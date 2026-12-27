import { Buffer } from 'node:buffer'

const BOUNDS = {
  intervalMs: [5000, 500, 120000],
  timeoutMs: [4000, 200, 60000],
  maxCalls: [24, 1, 500],
  maxTokens: [60000, 1, 2000000],
  maxCost: [0.5, 0, 100],
  outputTokens: [512, 16, 4096]
}
const MODES = ['classic', 'human', 'realtime', 'halftime']
const MAX_RESPONSE = 128 * 1024
const IDLE_MS = 60 * 60 * 1000
const object = value => value !== null && typeof value === 'object' && !Array.isArray(value)
const id = value => typeof value === 'string' && /^[A-Za-z0-9_.:-]{1,96}$/.test(value)
const shortText = (s, max) => typeof s === 'string' && s.length <= max

function readLimits(limits = {}) {
  if (!object(limits)) return null
  const out = {}
  for (const [key, [fallback, min, max]] of Object.entries(BOUNDS)) {
    const value = limits[key] === undefined ? fallback : limits[key]
    if (!Number.isFinite(value) || value < min || value > max ||
      (key !== 'maxCost' && !Number.isInteger(value))) return null
    out[key] = value
  }
  return out
}

function price(raw) {
  return /^\d{1,7}(?:\.\d{1,6})?$/.test(raw) && Number(raw) <= 1000000 ? Number(raw) : null
}

function readProviders(env) {
  const providers = new Map()
  for (const name of (env.GROVE_PROVIDERS || '').split(',')) {
    const id = name.trim().toLowerCase()
    if (!/^[a-z][a-z0-9_]{0,31}$/.test(id) || providers.has(id)) continue
    const field = suffix => (env['GROVE_' + id.toUpperCase() + '_' + suffix] || '').trim()
    const url = URL.parse(field('BASE_URL'))
    const local = ['127.0.0.1', '[::1]', 'localhost'].includes(url?.hostname)
    const safeUrl = url && !url.username && !url.password && !url.search && !url.hash &&
      (url.protocol === 'https:' || (url.protocol === 'http:' && local))
    const tokenField = field('TOKEN_FIELD') || 'max_completion_tokens'
    const noAuth = local && field('LOCAL_NO_AUTH') === '1'
    const key = noAuth ? '' : field('API_KEY')
    const label = field('LABEL') || id
    const model = field('MODEL')
    const inputPrice = price(field('INPUT_PRICE'))
    const outputPrice = price(field('OUTPUT_PRICE'))
    const ready = !!safeUrl && (noAuth || /^[!-~]+$/.test(key)) && !!model &&
      model.length <= 160 && label.length <= 80 &&
      ['max_completion_tokens', 'max_tokens'].includes(tokenField) &&
      inputPrice !== null && outputPrice !== null
    providers.set(id, {
      public: { id, label: label.slice(0, 80), model: model.slice(0, 160), ready, inputPrice, outputPrice },
      endpoint: safeUrl ? url.href.replace(/\/+$/, '') + '/chat/completions' : null,
      tokenField, key
    })
  }
  return providers
}

function prompt({ side, mode, instructions = '', memory = '', observation, rules }) {
  if (!shortText(rules, 8000) || !rules.trim() || !shortText(memory, 2000) ||
      !shortText(instructions, 2000) || !object(observation)) return null
  try {
    if (Buffer.byteLength(JSON.stringify(observation)) > 32768) return null
    return [
      { role: 'system', content: '你是对战智能体。只输出符合以下协议的单个 JSON 对象。\n' + rules },
      { role: 'user', content: JSON.stringify({ side, mode, instructions, memory, observation }) }
    ]
  } catch {
    return null
  }
}

// 以万亿分之一美元记账，避免多次小额累加后在预算边界上产生浮点偏差。
function fee(provider, input, output) {
  const rate = price => BigInt(Math.round(price * 1e6))
  return rate(provider.inputPrice) * BigInt(input) + rate(provider.outputPrice) * BigInt(output)
}

