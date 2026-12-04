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
    /// Sürüm notları (G63.2): exe'ye gömülü <c>release/SurumNotlari.md</c>'nin "Bu sürümde yeni" bölümü okunur. Pencere
    /// yalnız <b>bu sürümün</b> kullanıcıya yansıyan değişikliklerini gösterir, üç standart başlık altında: Eklenenler (yeni
    /// özellikler), Değişenler (iyileştirmeler) ve Düzeltilenler (hatalar). Her madde tek kısa cümledir. Arayüzden bağımsız,
    /// test edilebilir.
    /// </summary>
    public sealed class ReleaseNotes
    {
        public const string FileName = "SurumNotlari.md";
        public const string SectionTitle = "Bu sürümde yeni";

        /// <summary>Standart başlıklar, gösterim sırasıyla (Added / Changed / Fixed).</summary>
        public static readonly string[] CategoryTitles = { "Eklenenler", "Değişenler", "Düzeltilenler" };

        public sealed class Category
        {
            public string Title;
            public readonly List<string> Items = new List<string>();
        }

        public string Version;     // "1.13"
        public string Date;        // "04.12.2026" (yoksa null)

        /// <summary>Dolu başlıklar, standart sırayla (boş başlık yok).</summary>
        public readonly List<Category> Categories = new List<Category>();

        /// <summary>Bölümde tanınmayan başlık ya da başlıksız madde (biçim hatası; testler yakalar).</summary>
        public readonly List<string> Problems = new List<string>();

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
            var byTitle = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
            string section = null;
            Category current = null;
            foreach (string raw in (md ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                Match m;
                if (r.Version == null && (m = Title.Match(line)).Success) { r.Version = m.Groups[1].Value.TrimEnd('.'); continue; }
                if (r.Date == null && (m = DateLine.Match(line)).Success) { r.Date = m.Groups[1].Value.TrimEnd('.'); continue; }
                if (line.StartsWith("## ")) { section = line.Substring(3).Trim(); current = null; continue; }
                if (section != SectionTitle || line.Trim().Length == 0) continue;
                if (line.StartsWith("### "))
                {
                    string t = line.Substring(4).Trim();
                    if (!CategoryTitles.Contains(t, StringComparer.OrdinalIgnoreCase)) { r.Problems.Add("tanınmayan başlık: " + t); current = null; continue; }
                    if (!byTitle.TryGetValue(t, out current)) { current = new Category { Title = CategoryTitles.First(c => string.Equals(c, t, StringComparison.OrdinalIgnoreCase)) }; byTitle[t] = current; }
                    continue;
                }
                if (line.StartsWith("- ") || line.StartsWith("* "))
                {
                    if (current == null) { r.Problems.Add("başlıksız madde: " + line); continue; }
                    current.Items.Add(line.Substring(2).Trim());
                }
                else if (current != null && current.Items.Count > 0 && raw.StartsWith("  "))
                    current.Items[current.Items.Count - 1] += " " + line.Trim();   // alt satıra kaymış madde
                else r.Problems.Add("beklenmeyen satır: " + line);
            }
            foreach (string t in CategoryTitles)
            {
                Category c;
                if (byTitle.TryGetValue(t, out c) && c.Items.Count > 0) r.Categories.Add(c);
            }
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

        public int ItemCount { get { return Categories.Sum(c => c.Items.Count); } }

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
    /// Yalnız bu sürümün değişiklikleri. Üstte sürüm ve tarih, ortada başlık başlık maddeler, sağ altta Kapat.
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
            Size = new Size(740, 560);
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

            _browser.DocumentText = HelpDialog.Page(Body(notes));
            // Bağlantılar pencerenin içinde açılmasın
            _browser.Navigating += (s, e) =>
            {
                if (e.Url == null || e.Url.ToString() == "about:blank") return;
                e.Cancel = true;
            };
        }

        /// <summary>
        /// Notların görünümü: her başlık (Eklenenler / Değişenler / Düzeltilenler) renkli bir işaret ve madde sayısıyla,
        /// altında kısa maddeler. Yalnız dolu başlıklar gösterilir.
        /// </summary>
        internal static string Body(ReleaseNotes notes)
        {
            if (notes == null || notes.ItemCount == 0)
                return "<p class=\"lead\">Bu sürüm için not bulunamadı.</p>";
            var colors = new Dictionary<string, Color>
            {
                { ReleaseNotes.CategoryTitles[0], Theme.Success },
                { ReleaseNotes.CategoryTitles[1], Theme.Accent },
                { ReleaseNotes.CategoryTitles[2], Theme.Warning },
            };
            var sb = new StringBuilder();
            sb.Append("<style>");
            sb.Append(".cat{margin:6px 0 22px;} .cat h2{border:none;margin:18px 0 8px;padding:0;font-size:16px;display:flex;align-items:center;}");
            sb.Append(".mark{display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:10px;}");
            sb.Append(".count{font-weight:400;font-size:13px;margin-left:8px;color:" + Theme.Hex(Theme.TextMuted) + ";}");
            sb.Append(".cat ul{list-style:none;padding-left:0;margin:0;} .cat li{padding:9px 12px;margin:0 0 6px;border-radius:6px;");
            sb.Append("background:" + Theme.Hex(Theme.Surface) + ";border:1px solid " + Theme.Hex(Theme.Border) + ";}");
            sb.Append("</style>");
            foreach (ReleaseNotes.Category c in notes.Categories)
            {
                Color col;
                if (!colors.TryGetValue(c.Title, out col)) col = Theme.Accent;
                sb.Append("<div class=\"cat\"><h2><span class=\"mark\" style=\"background:" + Theme.Hex(col) + "\"></span>")
                  .Append(HelpMarkdown.Escape(c.Title)).Append("<span class=\"count\">").Append(c.Items.Count).Append("</span></h2><ul>");
                foreach (string item in c.Items)
                    sb.Append("<li style=\"border-left:3px solid " + Theme.Hex(col) + "\">").Append(HelpMarkdown.Inline(item)).Append("</li>");
                sb.Append("</ul></div>");
            }
            return sb.ToString();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }
    }
}
