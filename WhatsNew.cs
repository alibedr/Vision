using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Sürüm notları (G63.2): exe'ye gömülü <c>release/SurumNotlari.md</c>'den güncel sürümün "Bu sürümde yeni" bölümü ve
    /// "Önceki sürümlerde gelenler" tablosu okunur (arayüzden bağımsız, test edilebilir).
    /// </summary>
    public sealed class ReleaseNotes
    {
        public const string FileName = "SurumNotlari.md";

        public string Version;     // "1.13"
        public string Date;        // "04.12.2026" (yoksa null)
        public string NewSection;  // "Bu sürümde yeni" bölümünün markdown'ı (başlıksız)
        public readonly List<KeyValuePair<string, string>> Previous = new List<KeyValuePair<string, string>>();   // sürüm → özet

        private static readonly Regex Title = new Regex(@"^#\s+Vision\s+([0-9][0-9.]*)", RegexOptions.Compiled);
        private static readonly Regex DateLine = new Regex(@"\*\*Yayın tarihi:\*\*\s*([0-9.]+)", RegexOptions.Compiled);

        /// <summary>Gömülü sürüm notlarını okur (yoksa null).</summary>
        public static ReleaseNotes LoadEmbedded()
        {
            string source;
            string md = HelpMarkdown.LoadDocument(FileName, out source);
            return md == null ? null : Parse(md);
        }

        public static ReleaseNotes Parse(string md)
        {
            var r = new ReleaseNotes();
            string[] lines = (md ?? "").Replace("\r\n", "\n").Split('\n');
            string section = null;
            var news = new StringBuilder();
            foreach (string line in lines)
            {
                Match m;
                if (r.Version == null && (m = Title.Match(line)).Success) { r.Version = m.Groups[1].Value.TrimEnd('.'); continue; }
                if (r.Date == null && (m = DateLine.Match(line)).Success) { r.Date = m.Groups[1].Value.TrimEnd('.'); continue; }
                if (line.StartsWith("## ")) { section = line.Substring(3).Trim(); continue; }
                if (section == "Bu sürümde yeni") news.AppendLine(line);
                else if (section == "Önceki sürümlerde gelenler" && line.StartsWith("|"))
                {
                    string[] cells = line.Trim().Trim('|').Split(new[] { '|' }, 2);
                    if (cells.Length < 2) continue;
                    string v = cells[0].Trim(), text = cells[1].Trim().TrimEnd('|').Trim();
                    if (ParseVersion(v) == null) continue;   // başlık ve ayraç satırları
                    r.Previous.Add(new KeyValuePair<string, string>(v, text));
                }
            }
            r.NewSection = news.ToString().Trim();
            return r;
        }

        public static Version ParseVersion(string s)
        {
            Version v;
            if (string.IsNullOrWhiteSpace(s)) return null;
            string t = s.Trim();
            if (!t.Contains(".")) t += ".0";
            return System.Version.TryParse(t, out v) ? v : null;
        }

        /// <summary>
        /// Güncellemeden sonra gösterilecek metin: bu sürümün yenilikleri; <paramref name="from"/> verildiyse aradaki atlanan
        /// sürümlerin özetleri de (yeniden eskiye).
        /// </summary>
        public string ForUpgrade(Version from)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Vision " + Version);
            sb.AppendLine();
            sb.AppendLine(NewSection);
            Version current = ParseVersion(Version);
            var skipped = from == null ? new List<KeyValuePair<string, string>>()
                : Previous.Where(p => { Version v = ParseVersion(p.Key); return v > from && (current == null || v < current); }).ToList();
            foreach (KeyValuePair<string, string> p in skipped)
            {
                sb.AppendLine();
                sb.AppendLine("## Vision " + p.Key);
                sb.AppendLine();
                sb.AppendLine(p.Value);
            }
            return sb.ToString();
        }

        /// <summary>Yardım menüsünden: bu sürümün yenilikleri ve önceki sürümlerin tablosu.</summary>
        public string ForMenu()
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Bu sürümde yeni");
            sb.AppendLine();
            sb.AppendLine(NewSection);
            if (Previous.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Önceki sürümlerde gelenler");
                sb.AppendLine();
                sb.AppendLine("| Sürüm | Değişiklikler |");
                sb.AppendLine("|---|---|");
                foreach (KeyValuePair<string, string> p in Previous) sb.AppendLine("| " + p.Key + " | " + p.Value + " |");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Açılışta gösterilmeli mi: son gösterilen sürüm bu sürümden eskiyse. Hiç kaydı yoksa (1.13'ten önceki sürümden
        /// güncellendi ya da yeni kurulum) yalnız Vision daha önce kullanıldıysa gösterilir.
        /// </summary>
        public static bool ShouldShow(string lastSeen, string current, bool usedBefore)
        {
            Version cur = ParseVersion(current);
            if (cur == null) return false;
            if (string.IsNullOrEmpty(lastSeen)) return usedBefore;
            Version last = ParseVersion(lastSeen);
            return last == null || last < cur;
        }
    }

    /// <summary>
    /// "Bu sürümde neler yeni" penceresi (G63.2): güncellemeden sonraki ilk açılışta bir kez, ya da Yardım → Sürüm notları.
    /// Üstte sürüm ve tarih, altta notlar (kılavuzla aynı görünüm), sağ altta Kapat.
    /// </summary>
    public sealed class WhatsNewDialog : Form
    {
        private readonly WebBrowser _browser = new WebBrowser
        {
            Dock = DockStyle.Fill,
            ScriptErrorsSuppressed = true,
            AllowWebBrowserDrop = false,
            IsWebBrowserContextMenuEnabled = false,
            WebBrowserShortcutsEnabled = true,
        };

        /// <param name="previous">Güncellemeden sonra: önceki sürüm (bilinmiyorsa null). Menüden açılınca null ve fromMenu true.</param>
        public WhatsNewDialog(ReleaseNotes notes, Version previous, bool fromMenu)
        {
            Text = fromMenu ? "Sürüm notları  —  " + AppInfo.Name : "Bu sürümde neler yeni  —  " + AppInfo.Name;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(820, 640);
            MinimumSize = new Size(560, 400);
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Ui;
            ShowInTaskbar = false;
            MinimizeBox = false;
            if (Theme.AppIcon != null) Icon = Theme.AppIcon;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            // Üst bant: simge, başlık, tarih / önceki sürüm
            var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Theme.Surface };
            string ver = notes != null && notes.Version != null ? notes.Version : AppInfo.Version;
            var title = Theme.MakeLabel(fromMenu ? "Vision " + ver + " — Sürüm notları" : "Vision " + ver + " sürümüne güncellendi",
                                        Theme.Title, Theme.Text);
            title.Location = new Point(76, 16);
            var parts = new List<string>();
            if (notes != null && notes.Date != null) parts.Add("Yayın tarihi: " + notes.Date);
            if (previous != null) parts.Add("Önceki sürümünüz: " + AppUpdater.Short(previous));
            if (!fromMenu) parts.Add("Kartlarınız ve ayarlarınız olduğu gibi duruyor");
            var sub = Theme.MakeLabel(string.Join("   ·   ", parts), Theme.Ui, Theme.TextMuted);
            sub.Location = new Point(77, 48);
            header.Controls.Add(title);
            header.Controls.Add(sub);
            header.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Theme.AccentSurface)) g.FillEllipse(b, 22, 19, 42, 42);
                IconRenderer.Draw(g, IconKind.Info, new RectangleF(32, 29, 22, 22), Theme.Accent);
                using (var p = new Pen(Theme.Border)) g.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            // Alt bant: Kapat
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = Theme.Surface };
            var close = Theme.MakeButton("Kapat", Theme.ButtonKind.Primary);
            close.Size = new Size(110, 34);
            close.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            close.Click += (s, e) => Close();
            footer.Controls.Add(close);
            var hint = Theme.MakeLabel("Bu notlara sonra Yardım → Sürüm notları ile de ulaşabilirsiniz.", Theme.UiSmall, Theme.TextMuted);
            hint.Visible = !fromMenu;
            footer.Controls.Add(hint);
            footer.Resize += (s, e) =>
            {
                close.Location = new Point(footer.Width - close.Width - 20, 13);
                hint.Location = new Point(22, (footer.Height - hint.Height) / 2);
            };
            footer.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0); };
            AcceptButton = close;
            CancelButton = close;

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Window };
            body.Controls.Add(_browser);
            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(header);

            string md = notes == null ? "Sürüm notları bu derlemede bulunamadı."
                      : fromMenu ? notes.ForMenu() : notes.ForUpgrade(previous);
            List<HelpMarkdown.TocEntry> toc;
            _browser.DocumentText = HelpDialog.Page(HelpMarkdown.ToHtml(md, out toc));
            // Bağlantılar pencerenin içinde açılmasın
            _browser.Navigating += (s, e) =>
            {
                if (e.Url == null || e.Url.ToString() == "about:blank") return;
                e.Cancel = true;
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }
    }
}