function failure(entry, error, stop = false) {
  return { ok: false, decision: null, usage: usage(entry), estimated: !!entry?.estimated, error, stop }
}

function stopSide(entry, reason) {
  entry.stop = reason + (entry.estimated ? '，保留预扣' : '') + '，本局该侧已停用 API'
  return failure(entry, entry.stop, true)
}

function usage(entry) {
  if (!entry) return { calls: 0, tokens: 0, cost: 0 }
  return { calls: entry.calls, tokens: entry.tokens, cost: Number(entry.cost) / 1e12 }
}

class ReplyError extends Error {}

async function readReply(response) {
  if (!response.ok || Number(response.headers.get('content-length')) > MAX_RESPONSE) {
    await response.body?.cancel()
    if (response.ok) throw new ReplyError('模型响应过大')
    throw new ReplyError('模型服务返回 HTTP ' + response.status)
  }
  let size = 0
  const chunks = []
  for await (const chunk of response.body) {
    size += chunk.length
    if (size > MAX_RESPONSE) throw new ReplyError('模型响应过大')
    chunks.push(chunk)
  }
  try {
    return JSON.parse(Buffer.concat(chunks).toString('utf8'))
  } catch {
    throw new ReplyError('模型服务未返回 JSON')
  }
}

function readDecision(reply, key) {
  const choice = reply?.choices?.[0]
  const content = choice?.message?.content
  if ((choice?.finish_reason && choice.finish_reason !== 'stop') || typeof content !== 'string' ||
      Buffer.byteLength(content) > 32768) return null
  try {
    const text = content.trim().replace(/^```(?:json)?\s*([\s\S]*?)\s*```$/i, '$1')
    const decision = JSON.parse(text, (name, value) => {
      if (['__proto__', 'constructor', 'prototype'].includes(name) ||
        (typeof value === 'number' && !Number.isFinite(value))) throw new Error()
      return value
    })
    if (!object(decision) || (key && JSON.stringify(decision).includes(key))) return null
    return decision
  } catch {
    return null
  }
}

