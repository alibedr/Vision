using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Vision;

namespace VisionTests
{
    /// <summary>Telnet girişi (1.15, G65): hesaplar, şifrelerin saklanması.</summary>
    public sealed class LoginTests
    {
        [Test]
        public void Sifre_SifreliSaklanirVeCozulur()
        {
            string p = LoginSecrets.Protect("Gizli.Sifre-123");
            Check.True(!p.Contains("Gizli"), "açık şifre saklanmaz");
            Check.Equal("Gizli.Sifre-123", LoginSecrets.Unprotect(p), "aynı kullanıcı çözer");
            Check.True(LoginSecrets.Protect("Gizli.Sifre-123") != p, "her şifreleme farklı çıktı (tuz)");
            Check.Equal(null, LoginSecrets.Unprotect("bozuk-kayit"), "bozuk kayıt: null, hata değil");
            Check.Equal(null, LoginSecrets.Unprotect(Convert.ToBase64String(new byte[] { 1, 2, 3 })), "çözülemeyen kayıt: null");
            Check.Equal(null, LoginSecrets.Unprotect(null), "kayıt yok: null");
        }

        [Test]
        public void Hesaplar_VarsayilanKurallari()
        {
            var list = new List<LoginAccount>();
            var ali = new LoginAccount { UserName = "ali" };
            string def = LoginAccountsLogic.Add(list, null, ali);
            Check.Equal("ali", def, "ilk hesap kendiliğinden varsayılan");
            var test = new LoginAccount { UserName = "test" };
            def = LoginAccountsLogic.Add(list, def, test);
            Check.Equal("ali", def, "sonraki hesap varsayılanı değiştirmez");
            Check.True(LoginAccountsLogic.Find(list, "  ALI ") == ali, "büyük / küçük harf ve boşluk önemsiz");

            def = LoginAccountsLogic.Renamed(def, "ali", "ali2");
            Check.Equal("ali2", def, "varsayılan yeniden adlandırılınca yeni adı izler");
            Check.Equal("ali2", LoginAccountsLogic.Renamed(def, "test", "test2"), "başka hesap: varsayılan aynı");
            ali.UserName = "ali2";

            def = LoginAccountsLogic.Remove(list, def, ali);
            Check.Equal("test", def, "varsayılan silinince ilk hesap varsayılan");
            def = LoginAccountsLogic.Remove(list, def, test);
            Check.Equal(null, def, "hesap kalmadı");
        }

        [Test]
        public void Hesaplar_KullaniciAdiDenetimi()
        {
            var a = new LoginAccount { UserName = "ali" };
            var list = new List<LoginAccount> { a };
            Check.True(LoginAccountsLogic.ValidateUserName(list, "  ", null) != null, "boş olamaz");
            Check.True(LoginAccountsLogic.ValidateUserName(list, "ALI", null) != null, "aynı ad (harf farkı önemsiz)");
            Check.Equal(null, LoginAccountsLogic.ValidateUserName(list, "ali", a), "düzenlenen hesabın kendi adı");
            Check.Equal(null, LoginAccountsLogic.ValidateUserName(list, "veli", null), "yeni ad");
            Check.True(LoginAccountsLogic.ValidateUserName(list, "a\tb", null) != null, "görünmeyen karakter olamaz");
            Check.Equal("••••••••", LoginAccountsLogic.PasswordMask, "şifre sabit 8 nokta");
            Check.Equal("Kullanici:", LoginAccountsLogic.Prompt("  ", AppSettings.DefaultLoginUserPrompt), "boş istem: varsayılan");
            Check.Equal("User:", LoginAccountsLogic.Prompt(" User: ", AppSettings.DefaultLoginUserPrompt), "istem kırpılır");
        }

