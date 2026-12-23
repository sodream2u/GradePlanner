using System.Drawing;
using System.Windows.Forms;

namespace GradeWidgets
{
    // 한 줄 입력 창
    static class InputBox
    {
        public static string Show(string title, string prompt, string value)
        {
            float k = TrayApp.DpiScale();
            int S(int v) => (int)(v * k);
            using (var f = new Form
            {
                Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = false, MaximizeBox = false, ClientSize = new Size(S(460), S(150)), Font = new Font("Malgun Gothic", 9f), TopMost = true,
                Icon = TrayApp.AppIcon, ShowIcon = TrayApp.AppIcon != null
            })
            {
                var lbl = new Label { Text = prompt, Location = new Point(S(12), S(10)), Size = new Size(S(436), S(44)) };
                var box = new TextBox { Text = value ?? "", Location = new Point(S(12), S(60)), Width = S(436) };
                var ok = new Button { Text = "확인", DialogResult = DialogResult.OK, Location = new Point(S(282), S(104)), Size = new Size(S(80), S(30)) };
                var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Location = new Point(S(368), S(104)), Size = new Size(S(80), S(30)) };
                f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog() == DialogResult.OK ? box.Text : null;
            }
        }
    }
}
