using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace GradeWidgets
{
    [DataContract]
    public class WidgetCfg
    {
        [DataMember] public string Id;
        [DataMember] public string Page = "overview";
        [DataMember] public int X, Y, W, H;
        [DataMember] public double Zoom = 1.0;
        [DataMember] public bool TopMost;
        [DataMember] public int Refresh = 30;   // 자동 새로고침(분), 0 = 끔
    }

    [DataContract]
    public class AppSettings
    {
        [DataMember] public string Site = "";   // 사이트 주소(끝에 / 포함)
        [DataMember] public List<WidgetCfg> Widgets = new List<WidgetCfg>();

        static string FilePath => Path.Combine(Program.InstallDir, "settings.json");

        public static AppSettings Load()
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(FilePath))
                    using (var f = File.OpenRead(FilePath)) s = (AppSettings)new DataContractJsonSerializer(typeof(AppSettings)).ReadObject(f);
            }
            catch { s = null; }
            s = s ?? new AppSettings();
            if (s.Site == null) s.Site = "";
            if (s.Widgets == null) s.Widgets = new List<WidgetCfg>();
            s.Widgets.RemoveAll(w => w == null || string.IsNullOrEmpty(w.Id));
            foreach (var w in s.Widgets) { if (string.IsNullOrEmpty(w.Page)) w.Page = "overview"; if (w.Zoom < 0.3 || w.Zoom > 3) w.Zoom = 1; }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Program.InstallDir);
                var tmp = FilePath + ".tmp";
                using (var ms = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(AppSettings)).WriteObject(ms, this);
                    File.WriteAllBytes(tmp, ms.ToArray());
                }
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch { /* 저장 실패는 무시(다음 저장 때 다시) */ }
        }

        // 사이트 주소 정리: https:// 붙이기, index.html·#/… 떼기, 끝에 /
        public static string NormalizeSite(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return "";
            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s;
            int h = s.IndexOf('#'); if (h >= 0) s = s.Substring(0, h);
            int q = s.IndexOf('?'); if (q >= 0) s = s.Substring(0, q);
            if (s.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.LastIndexOf('/') + 1);
            if (!s.EndsWith("/")) s += "/";
            return Uri.IsWellFormedUriString(s, UriKind.Absolute) ? s : "";
        }
    }

    public static class Pages
    {
        public static readonly string[][] List =
        {
            new[] { "home", "홈" }, new[] { "overview", "학년 개요" }, new[] { "namelist", "학년 전체 명렬표" },
            new[] { "timetable-basic", "기초 시간표" }, new[] { "timetable-monthly", "월간 시간표 조회" }, new[] { "timetable-special", "전담 시간표" },
            new[] { "timetable-room", "특별실 시간표" }, new[] { "lookup-class", "반별 일정" }, new[] { "lookup-course", "강좌별 시간표 조회" },
            new[] { "budget", "예산" }, new[] { "mall-id", "쇼핑몰 학교 ID" }, new[] { "links", "바로가기" }, new[] { "classroom", "교실배치도" }, new[] { "extension", "내선번호" },
        };

        public static string Label(string id)
        {
            foreach (var p in List) if (p[0] == id) return p[1];
            return id;
        }

        public static bool Valid(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var c in id) if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) return false;
            return true;
        }
    }
}
