using System;

namespace Vision
{
    /// <summary>Telnet girişinin durumu (G65.3).</summary>
    public enum LoginStatus
    {
        /// <summary>Bakılmıyor: kart giriş istemedi (ya da bağlantı yok). Bugünkü kartlar hep bu durumda kalır.</summary>
        Off,
        /// <summary>Bağlantının başı: kullanıcı adı istemi aranıyor.</summary>
        Watching,
        /// <summary>Kullanıcı adı gönderildi, şifre istemi bekleniyor.</summary>
        SentUser,
        /// <summary>Şifre gönderildi; istem yeniden gelmezse giriş yapılmış sayılır.</summary>
        SentPassword,
        /// <summary>Giriş yapıldı.</summary>
        LoggedIn,
        /// <summary>Kart giriş istiyor ama kayıtlı (varsayılan) hesap yok; kart bekliyor.</summary>
        NoAccount,
        /// <summary>Varsayılan hesabın şifresi bu bilgisayarda / kullanıcıda çözülemedi; kart bekliyor.</summary>
        Unreadable,
        /// <summary>İstem yeniden geldi: kart kullanıcı adını / şifreyi kabul etmedi; kendiliğinden yeniden denenmez.</summary>
        Rejected,
    }

    /// <summary>Girişin bir veri parçasından ya da zamanlayıcıdan sonra yapılacak iş.</summary>
    public enum LoginAction { None, SendUser, SendPassword, NeedAccount, Blocked, Rejected, LoggedIn, Stalled }

    /// <summary>Girişte kullanılacak hesap (şifre yalnız bellekte, gönderilene kadar tutulur).</summary>
    public sealed class LoginCandidate
    {
        public string UserName;
        /// <summary>Çözülmüş şifre; null: bu bilgisayarda / kullanıcıda çözülemedi.</summary>
        public string Password;
        /// <summary>Bu hesap bu kartta daha önce reddedildi (şifresi değişmedi): kendiliğinden yeniden denenmez.</summary>
        public bool Blocked;
    }

    /// <summary>
    /// Kartın telnet girişini izleyen durum makinesi (G65.3; ağdan ve arayüzden bağımsız, test edilebilir). Kartın gönderdiği
    /// metin <see cref="Feed"/> ile verilir; dönen iş çağıran tarafından yapılır (kullanıcı adını / şifreyi göndermek,
    /// uyarı göstermek). Kurallar:
    /// <list type="bullet">
    /// <item>İstem, satırın tamamı olduğunda tanınır: satır başında, satır bitmemiş (kart imleçle bekliyor); büyük / küçük harf
    /// ve baştaki / sondaki boşluk önemsiz. Bir log satırının içinde geçen kelimeyle karışmaz.</item>
    /// <item>Kullanıcı adı istemi yalnız bağlantının başında (<see cref="WatchWindowMs"/>) aranır; gelmezse bakılmaz:
    /// imajı güncellenmeyen kartlarda hiçbir şey değişmez.</item>
    /// <item>Şifreden sonra istem (kullanıcı adı ya da şifre) yeniden gelirse giriş reddedilmiştir. Vision her bağlantıda
    /// kendiliğinden en fazla bir deneme yapar; ikincisi yalnız kullanıcı başka hesap seçince (<see cref="Retry"/>).
    /// Reddedilen hesap (şifresi değişmedikçe) yeniden bağlanmalarda da kendiliğinden denenmez: kart hesabı kilitlemesin.</item>
    /// </list>
    /// </summary>
    public sealed class TelnetLogin
    {
        /// <summary>Bağlantının başında kullanıcı adı isteminin aranacağı süre.</summary>
        public const int WatchWindowMs = 20000;
        /// <summary>Şifreden sonra bu kadar süre istem yeniden gelmezse giriş yapılmış sayılır.</summary>
        public const int SuccessQuietMs = 2000;
        /// <summary>Kullanıcı adından sonra bu kadar süre şifre istemi gelmezse girişe bakmayı bırakır (komutlar kilitli kalmasın).</summary>
        public const int PasswordPromptMs = 10000;
        private DateTime _sentUserUtc;
        private const int MaxTail = 256;

