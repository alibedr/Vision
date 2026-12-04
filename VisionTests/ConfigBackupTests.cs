using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vision;

namespace VisionTests
{
    /// <summary>
    /// Ayar dosyaları (G62.3, G62.6): config.xml / kartlar.xml / boot-kayitlari.xml ayrımı, eski config.xml'den taşıma,
    /// yalnız değişen dosyanın yazılması, günlük yedek, bir önceki kayıt, okunamayan dosyada yedekten geri yükleme.
    /// </summary>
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

        /// <summary>1.12 ve öncesinin yazdığı tek dosya: her şey config.xml içinde.</summary>
        private static void WriteLegacy(string path, AppConfig cfg)
        {
            using (var fs = File.Create(path))
                new System.Xml.Serialization.XmlSerializer(typeof(AppConfig)).Serialize(fs, cfg);
        }

        private static string Text(string path) { return File.ReadAllText(path); }

        [Test]
        public void UcDosya_KartlarVeKayitlarAyriYazilir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                AppConfig cfg = WithCard("10.0.0.1", "ilk");
                cfg.Settings.UpdateFolder = @"\\sunucu\Vision";
                ConfigStore.Save(cfg, path);
                Check.True(!Text(path).Contains("10.0.0.1"), "config.xml'de kart yok");
                Check.True(Text(path).Contains("GuncellemeKlasoru"), "config.xml'de ayarlar var");
                Check.True(Text(ConfigStore.CardsPath(path)).Contains("10.0.0.1"), "kartlar.xml'de kart var");
                Check.True(!Text(ConfigStore.CardsPath(path)).Contains("ilk"), "kartlar.xml'de boot kaydı yok");
                Check.True(Text(ConfigStore.BootRecordsPath(path)).Contains("ilk"), "boot-kayitlari.xml'de kayıt var");

                AppConfig back = ConfigStore.Load(path);
                Check.Equal("10.0.0.1", back.Groups[0].Cards[0].Ip, "kart geri okundu");
                Check.Equal("ilk", back.Groups[0].Cards[0].BootRecords[0].Name, "kayıt karta bağlandı");
                Check.Equal(@"\\sunucu\Vision", back.Settings.UpdateFolder, "ayar geri okundu");
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void YalnizDegisenDosyaYazilir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                AppConfig cfg = WithCard("10.0.0.1", "kayit");
                ConfigStore.Save(cfg, path);
                string boot = ConfigStore.BootRecordsPath(path);
                Check.True(!File.Exists(boot + ConfigStore.PreviousSuffix), "ilk yazma: önceki yok");
                cfg.Settings.UpdateFolder = "x";               // yalnız ayar değişti
                cfg.Groups[0].Cards[0].Name = "Ad";            // ve kartın adı
                ConfigStore.Save(cfg, path);
                Check.True(!File.Exists(boot + ConfigStore.PreviousSuffix), "boot kayıtları dosyası yeniden yazılmadı");
                Check.True(File.Exists(path + ConfigStore.PreviousSuffix), "config.xml yazıldı");
                Check.True(File.Exists(ConfigStore.CardsPath(path) + ConfigStore.PreviousSuffix), "kartlar.xml yazıldı");
                cfg.Groups[0].Cards[0].BootRecords.Add(new BootRecord { Name = "ikinci", Command = "bspBootChange" });
                ConfigStore.Save(cfg, path);
                Check.True(File.Exists(boot + ConfigStore.PreviousSuffix), "kayıt eklenince yazıldı");
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void EskiConfig_TasinirVeConfigtenSilinir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                AppConfig old = WithCard("10.0.0.9", "eski kayıt");
                old.Settings.UpdateFolder = "klasor";
                WriteLegacy(path, old);

                AppConfig cfg = ConfigStore.Load(path);
                Check.Equal("10.0.0.9", cfg.Groups[0].Cards[0].Ip, "kart geldi");
                Check.Equal("eski kayıt", cfg.Groups[0].Cards[0].BootRecords[0].Name, "boot kaydı geldi");
                Check.True(File.Exists(path + ConfigStore.BeforeSplitSuffix), "eski config.xml saklandı");
                Check.True(Text(path + ConfigStore.BeforeSplitSuffix).Contains("10.0.0.9"), "saklanan kopyada kart var");
                Check.True(!Text(path).Contains("10.0.0.9") && !Text(path).Contains("eski kayıt"), "config.xml'den silindi");
                Check.True(Text(path).Contains("klasor"), "ayarlar config.xml'de kaldı");
                Check.True(Text(ConfigStore.CardsPath(path)).Contains("10.0.0.9"), "kartlar.xml'e yazıldı");
                Check.True(Text(ConfigStore.BootRecordsPath(path)).Contains("eski kayıt"), "boot-kayitlari.xml'e yazıldı");