        [Test]
        public void Hesaplar_AyarDosyasinaYazilipOkunur()
        {
            string d = Path.Combine(Path.GetTempPath(), "vision-giris-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            try
            {
                string path = Path.Combine(d, "config.xml");
                var cfg = new AppConfig();
                cfg.Settings.LoginAccounts.Add(new LoginAccount { UserName = "ali", ProtectedPassword = LoginSecrets.Protect("s1") });
                cfg.Settings.LoginAccounts.Add(new LoginAccount { UserName = "test", ProtectedPassword = LoginSecrets.Protect("s2") });
                cfg.Settings.DefaultLoginAccount = "test";
                cfg.Settings.LoginUserPrompt = "User:";
                ConfigStore.Save(cfg, path);
                string text = File.ReadAllText(path);
                Check.True(text.Contains("ali") && text.Contains("test"), "kullanıcı adları açık: " + text);
                Check.True(!text.Contains(">s1<") && !text.Contains(">s2<"), "şifreler açık yazılmaz");

                AppConfig back = ConfigStore.Load(path);
                Check.Equal(2, back.Settings.LoginAccounts.Count, "hesaplar okundu");
                Check.Equal("test", back.Settings.DefaultAccount().UserName, "varsayılan hatırlandı");
                Check.Equal("s2", LoginSecrets.Unprotect(back.Settings.DefaultAccount().ProtectedPassword), "şifre çözülür");
                Check.Equal("User:", back.Settings.LoginUserPrompt, "istem okundu");
                Check.Equal(AppSettings.DefaultLoginPasswordPrompt, back.Settings.LoginPasswordPrompt, "değiştirilmeyen istem varsayılan");
            }
            finally { try { Directory.Delete(d, true); } catch { } }
        }

        [Test]
        public void Hesaplar_EskiAyarDosyasindaVarsayilanlar()
        {
            var s = new AppSettings();
            Check.Equal(0, s.LoginAccounts.Count, "hesap yok");
            Check.Equal(null, s.DefaultAccount(), "varsayılan yok");
            Check.Equal("Kullanici:", s.LoginUserPrompt, "kullanıcı adı istemi");
            Check.Equal("Password:", s.LoginPasswordPrompt, "şifre istemi");
        }

        [Test]
        public void Aktarma_SifrelerDosyayaKonmazBuradakilerKorunur()
        {
            var cfg = new AppConfig();
            cfg.Settings.LoginAccounts.Add(new LoginAccount { UserName = "ali", ProtectedPassword = LoginSecrets.Protect("Gizli-9") });
            cfg.Settings.DefaultLoginAccount = "ali";
            var ser = new System.Xml.Serialization.XmlSerializer(typeof(AppConfig));
            var raw = new MemoryStream();
            ser.Serialize(raw, cfg);
            string protectedText = cfg.Settings.LoginAccounts[0].ProtectedPassword;
            Check.True(Encoding.UTF8.GetString(raw.ToArray()).Contains(protectedText), "ayar dosyasında saklı şifre var");
            raw.Position = 0;
            var outS = new MemoryStream();
            SettingsTransfer.WriteWithoutPasswords(raw, outS);
            string exported = Encoding.UTF8.GetString(outS.ToArray());
            Check.True(!exported.Contains(protectedText) && !exported.Contains("<Sifre"), "dışa aktarılan dosyada şifre yok");
            Check.True(exported.Contains("ali"), "kullanıcı adı aktarılır");
            outS.Position = 0;
            var back = (AppConfig)ser.Deserialize(outS);
            Check.Equal("ali", back.Settings.DefaultLoginAccount, "varsayılan hesap aktarılır");
            Check.Equal(null, back.Settings.LoginAccounts[0].ProtectedPassword, "şifresiz hesap");

            // İçe aktarma: buradaki şifre korunur, yalnız burada olan hesap kalır
            var here = new AppSettings();
            here.LoginAccounts.Add(new LoginAccount { UserName = "ALI", ProtectedPassword = protectedText });
            here.LoginAccounts.Add(new LoginAccount { UserName = "test", ProtectedPassword = "t" });
            here.DefaultLoginAccount = "test";
            back.Settings.LoginAccounts.Add(new LoginAccount { UserName = "yeni" });
            SettingsTransfer.KeepLoginAccounts(back.Settings, here);
            Check.Equal(3, back.Settings.LoginAccounts.Count, "ali, yeni, test");
            Check.Equal(protectedText, LoginAccountsLogic.Find(back.Settings.LoginAccounts, "ali").ProtectedPassword, "şifre korundu");
            Check.Equal(null, LoginAccountsLogic.Find(back.Settings.LoginAccounts, "yeni").ProtectedPassword, "yeni hesabın şifresi girilmeli");
            Check.Equal("ali", back.Settings.DefaultLoginAccount, "dosyadaki varsayılan geçerli");

            var merged = SettingsTransfer.Merge(new AppConfig { Settings = here }, new AppConfig(), true);
            Check.Equal("test", merged.Settings.DefaultLoginAccount, "hesapsız dosya: buradaki hesaplar ve varsayılan kalır");
            Check.Equal(2, merged.Settings.LoginAccounts.Count, "hesaplar silinmez");
        }

        // ---------- Giriş akışı (durum makinesi) ----------

        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static LoginCandidate Ali() { return new LoginCandidate { UserName = "ali", Password = "s1" }; }

        private static LoginAction Feed(TelnetLogin l, string text, int ms, Func<LoginCandidate> resolve)
        {
            return l.Feed(text, T0.AddMilliseconds(ms), "Kullanici:", "Password:", resolve);
        }

        [Test]
        public void Giris_IstemTaninirSifreGonderilirGirisYapilir()
        {
            var l = new TelnetLogin();
            l.Reset(T0);
            Check.Equal(LoginAction.None, Feed(l, "VxWorks banner\nKullan", 10, Ali), "istem yarım: beklenir");
            Check.Equal(LoginAction.SendUser, Feed(l, "ici: ", 20, Ali), "parçalı gelen istem tanınır (sondaki boşluk önemsiz)");
            Check.Equal("ali", l.User, "varsayılan hesap");
            Check.True(l.Pending, "giriş sürerken komut gönderilmez");
            Check.Equal(LoginAction.None, Feed(l, "a", 30, Ali), "kartın ekosu (aynı satır)");
            Check.Equal(LoginAction.SendPassword, Feed(l, "li\nPASSWORD:", 40, Ali), "şifre istemi (büyük / küçük harf önemsiz)");
            Check.Equal("s1", l.TakePassword(), "gönderilecek şifre");
            Check.Equal(null, l.TakePassword(), "şifre bir kez verilir, bellekte kalmaz");
            Check.Equal(LoginAction.None, Feed(l, "\nhos geldiniz\n-> ", 60, Ali), "kabuk istemi");
            Check.Equal(LoginAction.None, l.Tick(T0.AddMilliseconds(1000)), "sessizlik süresi dolmadı");
            Check.Equal(LoginAction.LoggedIn, l.Tick(T0.AddMilliseconds(40 + TelnetLogin.SuccessQuietMs + 10)), "istem yeniden gelmedi: giriş yapıldı");
            Check.True(!l.Pending, "giriş sonrası komutlar serbest");
            Check.Equal(1, l.Attempts, "tek deneme");
        }

        [Test]
        public void Giris_LogSatirindakiKelimeIstemSayilmaz()
        {
            var l = new TelnetLogin();
            l.Reset(T0);
            Check.Equal(LoginAction.None, Feed(l, "Kullanici: ali baglandi\n", 10, Ali), "satırın parçası olan kelime");
            Check.Equal(LoginAction.None, Feed(l, "LOG Kullanici:\n", 20, Ali), "satır başında değil");
            Check.Equal(LoginAction.None, Feed(l, "Kullanici:\n", 30, Ali), "satır bitti: kart beklemiyor");
            Check.Equal(LoginStatus.Watching, l.Status, "hâlâ aranıyor");
            Check.Equal(LoginAction.None, l.Tick(T0.AddMilliseconds(TelnetLogin.WatchWindowMs + 1)), "süre doldu");
            Check.Equal(LoginStatus.Off, l.Status, "giriş istemeyen kart: bakılmaz (bugünkü kartlar)");
            Check.Equal(LoginAction.None, Feed(l, "Kullanici:", 30000, Ali), "bağlantının ortasında gelen istem cevaplanmaz");
            Check.True(!l.Pending, "komutlar serbest");
        }

        [Test]
        public void Giris_ReddedilinceYenidenDenenmez()
        {
            var l = new TelnetLogin();
            l.Reset(T0);
            Feed(l, "Kullanici:", 10, Ali);
            Feed(l, "ali\nPassword:", 20, Ali);
            Check.Equal(LoginAction.Rejected, Feed(l, "\nLogin incorrect\nKullanici:", 500, Ali), "istem yeniden geldi: reddedildi");
            Check.Equal(LoginStatus.Rejected, l.Status, "durum");
            Check.True(l.Pending, "kart bekliyor: komut gönderilmez");
            Check.Equal(LoginAction.None, Feed(l, "\nKullanici:", 600, Ali), "kendiliğinden ikinci deneme yok");
            Check.Equal(1, l.Attempts, "tek deneme");
            Check.Equal(LoginAction.SendUser, l.Retry(T0.AddMilliseconds(700), new LoginCandidate { UserName = "test", Password = "x" }),
                        "kullanıcı başka hesap seçti: kart istemde, hemen denenir");
            Check.Equal("test", l.User, "seçilen hesap");
            Check.Equal(2, l.Attempts, "ikinci deneme kullanıcının seçimiyle");
        }

        [Test]
        public void Giris_KullaniciAdiReddiVeGecReddedis()
        {
            var l = new TelnetLogin();
            l.Reset(T0);
            Feed(l, "Kullanici:", 10, Ali);
            Check.Equal(LoginAction.Rejected, Feed(l, "ali\nKullanici:", 20, Ali), "şifre sorulmadan kullanıcı adı yeniden: reddedildi");

            l.Reset(T0);
            Feed(l, "Kullanici:", 10, Ali);
            Feed(l, "ali\nPassword:", 20, Ali);
            Check.Equal(LoginAction.LoggedIn, l.Tick(T0.AddMilliseconds(20 + TelnetLogin.SuccessQuietMs + 1)), "sessizlik: giriş yapıldı sayıldı");
            Check.Equal(LoginAction.Rejected, Feed(l, "\nKullanici:", 6000, Ali), "kart geç cevap verdi: yine reddedildi");
            Check.Equal(LoginStatus.Rejected, l.Status, "durum");
        }

        [Test]
        public void Giris_HesapYokVeyaOkunamazsaKartBekler()
        {
            var l = new TelnetLogin();
            l.Reset(T0);
            Check.Equal(LoginAction.NeedAccount, Feed(l, "Kullanici:", 10, () => null), "hesap yok: hiçbir şey gönderilmez");
            Check.Equal(LoginStatus.NoAccount, l.Status, "durum");
            Check.True(l.Pending, "kart bekliyor");
            Check.Equal(LoginAction.SendUser, l.Retry(T0.AddMilliseconds(100), Ali()), "hesap eklendi: kart hâlâ istemde, denenir");

            l.Reset(T0);
            Check.Equal(LoginAction.NeedAccount, Feed(l, "Kullanici:", 10, () => new LoginCandidate { UserName = "ali", Password = null }), "şifre çözülemedi");
            Check.Equal(LoginStatus.Unreadable, l.Status, "durum");

            l.Reset(T0);
            Check.Equal(LoginAction.Blocked, Feed(l, "Kullanici:", 10, () => new LoginCandidate { UserName = "ali", Password = "s1", Blocked = true }),
                        "bu kartta reddedilmiş hesap kendiliğinden denenmez");
            Check.Equal(0, l.Attempts, "deneme yok");
            Check.Equal(LoginAction.SendUser, l.Retry(T0.AddMilliseconds(50), new LoginCandidate { UserName = "ali", Password = "s1", Blocked = true }),
                        "kullanıcı aynı hesabı seçerse denenir");
        }

        [Test]
        public void Giris_SifreIstemiGelmezseBirakilir()
        {
            var l = new TelnetLogin();
            l.Reset(T0);
            Feed(l, "Kullanici:", 0, Ali);
            Check.Equal(LoginAction.None, l.Tick(T0.AddMilliseconds(TelnetLogin.PasswordPromptMs - 1)), "bekleniyor");
            Check.Equal(LoginAction.Stalled, l.Tick(T0.AddMilliseconds(TelnetLogin.PasswordPromptMs + 1)), "şifre istemi gelmedi");
            Check.True(!l.Pending, "komutlar kilitli kalmaz");
            Check.Equal(null, l.TakePassword(), "şifre bellekte kalmaz");
        }

        // ---------- Gerçek bağlantıyla (sahte kart) ----------

        /// <summary>Giriş isteyen sahte kart: "Kullanici:" / "Password:" sorar; yanlışta yeniden sorar, 3 yanlışta kapatır.</summary>
        private sealed class LoginCard : IDisposable
        {
            private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly string _user, _pass;
            public readonly List<string> Received = new List<string>();
            public int LoggedIn;
            public int Accepted;
            public bool AskLogin = true;

            public LoginCard(string user, string pass)
            {
                _user = user;
                _pass = pass;
                _listener.Start();
                Loop();
            }

            public int Port { get { return ((IPEndPoint)_listener.LocalEndpoint).Port; } }

            private async void Loop()
            {
                while (true)
                {
                    TcpClient c;
                    try { c = await _listener.AcceptTcpClientAsync(); } catch { return; }
                    Interlocked.Increment(ref Accepted);
                    Serve(c);
                }
            }

            private static async Task Write(NetworkStream s, string text)
            {
                byte[] b = Encoding.ASCII.GetBytes(text);
                await s.WriteAsync(b, 0, b.Length);
            }

            private static async Task<string> ReadLine(NetworkStream s)
            {
                var sb = new StringBuilder();
                var one = new byte[1];
                while (true)
                {
                    int n = await s.ReadAsync(one, 0, 1);
                    if (n == 0) return null;
                    char ch = (char)one[0];
                    if (ch == '\n') return sb.ToString();
                    if (ch != '\r' && one[0] < 128) sb.Append(ch);   // telnet yoklaması (IAC NOP) satıra karışmasın
                }
            }

            private async void Serve(TcpClient c)
            {
                try
                {
                    using (c)
                    {
                        NetworkStream s = c.GetStream();
                        await Write(s, "\r\nVxWorks\r\n\r\n");
                        if (AskLogin)
                        {
                            for (int i = 0; ; i++)
                            {
                                if (i == 3) return;   // 3 yanlış: bağlantı kapanır
                                await Write(s, "Kullanici: ");
                                string u = await ReadLine(s);
                                if (u == null) return;
                                lock (Received) Received.Add(u);
                                await Write(s, u + "\r\nPassword: ");
                                string p = await ReadLine(s);
                                if (p == null) return;
                                lock (Received) Received.Add(p);
                                await Write(s, "\r\n");
                                if (u == _user && p == _pass) break;
                                await Write(s, "Login incorrect\r\n");
                            }
                            Interlocked.Increment(ref LoggedIn);
                        }
                        await Write(s, "-> ");
                        while (true)
                        {
                            string line = await ReadLine(s);
                            if (line == null) return;
                            lock (Received) Received.Add(line);
                            await Write(s, line + "\r\nvalue = 0 = 0x0\r\n-> ");
                        }
                    }
                }
                catch { }
            }

            public void Dispose() { try { _listener.Stop(); } catch { } }
        }

        private static CardSession LoginSession(LoginCard card, AppSettings settings, out string folder)
        {
            folder = Path.Combine(Path.GetTempPath(), "VisionGiris_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            CardEventLog.FolderOverride = folder;
            var group = new CardGroup { Name = "Test", Port = card.Port };
            var cfg = new CardConfig { Ip = "127.0.0.1", Group = group };
            group.Cards.Add(cfg);
            settings.LogToFile = false;
            var s = new CardSession(cfg, settings);
            s.AttachView();
            return s;
        }

        private static AppSettings WithAccounts(params string[] userPass)
        {
            var st = new AppSettings();
            for (int i = 0; i < userPass.Length; i += 2)
                st.DefaultLoginAccount = LoginAccountsLogic.Add(st.LoginAccounts, st.DefaultLoginAccount,
                    new LoginAccount { UserName = userPass[i], ProtectedPassword = LoginSecrets.Protect(userPass[i + 1]) });
            return st;
        }

        private static async Task Until(CardSession s, Func<bool> cond, int ms, string what)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            while (!cond())
            {
                if (DateTime.UtcNow > end) throw new CheckFailedException("Beklenen durum gelmedi: " + what + " (giriş: " + s.LoginState + ")");
                s.MonitorTick(DateTime.UtcNow);
                await Task.Delay(30);
            }
        }

        private static void Done(CardSession s, string folder)
        {
            s.Dispose();
            CardEventLog.FolderOverride = null;
            try { Directory.Delete(folder, true); } catch { }
        }

        [Test]
        public async Task Giris_KartaVarsayilanHesaplaGirilir()
        {
            using (var card = new LoginCard("ali", "Gizli-1"))
            {
                string folder;
                CardSession s = LoginSession(card, WithAccounts("ali", "Gizli-1", "test", "yanlis"), out folder);
                try
                {
                    await s.ConnectAsync();
                    await Until(s, () => s.LoginState == LoginStatus.LoggedIn, 8000, "giriş yapıldı");
                    Check.Equal(1, card.LoggedIn, "kart girişi kabul etti");
                    Check.Equal("ali|Gizli-1", string.Join("|", card.Received), "önce kullanıcı adı, sonra şifre; başka bir şey gönderilmedi");
                    string screen = s.TakePending();
                    Check.True(screen.Contains("Kullanici:"), "kartın istemi ekranda");
                    Check.True(!screen.Contains("Gizli-1"), "şifre ekrana yazılmaz");
                    string events = File.ReadAllText(Directory.GetFiles(folder, "*.log", SearchOption.AllDirectories)[0]);
                    Check.True(events.Contains("Giriş yapıldı (ali)"), "olay kaydı");
                    Check.True(!events.Contains("Gizli-1"), "şifre olay kaydına yazılmaz");
                    await s.SendCommandAsync("version");
                    await Until(s, () => card.Received.Contains("version"), 3000, "giriş sonrası komut gider");
                }
                finally { Done(s, folder); }
            }
        }

        [Test]
        public async Task Giris_YanlisSifreBirKezDenenirKomutGitmez()
        {
            using (var card = new LoginCard("ali", "dogru"))
            {
                string folder;
                AppSettings st = WithAccounts("ali", "yanlis");
                CardSession s = LoginSession(card, st, out folder);
                try
                {
                    await s.ConnectAsync();
                    await Until(s, () => s.LoginState == LoginStatus.Rejected, 8000, "giriş reddedildi");
                    await Task.Delay(500);
                    Check.Equal("ali|yanlis", string.Join("|", card.Received), "tek deneme: kendiliğinden yeniden denenmez");
                    Check.True(s.LoginPending, "kart bekliyor");
                    bool threw = false;
                    try { await s.SendCommandAsync("version"); } catch (InvalidOperationException) { threw = true; }
                    Check.True(threw, "giriş beklerken komut gönderilmez (kullanıcı adı yerine giderdi)");
                    Check.True(s.TakePending().Contains("Giriş reddedildi (ali)"), "ekranda uyarı");

                    // Kullanıcı şifreyi düzeltip yeniden denedi
                    st.LoginAccounts[0].ProtectedPassword = LoginSecrets.Protect("dogru");
                    s.RetryLogin("ali");
                    await Until(s, () => s.LoginState == LoginStatus.LoggedIn, 8000, "ikinci denemede giriş");
                    Check.Equal(1, card.LoggedIn, "kart kabul etti");
                }
                finally { Done(s, folder); }
            }
        }

        [Test]
        public async Task Giris_HesapYoksaHicbirSeyGonderilmez()
        {
            using (var card = new LoginCard("ali", "x"))
            {
                string folder;
                CardSession s = LoginSession(card, new AppSettings(), out folder);
                try
                {
                    await s.ConnectAsync();
                    await Until(s, () => s.LoginState == LoginStatus.NoAccount, 8000, "hesap yok");
                    await Task.Delay(300);
                    Check.Equal(0, card.Received.Count, "karta bir şey gönderilmedi");
                    Check.True(s.TakePending().Contains("kayıtlı hesap yok"), "ekranda uyarı");
                }
                finally { Done(s, folder); }
            }
        }

        [Test]
        public async Task Giris_IstemeyenKartaDokunulmaz()
        {
            using (var card = new LoginCard("ali", "x") { AskLogin = false })
            {
                string folder;
                CardSession s = LoginSession(card, WithAccounts("ali", "x"), out folder);
                try
                {
                    await s.ConnectAsync();
                    await Task.Delay(300);
                    Check.True(!s.LoginPending, "giriş beklenmiyor");
                    await s.SendCommandAsync("version");
                    await Until(s, () => card.Received.Contains("version"), 3000, "komut gider");
                    Check.Equal("version", string.Join("|", card.Received), "kullanıcı adı / şifre gönderilmedi");
                }
                finally { Done(s, folder); }
            }
        }
    }
}