        private string _tail = "";
        private DateTime _sinceUtc;
        private DateTime _sentPasswordUtc;
        private bool _lineSinceSend = true;   // gönderimden sonra yeni satır geldi mi (eko değil, kartın yeni istemi)
        private string _password;   // gönderilene kadar
        /// <summary>Şifreden sonra istem bu süre içinde yeniden gelirse (giriş yapıldı sayılmış olsa da) giriş reddedilmiştir.</summary>
        public const int RejectWindowMs = 15000;

        public LoginStatus Status { get; private set; }

        /// <summary>Kullanılan / denenen hesabın kullanıcı adı (yoksa null).</summary>
        public string User { get; private set; }

        /// <summary>Bu bağlantıda yapılan deneme sayısı.</summary>
        public int Attempts { get; private set; }

        /// <summary>Durum her değiştiğinde artar (arayüz yalnız değişince yenilenir).</summary>
        public int Version { get; private set; }

        /// <summary>
        /// Giriş sürüyor ya da bekliyor: karta komut gönderilmez (komut kullanıcı adı / şifre yerine gider, komut satırından
        /// yazılan şifre geçmişe düşerdi).
        /// </summary>
        public bool Pending
        {
            get
            {
                return Status == LoginStatus.SentUser || Status == LoginStatus.SentPassword || Status == LoginStatus.NoAccount ||
                       Status == LoginStatus.Unreadable || Status == LoginStatus.Rejected;
            }
        }

        /// <summary>Kart şu an kullanıcı adı istemiyle bekliyor mu?</summary>
        public bool AtUserPrompt { get; private set; }

        private void Set(LoginStatus s)
        {
            if (Status == s) return;
            Status = s;
            Version++;
        }

        /// <summary>Yeni bağlantı: istem aranmaya başlanır.</summary>
        public void Reset(DateTime nowUtc)
        {
            _tail = "";
            _lineSinceSend = true;
            _sinceUtc = nowUtc;
            User = null;
            _password = null;
            Attempts = 0;
            AtUserPrompt = false;
            Set(LoginStatus.Watching);
            Version++;
        }

        /// <summary>Bağlantı yok: bakılmaz.</summary>
        public void Stop()
        {
            _tail = "";
            _password = null;
            AtUserPrompt = false;
            Set(LoginStatus.Off);
        }

