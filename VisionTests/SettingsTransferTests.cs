using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Vision;

namespace VisionTests
{
    /// <summary>Ayarları dışa / içe aktarma (G63.3): dosya, denetim, birleştirme, değiştirme, önceki ayarların yedeği.</summary>
    public sealed class SettingsTransferTests
    {
        private static string NewDir(string tag)
        {
            string d = Path.Combine(Path.GetTempPath(), "VisionAkt_" + tag + "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(d);
            return d;
        }

        private static AppConfig Cfg(string folder, params string[] ips)
        {
            var cfg = new AppConfig { Groups = new List<CardGroup>() };
            var g = new CardGroup { Name = "G", Port = 23 };
            foreach (string ip in ips)
                g.Cards.Add(new CardConfig { Ip = ip, BootRecords = new List<BootRecord> { new BootRecord { Name = "k" + ip, Command = "bspBootChange" } } });
            cfg.Groups.Add(g);
            cfg.Settings.UpdateFolder = folder;
            return cfg;
        }

        private static void Clean(params string[] dirs) { foreach (string d in dirs) try { Directory.Delete(d, true); } catch { } }

        [Test]
        public void DisaAktar_DenetleBirlestir()
        {
            string a = NewDir("a"), b = NewDir("b"), bak = NewDir("yedek"), zip = Path.Combine(NewDir("z"), "ayarlar.zip");
            try
            {
                // A bilgisayarı: 2 kart, ayar, geçmiş
                ConfigStore.Save(Cfg("klasorA", "10.0.0.1", "10.0.0.2"), Path.Combine(a, "config.xml"));
                File.WriteAllText(Path.Combine(a, "KomutGecmisi.txt"), "ll\r\nversion\r\n");
                File.WriteAllText(Path.Combine(a, "config.xml.onceki"), "yedek");   // aktarılmaz
                Check.Equal(4, SettingsTransfer.Export(a, zip), "3 xml + 1 txt");

                SettingsTransfer.PackageInfo info = SettingsTransfer.Inspect(zip);
                Check.Equal(1, info.Groups, "grup");
                Check.Equal(2, info.Cards, "kart");
                Check.Equal(2, info.BootRecords, "kayıt");
                Check.Equal(1, info.HistoryFiles, "geçmiş");
                Check.True(info.HasSettings, "Vision ayarları");
                Check.Equal(AppInfo.Version, info.ExportedVersion, "bilgi dosyası");
                Check.True(!info.Files.Any(f => f.EndsWith(".onceki")), "yedek dosyası aktarılmaz");

                // B bilgisayarı: kendi kartı (10.0.0.2 ortak, 10.0.0.9 yalnız B'de) ve geçmişi
                string bCfg = Path.Combine(b, "config.xml");
                ConfigStore.Save(Cfg("klasorB", "10.0.0.2", "10.0.0.9"), bCfg);
                File.WriteAllText(Path.Combine(b, "KomutGecmisi.txt"), "reboot\r\n");
                SettingsTransfer.Stage(zip, b, SettingsTransfer.Mode.Merge);
                Check.True(SettingsTransfer.HasPending(b), "bekleyen içe aktarma");
                Check.Equal("klasorB", ConfigStore.Load(bCfg).Settings.UpdateFolder, "hazırlıkta ayarlara dokunulmaz");

                string msg = SettingsTransfer.ApplyPending(bCfg, bak);
                Check.True(msg != null && !msg.StartsWith("⚠"), "uygulandı: " + msg);
                Check.True(!SettingsTransfer.HasPending(b), "bekleyen kalmadı");
                AppConfig merged = ConfigStore.Load(bCfg);
                Check.Equal("10.0.0.2,10.0.0.9,10.0.0.1", string.Join(",", merged.Groups[0].Cards.Select(c => c.Ip)), "B'nin kartları korundu, A'nınki eklendi");
                Check.Equal(1, merged.Groups[0].Cards[0].BootRecords.Count, "ortak kartta kayıt yinelenmedi");
                Check.Equal("klasorA", merged.Settings.UpdateFolder, "Vision ayarları dosyadan");
                List<string> hist = CommandHistoryStore.Load(Path.Combine(b, "KomutGecmisi.txt"));
                Check.Equal("ll,version,reboot", string.Join(",", hist), "geçmişler birleşti (bu bilgisayarınki en yeni)");
                Check.Equal(1, Directory.GetFiles(bak, "kullanici_ayarlari_ice_aktarmadan_once_*.zip").Length, "önceki ayarlar yedeklendi");
            }
            finally { Clean(a, b, bak, Path.GetDirectoryName(zip)); }
        }

        [Test]
        public void Degistir_HerSeyDosyadaki()
        {
            string a = NewDir("a"), b = NewDir("b"), zip = Path.Combine(NewDir("z"), "ayarlar.zip");
            try
            {
                ConfigStore.Save(Cfg("klasorA", "10.0.0.1"), Path.Combine(a, "config.xml"));
                SettingsTransfer.Export(a, zip);
                string bCfg = Path.Combine(b, "config.xml");
                ConfigStore.Save(Cfg("klasorB", "10.0.0.9"), bCfg);
                File.WriteAllText(Path.Combine(b, "KomutGecmisi.txt"), "reboot\r\n");
                SettingsTransfer.Stage(zip, b, SettingsTransfer.Mode.Replace);
                SettingsTransfer.ApplyPending(bCfg, b);
                AppConfig cfg = ConfigStore.Load(bCfg);
                Check.Equal("10.0.0.1", string.Join(",", cfg.Groups.SelectMany(g => g.Cards).Select(c => c.Ip)), "yalnız dosyadaki kart");
                Check.Equal("klasorA", cfg.Settings.UpdateFolder, "ayarlar dosyadan");
                Check.True(!File.Exists(Path.Combine(b, "KomutGecmisi.txt")), "dosyada olmayan geçmiş de kalktı");
                Check.Equal(1, Directory.GetFiles(b, "kullanici_ayarlari_ice_aktarmadan_once_*.zip").Length, "önceki ayarlar yedeklendi");
            }
            finally { Clean(a, b, Path.GetDirectoryName(zip)); }
        }

        [Test]
        public void UygunOlmayanDosyaReddedilir()
        {
            string d = NewDir("x");
            try
            {
                string notZip = Path.Combine(d, "metin.zip");
                File.WriteAllText(notZip, "zip değil");
                Check.Throws<InvalidDataException>(() => SettingsTransfer.Inspect(notZip), "zip değil");

                string foreign = Path.Combine(d, "yabanci.zip");
                using (var z = ZipFile.Open(foreign, ZipArchiveMode.Create)) z.CreateEntry("resim.png");
                Check.Throws<InvalidDataException>(() => SettingsTransfer.Inspect(foreign), "beklenmeyen dosya");

                string noSettings = Path.Combine(d, "ayarsiz.zip");
                using (var z = ZipFile.Open(noSettings, ZipArchiveMode.Create))
                using (var w = new StreamWriter(z.CreateEntry("KomutGecmisi.txt").Open())) w.Write("ll");
                Check.Throws<InvalidDataException>(() => SettingsTransfer.Inspect(noSettings), "ayar dosyası yok");

                string broken = Path.Combine(d, "bozuk.zip");
                using (var z = ZipFile.Open(broken, ZipArchiveMode.Create))
                using (var w = new StreamWriter(z.CreateEntry("kartlar.xml").Open())) w.Write("<Kartlar><bozuk");
                Check.Throws<InvalidDataException>(() => SettingsTransfer.Inspect(broken), "bozuk xml");
            }
            finally { Clean(d); }
        }
    }
}
