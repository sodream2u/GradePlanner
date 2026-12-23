using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GradeWidgets
{
    // 이미 실행 중인 프로그램에 명령(gpwidget:// 주소, show, quit)을 전달하는 통로
    static class Ipc
    {
        static readonly string PipeName = Program.AppId + "_" + Environment.UserName + "_" + System.Diagnostics.Process.GetCurrentProcess().SessionId;

        public static bool Send(string msg)
        {
            try
            {
                using (var c = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    c.Connect(3000);
                    var b = Encoding.UTF8.GetBytes(msg ?? "");
                    c.Write(b, 0, b.Length);
                    c.Flush();
                }
                return true;
            }
            catch { return false; }
        }

        public static void StartServer(Control invoker, Action<string> onMessage)
        {
            var th = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        using (var s = new NamedPipeServerStream(PipeName, PipeDirection.In, 1))
                        {
                            s.WaitForConnection();
                            string m;
                            using (var r = new StreamReader(s, Encoding.UTF8)) m = r.ReadToEnd();
                            if (!invoker.IsDisposed) invoker.BeginInvoke(onMessage, m);
                        }
                    }
                    catch { Thread.Sleep(500); }
                }
            }) { IsBackground = true, Name = "ipc" };
            th.Start();
        }
    }
}