        /// <summary>Metin satırın tamamı olarak istem mi (satır başı, bitmemiş satır)?</summary>
        public static bool IsPrompt(string tail, string prompt)
        {
            string p = (prompt ?? "").Trim();
            if (p.Length == 0 || tail == null) return false;
            return string.Equals(tail.Trim(), p, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Karttan gelen metin (satır sonları "\n"e çevrilmiş). <paramref name="resolve"/> giriş istemi görülünce çağrılır:
        /// kullanılacak hesabı verir (null: kayıtlı hesap yok).
        /// </summary>
        public LoginAction Feed(string text, DateTime nowUtc, string userPrompt, string passwordPrompt, Func<LoginCandidate> resolve)
        {
            if (Status == LoginStatus.Off || string.IsNullOrEmpty(text)) return LoginAction.None;
            if (Status == LoginStatus.LoggedIn && (nowUtc - _sentPasswordUtc).TotalMilliseconds > RejectWindowMs) return LoginAction.None;
            string clean = text.Replace("\r", "");
            int nl = clean.LastIndexOf('\n');
            _tail = nl >= 0 ? clean.Substring(nl + 1) : _tail + clean;
            if (nl >= 0) _lineSinceSend = true;
            if (_tail.Length > MaxTail) _tail = _tail.Substring(_tail.Length - MaxTail);
            bool atUser = IsPrompt(_tail, userPrompt);
            bool atPass = IsPrompt(_tail, passwordPrompt);
            AtUserPrompt = atUser;

            switch (Status)
            {
                case LoginStatus.Watching:
                    if (!atUser) return LoginAction.None;
                    return Begin(resolve != null ? resolve() : null, nowUtc);
                case LoginStatus.SentUser:
                    if (!_lineSinceSend) return LoginAction.None;   // hâlâ gönderdiğimiz cevabın satırı
                    if (atPass)
                    {
                        _sentPasswordUtc = nowUtc;
                        _lineSinceSend = false;
                        Set(LoginStatus.SentPassword);
                        return LoginAction.SendPassword;
                    }
                    if (atUser) return Reject();   // kullanıcı adı kabul edilmedi
                    return LoginAction.None;
                case LoginStatus.SentPassword:
                case LoginStatus.LoggedIn:
                    if (!_lineSinceSend) return LoginAction.None;
                    if (atUser || atPass) return Reject();
                    return LoginAction.None;
                default:
                    return LoginAction.None;   // NoAccount / Unreadable / Rejected: kullanıcıyı bekler
            }
        }

        private LoginAction Reject()
        {
            _password = null;
            Set(LoginStatus.Rejected);
            return LoginAction.Rejected;
        }

        private LoginAction Begin(LoginCandidate c, DateTime nowUtc)
        {
            _password = null;
            if (c == null) { User = null; Set(LoginStatus.NoAccount); return LoginAction.NeedAccount; }
            User = c.UserName;
            if (c.Password == null) { Set(LoginStatus.Unreadable); return LoginAction.NeedAccount; }
            if (c.Blocked) { Set(LoginStatus.Rejected); Version++; return LoginAction.Blocked; }
            _password = c.Password;
            _sentUserUtc = nowUtc;
            Attempts++;
            _lineSinceSend = false;
            Set(LoginStatus.SentUser);
            Version++;
            return LoginAction.SendUser;
        }

        /// <summary>Şifre istemi geldi: gönderilecek şifreyi verir ve bellekten siler.</summary>
        public string TakePassword()
        {
            string p = _password;
            _password = null;
            return p;
        }

        /// <summary>Zamanlayıcıdan: istem penceresi bitti mi, şifreden sonra istem gelmeden süre doldu mu?</summary>
        public LoginAction Tick(DateTime nowUtc)
        {
            if (Status == LoginStatus.Watching && (nowUtc - _sinceUtc).TotalMilliseconds > WatchWindowMs)
            {
                Set(LoginStatus.Off);   // kart giriş istemedi: bugünkü kartlar
                return LoginAction.None;
            }
            if (Status == LoginStatus.SentUser && (nowUtc - _sentUserUtc).TotalMilliseconds > PasswordPromptMs)
            {
                _password = null;
                Set(LoginStatus.Off);
                return LoginAction.Stalled;
            }
            if (Status == LoginStatus.SentPassword && (nowUtc - _sentPasswordUtc).TotalMilliseconds > SuccessQuietMs)
            {
                Set(LoginStatus.LoggedIn);
                return LoginAction.LoggedIn;
            }
            return LoginAction.None;
        }

        /// <summary>
        /// Kullanıcı hesap seçti ya da hesap ekledi: kart kullanıcı adı istemindeyse bu hesapla denenir (SendUser döner;
        /// kullanıcının seçimi olduğu için daha önce reddedilmiş hesap da denenir). İstemde değilse istem gelince denenmek
        /// üzere izlemeye dönülür.
        /// </summary>
        public LoginAction Retry(DateTime nowUtc, LoginCandidate c)
        {
            if (Status != LoginStatus.NoAccount && Status != LoginStatus.Unreadable && Status != LoginStatus.Rejected) return LoginAction.None;
            if (c != null) c.Blocked = false;
            if (AtUserPrompt) return Begin(c, nowUtc);
            _sinceUtc = nowUtc;
            Set(LoginStatus.Watching);
            return LoginAction.None;
        }
    }
}
