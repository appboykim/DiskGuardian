using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace DiskGuardian
{
    class Report
    {
        public string Title = "", Verdict = "", Summary = "";
        public string Tone = "gray"; // good, warn, bad, gray
        public string Shop = "", Customer = "", Ticket = "";
        public List<KeyValuePair<string, string>> Rows = new List<KeyValuePair<string, string>>();
        public List<string> Notes = new List<string>();

        public void Add(string k, string v) { Rows.Add(new KeyValuePair<string, string>(k, string.IsNullOrEmpty(v) ? "N/A" : v)); }

        public static List<KeyValuePair<string, string>> HealthRows(Disk d)
        {
            Health h = d.Health;
            var r = new Report();
            r.Add("온도", h.Temp == null ? null : h.Temp + "°C");
            r.Add("사용 시간", h.Hours == null ? null : h.Hours.Value.ToString("N0") + "시간");
            r.Add("켠 횟수", h.PowerCycles == null ? null : h.PowerCycles.Value.ToString("N0") + "회");
            if (d.Rotates != true)
            {
                r.Add("남은 수명", h.LifeLeft == null ? null : h.LifeLeft + "%");
                r.Add("총 쓰기", h.WrittenBytes == null ? null : (h.WrittenBytes.Value / 1e12).ToString("N1") + " TB");
            }
            if (d.Bus == 17) r.Add("데이터 오류", h.MediaErrors == null ? null : h.MediaErrors.Value.ToString("N0") + "건");
            else
            {
                r.Add("재할당 섹터", h.Reallocated == null ? null : h.Reallocated.Value.ToString("N0"));
                r.Add("불안정 섹터", h.Pending == null ? null : h.Pending.Value.ToString("N0"));
            }
            return r.Rows;
        }

        private void AddDisk(Disk d)
        {
            Add("모델", d.Model);
            Add("시리얼", d.Serial);
            Add("펌웨어", d.Firmware);
            Add("종류", d.Kind);
            Add("용량", Disk.SizeText(d.Size) + " (" + d.Size.ToString("N0") + " 바이트)");
        }

        public static Report ForDisk(Disk d)
        {
            Verdict v = d.Health.Verdict;
            var r = new Report { Title = "디스크 진단 결과", Verdict = Health.Name(v), Summary = d.Model, Tone = v == DiskGuardian.Verdict.Good ? "good" : v == DiskGuardian.Verdict.Caution ? "warn" : v == DiskGuardian.Verdict.Bad ? "bad" : "gray" };
            r.Add("검사 시각", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            r.AddDisk(d);
            r.Rows.AddRange(HealthRows(d));
            BenchResult b = d.Bench ?? new BenchResult();
            r.Add("순차 읽기", BenchResult.Text(b.SeqRead));
            r.Add("순차 쓰기", BenchResult.Text(b.SeqWrite));
            r.Add("4K 읽기", BenchResult.Text(b.RandRead));
            r.Add("4K 쓰기", BenchResult.Text(b.RandWrite));
            r.Notes.AddRange(d.Health.Reasons);
            r.Notes.Add("진단은 디스크가 스스로 알려준 값을 읽은 결과이며, 앞으로 고장이 없다는 보증은 아닙니다.");
            return r;
        }

        public static Report ForErase(Disk d, EraseResult e)
        {
            var r = new Report { Title = "디스크 소거 결과", Verdict = e.Title, Summary = e.Message.Length > 0 ? e.Message : d.Model, Tone = e.Status == EraseStatus.Complete ? "good" : "bad" };
            r.AddDisk(d);
            r.Add("소거 방식", e.MethodText);
            r.Add("시작", e.Start.ToString("yyyy-MM-dd HH:mm:ss"));
            r.Add("종료", e.End.ToString("yyyy-MM-dd HH:mm:ss"));
            r.Add("확인 결과", e.Verify);
            if (e.Method == EraseMethod.Overwrite1 || e.Method == EraseMethod.Overwrite3)
            {
                r.Add("쓴 용량", e.Written.ToString("N0") + " 바이트");
                r.Add("쓰지 못한 곳", e.BadBlocks.ToString("N0"));
                r.Notes.Add(d.Rotates == true ? "이미 재할당된 섹터는 덮어쓰기로 지울 수 없습니다." : "덮어쓰기는 SSD 의 예비 영역과 재할당된 영역에 닿지 않습니다. 이 결과는 SSD 완전 소거를 뜻하지 않습니다.");
            }
            r.Notes.AddRange(e.Notes);
            r.Notes.Add("확인은 표본을 읽어 비교한 것이며 전체를 읽은 것은 아닙니다.");
            return r;
        }

        // 저장한 HTML 경로를 돌려준다. 실패하면 예외.
        public string Save(string dir, string kind)
        {
            Directory.CreateDirectory(dir);
            string name = kind + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string html = Path.Combine(dir, name + ".html");
            File.WriteAllText(html, BuildHtml(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, name + ".txt"), BuildText(), Encoding.UTF8);
            return html;
        }

        private List<KeyValuePair<string, string>> AllRows()
        {
            var l = new List<KeyValuePair<string, string>>();
            if (Customer.Length > 0) l.Add(new KeyValuePair<string, string>("고객", Customer));
            if (Ticket.Length > 0) l.Add(new KeyValuePair<string, string>("접수번호", Ticket));
            l.AddRange(Rows);
            return l;
        }

        internal string BuildText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[" + Title + "] " + Verdict);
            sb.AppendLine(Summary);
            if (Shop.Length > 0) sb.AppendLine("매장: " + Shop);
            sb.AppendLine();
            foreach (var p in AllRows()) sb.AppendLine("- " + p.Key + ": " + p.Value);
            sb.AppendLine();
            foreach (string n in Notes) sb.AppendLine("* " + n);
            sb.AppendLine();
            sb.AppendLine("DiskGuardian (무료) https://blog.naver.com/pcpara");
            return sb.ToString();
        }

        private static string H(string s) { return WebUtility.HtmlEncode(s); }

        internal string BuildHtml()
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang='ko'><head><meta charset='UTF-8'><title>").Append(H(Title)).Append("</title><style>")
              .Append("@page{size:A4;margin:14mm}body{font-family:'Malgun Gothic',sans-serif;color:#1c2128;max-width:760px;margin:24px auto;padding:0 16px;font-size:13px;line-height:1.55}")
              .Append("h1{font-size:20px;margin:0}.top{display:flex;justify-content:space-between;align-items:flex-start;gap:16px}")
              .Append(".verdict{border:2px solid;border-radius:6px;padding:12px 16px;margin:16px 0}.verdict b{font-size:22px;display:block}.good{color:#157347}.warn{color:#8a5a00}.bad{color:#b42318}.gray{color:#57606a}.verdict span{color:#1c2128}")
              .Append("table{border-collapse:collapse;width:100%}th,td{border-bottom:1px solid #d5dae0;padding:5px 8px;text-align:left;vertical-align:top}th{width:150px;font-weight:400;color:#57606a}")
              .Append("ul{padding-left:18px}footer{margin-top:24px;color:#57606a;font-size:11px}button{padding:8px 14px}@media print{button{display:none}body{margin:0;padding:0}}")
              .Append("</style></head><body><div class='top'><div><h1>").Append(H(Title)).Append("</h1>");
            if (Shop.Length > 0) sb.Append("<div>").Append(H(Shop)).Append("</div>");
            sb.Append("</div><button onclick='window.print()'>인쇄 / PDF 저장</button></div>");
            sb.Append("<div class='verdict ").Append(Tone).Append("'><b>").Append(H(Verdict)).Append("</b><span>").Append(H(Summary)).Append("</span></div><table>");
            foreach (var p in AllRows()) sb.Append("<tr><th>").Append(H(p.Key)).Append("</th><td>").Append(H(p.Value)).Append("</td></tr>");
            sb.Append("</table><ul>");
            foreach (string n in Notes) sb.Append("<li>").Append(H(n)).Append("</li>");
            sb.Append("</ul><footer>DiskGuardian, 무료 프로그램 (상업적 재판매 금지). https://blog.naver.com/pcpara</footer></body></html>");
            return sb.ToString();
        }
    }
}
