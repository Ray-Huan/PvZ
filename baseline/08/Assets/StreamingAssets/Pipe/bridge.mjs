// 模型配置只由本进程按已启用用户档案的路径读取。没有监听端口、命令执行或自动探测。
import { createInterface } from 'node:readline'
import { readFileSync, lstatSync } from 'node:fs'
import { basename, isAbsolute } from 'node:path'
import { parseEnv } from 'node:util'
import { createGateway } from './gateway.mjs'

const [major,minor]=process.versions.node.split('.').map(Number)
if (major<22 || (major===22 && minor<12)) process.exit(1)
const input=createInterface({input:process.stdin,crlfDelay:Infinity})
const pending=new Map()
let gateway=null
const send=(id,body)=>process.stdout.write(id+' '+body+'\n')
const reject=(id,error)=>send(id,JSON.stringify({ok:false,stop:true,error}))
function cancelAll(){for(const c of pending.values()) c.abort()}
input.once('close',()=>{cancelAll();process.exit(0)})
process.stdout.once('error',()=>process.exit(1))

function open(encoded) {
  const file=Buffer.from(encoded,'base64').toString('utf8')
  if(!isAbsolute(file)||basename(file)!=='models.env') throw Error()
  const stat=lstatSync(file)
  if(!stat.isFile()||stat.size>65536)throw Error()
  const env=parseEnv(readFileSync(file,'utf8').replace(/^\uFEFF/,''))
  gateway=createGateway({env})
  const ids=gateway.providers().filter(p=>p.ready).map(p=>p.id)
  if(!ids.length) throw Error()
  // 元数据、价格、模型原名和本地地址都不会传给 UI。
  return ids.join(',')
}

function normalize(decision,side,mode) {
  const source=decision?.actions
  if(!Array.isArray(source))return null
  const plant=side==='plant',actions=[]
  for(const entry of source.slice(0,6)){
    if(!entry||!Number.isInteger(entry.card)||!Number.isInteger(entry.row))return null
    const {card,row}=entry
    if(plant&&mode==='human'&&card===-2&&row>=0&&row<=2147483647){
      actions.push({card,row,col:-1})
      continue
    }
    if((card===-4||card===-1)&&Number.isInteger(entry.unit)&&entry.unit>0&&entry.unit<2147483647){
      if(row<0||row>4)return null
      const col=plant?entry.col:-1
      if(plant&&(!Number.isInteger(col)||col<0||col>8))return null
      if(!plant&&entry.col!==undefined&&entry.col!==-1)return null
      const x=card===-4&&!plant?entry.x:-1
      if(!Number.isFinite(x)||(x!==-1&&(x<=0||x>10.1)))return null
      actions.push({card,row,col,unit:entry.unit,x})
      continue
    }
    if(!plant&&entry.col!==undefined&&entry.col!==-1)return null
    if(row<0||row>4||(plant?(card < -1||card>5):(card<6||card>11)))return null
    if(plant&&(!Number.isInteger(entry.col)||entry.col<0||entry.col>8))return null
    actions.push({card,row,col:plant?entry.col:-1})
  }
  return {actions}
}

input.on('line',async line=>{
  if(line==='cancel'){cancelAll();return}
  const at=line.indexOf(' '),id=line.slice(0,at)
  if(at<1||!/^\d{1,10}$/.test(id))return
  const body=line.slice(at+1)
  if(!gateway){
    if(id!=='0'||body.length>90000)return send('0','-')
    try{send('0',open(body))}catch{send('0','-')}
    return
  }
  if(id==='0'||pending.has(id)||pending.size>=8||Buffer.byteLength(body)>98304)
    return reject(id,'本机管道请求已拒绝')
  let packet
  try{packet=JSON.parse(body)}catch{return reject(id,'请求必须是 JSON')}
  if(!packet||!['human','classic'].includes(packet.mode)||!packet.limits||
     !['maxCalls','maxTokens','maxCost','outputTokens','intervalMs','timeoutMs'].every(k=>Object.hasOwn(packet.limits,k)))
    return reject(id,'模式或预算字段不完整')
  const controller=new AbortController()
  pending.set(id,controller)
  try{
    const reply=await gateway.decide(packet,controller.signal)
    if(reply.ok){
      reply.decision=normalize(reply.decision,packet.side,packet.mode)
      if(!reply.decision){
        reply.ok=false
        reply.error='模型出牌格式或阵营错误'
      }
    }
    // 本侧一旦有失败就停用，调用方只负责下一次主动决策，不自动重发。
    reply.stop=!reply.ok || reply.usage.calls>=packet.limits.maxCalls
    send(id,JSON.stringify(reply))
  }catch{
    send(id,JSON.stringify({ok:false,stop:true,unknown:true,error:'模型用量待核，本侧停止调用'}))
  }finally{
    pending.delete(id)
  }
})
