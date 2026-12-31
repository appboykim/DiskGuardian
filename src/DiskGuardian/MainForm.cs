using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DiskGuardian
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(20, 23, 28), Panel = Color.FromArgb(28, 33, 40), Track = Color.FromArgb(42, 49, 59);
        public static readonly Color Ink = Color.FromArgb(232, 234, 237), Muted = Color.FromArgb(154, 163, 174);
        public static readonly Color Ok = Color.FromArgb(76, 195, 138), Bad = Color.FromArgb(242, 106, 94), Warn = Color.FromArgb(232, 176, 75), Accent = Color.FromArgb(47, 111, 222);
        public static Color Of(Verdict v) { return v == Verdict.Good ? Ok : v == Verdict.Caution ? Warn : v == Verdict.Bad ? Bad : Muted; }
    }

    class DiskList : ListBox
    {
        private readonly float s;
        private readonly Font small;
        public DiskList(float scale)
        {
            s = scale;
            small = new Font("Malgun Gothic", 11 * s, GraphicsUnit.Pixel);
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = (int)(48 * s);
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            BackColor = Theme.Panel;
            ForeColor = Theme.Ink;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var d = (Disk)Items[e.Index];
            bool on = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(on ? Theme.Track : Theme.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
            if (on) using (var b = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(b, e.Bounds.X, e.Bounds.Y, (int)(3 * s), e.Bounds.Height);
            int x = e.Bounds.X + (int)(12 * s), w = e.Bounds.Width - (int)(18 * s), y = e.Bounds.Y;
            const TextFormatFlags f = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(e.Graphics, d.Model, Font, new Rectangle(x, y + (int)(6 * s), w, (int)(18 * s)), Enabled ? Theme.Ink : Theme.Muted, f);
            string v = Health.Name(d.Health.Verdict);
            int vw = TextRenderer.MeasureText(v, small, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(e.Graphics, Disk.SizeText(d.Size) + "  " + d.Kind + (d.Letters.Length > 0 ? "  " + d.Letters : ""), small, new Rectangle(x, y + (int)(26 * s), w - vw - (int)(8 * s), (int)(16 * s)), Theme.Muted, f);
            TextRenderer.DrawText(e.Graphics, v, small, new Rectangle(x + w - vw, y + (int)(26 * s), vw, (int)(16 * s)), Theme.Of(d.Health.Verdict), f);
        }
    }

    // 640×480 고정 화면. 좌표는 96dpi 기준이고 화면 배율(s)만큼 확대한다.
    class MainForm : Form
    {
        private readonly float s;
        private readonly Settings settings;
        private readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        private DiskList list;
        private TextBox customer, ticket;
        private Button refresh, folder, options, bench, erase, save, cancel;
        private bool busy, scanning, canCancel;
        private Action cancelWork;
        private string phase = "", side = "", message = "";
        private double fraction = -1;
        private Color messageColor = Theme.Muted;

        public MainForm()
        {
            using (Graphics g = CreateGraphics()) s = g.DpiX / 96f;
            settings = new Settings(Program.DataDir);
            BuildUi();
            Shown += delegate { Rescan(null); };
            FormClosing += OnClosingForm;
        }

        private Rectangle R(float x, float y, float w, float h) { return Rectangle.Round(new RectangleF(x * s, y * s, w * s, h * s)); }

        private Font F(float px, FontStyle style)
        {
            string key = px + "" + style;
            Font f;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font("Malgun Gothic", px * s, style, GraphicsUnit.Pixel);
            return f;
        }

        private void BuildUi()
        {
            Text = Env.AppName;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size((int)(640 * s), (int)(480 * s));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Ink;
            DoubleBuffered = true;
            Font = F(12, FontStyle.Regular);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            refresh = Flat("새로고침", 428, 8, 64, 26, Theme.Bg, Theme.Muted);
            refresh.Click += delegate { message = ""; Rescan(Selected); };
            folder = Flat("보고서 폴더", 496, 8, 76, 26, Theme.Bg, Theme.Muted);
            folder.Click += delegate { OpenFolder(); };
            options = Flat("설정", 578, 8, 44, 26, Theme.Bg, Theme.Muted);
            options.Click += delegate { using (var d = new SettingsDialog(settings, s)) d.ShowDialog(this); };

            list = new DiskList(s) { Bounds = R(18, 46, 250, 290), Font = F(12.5f, FontStyle.Regular), AccessibleName = "디스크 목록" };
            list.SelectedIndexChanged += delegate { UpdateButtons(); Invalidate(); };
            Controls.Add(list);

            customer = Input("고객", 50, 100);
            ticket = Input("접수번호", 212, 92);
            bench = Flat("속도 측정", 316, 424, 96, 36, Theme.Track, Theme.Ink);
            bench.Click += delegate { StartBench(); };
            erase = Flat("소거", 420, 424, 80, 36, Theme.Track, Theme.Bad);
            erase.Click += delegate { StartErase(); };
            save = Flat("보고서 저장", 508, 424, 114, 36, Theme.Ink, Theme.Bg);
            ((FlatTextButton)save).HoverColor = Color.White;
            save.Click += delegate { SaveDiskReport(); };
            cancel = Flat("중단", 546, 372, 64, 28, Theme.Track, Theme.Ink);
            cancel.Visible = false;
            cancel.Click += delegate { AskCancel(); };
            UpdateButtons();
            ActiveControl = list;
        }

        private Button Flat(string text, int x, int y, int w, int h, Color back, Color ink)
        {
            var b = new FlatTextButton { Text = text, Bounds = R(x, y, w, h), HoverColor = back == Theme.Bg ? Theme.Panel : Theme.Accent, BackColor = back, ForeColor = ink, Font = F(12, back == Theme.Bg ? FontStyle.Regular : FontStyle.Bold) };
            Controls.Add(b);
            return b;
        }

        private TextBox Input(string name, int x, int w)
        {
            var t = new TextBox { AccessibleName = name, MaxLength = 30, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Panel, ForeColor = Theme.Ink, Bounds = R(x, 431, w, 24) };
            Controls.Add(t);
            return t;
        }

        private Disk Selected { get { return list.SelectedItem as Disk; } }

        private void UpdateButtons()
        {
            Disk d = Selected;
            bool idle = !busy && !scanning;
            list.Enabled = refresh.Enabled = options.Enabled = idle;
            save.Enabled = idle && d != null;
            bench.Enabled = idle && d != null && BenchVolume(d) != null;
            erase.Enabled = idle && d != null && d.Protected.Length == 0 && Program.IsAdmin;
            cancel.Visible = busy;
            cancel.Enabled = canCancel;
        }

        private void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }

        private void Say(string text, Color c) { message = text; messageColor = c; Invalidate(); }

        // ---------------- 디스크 읽기 ----------------
        private void Rescan(Disk keep)
        {
            if (busy || scanning) return;
            scanning = true;
            UpdateButtons();
            Invalidate();
            var old = new List<Disk>();
            foreach (Disk d in list.Items) old.Add(d);
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Disk> disks = null;
                Exception error = null;
                try { disks = DiskScanner.Scan(true); } catch (Exception ex) { error = ex; Program.LogException(ex); }
                Ui(delegate
                {
                    scanning = false;
                    list.BeginUpdate();
                    list.Items.Clear();
                    if (disks != null)
                        foreach (Disk d in disks)
                        {
                            Disk was = old.Find(delegate(Disk x) { return x.Identity == d.Identity; });
                            if (was != null) d.Bench = was.Bench;
                            list.Items.Add(d);
                            if (keep != null && d.Identity == keep.Identity) list.SelectedItem = d;
                        }
                    list.EndUpdate();
                    if (list.SelectedIndex < 0 && list.Items.Count > 0) list.SelectedIndex = 0;
                    if (error != null) Say("디스크를 읽지 못했습니다. " + error.Message, Theme.Bad);
                    UpdateButtons();
                    Invalidate();
                });
            });
        }

        private void Begin(string first, Action onCancel)
        {
            busy = true;
            canCancel = true;
            cancelWork = onCancel;
            phase = first;
            side = "";
            fraction = 0;
            message = "";
            UpdateButtons();
            Invalidate();
        }

        private void End() { busy = false; cancelWork = null; UpdateButtons(); Invalidate(); }

        private void AskCancel()
        {
            if (!busy || !canCancel || cancelWork == null) return;
            Action stop = cancelWork;
            if (MessageBox.Show(this, "진행 중인 작업을 중단할까요?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes && busy) stop();
        }

        private void OnClosingForm(object sender, FormClosingEventArgs e)
        {
            if (!busy) return;
            e.Cancel = true;
            if (canCancel) AskCancel();
            else MessageBox.Show(this, "디스크가 스스로 지우는 중이라 멈출 수 없습니다. 끝날 때까지 전원을 켜 두세요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // ---------------- 속도 측정 ----------------
        private static Volume BenchVolume(Disk d)
        {
            Volume best = null;
            foreach (Volume v in d.Volumes)
                if (v.Letter.Length > 0 && v.Disks.Count == 1 && Bench.FileSize(v.Free) > 0 && (best == null || v.Free > best.Free)) best = v;
            return best;
        }

        private void StartBench()
        {
            Disk d = Selected;
            Volume v = d == null ? null : BenchVolume(d);
            if (v == null || busy) return;
            var b = new Bench();
            b.Progress = delegate(string p, int pct) { Ui(delegate { phase = "속도 측정, " + p; side = v.Letter; fraction = pct / 100.0; Invalidate(); }); };
            Begin("속도 측정 준비", delegate { b.Cancel = true; });
            ThreadPool.QueueUserWorkItem(delegate
            {
                BenchResult r = null;
                string error = null;
                try { r = b.Run(v.Letter + "\\", Bench.FileSize(v.Free)); }
                catch (OperationCanceledException) { error = "속도 측정을 중단했습니다."; }
                catch (Exception ex) { Program.LogException(ex); error = ex.Message; }
                Ui(delegate { if (r != null) d.Bench = r; End(); if (error != null) Say(error, Theme.Warn); });
            });
        }

        // ---------------- 소거 ----------------
        private void StartErase()
        {
            Disk d = Selected;
            if (d == null || busy || d.Protected.Length > 0) return;
            if (Env.DataDirIsVolatile(Program.DataDir) && MessageBox.Show(this, "보고서가 PE 메모리에 저장돼 재부팅하면 사라집니다. 프로그램을 USB 에 두고 실행하는 것이 좋습니다.\n그래도 계속할까요?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            List<EraseOption> choices;
            Cursor = Cursors.WaitCursor;
            try { using (var dev = new RawDevice(d.Number)) choices = Eraser.Options(d, dev, Env.IsPe); }
            catch (EraseException ex) { Say(ex.Message, Theme.Bad); return; }
            finally { Cursor = Cursors.Default; }

            EraseMethod method;
            using (var dlg = new EraseDialog(d, choices, s))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                method = dlg.Method;
            }
            var eraser = new Eraser();
            string who = customer.Text.Trim(), no = ticket.Text.Trim();
            eraser.Progress = delegate(EraseProgress p)
            {
                Ui(delegate
                {
                    if (!busy) return;
                    phase = p.Phase;
                    fraction = p.Fraction;
                    side = (p.Fraction >= 0 ? (p.Fraction * 100).ToString("0.0") + "%" : "") + (p.Speed > 0 ? "  " + p.Speed.ToString("N0") + " MB/s" : "") + (p.Left != null ? "  " + LeftText(p.Left.Value) : "");
                    canCancel = p.CanCancel;
                    cancel.Enabled = canCancel;
                    Invalidate();
                });
            };
            Begin("소거 준비", delegate { eraser.Cancel = true; });
            ThreadPool.QueueUserWorkItem(delegate
            {
                EraseResult r = eraser.Run(d, method);
                string saved = "";
                try
                {
                    Report rep = Report.ForErase(d, r);
                    rep.Shop = settings.Shop; rep.Customer = who; rep.Ticket = no;
                    rep.Save(Program.DataDir, "소거");
                    saved = " 보고서를 저장했습니다.";
                }
                catch (Exception ex) { Program.LogException(ex); saved = " 보고서는 저장하지 못했습니다: " + ex.Message; }
                Ui(delegate
                {
                    End();
                    bool good = r.Status == EraseStatus.Complete;
                    Say(r.Title + ". " + (r.Message.Length > 0 ? r.Message : r.Verify + ".") + saved, good ? Theme.Ok : Theme.Bad);
                    MessageBox.Show(this, r.Title + "\n" + d.Model + "\n\n" + (r.Message.Length > 0 ? r.Message + "\n" : "") + "확인: " + r.Verify + "\n" + saved.Trim(), Text, MessageBoxButtons.OK, good ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    Rescan(d);
                });
            });
        }

        internal static string LeftText(TimeSpan t)
        {
            if (t.TotalHours >= 1) return "약 " + (int)t.TotalHours + "시간 " + t.Minutes + "분 남음";
            return t.TotalMinutes >= 1 ? "약 " + (int)Math.Ceiling(t.TotalMinutes) + "분 남음" : "1분 안에 끝남";
        }

        // ---------------- 보고서 ----------------
        private void SaveDiskReport()
        {
            Disk d = Selected;
            if (d == null) return;
            try
            {
                Report r = Report.ForDisk(d);
                r.Shop = settings.Shop; r.Customer = customer.Text.Trim(); r.Ticket = ticket.Text.Trim();
                string path = r.Save(Program.DataDir, "진단");
                Say("저장했습니다: " + path, Theme.Ok);
                if (!Env.IsPe) Process.Start(path);
            }
            catch (Exception ex) { Program.LogException(ex); Say("보고서를 저장하지 못했습니다. " + ex.Message, Theme.Bad); }
        }

        private void OpenFolder()
        {
            try { Directory.CreateDirectory(Program.DataDir); Process.Start("explorer.exe", "\"" + Program.DataDir + "\""); }
            catch { Say("보고서 위치: " + Program.DataDir, Theme.Muted); } // 탐색기가 없는 PE
        }

        // ---------------- 그리기 ----------------
        private void T(Graphics g, string text, Font f, Color c, float x, float y, float w, float h, TextFormatFlags more)
        {
            TextRenderer.DrawText(g, text, f, R(x, y, w, h), c, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | more);
        }

        private void Fill(Graphics g, Color c, float x, float y, float w, float h) { using (var b = new SolidBrush(c)) g.FillRectangle(b, R(x, y, w, h)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            T(g, Env.AppName, F(14, FontStyle.Bold), Theme.Ink, 18, 11, 300, 22, 0);
            Fill(g, Theme.Panel, 278, 46, 344, 290);
            Disk d = Selected;
            if (scanning) T(g, "디스크를 읽는 중입니다", F(14, FontStyle.Regular), Theme.Muted, 294, 62, 310, 24, 0);
            else if (d == null) T(g, "연결된 디스크가 없습니다", F(14, FontStyle.Regular), Theme.Muted, 294, 62, 310, 24, 0);
            else PaintDisk(g, d);

            if (busy) PaintProgress(g); else PaintSpeed(g, d);
            T(g, "고객", F(12, FontStyle.Regular), Theme.Muted, 18, 434, 30, 18, 0);
            T(g, "접수번호", F(12, FontStyle.Regular), Theme.Muted, 160, 434, 52, 18, 0);
        }

        private void PaintDisk(Graphics g, Disk d)
        {
            Health h = d.Health;
            T(g, Health.Name(h.Verdict), F(24, FontStyle.Bold), Theme.Of(h.Verdict), 294, 54, 120, 34, 0);
            T(g, d.Model, F(12.5f, FontStyle.Bold), Theme.Ink, 294, 92, 312, 20, TextFormatFlags.SingleLine);
            var rows = new List<KeyValuePair<string, string>>();
            rows.Add(new KeyValuePair<string, string>("용량", Disk.SizeText(d.Size)));
            rows.Add(new KeyValuePair<string, string>("종류", d.Kind));
            rows.AddRange(Report.HealthRows(d));
            for (int i = 0; i < rows.Count; i++)
            {
                float x = 294 + i % 2 * 158, y = 118 + i / 2 * 21;
                T(g, rows[i].Key, F(12, FontStyle.Regular), Theme.Muted, x, y, 70, 18, 0);
                T(g, rows[i].Value, F(12, FontStyle.Regular), Theme.Ink, x + 70, y, 84, 18, TextFormatFlags.SingleLine);
            }
            float at = 118 + (rows.Count + 1) / 2 * 21;
            T(g, "시리얼", F(12, FontStyle.Regular), Theme.Muted, 294, at, 70, 18, 0);
            T(g, d.Serial.Length > 0 ? d.Serial : "N/A", F(12, FontStyle.Regular), Theme.Ink, 364, at, 242, 18, TextFormatFlags.SingleLine);
            at += 26;
            var notes = new List<string>(h.Reasons);
            notes.Add(!Program.IsAdmin ? "소거: 관리자 권한으로 실행해야 합니다" : d.Protected.Length > 0 ? "소거 불가: " + d.Protected : d.HasWindows ? "주의: Windows 가 설치된 디스크입니다" : "소거 가능");
            T(g, string.Join("\n", notes.ToArray()), F(11.5f, FontStyle.Regular), h.Verdict >= Verdict.Caution ? Theme.Of(h.Verdict) : Theme.Muted, 294, at, 312, 330 - at, TextFormatFlags.WordBreak);
        }

        private void PaintSpeed(Graphics g, Disk d)
        {
            BenchResult b = d == null || d.Bench == null ? null : d.Bench;
            string[] names = { "순차 읽기", "순차 쓰기", "4K 읽기", "4K 쓰기" };
            double?[] v = b == null ? new double?[4] : new[] { b.SeqRead, b.SeqWrite, b.RandRead, b.RandWrite };
            for (int i = 0; i < 4; i++)
            {
                float x = 18 + i * 152;
                Fill(g, Theme.Panel, x, 344, 148, 46);
                T(g, names[i], F(11, FontStyle.Regular), Theme.Muted, x + 10, 348, 128, 16, 0);
                T(g, v[i] == null ? "-" : BenchResult.Text(v[i]), F(14, FontStyle.Bold), v[i] == null ? Theme.Muted : Theme.Ink, x + 10, 365, 134, 22, 0);
            }
            string t = message.Length > 0 ? message : b != null ? b.Drive + " 에서 " + b.Time.ToString("HH:mm") + " 측정" : "";
            T(g, t, F(11.5f, FontStyle.Regular), message.Length > 0 ? messageColor : Theme.Muted, 18, 396, 604, 18, TextFormatFlags.SingleLine);
        }

        private void PaintProgress(Graphics g)
        {
            Fill(g, Theme.Panel, 18, 344, 604, 66);
            T(g, phase, F(12.5f, FontStyle.Bold), Theme.Ink, 30, 352, 330, 20, TextFormatFlags.SingleLine);
            T(g, side, F(12, FontStyle.Regular), Theme.Muted, 330, 352, 280, 20, TextFormatFlags.Right | TextFormatFlags.SingleLine);
            Fill(g, Theme.Track, 30, 382, 502, 8);
            if (fraction >= 0) Fill(g, Theme.Accent, 30, 382, (float)(502 * Math.Min(1, fraction)), 8);
            else T(g, "디스크가 진행률을 알려주지 않습니다. 끝날 때까지 기다려 주세요.", F(11, FontStyle.Regular), Theme.Muted, 30, 392, 500, 16, 0);
        }
    }
}
