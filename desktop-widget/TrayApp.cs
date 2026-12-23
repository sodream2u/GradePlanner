using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace GradeWidgets
{
    // 알림 영역(오른쪽 아래) 아이콘 + 위젯 창들을 관리
    class TrayApp : ApplicationContext
    {
        public readonly AppSettings S;
        readonly NotifyIcon tray;
        readonly Control invoker = new Control();
        readonly List<WidgetForm> forms = new List<WidgetForm>();
        Task<CoreWebView2Environment> envTask;
        public bool Exiting { get; private set; }
        public static Icon AppIcon;

        public TrayApp(bool welcome, string url)
        {
            S = AppSettings.Load();
            var h = invoker.Handle;   // 다른 스레드에서 받은 명령을 이 화면 스레드로 넘기는 데 씀
            using (var st = typeof(Program).Assembly.GetManifestResourceStream("app.ico")) AppIcon = new Icon(st);

            tray = new NotifyIcon { Icon = AppIcon, Text = Program.AppName, Visible = true, ContextMenuStrip = BuildMenu() };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowAll(); };
            Ipc.StartServer(invoker, HandleCommand);

            foreach (var w in S.Widgets.ToList()) Open(w);

            if (welcome)
                tray.ShowBalloonTip(8000, "설치가 끝났어요", "사이트의 [바탕화면 위젯] 메뉴에서 위젯을 추가하거나, 이 아이콘을 오른쪽 단추로 눌러 [위젯 추가]를 고르세요.", ToolTipIcon.Info);
            if (url != null) invoker.BeginInvoke((Action)(() => HandleCommand(url)));
        }

        // ------------------------------------------------------------ WebView2(엣지 화면) 준비: 모든 위젯이 같은 저장 공간을 씀(테마·학급 선택 등 공유)
        public Task<CoreWebView2Environment> Env => envTask ?? (envTask = CreateEnv());

        async Task<CoreWebView2Environment> CreateEnv()
        {
            try
            {
                var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : Environment.Is64BitProcess ? "x64" : "x86";
                var dir = Path.Combine(Program.InstallDir, "runtimes", arch);
                var dll = Path.Combine(dir, "WebView2Loader.dll");
                using (var st = typeof(Program).Assembly.GetManifestResourceStream("native." + arch + ".WebView2Loader.dll"))
                {
                    if (!File.Exists(dll) || new FileInfo(dll).Length != st.Length)
                    {
                        Directory.CreateDirectory(dir);
                        using (var f = File.Create(dll)) st.CopyTo(f);
                    }
                }
                CoreWebView2Environment.SetLoaderDllFolderPath(dir);
                CoreWebView2Environment.GetAvailableBrowserVersionString();   // WebView2가 없으면 여기서 예외
            }
            catch (WebView2RuntimeNotFoundException)
            {
                if (MessageBox.Show("위젯 화면을 보여 주는 'Microsoft Edge WebView2 런타임'이 이 컴퓨터에 없어요.\n[확인]을 누르면 마이크로소프트 다운로드 페이지가 열려요. 설치한 뒤 위젯 프로그램을 다시 실행해 주세요.",
                        Program.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK)
                    OpenExternal("https://developer.microsoft.com/microsoft-edge/webview2/#download-section");
                return null;
            }
            catch (Exception ex)
            {
                MessageBox.Show("위젯 화면을 준비하지 못했어요.\n\n" + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
            return await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.InstallDir, "WebView2"));
        }

        // ------------------------------------------------------------ 알림 영역 메뉴
        ToolStripMenuItem autoItem;

        ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip();
            var add = new ToolStripMenuItem("위젯 추가");
            foreach (var p in Pages.List) { var id = p[0]; add.DropDownItems.Add(p[1], null, (s, e) => AddWidget(id)); }
            m.Items.Add(add);
            m.Items.Add("모든 위젯 보이기", null, (s, e) => ShowAll());
            m.Items.Add("모든 위젯 숨기기", null, (s, e) => forms.ForEach(f => f.Hide()));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("사이트 열기", null, (s, e) => { if (EnsureSite()) OpenExternal(S.Site); });
            m.Items.Add("사이트 주소 바꾸기…", null, (s, e) => AskSite(true));
            autoItem = new ToolStripMenuItem("컴퓨터를 켤 때 자동 실행") { CheckOnClick = true };
            autoItem.Click += (s, e) => { try { Installer.SetAutoStart(autoItem.Checked); } catch (Exception ex) { MessageBox.Show(ex.Message, Program.AppName); } };
            m.Items.Add(autoItem);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("버전 " + Program.Version).Enabled = false;
            m.Items.Add("제거…", null, (s, e) => { if (Installer.Uninstall(true)) ExitAll(); });
            m.Items.Add("종료", null, (s, e) => ExitAll());
            m.Opening += (s, e) => { try { autoItem.Checked = Installer.IsAutoStart(); } catch { } };
            return m;
        }

        // ------------------------------------------------------------ 명령 처리 (사이트 단추 gpwidget://…, 두 번째 실행)
        void HandleCommand(string msg)
        {
            msg = (msg ?? "").Trim();
            if (msg == "quit") { ExitAll(); return; }
            if (msg.StartsWith(Program.Protocol + ":", StringComparison.OrdinalIgnoreCase))
            {
                var q = ParseQuery(msg);
                if (q.TryGetValue("site", out var site))
                {
                    var n = AppSettings.NormalizeSite(site);
                    if (n.Length > 0 && n != S.Site)
                    {
                        S.Site = n; S.Save();
                        forms.ForEach(f => f.Reload(true));
                    }
                }
                if (q.TryGetValue("page", out var page) && Pages.Valid(page)) { AddWidget(page); return; }
                ShowAll();
                if (forms.Count == 0) tray.ShowBalloonTip(5000, Program.AppName, "사이트와 연결했어요. 사이트에서 [위젯 추가하기]를 누르거나 이 아이콘의 [위젯 추가]를 고르세요.", ToolTipIcon.Info);
                return;
            }
            ShowAll();
            if (forms.Count == 0) tray.ShowBalloonTip(5000, Program.AppName, "실행 중이에요. 이 아이콘을 오른쪽 단추로 눌러 [위젯 추가]를 고르세요.", ToolTipIcon.Info);
        }

        static Dictionary<string, string> ParseQuery(string url)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int i = url.IndexOf('?'); if (i < 0) return d;
            foreach (var part in url.Substring(i + 1).Split('&'))
            {
                var kv = part.Split(new[] { '=' }, 2);
                if (kv.Length == 2) { try { d[Uri.UnescapeDataString(kv[0])] = Uri.UnescapeDataString(kv[1].Replace('+', ' ')); } catch { } }
            }
            return d;
        }

        // ------------------------------------------------------------ 위젯
        public void AddWidget(string page)
        {
            if (!EnsureSite()) return;
            var area = Screen.PrimaryScreen.WorkingArea;
            int k = forms.Count % 8;
            float dpi = DpiScale();
            int w = (int)(420 * dpi), h = (int)(560 * dpi);
            var cfg = new WidgetCfg
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 10), Page = page, Zoom = 0.9, Refresh = 30,
                W = w, H = h, X = area.Right - w - 24 - k * 30, Y = area.Top + 24 + k * 30
            };
            S.Widgets.Add(cfg); S.Save();
            var f = Open(cfg); f.Activate();
        }

        WidgetForm Open(WidgetCfg cfg)
        {
            var f = new WidgetForm(this, cfg);
            forms.Add(f);
            f.Show();
            return f;
        }

        public void RemoveWidget(WidgetForm f)
        {
            forms.Remove(f);
            S.Widgets.Remove(f.Cfg); S.Save();
            f.CloseForGood();
        }

        void ShowAll()
        {
            foreach (var f in forms) { f.Show(); if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal; f.BringToFront(); }
        }

        public bool EnsureSite() => S.Site.Length > 0 || AskSite(false);

        bool AskSite(bool change)
        {
            var v = InputBox.Show(Program.AppName,
                (change ? "" : "먼저 위젯에 띄울 사이트 주소를 알려 주세요.\n") + "사이트 주소(예: https://내아이디.github.io/gradeplanner/)",
                S.Site);
            if (v == null) return S.Site.Length > 0;
            var n = AppSettings.NormalizeSite(v);
            if (n.Length == 0) { MessageBox.Show("주소가 올바르지 않아요.", Program.AppName); return S.Site.Length > 0; }
            if (n != S.Site) { S.Site = n; S.Save(); forms.ForEach(f => f.Reload(true)); }
            return true;
        }

        public static float DpiScale()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        public static void OpenExternal(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        public void ExitAll()
        {
            if (Exiting) return;
            Exiting = true;
            S.Save();
            foreach (var f in forms.ToList()) f.CloseForGood();
            forms.Clear();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }
}
