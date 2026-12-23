using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GradeWidgets
{
    // 설치·제거 (내 계정에만 설치하므로 관리자 권한이 필요 없음)
    static class Installer
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Program.AppId;
        static string ProtocolKey => @"Software\Classes\" + Program.Protocol;
        static string StartMenuLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "학년 위젯.lnk");
        static string DesktopLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "학년 위젯.lnk");
        static string Q(string s) => "\"" + s + "\"";

        public static void InstallAndLaunch(string url)
        {
            bool upgrade = File.Exists(Program.InstalledExe);
            string ask = upgrade
                ? Program.AppName + "을(를) 새 버전(" + Program.Version + ")으로 업데이트할까요?\n\n만들어 둔 위젯과 설정은 그대로 남아요."
                : Program.AppName + "을(를) 이 컴퓨터에 설치할까요?\n\n• 관리자 권한 없이 내 계정에만 설치돼요.\n• 컴퓨터를 켤 때 자동으로 실행돼요.\n• 화면 오른쪽 아래 알림 영역의 아이콘에서 위젯을 추가하고 관리해요.\n• 제거: 윈도우 설정 › 앱 › 설치된 앱 › " + Program.AppName;
            if (MessageBox.Show(ask, Program.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            try
            {
                Program.StopRunningInstance();
                Directory.CreateDirectory(Program.InstallDir);
                CopyWithRetry(Program.SelfExe, Program.InstalledExe);
                Register(Program.InstalledExe);
                if (!upgrade) SetAutoStart(true);
                else if (IsAutoStart()) SetAutoStart(true);   // 새 경로·인자로 다시 씀
                var args = (upgrade ? "" : "--welcome") + (url != null ? " " + Q(url) : "");
                Process.Start(new ProcessStartInfo(Program.InstalledExe, args.Trim()) { UseShellExecute = false, WorkingDirectory = Program.InstallDir });
            }
            catch (Exception ex)
            {
                MessageBox.Show("설치하지 못했어요.\n\n" + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static void CopyWithRetry(string from, string to)
        {
            for (int i = 0; ; i++)
            {
                try { File.Copy(from, to, true); return; }
                catch (IOException) when (i < 15) { Thread.Sleep(400); }
            }
        }

        static void Register(string exe)
        {
            // 사이트의 [위젯 추가하기] 단추(gpwidget://…)로 이 프로그램을 부를 수 있게
            using (var k = Registry.CurrentUser.CreateSubKey(ProtocolKey))
            {
                k.SetValue("", "URL:" + Program.AppName);
                k.SetValue("URL Protocol", "");
                using (var ic = k.CreateSubKey("DefaultIcon")) ic.SetValue("", Q(exe) + ",0");
                using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", Q(exe) + " \"%1\"");
            }
            // 윈도우 설정 › 앱 목록에 보이게(여기서 제거 가능)
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", Program.AppName);
                k.SetValue("DisplayVersion", Program.Version);
                k.SetValue("Publisher", "GradePlanner");
                k.SetValue("DisplayIcon", Q(exe) + ",0");
                k.SetValue("InstallLocation", Program.InstallDir);
                k.SetValue("UninstallString", Q(exe) + " --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", 2048, RegistryValueKind.DWord);
            }
            MakeShortcut(StartMenuLnk, exe, "", Program.AppName);
            MakeShortcut(DesktopLnk, exe, "", Program.AppName);
        }

        public static bool IsAutoStart()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(Program.AppId) != null;
        }

        public static void SetAutoStart(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(Program.AppId, Q(Program.InstalledExe) + " --startup");
                else if (k.GetValue(Program.AppId) != null) k.DeleteValue(Program.AppId);
            }
        }

        static void MakeShortcut(string lnk, string target, string args, string desc)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                var st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(target) });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            catch { /* 바로 가기는 없어도 동작에 문제없음 */ }
        }

        // fromApp: 실행 중인 프로그램의 메뉴에서 부름(그 경우 프로그램 종료는 부른 쪽이 함)
        public static bool Uninstall(bool fromApp)
        {
            if (MessageBox.Show(Program.AppName + "을(를) 제거할까요?\n\n만들어 둔 위젯과 설정도 함께 지워져요.", Program.AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return false;
            if (!fromApp) Program.StopRunningInstance();
            try { SetAutoStart(false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(ProtocolKey, false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            foreach (var l in new[] { StartMenuLnk, DesktopLnk }) { try { if (File.Exists(l)) File.Delete(l); } catch { } }
            // 프로그램이 끝난 뒤 폴더를 지움(실행 중인 exe·위젯 화면 파일은 바로 못 지우므로 몇 초 뒤에)
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 6 >nul & rmdir /s /q " + Q(Program.InstallDir))
                { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetTempPath() });
            }
            catch { }
            MessageBox.Show("제거했어요.", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }
    }
}
