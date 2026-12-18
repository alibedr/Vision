using System;
using System.Collections.Generic;
using System.IO;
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
    }
}
