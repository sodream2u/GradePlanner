using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

namespace GradeWidgets
{
    // 학년 통합 관리 위젯: 사이트 페이지를 바탕화면의 작은 창(위젯)으로 띄우는 윈도우 프로그램
    //  - 설치: 받은 GradeWidgets.exe 를 실행하면 내 계정 폴더(%LOCALAPPDATA%\GradePlannerWidgets)에 복사·등록(관리자 권한 필요 없음)
    //  - 실행: 컴퓨터를 켜면 자동 실행(시작 프로그램 등록), 알림 영역 아이콘에서 위젯 추가·관리
    //  - 사이트의 [위젯 추가하기] 단추는 gpwidget://add?site=...&page=... 주소로 이 프로그램을 부름
    static class Program
    {
        public const string AppId = "GradePlannerWidgets";
        public const string AppName = "학년 통합 관리 위젯";
        public const string Protocol = "gpwidget";
        public static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppId);
        public static string InstalledExe => Path.Combine(InstallDir, "GradeWidgets.exe");
        public static string SelfExe => Path.GetFullPath(Application.ExecutablePath);
        public static string Version => typeof(Program).Assembly.GetName().Version.ToString(3);

        [STAThread]
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbedded;   // WebView2 DLL은 exe 안에 들어 있음
            Run(args);
        }

        static readonly System.Collections.Generic.Dictionary<string, Assembly> loaded = new System.Collections.Generic.Dictionary<string, Assembly>();

        static Assembly ResolveEmbedded(object sender, ResolveEventArgs e)
        {
            var name = new AssemblyName(e.Name).Name;
            lock (loaded)
            {
                if (loaded.TryGetValue(name, out var a)) return a;   // 같은 DLL을 두 번 불러오면 서로 다른 것으로 취급되므로 한 번만
                using (var st = typeof(Program).Assembly.GetManifestResourceStream("lib." + name + ".dll"))
                {
                    if (st == null) return null;
                    using (var ms = new MemoryStream()) { st.CopyTo(ms); a = Assembly.Load(ms.ToArray()); }
                }
                loaded[name] = a;
                return a;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var url = args.FirstOrDefault(a => a.StartsWith(Protocol + ":", StringComparison.OrdinalIgnoreCase));
            bool Has(string f) => args.Any(a => string.Equals(a, f, StringComparison.OrdinalIgnoreCase));

            if (Has("--uninstall")) { Installer.Uninstall(false); return; }

            // 설치된 자리가 아닌 곳(다운로드 폴더 등)에서 실행하면 설치(또는 업데이트) 후 설치된 프로그램을 실행
            if (!string.Equals(SelfExe, Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase))
            {
                Installer.InstallAndLaunch(url);
                return;
            }

            // 한 번만 실행: 이미 실행 중이면 그쪽에 전달하고 끝냄
            using (var mutex = new Mutex(true, @"Local\" + AppId, out bool first))
            {
                if (!first) { Ipc.Send(url ?? "show"); return; }
                var app = new TrayApp(Has("--welcome"), url);
                Application.Run(app);
                GC.KeepAlive(mutex);
            }
        }

        // 실행 중인 프로그램이 있으면 끄라고 알리고 끝날 때까지 기다림(설치·업데이트·제거 전에)
        public static void StopRunningInstance()
        {
            if (!IsRunning()) return;
            Ipc.Send("quit");
            for (int i = 0; i < 50 && IsRunning(); i++) Thread.Sleep(200);
            Thread.Sleep(800);   // 위젯 화면(브라우저) 프로세스가 끝날 시간
        }

        public static bool IsRunning()
        {
            try { using (Mutex.OpenExisting(@"Local\" + AppId)) return true; }
            catch { return false; }
        }
    }
}
