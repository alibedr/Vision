using System;
using System.Collections.Generic;
using System.IO;
using Vision;

namespace VisionTests
{
    /// <summary>Otomatik güncelleme (G61.8): sürüm klasörü seçimi, dosya kopyalama / yerleştirme, geri alma, temizlik.</summary>
    public sealed class UpdateTests
    {
        private static string NewTemp()
        {
            string d = Path.Combine(Path.GetTempPath(), "VisionUpd_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Write(string root, string rel, string text)
        {
            string p = Path.Combine(root, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
        }

        private static string Read(string root, string rel) { return File.ReadAllText(Path.Combine(root, rel)); }

        private static void Clean(string d) { try { Directory.Delete(d, true); } catch { } }

        [Test]
        public void SurumKlasoru_EnYuksekYeniSecilir()
        {
            string root = NewTemp();
            try
            {
                var versions = new Dictionary<string, string>
                {
                    { "v1.10", "1.10.0.0" }, { "v1.11", "1.11.0.0" }, { "v1.12", "1.12.0.0" },
                    { "v1.13_hazirlaniyor", "1.13.0.0" }, { "eski", "9.0.0.0" }, { "V1.12.1", "1.12.1.0" },
                };
                foreach (string k in versions.Keys) Directory.CreateDirectory(Path.Combine(root, k));
                Func<string, Version> read = dir => AppUpdater.ParseVersion(versions[Path.GetFileName(dir)]);

                UpdateCandidate c = AppUpdater.FindNewer(root, new Version(1, 11), read);
                Check.NotNull(c, "yeni sürüm bulunmalı");
                Check.Equal("V1.12.1", Path.GetFileName(c.Folder), "en yüksek; _hazirlaniyor ve v ile başlamayan atlanır");
                Check.Equal(new Version(1, 12, 1, 0), c.Version, "sürüm exe'den");
                Check.Null(AppUpdater.FindNewer(root, new Version(1, 12, 1, 0), read), "aynı sürüm: güncelleme yok");
                Check.Null(AppUpdater.FindNewer(root, new Version(2, 0), read), "eski sürüme dönülmez");
                Check.Null(AppUpdater.FindNewer(Path.Combine(root, "yok"), new Version(1, 0), read), "klasör yok");
                versions["V1.12.1"] = null;   // exe yok / okunamadı
                Check.Equal("v1.12", Path.GetFileName(AppUpdater.FindNewer(root, new Version(1, 11), read).Folder), "exe'siz klasör atlanır");
            }
            finally { Clean(root); }
        }

        [Test]
        public void Surum_Okuma()
        {
            Check.Equal(new Version(1, 12, 0, 0), AppUpdater.ParseVersion("1.12.0.0"), "dört parça");
            Check.Equal(new Version(1, 12, 0, 0), AppUpdater.ParseVersion("1.12"), "iki parça");
            Check.Equal(new Version(1, 11, 0, 0), AppUpdater.ParseVersion("1.11, beta"), "ek metin");
            Check.Null(AppUpdater.ParseVersion("abc"), "okunamaz");
            Check.True(AppUpdater.Normalize(new Version(1, 11)) == new Version(1, 11, 0, 0), "1.11 = 1.11.0.0");
        }

        [Test]
        public void Guncelleme_DosyalarDegisirLogsDokunulmaz()
        {
            string app = NewTemp(), src = NewTemp();
            try
            {
                Write(app, "Vision.exe", "eski exe");
                Write(app, @"lib\a.dll", "eski a");
                Write(app, @"logs\hatalar.log", "kayıt");
                Write(app, "kendi.txt", "kullanıcının dosyası");
                Write(src, "Vision.exe", "yeni exe");
                Write(src, @"lib\a.dll", "yeni a");
                Write(src, @"lib\runtimes\x64\b.dll", "yeni b");
                Write(src, @"logs\hatalar.log", "sunucudaki log");
                Write(src, "SurumNotlari.md", "notlar");

                string staging = AppUpdater.Stage(src, app);
                Check.Equal("eski exe", Read(app, "Vision.exe"), "kopyalama aşamasında Vision'ın dosyalarına dokunulmaz");
                AppUpdater.Swap(staging, app);

                Check.Equal("yeni exe", Read(app, "Vision.exe"), "exe yenilendi");
                Check.Equal("yeni a", Read(app, @"lib\a.dll"), "lib yenilendi");
                Check.Equal("yeni b", Read(app, @"lib\runtimes\x64\b.dll"), "yeni alt klasör");
                Check.Equal("notlar", Read(app, "SurumNotlari.md"), "ek dosya");
                Check.Equal("kayıt", Read(app, @"logs\hatalar.log"), "logs'a dokunulmaz");
                Check.Equal("kullanıcının dosyası", Read(app, "kendi.txt"), "yeni sürümde olmayan dosya kalır");
                Check.Equal("eski exe", Read(app, "Vision.exe" + AppUpdater.OldSuffix), "eski exe .eski");
                Check.True(!Directory.Exists(Path.Combine(app, AppUpdater.StagingFolderName)), "geçici klasör silindi");

                Check.Equal(2, AppUpdater.CleanupOld(app), "sonraki açılışta .eski dosyalar silinir");
                Check.True(!File.Exists(Path.Combine(app, "Vision.exe" + AppUpdater.OldSuffix)), ".eski yok");
                Check.Equal("yeni exe", Read(app, "Vision.exe"), "yeni exe yerinde");
            }
            finally { Clean(app); Clean(src); }
        }

        [Test]
        public void Guncelleme_HatadaGeriAlinir()
        {
            string app = NewTemp(), src = NewTemp();
            try
            {
                Write(app, "Vision.exe", "eski exe");
                Write(app, @"lib\a.dll", "eski a");
                Directory.CreateDirectory(Path.Combine(app, @"lib\c.dll"));   // aynı adda klasör: c.dll yerleştirilemez
                Write(src, "Vision.exe", "yeni exe");
                Write(src, @"lib\a.dll", "yeni a");
                Write(src, @"lib\c.dll", "yeni c");

                string staging = AppUpdater.Stage(src, app);
                bool threw = false;
                try { AppUpdater.Swap(staging, app); } catch { threw = true; }
                Check.True(threw, "yerleştirme başarısız olmalı");
                Check.Equal("eski a", Read(app, @"lib\a.dll"), "a.dll eski haline döndü");
                Check.Equal("eski exe", Read(app, "Vision.exe"), "exe'ye dokunulmadı");
                Check.True(!File.Exists(Path.Combine(app, @"lib\a.dll" + AppUpdater.OldSuffix)), ".eski kalmadı");
            }
            finally { Clean(app); Clean(src); }
        }

        [Test]
        public void Guncelleme_ExeYoksaYapilmaz()
        {
            string app = NewTemp(), src = NewTemp();
            try
            {
                Write(app, "Vision.exe", "eski exe");
                Write(src, @"lib\a.dll", "yeni a");
                bool threw = false;
                try { AppUpdater.Stage(src, app); } catch { threw = true; }
                Check.True(threw, "Vision.exe olmayan sürüm klasörü reddedilir");
                Check.True(!Directory.Exists(Path.Combine(app, AppUpdater.StagingFolderName)), "geçici klasör kalmadı");
                Check.Equal("eski exe", Read(app, "Vision.exe"), "dokunulmadı");
            }
            finally { Clean(app); Clean(src); }
        }

        [Test]
        public void Arama_SonucVeNeden()
        {
            AppUpdater.SearchResult off = AppUpdater.SearchAsync("").Result;
            Check.NotNull(off.Problem, "klasör boş: güncelleme kapalı");
            Check.Null(off.Found, "boş klasörde sürüm yok");
            string root = NewTemp();
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "v99.0"));   // exe'siz: atlanır
                AppUpdater.SearchResult r = AppUpdater.SearchAsync(root).Result;
                Check.Null(r.Problem, "klasöre bakıldı");
                Check.Null(r.Found, "yeni sürüm yok");
            }
            finally { Clean(root); }
            Check.Equal("1.13", AppUpdater.Short(new Version(1, 13, 0, 0)), "kısa");
            Check.Equal("1.12.1", AppUpdater.Short(new Version(1, 12, 1, 0)), "yama");
            Check.True(UpdateWatcher.Interval == TimeSpan.FromHours(24), "günde bir kez");
        }