export function createGateway({ env = process.env, fetchImpl = globalThis.fetch } = {}) {
  const providers = readProviders(env)
  const entries = new Map()
  let active = 0

  async function decide(payload, signal) {
    if (!object(payload) || !id(payload.match) || !id(payload.agent) || !id(payload.provider) ||
        !['plant', 'zombie'].includes(payload.side) || !MODES.includes(payload.mode)) {
      return failure(null, '对局或智能体标识无效', true)
    }
    const { match, side, mode, agent } = payload
    const now = performance.now()
    for (const [key, entry] of entries) {
      if (!entry.pending && now - entry.touched >= IDLE_MS) entries.delete(key)
    }
    const slot = match + '/' + side
    const other = entries.get(match + (side === 'plant' ? '/zombie' : '/plant'))
    let entry = entries.get(slot)
    const provider = providers.get(payload.provider)
    if (!provider?.public.ready) return failure(entry, '模型、价格或本机认证配置不完整', true)
    const limits = readLimits(payload.limits)
    if (!limits) return failure(entry, '模型调用限额无效', true)
    const messages = prompt(payload)
    if (!messages) return failure(entry, '规则、记忆或观测格式不符或过长')
    const quota = JSON.stringify(limits)
    if (other && (mode !== other.mode ||
        (['realtime', 'halftime'].includes(mode) && quota !== other.quota))) {
      return failure(entry, '双方模式不一致，或编程对战配额不对等', true)
    }
    if (!entry) {
      if (entries.size >= 512) return failure(null, '对局记账已满，请稍后重试')
      entry = { mode, provider, agent, quota, touched: now, last: -Infinity, calls: 0,
        tokens: 0, cost: 0n, estimated: false, pending: false }
      entries.set(slot, entry)
    }
    if (entry.provider !== provider || entry.agent !== agent || entry.mode !== mode || entry.quota !== quota) {
      return failure(entry, '本局已锁定智能体、模型和预算', true)
    }
    entry.touched = now
    if (entry.stop) return failure(entry, entry.stop, true)
    if (entry.pending) return failure(entry, '上一次请求尚未结束')
    if (entry.calls >= limits.maxCalls) return stopSide(entry, '本局调用次数已用完')
    if (now - entry.last < limits.intervalMs) return failure(entry, '尚未到下次调用时间')
    if (active >= 8) return failure(entry, '网关繁忙，请稍后重试')
    if (signal?.aborted) return failure(entry, '请求已取消')

    const input = Buffer.byteLength(JSON.stringify(messages)) + 128
    const output = limits.outputTokens
    const reserve = fee(provider.public, input, output)
    if (entry.tokens + input + output > limits.maxTokens) {
      return stopSide(entry, '剩余 token 不足以预留本次调用')
    }
    if (Number(entry.cost + reserve) / 1e12 > limits.maxCost) {
      return stopSide(entry, '剩余费用不足以预留本次调用')
    }

    // 请求一旦发出，就可能在断线或超时之后继续计费。先占用配额，再按可信回执结算。
    entry.pending = true
    entry.last = now
    entry.calls++
    entry.estimated = true
    entry.tokens += input + output
    entry.cost += reserve
    active++
    const expiry = new AbortController()
    const timer = setTimeout(() => expiry.abort(), limits.timeoutMs)
    const cancel = signal ? AbortSignal.any([signal, expiry.signal]) : expiry.signal
    let onAbort
    try {
      const canceled = new Promise((_, reject) => {
        onAbort = () => reject(new Error())
        cancel.addEventListener('abort', onAbort, { once: true })
      })
      const headers = { 'Content-Type': 'application/json' }
      if (provider.key) headers.Authorization = 'Bearer ' + provider.key
      const call = fetchImpl(provider.endpoint, {
        method: 'POST', headers, signal: cancel, redirect: 'error',
        body: JSON.stringify({ model: provider.public.model, messages, [provider.tokenField]: output, stream: false })
      }).then(readReply)
      const reply = await Promise.race([call, canceled])
      if (cancel.aborted || performance.now() - now >= limits.timeoutMs) throw new Error()
      if (!object(reply?.usage)) return stopSide(entry, '模型服务缺少用量回执')
      const { prompt_tokens: p, completion_tokens: c, total_tokens: total } = reply.usage
      const prior = entry.tokens - input - output
      if (![p, c].every(Number.isSafeInteger) || p <= 0 || c < 0 ||
          !Number.isSafeInteger(prior + p + c) || (total !== undefined && total !== p + c)) {
        return stopSide(entry, '用量回执不完整或矛盾')
      }
      entry.tokens = prior + p + c
      entry.cost += fee(provider.public, p, c) - reserve
      entry.estimated = false
      if (entry.tokens > limits.maxTokens || Number(entry.cost) / 1e12 > limits.maxCost) {
        return stopSide(entry, '回执用量超出预留，累计 token 或费用已超过预算')
      }
      if (p > input || c > output) return stopSide(entry, '回执用量超出预留')
      const decision = readDecision(reply, provider.key)
      if (!decision) return failure(entry, '模型未给出完整有效的 JSON 决策')
      return { ok: true, decision, usage: usage(entry), estimated: false }
    } catch (error) {
      if (signal?.aborted) return stopSide(entry, '请求已取消')
      if (cancel.aborted || performance.now() - now >= limits.timeoutMs) {
        return stopSide(entry, '模型响应超时')
      }
      return stopSide(entry, error instanceof ReplyError ? error.message : '模型连接失败')
    } finally {
      clearTimeout(timer)
      cancel.removeEventListener('abort', onAbort)
      entry.pending = false
      active--
    }
  }

  return { providers: () => [...providers.values()].map(p => ({ ...p.public })), decide }
}
