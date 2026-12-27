using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Garden
{
    // 所有公开方法均在游戏主线程使用。管道线程不接触 Unity、档案或对局状态。
    public sealed class ModelLink : IDisposable
    {
        const string GatewayHash = "0ED77F90649BE1E17A3D9E3F39141FBBFE7173714BA32A32AAF411939A3C2464";
        const string BridgeHash = "7E29AB1A984DCD8838009A0F0EA7BE34995779A758DB36097403E50A07F6391C";
        const string Unknown = "{\"ok\":false,\"stop\":true,\"unknown\":true,\"error\":\"模型管道中断，用量待核，已停止调用\"}";
        const string Refused = "{\"ok\":false,\"stop\":true,\"error\":\"本机未发出请求，请核对模型连接和请求长度\"}";
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        readonly Dictionary<int, Pending> pending = new Dictionary<int, Pending>();
        readonly Queue<Action> rejected = new Queue<Action>();
        int serial;
        Transport pipe;
        long opened;
        string[] aliases = new string[0];
        bool disposed;

        public bool Ready { get { return pipe != null && aliases.Length > 0 && !pipe.Closed; } }
        public string Status { get; private set; }
        public string[] Providers { get { return (string[])aliases.Clone(); } }
        public ModelLink() { Status = "本机模型未启用"; }

        sealed class Pending
        {
            internal Action<string> callback;
            internal long started;
        }

        static void Verify(string file, string expected)
        {
            using (var input = File.OpenRead(file))
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "") != expected)
                    throw new InvalidDataException();
        }

        public void Open(string pipeDir, string profileDir)
        {
            if (disposed || pipe != null) return;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT || IntPtr.Size != 8)
            {
                Status = "模型通道需要 Windows x64";
                return;
            }
            try
            {
                string node = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe");
                string config = Path.GetFullPath(Path.Combine(profileDir, "models.env"));
                if (!File.Exists(config)) { Status = "未找到 models.env，仍可离线对战"; return; }
                if (!File.Exists(node)) { Status = "需要 Program Files 下的 Node.js 22.12+"; return; }
                pipeDir = Path.GetFullPath(pipeDir);
                Verify(Path.Combine(pipeDir, "bridge.mjs"), BridgeHash);
                Verify(Path.Combine(pipeDir, "gateway.mjs"), GatewayHash);
                opened = Stopwatch.GetTimestamp();
                Status = "读取模型别名…";
                pipe = new Transport();
                pipe.Start(node, pipeDir, config);
            }
            catch (InvalidDataException) { Close("模型管道文件校验失败"); }
            catch { Close("模型管道启动失败，仍可离线对战"); }
        }

        public void Decide(string payload, Action<string> finished)
        {
            if (finished == null) throw new ArgumentNullException("finished");
            if (!Ready || pending.Count >= 8 || String.IsNullOrEmpty(payload) || Utf8.GetByteCount(payload) > 98304 ||
                payload.IndexOf('\r') >= 0 || payload.IndexOf('\n') >= 0)
            {
                rejected.Enqueue(delegate { finished(Refused); });
                return;
            }
            int id = ++serial;
            pending.Add(id, new Pending { callback = finished, started = Stopwatch.GetTimestamp() });
            pipe.Send(id.ToString(CultureInfo.InvariantCulture) + " " + payload);
        }

        public void CancelAll()
        {
            rejected.Clear();
            pending.Clear();
            if (Ready) pipe.Cancel();
        }

        public void Poll()
        {
            int count = rejected.Count;
            for (int n = 0; n < count && rejected.Count > 0; ++n) rejected.Dequeue()();
            string line;
            while (pipe != null && pipe.incoming.TryDequeue(out line))
            {
                int split = line.IndexOf(' '), id;
                if (split < 1 || !Int32.TryParse(line.Substring(0, split), out id)) continue;
                string data = line.Substring(split + 1);
                if (id == 0)
                {
                    if (data == "-" || data.Length == 0) { Close("没有可用模型，请检查本机配置和单价"); return; }
                    aliases = data.Split(',');
                    Status = "本机管道已连接 · " + aliases.Length + " 个模型";
                    continue;
                }
                Pending p;
                if (!pending.TryGetValue(id, out p)) continue;
                pending.Remove(id);
                p.callback(data);
            }
            if (pipe == null) return;
            long now = Stopwatch.GetTimestamp();
            if (pipe.Closed || (aliases.Length == 0 && now - opened > Stopwatch.Frequency * 6))
            {
                Close("模型通道不可用，请检查 Node.js 22.12+ 和配置");
                return;
            }
            foreach (var req in pending.Values)
            {
                if (now - req.started > Stopwatch.Frequency * 64)
                {
                    Close("等待模型管道超时，用量待核");
                    return;
                }
            }
        }

        void Close(string reason)
        {
            Status = reason;
            aliases = new string[0];
            Transport previous = pipe;
            pipe = null;
            if (previous != null) previous.Dispose();
            var unreported = new List<Pending>(pending.Values);
            pending.Clear();
            foreach (var req in unreported) req.callback(Unknown);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CancelAll();
            Close("模型通道已关闭");
        }

        sealed class Transport : IDisposable
        {
            // Windows x64 的 JOBOBJECT_EXTENDED_LIMIT_INFORMATION.LimitFlags 在偏移 16。
            [StructLayout(LayoutKind.Explicit, Size = 144)] struct JobLimits { [FieldOffset(16)] public uint flags; }
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr attr, string name);
            [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimits info, int length);
            [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
            [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

            readonly BlockingCollection<string> outgoing = new BlockingCollection<string>();
            internal readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
            internal volatile bool Closed;
            IntPtr job;
            Process worker;
            StreamWriter input;

            internal void Start(string node, string dir, string config)
            {
                job = CreateJobObject(IntPtr.Zero, null);
                var limits = new JobLimits { flags = 0x2000 };
                if (job == IntPtr.Zero || !SetInformationJobObject(job, 9, ref limits, 144))
                    throw new IOException();
                var launch = new ProcessStartInfo(node, "bridge.mjs") {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Utf8
                };
                launch.EnvironmentVariables.Clear();
                launch.EnvironmentVariables["SystemRoot"] = Environment.GetEnvironmentVariable("SystemRoot");
                worker = new Process { StartInfo = launch };
                worker.OutputDataReceived += delegate(object sender, DataReceivedEventArgs args) {
                    if (args.Data == null) Closed = true;
                    else incoming.Enqueue(args.Data);
                };
                worker.ErrorDataReceived += delegate { }; // 丢弃上游错误原文，避免回显或日志泄露。
                if (!worker.Start() || !AssignProcessToJobObject(job, worker.Handle)) throw new IOException();
                worker.BeginErrorReadLine();
                worker.BeginOutputReadLine();
                input = new StreamWriter(worker.StandardInput.BaseStream, Utf8) { AutoFlush = true };
                new Thread(Write) { IsBackground = true, Name = "Garden model pipe" }.Start();
                // 先加入随父进程关闭的作业，再告知配置路径。进程参数不含路径、凭据或局面。
                Send("0 " + Convert.ToBase64String(Utf8.GetBytes(config)));
            }

            internal void Send(string message) { outgoing.Add(message); }
            internal void Cancel()
            {
                string removed;
                while (outgoing.TryTake(out removed)) { }
                outgoing.Add("cancel");
            }

            void Write()
            {
                try
                {
                    foreach (string line in outgoing.GetConsumingEnumerable())
                    {
                        if (Closed) break;
                        input.WriteLine(line);
                    }
                }
                catch { Closed = true; }
            }

            public void Dispose()
            {
                Closed = true;
                outgoing.CompleteAdding();
                if (job != IntPtr.Zero) { CloseHandle(job); job = IntPtr.Zero; }
                if (worker == null) return;
                try { if (!worker.HasExited) worker.Kill(); worker.WaitForExit(1200); } catch { }
                worker.Dispose();
            }
        }
    }
}
