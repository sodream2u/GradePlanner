using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GradeWidgets
{
    // 위젯 창 하나: 테두리 없는 창 + 위쪽 손잡이 줄(끌어서 옮기기, 단추) + 사이트 페이지
    class WidgetForm : Form
    {
        public readonly WidgetCfg Cfg;
        readonly TrayApp app;
        readonly WebView2 web;
        readonly Panel head;
        readonly Label title;
        readonly ContextMenuStrip menu;
        readonly Timer saveTimer = new Timer { Interval = 700 };
        readonly Timer refreshTimer = new Timer { Interval = 30000 };
        DateTime lastLoad = DateTime.Now;
        string day = DateTime.Today.ToString("yyyyMMdd");
        bool ready, closingForGood;
        readonly float k;
        int Px(int v) => (int)Math.Round(v * k);

        static readonly Color Edge = Color.FromArgb(203, 213, 225), HeadBg = Color.FromArgb(241, 245, 249), HeadFg = Color.FromArgb(51, 65, 85);

        public WidgetForm(TrayApp app, WidgetCfg cfg)
        {
            this.app = app; Cfg = cfg;
            k = TrayApp.DpiScale();
            Text = Pages.Label(cfg.Page) + " - 학년 위젯";
            Icon = TrayApp.AppIcon;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Edge;
            Padding = new Padding(Px(4));   // 가장자리 4px: 끌어서 크기 조절
            MinimumSize = new Size(Px(180), Px(120));
            Font = new Font("Malgun Gothic", 9f);
            Bounds = FitOnScreen(new Rectangle(cfg.X, cfg.Y, cfg.W > 0 ? cfg.W : Px(420), cfg.H > 0 ? cfg.H : Px(560)));
            TopMost = cfg.TopMost;

            // 위쪽 손잡이 줄
            head = new Panel { Dock = DockStyle.Top, Height = Px(26), BackColor = HeadBg };
            title = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = HeadFg, Font = new Font("Malgun Gothic", 9f, FontStyle.Bold), Padding = new Padding(Px(6), 0, 0, 0), AutoEllipsis = true };
            // 오른쪽에 붙는 단추: 화면에는 왼쪽부터 ⟳ － ＋ ☰
            var more = HeadButton("☰", "위젯 메뉴 (페이지 바꾸기·배율·항상 위·삭제)", null);
            head.Controls.Add(HeadButton("⟳", "새로고침", (s, e) => Reload(false)));
            head.Controls.Add(HeadButton("－", "작게 보기", (s, e) => SetZoom(Cfg.Zoom - 0.1)));
            head.Controls.Add(HeadButton("＋", "크게 보기", (s, e) => SetZoom(Cfg.Zoom + 0.1)));
            head.Controls.Add(more);
            head.Controls.Add(title);
            title.BringToFront();   // 단추들이 자리 잡은 뒤 남은 폭을 제목이 채움
            foreach (Control c in new Control[] { head, title }) { c.MouseDown += DragMove; c.DoubleClick += (s, e) => Reload(false); }

            menu = BuildMenu();
            more.Click += (s, e) => menu.Show(more, new Point(0, more.Height));
            title.ContextMenuStrip = menu; head.ContextMenuStrip = menu;

            web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(248, 250, 252) };
            Controls.Add(head);
            Controls.Add(web);
            web.BringToFront();   // 손잡이 줄이 먼저 위에 자리 잡고 나머지를 화면이 채움

            UpdateTitle();
            saveTimer.Tick += (s, e) => { saveTimer.Stop(); SaveBounds(); };
            refreshTimer.Tick += (s, e) => AutoRefresh();
            refreshTimer.Start();
            Load += async (s, e) => await InitWeb();
        }

        Button HeadButton(string text, string tip, EventHandler click)
        {
            var b = new Button
            {
                Text = text, Width = Px(26), Height = Px(26), Dock = DockStyle.Right, Margin = new Padding(0), FlatStyle = FlatStyle.Flat, TabStop = false,
                ForeColor = HeadFg, BackColor = HeadBg, Font = new Font("Malgun Gothic", 9f, FontStyle.Bold), Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(223, 232, 253);
            new ToolTip().SetToolTip(b, tip);
            if (click != null) b.Click += click;
            return b;
        }

        ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip();
            var page = new ToolStripMenuItem("띄울 페이지");
            foreach (var p in Pages.List) { var id = p[0]; page.DropDownItems.Add(new ToolStripMenuItem(p[1], null, (s, e) => SetPage(id)) { Tag = id }); }
            var zoom = new ToolStripMenuItem("배율");
            foreach (var z in new[] { 0.5, 0.6, 0.7, 0.8, 0.9, 1.0, 1.1, 1.25, 1.5, 1.75, 2.0 }) { var v = z; zoom.DropDownItems.Add(new ToolStripMenuItem(Math.Round(z * 100) + "%", null, (s, e) => SetZoom(v)) { Tag = v }); }
            var refresh = new ToolStripMenuItem("자동 새로고침");
            foreach (var r in new[] { new object[] { 0, "끔" }, new object[] { 10, "10분마다" }, new object[] { 30, "30분마다" }, new object[] { 60, "1시간마다" } })
            { var v = (int)r[0]; refresh.DropDownItems.Add(new ToolStripMenuItem((string)r[1], null, (s, e) => { Cfg.Refresh = v; app.S.Save(); }) { Tag = v }); }
            var top = new ToolStripMenuItem("항상 위에 표시");
            top.Click += (s, e) => { Cfg.TopMost = !Cfg.TopMost; TopMost = Cfg.TopMost; app.S.Save(); };
            m.Items.Add(page); m.Items.Add(zoom); m.Items.Add(refresh); m.Items.Add(top);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("새로고침", null, (s, e) => Reload(false));
            m.Items.Add("브라우저에서 열기", null, (s, e) => { if (app.S.Site.Length > 0) TrayApp.OpenExternal(app.S.Site + "index.html#/" + Cfg.Page); });
            m.Items.Add("새 위젯 추가", null, (s, e) => app.AddWidget(Cfg.Page));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("이 위젯 삭제", null, (s, e) =>
            {
                if (MessageBox.Show(this, "'" + Pages.Label(Cfg.Page) + "' 위젯을 삭제할까요?", Program.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK) app.RemoveWidget(this);
            });
            m.Opening += (s, e) =>
            {
                foreach (ToolStripMenuItem i in page.DropDownItems) i.Checked = (string)i.Tag == Cfg.Page;
                foreach (ToolStripMenuItem i in zoom.DropDownItems) i.Checked = Math.Abs((double)i.Tag - Cfg.Zoom) < 0.001;
                foreach (ToolStripMenuItem i in refresh.DropDownItems) i.Checked = (int)i.Tag == Cfg.Refresh;
                top.Checked = Cfg.TopMost;
            };
            return m;
        }

        // ------------------------------------------------------------ 화면(WebView2)
        string Url => app.S.Site + "index.html?w=1#/" + Cfg.Page;

        async System.Threading.Tasks.Task InitWeb()
        {
            try
            {
                var env = await app.Env;
                if (env == null || IsDisposed) return;
                await web.EnsureCoreWebView2Async(env);
                var c = web.CoreWebView2;
                c.Settings.IsStatusBarEnabled = false;
                c.Settings.IsZoomControlEnabled = true;
                // 새 창으로 여는 링크(일정 링크 등)는 기본 브라우저에서
                c.NewWindowRequested += (s, e) => { e.Handled = true; TrayApp.OpenExternal(e.Uri); };
                c.NavigationCompleted += (s, e) => lastLoad = DateTime.Now;
                web.ZoomFactorChanged += (s, e) => { if (ready && Math.Abs(web.ZoomFactor - Cfg.Zoom) > 0.001) { Cfg.Zoom = Math.Round(web.ZoomFactor, 2); app.S.Save(); } };
                web.ZoomFactor = Cfg.Zoom;
                ready = true;
                Navigate();
            }
            catch (Exception ex)
            {
                title.Text = "화면을 열지 못했어요: " + ex.Message;
            }
        }

        void Navigate()
        {
            if (!ready) return;
            if (app.S.Site.Length == 0) { web.CoreWebView2.NavigateToString("<meta charset=utf-8><body style='font-family:Malgun Gothic;color:#475569;padding:16px'>사이트 주소가 아직 없어요.<br>알림 영역 아이콘 › [사이트 주소 바꾸기]에서 입력해 주세요.</body>"); return; }
            web.CoreWebView2.Navigate(Url);
            lastLoad = DateTime.Now;
        }

        public void Reload(bool full)
        {
            if (!ready) return;
            if (full || web.Source == null || !web.Source.AbsoluteUri.StartsWith(app.S.Site, StringComparison.OrdinalIgnoreCase)) Navigate();
            else { web.CoreWebView2.Reload(); lastLoad = DateTime.Now; }
        }

        void SetPage(string id)
        {
            Cfg.Page = id; app.S.Save(); UpdateTitle(); Navigate();
        }

        void SetZoom(double z)
        {
            z = Math.Max(0.3, Math.Min(3, Math.Round(z, 2)));
            Cfg.Zoom = z; app.S.Save();
            if (ready) web.ZoomFactor = z;
            UpdateTitle();
        }

        void UpdateTitle()
        {
            title.Text = Pages.Label(Cfg.Page) + (Math.Abs(Cfg.Zoom - 1) > 0.001 ? "  " + Math.Round(Cfg.Zoom * 100) + "%" : "");
            Text = Pages.Label(Cfg.Page) + " - 학년 위젯";
        }

        // 쓰는 중(창 안에 마우스·입력)이 아닐 때만 자동 새로고침, 날짜가 바뀌면 새로고침
        void AutoRefresh()
        {
            if (!ready || !Visible || ContainsFocus || Bounds.Contains(Cursor.Position)) return;
            var today = DateTime.Today.ToString("yyyyMMdd");
            if (today != day || (Cfg.Refresh > 0 && (DateTime.Now - lastLoad).TotalMinutes >= Cfg.Refresh)) { day = today; Reload(false); }
        }

        // ------------------------------------------------------------ 창 옮기기·크기 조절·저장
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        void DragMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.Clicks > 1) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1 /* WM_NCLBUTTONDOWN */, (IntPtr)2 /* HTCAPTION */, IntPtr.Zero);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84 /* WM_NCHITTEST */ && (int)m.Result == 1 /* HTCLIENT */)
            {
                var p = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                int g = Px(6);
                bool l = p.X < g, r = p.X >= ClientSize.Width - g, t = p.Y < g, b = p.Y >= ClientSize.Height - g;
                int hit = t && l ? 13 : t && r ? 14 : b && l ? 16 : b && r ? 17 : l ? 10 : r ? 11 : t ? 12 : b ? 15 : 1;
                m.Result = (IntPtr)hit;
            }
        }

        // 테두리 없는 창도 작업 전환(Alt+Tab)에서 그림자·최소 크기 등이 자연스럽게
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000 /* CS_DROPSHADOW */; return cp; }
        }

        protected override void OnMove(EventArgs e) { base.OnMove(e); RestartSave(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); RestartSave(); }
        void RestartSave() { if (!IsHandleCreated) return; saveTimer.Stop(); saveTimer.Start(); }

        void SaveBounds()
        {
            if (WindowState != FormWindowState.Normal || closingForGood) return;
            Cfg.X = Left; Cfg.Y = Top; Cfg.W = Width; Cfg.H = Height;
            app.S.Save();
        }

        static Rectangle FitOnScreen(Rectangle r)
        {
            // 모니터를 빼는 등으로 저장된 자리가 화면 밖이면 주 화면 안으로
            if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(r.X + 40, r.Y, Math.Max(1, r.Width - 80), 30)))) return r;
            var a = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(r.Width, a.Width), h = Math.Min(r.Height, a.Height);
            return new Rectangle(a.Right - w - 24, a.Top + 24, w, h);
        }

        // Alt+F4 등으로 닫으면 지우지 않고 숨김(알림 영역 아이콘 › 모든 위젯 보이기로 다시 보임)
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!closingForGood && !app.Exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            base.OnFormClosing(e);
        }

        public void CloseForGood()
        {
            closingForGood = true;
            saveTimer.Stop(); refreshTimer.Stop();
            try { Close(); } catch { }
            try { Dispose(); } catch { }
        }
    }
}