                // İkinci açılış: taşınacak bir şey yok, aynı sonuç
                File.Delete(path + ConfigStore.BeforeSplitSuffix);
                AppConfig again = ConfigStore.Load(path);
                Check.True(!File.Exists(path + ConfigStore.BeforeSplitSuffix), "taşıma yeniden yapılmadı");
                Check.Equal(1, again.Groups.Count, "grup yinelenmedi");
                Check.Equal(1, again.Groups[0].Cards.Count, "kart yinelenmedi");
                Check.Equal(1, again.Groups[0].Cards[0].BootRecords.Count, "kayıt yinelenmedi");
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void EskiSurumunEkledigiKartlarBirlestirilir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                ConfigStore.Save(WithCard("10.0.0.1", "a"), path);
                // Eski bir sürüm açıldı ve config.xml'e kart ekledi (aynı grup + yeni kart, aynı kart + yeni kayıt)
                AppConfig old = WithCard("10.0.0.2", "b");
                old.Groups[0].Cards.Add(new CardConfig { Ip = "10.0.0.1", BootRecords = new List<BootRecord> { new BootRecord { Name = "c", Command = "bspBootChange" } } });
                WriteLegacy(path, old);
                AppConfig cfg = ConfigStore.Load(path);
                Check.Equal(1, cfg.Groups.Count, "aynı grup");
                Check.Equal("10.0.0.1,10.0.0.2", string.Join(",", cfg.Groups[0].Cards.Select(c => c.Ip)), "kartlar birleşti");
                Check.Equal("a,c", string.Join(",", cfg.Groups[0].Cards[0].BootRecords.Select(r => r.Name)), "kayıtlar birleşti");
                Check.True(!Text(path).Contains("10.0.0.2"), "config.xml yine temizlendi");
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void TekYedek_OncekiHalYazildikcaGuncellenir()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                AppConfig cfg = WithCard("10.0.0.1", "bir");
                ConfigStore.Save(cfg, path);
                cfg.Groups[0].Cards[0].BootRecords.Add(new BootRecord { Name = "iki", Command = "bspBootChange" });
                ConfigStore.Save(cfg, path);
                cfg.Groups[0].Cards[0].BootRecords.Add(new BootRecord { Name = "uc", Command = "bspBootChange" });
                ConfigStore.Save(cfg, path);
                string boot = ConfigStore.BootRecordsPath(path);
                string prev = Text(boot + ConfigStore.PreviousSuffix);
                Check.True(prev.Contains("iki") && !prev.Contains("uc"), "yedek bir önceki hal");
                Check.Equal(4, Directory.GetFiles(d).Length, "üç dosya + bir yedek (kartlar ve config değişmedi): " +
                            string.Join(", ", Directory.GetFiles(d).Select(Path.GetFileName)));

                // 1.12'nin ilk derlemelerinden kalan günlük yedekler silinir
                File.WriteAllText(path + ".yedek-2026-12-03", "x");
                File.WriteAllText(boot + ".yedek-2026-12-03", "x");
                ConfigStore.RemoveOldDailyBackups(path);
                Check.True(!Directory.GetFiles(d, "*.yedek-*").Any(), "günlük yedekler silindi");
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
                AppConfig first = WithCard("10.0.0.7", "saklı");
                ConfigStore.Save(first, path);
                first.Groups[0].Cards[0].BootRecords.Add(new BootRecord { Name = "yeni", Command = "bspBootChange" });
                ConfigStore.Save(first, path);   // boot-kayitlari.xml.onceki = yalnız "saklı"
                string boot = ConfigStore.BootRecordsPath(path);
                File.WriteAllText(boot, "<BootKayitlari><bozuk");
                string from;
                bool failed;
                AppConfig cfg = ConfigStore.LoadSafe(path, out from, out failed);
                Check.True(!failed, "yedek bulundu");
                Check.True(File.Exists(boot + ".bozuk"), "bozuk dosya saklandı");
                Check.NotNull(from, "yedekten geri yüklendi");
                Check.True(from.Contains(ConfigStore.BootRecordsFileName), "hangi dosya: " + from);
                Check.Equal("10.0.0.7", cfg.Groups[0].Cards[0].Ip, "kart yerinde (ayrı dosya)");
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

                ConfigStore.Save(WithCard("10.0.0.3", null), path);
                ConfigStore.Save(WithCard("10.0.0.4", null), path);   // kartlar.xml.onceki = 10.0.0.3
                File.Delete(ConfigStore.CardsPath(path));             // dosya kayboldu
                AppConfig cfg = ConfigStore.LoadSafe(path, out from, out failed);
                Check.True(from != null && from.EndsWith(ConfigStore.PreviousSuffix), "önceki kayıttan: " + from);
                Check.Equal("10.0.0.3", cfg.Groups[0].Cards[0].Ip, "kart geri geldi");
            }
            finally { Directory.Delete(d, true); }
        }

        [Test]
        public void KartiBulunamayanKayitSilinmez()
        {
            string d = NewDir();
            try
            {
                string path = Path.Combine(d, "config.xml");
                ConfigStore.Save(WithCard("10.0.0.5", "korunacak"), path);
                File.Delete(ConfigStore.CardsPath(path));   // kartlar.xml kayboldu, yedeği yok
                AppConfig cfg = ConfigStore.Load(path);
                Check.Equal(0, cfg.Groups.Count, "kart yok");
                ConfigStore.Save(cfg, path);                 // boş liste kaydedildi
                Check.True(Text(ConfigStore.BootRecordsPath(path)).Contains("korunacak"), "kayıt dosyada kaldı");
                cfg.Groups.AddRange(WithCard("10.0.0.5", null).Groups);   // kart yeniden eklendi (aynı oturum)
                ConfigStore.Save(cfg, path);
                AppConfig back = ConfigStore.Load(path);
                Check.True(back.Groups[0].Cards[0].BootRecords != null && back.Groups[0].Cards[0].BootRecords.Count == 1,
                           "kart geri gelince kaydı da bağlandı");
            }
            finally { Directory.Delete(d, true); }
        }
    }
}
