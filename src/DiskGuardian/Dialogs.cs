using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DiskGuardian
{
    class Settings
    {
        public string Shop = "";
        private readonly string path;

        public Settings(string dir)
        {
            path = Path.Combine(dir, "settings.txt");
            try { foreach (string l in File.ReadAllLines(path, Encoding.UTF8)) if (l.StartsWith("SHOP=")) Shop = l.Substring(5); } catch { }
        }

        public void Save() { try { File.WriteAllText(path, "SHOP=" + Shop + "\r\n", Encoding.UTF8); } catch (Exception ex) { Program.LogException(ex); } }
    }

    class ScaledDialog : Form
    {
        protected readonly float s;
        protected ScaledDialog(float scale, string title, int w, int h)
        {
            s = scale;
            Text = title;
            Font = new Font("Malgun Gothic", 12 * s, GraphicsUnit.Pixel);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size((int)(w * s), (int)(h * s));
        }

        protected Rectangle R(float x, float y, float w, float h) { return Rectangle.Round(new RectangleF(x * s, y * s, w * s, h * s)); }

        protected Label Put(string text, int x, int y, int w, int h)
        {
            var l = new Label { Text = text, Bounds = R(x, y, w, h), UseMnemonic = false };
            Controls.Add(l);
            return l;
        }
    }

    class SettingsDialog : ScaledDialog
    {
        public SettingsDialog(Settings st, float scale) : base(scale, "설정", 360, 140)
        {
            Put("매장명 (보고서에 표시)", 16, 20, 150, 20);
            var shop = new TextBox { Text = st.Shop, MaxLength = 40, Bounds = R(170, 17, 174, 24) };
            var ok = new Button { Text = "저장", DialogResult = DialogResult.OK, Bounds = R(168, 94, 84, 32) };
            var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Bounds = R(260, 94, 84, 32) };
            ok.Click += delegate { st.Shop = shop.Text.Trim(); st.Save(); };
            Controls.AddRange(new Control[] { shop, ok, cancel });
            if (!Env.IsPe)
            {
                var blog = new LinkLabel { Text = "공식 블로그", Bounds = R(16, 102, 100, 20) };
                blog.LinkClicked += delegate { try { Process.Start("https://blog.naver.com/pcpara"); } catch { } };
                Controls.Add(blog);
            }
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    // 소거 방식 선택과 확인. 시리얼 끝자리를 직접 입력해야 시작할 수 있다.
    class EraseDialog : ScaledDialog
    {
        public EraseMethod Method;
        private readonly TextBox code;
        private readonly Button ok;

        // 시리얼이 짧거나 없으면 용량 숫자로 대신한다
        internal static string Code(Disk d)
        {
            string t = "";
            foreach (char c in d.Serial) if (char.IsLetterOrDigit(c)) t += c;
            return t.Length >= 4 ? t.Substring(t.Length - 4) : (d.Size / 1000000000L).ToString();
        }

        public EraseDialog(Disk d, List<EraseOption> options, float scale) : base(scale, "디스크 소거", 470, 212 + options.Count * 56)
        {
            var name = Put(d.Model + ", " + Disk.SizeText(d.Size), 16, 14, 438, 20);
            name.Font = new Font(Font, FontStyle.Bold);
            var parts = new List<string>();
            foreach (Volume v in d.Volumes) if (v.Letter.Length > 0) parts.Add(v.Letter + (v.Label.Length > 0 ? " " + v.Label : "") + (v.Size > 0 ? " (사용 " + Disk.SizeText(v.Size - v.Free) + ")" : ""));
            Put("시리얼 " + (d.Serial.Length > 0 ? d.Serial : "없음"), 16, 36, 438, 18);
            var what = Put((parts.Count > 0 ? "지워지는 드라이브: " + string.Join(", ", parts.ToArray()) : "드라이브 문자 없음") + (d.HasWindows ? "\nWindows 가 설치된 디스크입니다." : ""), 16, 56, 438, 36);
            what.ForeColor = Color.FromArgb(180, 35, 24);
            what.AutoEllipsis = true;

            int y = 98;
            foreach (EraseOption o in options)
            {
                EraseOption opt = o;
                var b = new RadioButton { Text = o.Name + (o.Recommended ? "  (추천)" : ""), Bounds = R(16, y, 438, 22), Enabled = o.Blocked == null, Checked = o.Recommended && o.Blocked == null };
                if (b.Checked) Method = o.Method;
                b.CheckedChanged += delegate { if (b.Checked) Method = opt.Method; };
                Controls.Add(b);
                var n = Put(o.Blocked != null ? "사용 불가: " + o.Blocked : o.Note, 34, y + 22, 420, 32);
                n.ForeColor = SystemColors.GrayText;
                y += 56;
            }

            string want = Code(d);
            Put("이 디스크의 모든 데이터를 지웁니다. 되돌릴 수 없습니다.\n계속하려면 " + (d.Serial.Length >= 4 ? "시리얼 끝 4자리 " : "용량 숫자 ") + want + " 를 입력하세요.", 16, y + 6, 438, 38);
            code = new TextBox { Bounds = R(16, y + 52, 110, 24), MaxLength = 12, AccessibleName = "확인 입력" };
            ok = new Button { Text = "소거 시작", DialogResult = DialogResult.OK, Bounds = R(262, y + 66, 100, 34), Enabled = false };
            var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Bounds = R(370, y + 66, 84, 34) };
            code.TextChanged += delegate { ok.Enabled = string.Equals(code.Text.Trim(), want, StringComparison.OrdinalIgnoreCase); };
            Controls.AddRange(new Control[] { code, ok, cancel });
            CancelButton = cancel; // Enter 로는 시작되지 않게 AcceptButton 은 두지 않는다
        }
    }
}
