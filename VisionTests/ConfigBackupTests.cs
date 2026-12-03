using System;
using System.Collections.Generic;
using System.IO;
using Vision;

namespace VisionTests
{
    /// <summary>config.xml yedekleme ve kurtarma (G62.3): günlük yedek, bir önceki kayıt, okunamayan dosyada yedekten geri yükleme.</summary>
    public sealed class ConfigBackupTests
    {
        private static string NewDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "VisionCfg_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d);
            return d;
        }

        private static AppConfig WithCard(string ip, string recordName)
        {
            var cfg = new AppConfig { Groups = new List<CardGroup>() };
            var g = new CardGroup { Name = "G", Port = 23 };
            var c = new CardConfig { Ip = ip, BootRecords = new List<BootRecord>() };
            if (recordName != null) c.BootRecords.Add(new BootRecord { Name = recordName, Command = "bspBootChange", Created = new DateTime(2026, 12, 1) });
            g.Cards.Add(c);
            cfg.Groups.Add(g);
            return cfg;
        }

        [Test]
        public void Kaydet_OncekiKopyaKalir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                ConfigStore.Save(WithCard("10.0.0.1", "ilk"), path);
                ConfigStore.Save(WithCard("10.0.0.2", null), path);
                Check.True(File.Exists(path + ConfigStore.PreviousSuffix), "config.xml.onceki oluştu");
                AppConfig prev = ConfigStore.Load(path + ConfigStore.PreviousSuffix);
                Check.Equal("10.0.0.1", prev.Groups[0].Cards[0].Ip, "önceki kayıtta eski içerik");
                Check.Equal("ilk", prev.Groups[0].Cards[0].BootRecords[0].Name, "boot ayarı kaydı korunur");
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void GunlukYedek_BesGunSaklanir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                ConfigStore.Save(WithCard("10.0.0.1", "kayit"), path);
                for (int i = 0; i < 8; i++) ConfigStore.BackupDaily(path, new DateTime(2026, 12, 1).AddDays(i));
                ConfigStore.BackupDaily(path, new DateTime(2026, 12, 8));   // aynı gün ikinci kez: yeni yedek yok
                List<string> b = ConfigStore.DailyBackups(path);
                Check.Equal(ConfigStore.DailyBackupCount, b.Count, "en fazla 5 yedek");
                Check.True(b[0].EndsWith("2026-12-08"), "en yenisi önce: " + Path.GetFileName(b[0]));
                Check.True(b[4].EndsWith("2026-12-04"), "en eskileri silindi: " + Path.GetFileName(b[4]));
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void Bozuk_YedektenGeriYuklenir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                ConfigStore.Save(WithCard("10.0.0.7", "saklı"), path);
                ConfigStore.BackupDaily(path, new DateTime(2026, 12, 3));
                File.Delete(path + ConfigStore.PreviousSuffix);
                File.WriteAllText(path, "<TelnetCards><bozuk");
                string from;
                bool failed;
                AppConfig cfg = ConfigStore.LoadSafe(path, out from, out failed);
                Check.True(failed, "config.xml okunamadı");
                Check.True(File.Exists(path + ".bozuk"), "bozuk dosya saklandı");
                Check.NotNull(from, "yedekten geri yüklendi");
                Check.Equal("saklı", cfg.Groups[0].Cards[0].BootRecords[0].Name, "boot ayarı kayıtları geri geldi");
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void Yok_OncekidenGeriYuklenirYeniKurulumdaGelmez()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                string from;
                bool failed;
                AppConfig fresh = ConfigStore.LoadSafe(path, out from, out failed);
                Check.True(from == null && !failed && fresh.Groups.Count == 0, "yeni kurulum: boş, kurtarma yok");

                ConfigStore.Save(WithCard("10.0.0.3", "a"), path);
                ConfigStore.Save(WithCard("10.0.0.3", "b"), path);   // .onceki = "a"
                File.Delete(path);                                     // dosya kayboldu
                AppConfig cfg = ConfigStore.LoadSafe(path, out from, out failed);
                Check.True(from != null && from.EndsWith(ConfigStore.PreviousSuffix), "önceki kayıttan: " + from);
                Check.Equal("a", cfg.Groups[0].Cards[0].BootRecords[0].Name, "kayıt geri geldi");
            }
            finally { Directory.Delete(d, true); }
        }
    }
}