        [Test]
        public void Klasor_EskiVarsayilanYenisineCevrilir()
        {
            Check.Equal(@"\\18.210.6.81\HSEIR\Vision\", AppUpdater.DefaultFolder, "yeni varsayılan");
            Check.Equal(AppUpdater.DefaultFolder, AppUpdater.MigrateFolder(@"\\18.210.6.81\Vision\"), "eski varsayılan");
            Check.Equal(AppUpdater.DefaultFolder, AppUpdater.MigrateFolder(@"\\18.210.6.81\vision"), "harf ve sondaki \\ fark etmez");
            Check.Equal(@"\\baska\klasor", AppUpdater.MigrateFolder(@"\\baska\klasor"), "elle yazılan klasör değişmez");
            Check.Equal("", AppUpdater.MigrateFolder(""), "boş: güncelleme kapalı kalır");
            Check.True(AppUpdater.SameFolder(@"\\18.210.6.81\HSEIR\Vision\", @"\\18.210.6.81\hseir\vision"), "HSEIR = hseir");
        }

        [Test]
        public void Yollar()
        {
            Check.Equal("18.210.6.81", AppUpdater.UncHost(@"\\18.210.6.81\Vision\"), "UNC sunucu");
            Check.Null(AppUpdater.UncHost(@"C:\Vision"), "yerel yol");
            Check.True(AppUpdater.IsUnder(@"C:\paylasim\Vision\v1.11\", @"C:\paylasim\Vision"), "güncelleme klasörünün içinden çalışıyor");
            Check.True(!AppUpdater.IsUnder(@"C:\Araclar\Vision\", @"C:\paylasim\Vision"), "başka yer");
            Check.True(!AppUpdater.IsUnder(@"C:\paylasim\Vision2\", @"C:\paylasim\Vision"), "ad benzerliği yanıltmaz");
        }
    }
}
