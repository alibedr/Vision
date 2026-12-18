using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace Vision
{
    /// <summary>
    /// Kartın telnet girişinde kullanılacak bir hesap (G65.1). Kullanıcı adı açık durur (ne olduğu görülsün); şifre
    /// <see cref="LoginSecrets"/> ile şifrelenmiş olarak saklanır, hiçbir yerde açık hâliyle gösterilmez.
    /// </summary>
    public sealed class LoginAccount
    {
        [XmlAttribute("kullanici")] public string UserName { get; set; }

        /// <summary>Şifre: Windows'un kullanıcıya özel şifrelemesiyle (DPAPI), Base64. Açık şifre değil.</summary>
        [XmlElement("Sifre")] public string ProtectedPassword { get; set; }

        public LoginAccount Clone()
        {
            return new LoginAccount { UserName = UserName, ProtectedPassword = ProtectedPassword };
        }
    }

    /// <summary>
    /// Şifrelerin saklanması (G65.1): Windows'un kullanıcıya özel şifrelemesi (DPAPI, CurrentUser). Dosyayı başka bilgisayara
    /// ya da başka Windows kullanıcısına kopyalayan çözemez; anahtarı Windows tutar, kodda gizli anahtar yok. Hash değil:
    /// Vision şifrenin kendisini karta göndermek zorunda.
    /// </summary>
    public static class LoginSecrets
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Vision.TelnetGiris.1");

        public static string Protect(string plain)
        {
            byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain ?? ""), Entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(data);
        }

        /// <summary>Şifreyi çözer; çözülemezse (başka bilgisayar / kullanıcı, bozuk kayıt) null.</summary>
        public static string Unprotect(string protectedText)
        {
            if (string.IsNullOrEmpty(protectedText)) return null;
            try
            {
                byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(protectedText), Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(data);
            }
            catch (Exception ex)
            {
                ErrorText.LogDetail("giriş: kayıtlı şifre çözülemedi", ex.GetType().Name);
                return null;
            }
        }
    }

    /// <summary>Hesap listesi kuralları (arayüzden bağımsız, test edilebilir; G65.1).</summary>
    public static class LoginAccountsLogic
    {
        /// <summary>Şifrenin her yerdeki gösterimi: uzunluğundan bağımsız sabit sayıda nokta.</summary>
        public const string PasswordMask = "••••••••";

        public static LoginAccount Find(IEnumerable<LoginAccount> accounts, string userName)
        {
            if (accounts == null || string.IsNullOrWhiteSpace(userName)) return null;
            string n = userName.Trim();
            return accounts.FirstOrDefault(a => a != null && string.Equals((a.UserName ?? "").Trim(), n, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Kullanıcı adı geçerli mi? Geçersizse nedeni, geçerliyse null. <paramref name="except"/> düzenlenen hesap.</summary>
        public static string ValidateUserName(IEnumerable<LoginAccount> accounts, string userName, LoginAccount except)
        {
            string n = (userName ?? "").Trim();
            if (n.Length == 0) return "Kullanıcı adı boş olamaz.";
            if (n.Any(char.IsControl)) return "Kullanıcı adında görünmeyen karakter olamaz.";
            LoginAccount same = Find(accounts, n);
            if (same != null && !ReferenceEquals(same, except)) return "Bu kullanıcı adıyla bir hesap zaten var.";
            return null;
        }

        /// <summary>Hesap ekler; ilk hesap kendiliğinden varsayılan olur. Varsayılanın yeni adını döndürür.</summary>
        public static string Add(List<LoginAccount> accounts, string defaultName, LoginAccount account)
        {
            accounts.Add(account);
            return Find(accounts, defaultName) != null ? defaultName : account.UserName;
        }

        /// <summary>Hesabın adı değişti: varsayılan oysa varsayılan da yeni adı izler.</summary>
        public static string Renamed(string defaultName, string oldName, string newName)
        {
            return string.Equals((defaultName ?? "").Trim(), (oldName ?? "").Trim(), StringComparison.OrdinalIgnoreCase) ? newName : defaultName;
        }

        /// <summary>Hesabı siler; varsayılan silindiyse listedeki ilk hesap varsayılan olur (yoksa null).</summary>
        public static string Remove(List<LoginAccount> accounts, string defaultName, LoginAccount account)
        {
            accounts.Remove(account);
            if (Find(accounts, defaultName) != null) return defaultName;
            return accounts.Count > 0 ? accounts[0].UserName : null;
        }

        /// <summary>İstem metni: boşsa varsayılan.</summary>
        public static string Prompt(string text, string fallback)
        {
            string t = (text ?? "").Trim();
            return t.Length == 0 ? fallback : t;
        }
    }

    /// <summary>
    /// "Kullanıcı Hesapları" penceresi (G65.2): kartın telnet girişinde kullanılan hesaplar (ekle / düzenle / sil,
    /// varsayılan) ve kartın giriş metinleri (imaj değişince buradan güncellenir). Telnet sekmesinin üst çubuğundaki
    /// "Kullanıcı Hesapları" düğmesiyle açılır. Değişiklikler Kaydet'e basınca uygulanır.
    /// </summary>
    public sealed class LoginAccountsDialog : DarkDialog
    {
        private readonly AppSettings _settings;
        private readonly List<LoginAccount> _accounts;
        private string _default;

        private readonly AccountList _list = new AccountList();
        private readonly Label _empty = Theme.MakeLabel("Henüz hesap yok.  \"Ekle…\" ile ekleyin.", Theme.Ui, Theme.TextMuted);
        private readonly Button _add = Theme.MakeButton("Ekle…", Theme.ButtonKind.Secondary);
        private readonly Button _edit = Theme.MakeButton("Düzenle…", Theme.ButtonKind.Secondary);
        private readonly Button _makeDefault = Theme.MakeButton("Varsayılan yap", Theme.ButtonKind.Secondary);
        private readonly Button _delete = Theme.MakeButton("Sil", Theme.ButtonKind.Secondary);
        private readonly TextBox _userPrompt = new TextBox();
        private readonly TextBox _passPrompt = new TextBox();
        private readonly ToolTip _tips = new DarkToolTip();

        public LoginAccountsDialog(AppSettings settings)
            : base("Kullanıcı Hesapları", new Size(600, 524))
        {
            _settings = settings;
            _accounts = (settings.LoginAccounts ?? new List<LoginAccount>()).Where(a => a != null).Select(a => a.Clone()).ToList();
            _default = settings.DefaultLoginAccount;
            if (LoginAccountsLogic.Find(_accounts, _default) == null) _default = _accounts.Count > 0 ? _accounts[0].UserName : null;

            var intro = Theme.MakeLabel(
                "İmajı güncellenen kartlar telnet bağlantısında kullanıcı adı ve şifre ister; Vision bu kartlara varsayılan hesapla " +
                "kendiliğinden girer. Sormayan kartlarda hiçbir şey yapılmaz. Şifreler bu bilgisayarda, Windows kullanıcınıza özel " +
                "şifrelenmiş olarak saklanır.", Theme.Ui, Theme.TextMuted);
            intro.Location = new Point(20, 16);
            intro.MaximumSize = new Size(560, 0);

            Control cap = Caption("HESAPLAR", 20, 84);
            var hUser = Theme.MakeLabel("Kullanıcı adı", Theme.UiSmall, Theme.TextFaint);
            hUser.Location = new Point(20 + AccountList.UserX, 104);
            var hPass = Theme.MakeLabel("Şifre", Theme.UiSmall, Theme.TextFaint);
            hPass.Location = new Point(20 + AccountList.PassX, 104);

            _list.SetBounds(20, 122, 440, 180);
            _list.DefaultName = () => _default;
            _list.SelectedIndexChanged += (s, e) => UpdateButtons();
            _list.DoubleClick += (s, e) => EditSelected();
            _list.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete) { e.Handled = true; DeleteSelected(); }
                else if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; EditSelected(); }
            };
            _empty.AutoSize = false;
            _empty.SetBounds(21, 123, 438, 178);
            _empty.TextAlign = ContentAlignment.MiddleCenter;
            _empty.BackColor = Theme.Input;

            int bx = 472, bw = 108;
            _add.SetBounds(bx, 122, bw, 30);
            _edit.SetBounds(bx, 158, bw, 30);
            _makeDefault.SetBounds(bx, 194, bw, 30);
            _delete.SetBounds(bx, 230, bw, 30);
            _add.Click += (s, e) => AddAccount();
            _edit.Click += (s, e) => EditSelected();
            _makeDefault.Click += (s, e) => MakeDefault();
            _delete.Click += (s, e) => DeleteSelected();
            _tips.SetToolTip(_makeDefault, "Vision kartlara bu hesapla girer. Seçim, Vision kapanıp açılınca da hatırlanır.");

            Control cap2 = Caption("KARTIN GİRİŞ METİNLERİ", 20, 322);
            var hint = Theme.MakeLabel("Kartın kullanıcı adı ve şifre isterken yazdığı metinler. İmaj değişip bunlar değişirse buradan güncelleyin.",
                                       Theme.UiSmall, Theme.TextFaint);
            hint.Location = new Point(20, 342);
            hint.MaximumSize = new Size(560, 0);
            var lUser = Theme.MakeLabel("Kullanıcı adı istemi", Theme.Ui, Theme.Text);
            lUser.Location = new Point(20, 376);
            var lPass = Theme.MakeLabel("Şifre istemi", Theme.Ui, Theme.Text);
            lPass.Location = new Point(20, 410);
            foreach (TextBox t in new[] { _userPrompt, _passPrompt }) { Theme.StyleTextBox(t); t.Font = new Font("Consolas", 10f); }
            _userPrompt.SetBounds(180, 372, 200, 26);
            _passPrompt.SetBounds(180, 406, 200, 26);
            _userPrompt.Text = LoginAccountsLogic.Prompt(settings.LoginUserPrompt, AppSettings.DefaultLoginUserPrompt);
            _passPrompt.Text = LoginAccountsLogic.Prompt(settings.LoginPasswordPrompt, AppSettings.DefaultLoginPasswordPrompt);
            var resetPrompts = Theme.MakeButton("Varsayılana dön", Theme.ButtonKind.Ghost);
            resetPrompts.SetBounds(392, 388, 130, 30);
            resetPrompts.Click += (s, e) =>
            {
                _userPrompt.Text = AppSettings.DefaultLoginUserPrompt;
                _passPrompt.Text = AppSettings.DefaultLoginPasswordPrompt;
            };
            _tips.SetToolTip(resetPrompts, "\"" + AppSettings.DefaultLoginUserPrompt + "\" ve \"" + AppSettings.DefaultLoginPasswordPrompt + "\"");

            var save = Theme.MakeButton("Kaydet", Theme.ButtonKind.Primary);
            var cancel = Theme.MakeButton("İptal", Theme.ButtonKind.Secondary);
            save.SetBounds(480, 476, 100, 32);
            cancel.SetBounds(372, 476, 100, 32);
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            save.Click += (s, e) => Save();

            Controls.AddRange(new Control[] { intro, cap, hUser, hPass, _empty, _list, _add, _edit, _makeDefault, _delete,
                                              cap2, hint, lUser, lPass, _userPrompt, _passPrompt, resetPrompts, save, cancel });
            _empty.BringToFront();
            RefreshList(null);
        }

        private LoginAccount Selected { get { return _list.SelectedItem as LoginAccount; } }

        private void RefreshList(LoginAccount select)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (LoginAccount a in _accounts) _list.Items.Add(a);
            _list.EndUpdate();
            if (select != null) _list.SelectedItem = select;
            else if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            _empty.Visible = _accounts.Count == 0;
            _list.Invalidate();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            LoginAccount a = Selected;
            _edit.Enabled = _delete.Enabled = a != null;
            _makeDefault.Enabled = a != null && LoginAccountsLogic.Find(new[] { a }, _default) == null;
        }

        private void AddAccount()
        {
            using (var d = new LoginAccountEditDialog(_accounts, null))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                _default = LoginAccountsLogic.Add(_accounts, _default, d.Result);
                RefreshList(d.Result);
            }
        }

        private void EditSelected()
        {
            LoginAccount a = Selected;
            if (a == null) return;
            using (var d = new LoginAccountEditDialog(_accounts, a))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string old = a.UserName;
                a.UserName = d.Result.UserName;
                a.ProtectedPassword = d.Result.ProtectedPassword;
                _default = LoginAccountsLogic.Renamed(_default, old, a.UserName);
                RefreshList(a);
            }
        }

        private void MakeDefault()
        {
            LoginAccount a = Selected;
            if (a == null) return;
            _default = a.UserName;
            _list.Invalidate();
            UpdateButtons();
        }

        private void DeleteSelected()
        {
            LoginAccount a = Selected;
            if (a == null) return;
            if (ChoiceDialog.Ask(this, "Hesabı sil", "\"" + a.UserName + "\" hesabı silinsin mi?",
                                 "Kaydet'e basınca silinir.", new[] { "Sil", "Vazgeç" }, 1, 0) != 0) return;
            _default = LoginAccountsLogic.Remove(_accounts, _default, a);
            RefreshList(null);
        }

        private void Save()
        {
            _settings.LoginAccounts = _accounts;
            _settings.DefaultLoginAccount = _default;
            _settings.LoginUserPrompt = LoginAccountsLogic.Prompt(_userPrompt.Text, AppSettings.DefaultLoginUserPrompt);
            _settings.LoginPasswordPrompt = LoginAccountsLogic.Prompt(_passPrompt.Text, AppSettings.DefaultLoginPasswordPrompt);
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tips.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Hesap listesi: varsayılan işareti, kullanıcı adı, sabit noktalı şifre.</summary>
        private sealed class AccountList : ListBox
        {
            public const int UserX = 34;
            public const int PassX = 270;
            public Func<string> DefaultName;

            public AccountList()
            {
                DrawMode = DrawMode.OwnerDrawFixed;
                ItemHeight = 32;
                BorderStyle = BorderStyle.FixedSingle;
                BackColor = Theme.Input;
                ForeColor = Theme.Text;
                IntegralHeight = false;
                Font = Theme.Ui;
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= Items.Count) return;
                var a = (LoginAccount)Items[e.Index];
                bool selected = (e.State & DrawItemState.Selected) != 0;
                bool isDefault = LoginAccountsLogic.Find(new[] { a }, DefaultName != null ? DefaultName() : null) != null;
                Graphics g = e.Graphics;
                Rectangle b = e.Bounds;
                using (var bg = new SolidBrush(selected ? Theme.Selection : Theme.Input)) g.FillRectangle(bg, b);

                // Varsayılan işareti: dolu daire (varsayılan) / boş daire
                var dot = new Rectangle(b.X + 12, b.Y + (b.Height - 12) / 2, 12, 12);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                if (isDefault) using (var br = new SolidBrush(Theme.Accent)) g.FillEllipse(br, dot);
                else using (var pen = new Pen(Theme.TextFaint, 1.3f)) g.DrawEllipse(pen, dot);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;

                const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                var user = new Rectangle(b.X + UserX, b.Y, PassX - UserX - 10, b.Height);
                TextRenderer.DrawText(g, a.UserName ?? "", isDefault ? Theme.UiBold : Theme.Ui, user, Theme.Text, flags);
                var pass = new Rectangle(b.X + PassX, b.Y, 90, b.Height);
                TextRenderer.DrawText(g, LoginAccountsLogic.PasswordMask, Theme.Ui, pass, Theme.TextMuted, flags);
                if (isDefault)
                {
                    var tag = new Rectangle(pass.Right + 4, b.Y, b.Right - pass.Right - 8, b.Height);
                    TextRenderer.DrawText(g, "varsayılan", Theme.UiSmall, tag, Theme.Accent, flags | TextFormatFlags.Right);
                }
            }
        }
    }

    /// <summary>Hesap ekleme / düzenleme (G65.2). Düzenlerken şifre alanı boş gelir; boş bırakılırsa şifre değişmez.</summary>
    public sealed class LoginAccountEditDialog : DarkDialog
    {
        private readonly List<LoginAccount> _accounts;
        private readonly LoginAccount _editing;
        private readonly TextBox _user = new TextBox();
        private readonly TextBox _pass = new TextBox();
        private readonly Label _error = Theme.MakeLabel("", Theme.UiSmall, Theme.Danger);

        /// <summary>Kaydedilen hesap (düzenlemede yeni değerlerle bir kopya).</summary>
        public LoginAccount Result { get; private set; }

        public LoginAccountEditDialog(List<LoginAccount> accounts, LoginAccount editing)
            : base(editing == null ? "Hesap ekle" : "Hesabı düzenle", new Size(440, 262))
        {
            _accounts = accounts;
            _editing = editing;

            var lUser = Theme.MakeLabel("Kullanıcı adı", Theme.Ui, Theme.Text);
            lUser.Location = new Point(20, 22);
            var lPass = Theme.MakeLabel("Şifre", Theme.Ui, Theme.Text);
            lPass.Location = new Point(20, 66);
            foreach (TextBox t in new[] { _user, _pass }) { Theme.StyleTextBox(t); t.Font = new Font("Consolas", 10.5f); }
            _user.SetBounds(140, 18, 280, 28);
            _pass.SetBounds(140, 62, 280, 28);
            _pass.UseSystemPasswordChar = true;
            _user.Text = editing != null ? editing.UserName : "";
            var passHint = Theme.MakeLabel(editing != null ? "Boş bırakırsanız şifre değişmez." : "Kartın kabul ettiği şifre.",
                                           Theme.UiSmall, Theme.TextFaint);
            passHint.Location = new Point(140, 96);
            _error.Location = new Point(20, 128);
            _error.MaximumSize = new Size(400, 0);

            var ok = Theme.MakeButton("Tamam", Theme.ButtonKind.Primary);
            var cancel = Theme.MakeButton("İptal", Theme.ButtonKind.Secondary);
            ok.SetBounds(320, 214, 100, 32);
            cancel.SetBounds(212, 214, 100, 32);
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += (s, e) => Accept();
            foreach (TextBox t in new[] { _user, _pass })
            {
                t.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter && !e.Alt && !e.Control) { e.SuppressKeyPress = e.Handled = true; Accept(); }
                    else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = e.Handled = true; DialogResult = DialogResult.Cancel; Close(); }
                };
                t.TextChanged += (s, e) => _error.Text = "";
            }
            Controls.AddRange(new Control[] { lUser, lPass, _user, _pass, passHint, _error, ok, cancel });
            Shown += (s, e) => { if (editing != null) _pass.Focus(); else _user.Focus(); };
        }

        private void Accept()
        {
            string name = _user.Text.Trim();
            string err = LoginAccountsLogic.ValidateUserName(_accounts, name, _editing);
            if (err == null && _editing == null && _pass.Text.Length == 0) err = "Şifre boş olamaz.";
            if (err != null)
            {
                _error.Text = err;
                return;
            }
            string protectedPass;
            try
            {
                protectedPass = _pass.Text.Length > 0 ? LoginSecrets.Protect(_pass.Text) : _editing.ProtectedPassword;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("giriş: şifre saklanamadı", ex);
                _error.Text = "Şifre saklanamadı: " + ErrorText.Describe(ex);
                return;
            }
            Result = new LoginAccount { UserName = name, ProtectedPassword = protectedPass };
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
