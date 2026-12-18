using System;
using System.Drawing;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Kart penceresinde telnet girişi şeridi (G65.4): kart kullanıcı adı / şifre istiyor ama hesap yok, giriş reddedildi
    /// ya da giriş yapılıyor. Şeride tıklayınca hesap seçilir ya da Kullanıcı Hesapları penceresi açılır. Giriş yapılınca
    /// ya da kart giriş istemiyorsa şerit görünmez (bugünkü kartlarda hiçbir şey değişmez).
    /// </summary>
    public sealed partial class CardView
    {
        private readonly ContextMenuStrip _loginMenu = new ContextMenuStrip();
        private int _shownLoginVersion = -1;
        private bool _loginStripActive;

        private void BuildLoginStrip()
        {
            _loginMenu.Renderer = new DarkMenuRenderer();
            _loginMenu.ShowImageMargin = false;
            _stateStrip.MouseUp += (s, e) => { if (_loginStripActive && e.Button == MouseButtons.Left) ShowLoginMenu(); };
        }

        /// <summary>Tick'ten: giriş durumu değiştiyse şeridi yeniler.</summary>
        private void RefreshLoginIfChanged()
        {
            int v = Session.LoginVersion;
            if (v != _shownLoginVersion) RefreshState();
        }

        /// <summary>Bağlıyken giriş şeridini kurar; gösterilecek bir şey yoksa false.</summary>
        private bool ApplyLoginStrip()
        {
            _shownLoginVersion = Session.LoginVersion;
            LoginStatus ls = Session.LoginState;
            string user = Session.LoginUser;
            string text = null;
            bool danger = false;
            switch (ls)
            {
                case LoginStatus.SentUser:
                case LoginStatus.SentPassword:
                    text = "●  Giriş yapılıyor (" + user + ")…";
                    break;
                case LoginStatus.NoAccount:
                    text = "⚠  Kart kullanıcı adı / şifre istiyor; kayıtlı hesap yok  —  Hesapları aç…";
                    break;
                case LoginStatus.Unreadable:
                    text = "⚠  Kart kullanıcı adı / şifre istiyor; \"" + user + "\" hesabının şifresi kayıtlı değil  —  Hesapları aç…";
                    break;
                case LoginStatus.Rejected:
                    text = "⚠  Giriş reddedildi (" + user + ")  —  Başka hesapla dene…";
                    danger = true;
                    break;
            }
            _loginStripActive = ls == LoginStatus.NoAccount || ls == LoginStatus.Unreadable || ls == LoginStatus.Rejected;
            _stateStrip.Cursor = _loginStripActive ? Cursors.Hand : Cursors.Default;
            if (text == null) return false;
            _stateStrip.Text = text;
            _stateStrip.BackColor = danger ? Theme.StripError : Theme.StripConnecting;
            _stateStrip.ForeColor = danger ? Theme.Danger : Theme.Warning;
            return true;
        }

        private void ShowLoginMenu()
        {
            _loginMenu.Items.Clear();
            string current = Session.LoginUser;
            foreach (LoginAccount a in Session.LoginAccounts)
            {
                string name = a.UserName;
                var item = new ToolStripMenuItem(name + "  ile giriş yap") { ForeColor = Theme.Text };
                if (current != null && string.Equals(name, current, StringComparison.OrdinalIgnoreCase)) item.Text = name + "  ile yeniden dene";
                item.Click += (s, e) => Session.RetryLogin(name);
                _loginMenu.Items.Add(item);
            }
            if (_loginMenu.Items.Count > 0) _loginMenu.Items.Add(new ToolStripSeparator());
            var open = new ToolStripMenuItem("Hesapları aç…") { ForeColor = Theme.Text };
            open.Click += (s, e) => OpenLoginAccounts();
            _loginMenu.Items.Add(open);
            _loginMenu.Show(_stateStrip, new Point(10, _stateStrip.Height));
        }

        private void OpenLoginAccounts()
        {
            var main = FindForm() as MainForm;
            if (main != null) main.ShowLoginAccounts();
        }
    }
}
