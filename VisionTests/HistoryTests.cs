using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vision;

namespace VisionTests
{
    /// <summary>
    /// Kart / port öncelikli komut geçmişi (G61.2): aynı komutun başka kartta yazılmış farklı sonu, bu kartta yazılanın
    /// önüne geçmemeli; Tab adayları ve ↑ / ↓ aynı sırayla (bu kart → ortak geçmiş); kaynak geçmişi kalıcı.
    /// </summary>
    public sealed class HistoryTests
    {
        private static string TempFile()
        {
            return Path.Combine(Path.GetTempPath(), "VisionTests_" + Guid.NewGuid().ToString("N").Substring(0, 8), "KartKomutGecmisi.txt");
        }

        private static void Cleanup(string file)
        {
            try { Directory.Delete(Path.GetDirectoryName(file), true); } catch { }
        }

        /// <summary>A ve B kartları (aynı ortak liste, aynı kaynak deposu) — kullanıcının anlattığı durum.</summary>
        private static void TwoCards(string file, out CommandHistory a, out CommandHistory b, out List<string> shared)
        {
            var store = new KeyedHistoryStore("x.txt", "test") { FilePath = file };
            var list = new List<string>();
            shared = list;
            a = new CommandHistory(list, null, store, () => "10.0.0.1");
            b = new CommandHistory(list, null, store, () => "10.0.0.2");
        }

        [Test]
        public void Oneri_OnceBuKartinKomutu()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                a.Add("ifShow \"gei0\"");
                b.Add("ifShow \"gei1\"");                       // ortak geçmişte en yenisi bu
                Check.Equal("ifShow \"gei0\"", a.Suggest("ifShow"), "A'da A'nın komutu önerilmeli");
                Check.Equal("ifShow \"gei1\"", b.Suggest("ifShow"), "B'de B'nin komutu önerilmeli");
                Check.Equal(2, shared.Count, "ortak geçmişte ikisi de var");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void Oneri_BuKartdaYoksaOrtakGecmis()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                b.Add("devs");
                Check.Equal("devs", a.Suggest("de"), "A'da yazılmamış komut ortak geçmişten önerilir");
                var global = new CommandHistory(shared, null);   // genel komut çubuğu: yalnız ortak geçmiş
                Check.Equal("devs", global.Suggest("d"), "genel komut çubuğu ortak geçmişi kullanır");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void Adaylar_SiraVeTekrarYok()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                a.Add("ping \"10.0.0.5\"");
                a.Add("ping \"10.0.0.6\"");
                b.Add("ping \"10.0.0.7\"");
                b.Add("ping \"10.0.0.5\"");                     // A'da da var: tekrarlanmamalı
                List<string> c = a.Candidates("ping");
                Check.Equal("ping \"10.0.0.6\"|ping \"10.0.0.5\"|ping \"10.0.0.7\"", string.Join("|", c),
                            "önce A'nınkiler (en yeni önce), sonra ortak geçmiştekiler");
                Check.Equal(0, a.Candidates("ping \"10.0.0.6\"").Count, "yazılandan uzun aday yoksa boş");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void YukariAsagi_OnceBuKart()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                a.Add("version");
                b.Add("devs");
                a.Add("ll");
                b.Add("i");
                Check.Equal("ll", a.Previous("taslak"), "↑ 1: A'nın en yenisi");
                Check.Equal("version", a.Previous(null), "↑ 2: A'nın daha eskisi");
                Check.Equal("i", a.Previous(null), "↑ 3: sonra ortak geçmişin en yenisi");
                Check.Equal("devs", a.Previous(null), "↑ 4");
                Check.Null(a.Previous(null), "en eskinin ötesi yok");
                Check.Equal("i", a.Next(), "↓");
                Check.Equal("version", a.Next(), "↓");
                Check.Equal("ll", a.Next(), "↓");
                Check.Equal("taslak", a.Next(), "en yeninin ötesi: taslak");
                Check.True(!a.IsNavigating, "gezinme bitti");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void Silme_HerYerdenSiler()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                a.Add("reboot");
                b.Add("reboot");
                b.Add("devs");
                Check.True(a.Remove("reboot"), "silindi");
                Check.Null(a.Suggest("reb"), "A'da önerilmez");
                Check.Null(b.Suggest("reb"), "B'de de önerilmez");
                Check.Equal(0, a.Search("reboot").Count, "aramada yok");
                b.Clear();
                Check.Equal(0, a.Count, "Tümünü sil: A'da hiçbir şey kalmaz");
                Check.Equal(0, shared.Count, "ortak geçmiş boş");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void Arama_OnceBuKart()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                a.Add("ifShow \"gei0\"");
                b.Add("ifShow \"gei1\"");
                Check.Equal("ifShow \"gei0\"|ifShow \"gei1\"", string.Join("|", a.Search("ifshow")), "Ctrl+R: önce A'nınki");
                Check.Equal(2, a.Count, "toplam komut");
                Check.Equal(1, a.OwnCount, "A'da yazılan");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void Kalicilik_IpIleVeYenidenAcilinca()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                a.Add("ifShow \"gei0\"");
                a.Add("komut\tsekmeli");
                b.Add("ifShow \"gei1\"");
                // Uygulama yeniden açıldı: ortak geçmiş aynı sırayla (KomutGecmisi.txt), kart geçmişi dosyadan
                var store2 = new KeyedHistoryStore("x.txt", "test") { FilePath = file };
                var a2 = new CommandHistory(new List<string>(shared), null, store2, () => " 10.0.0.1 ");
                Check.Equal("ifShow \"gei0\"", a2.Suggest("ifS"), "yeniden açılınca da A'nın komutu önce (IP boşlukla da tanınır)");
                Check.Equal("komut\tsekmeli", a2.OwnItems.Last(), "sekme içeren komut korunur");
                Check.Equal(2, store2.Items("10.0.0.1").Count, "A'nın iki komutu");
                Check.Equal(1, store2.Items("10.0.0.2").Count, "B'nin bir komutu");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void Depo_SinirlarVeBozukSatirlar()
        {
            string file = TempFile();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, "bozuk satir\r\n\tanahtarsiz\r\nCOM3\t\r\nCOM3\tdevs\r\nCOM3\tll\r\nCOM3\tdevs\r\n");
                var store = new KeyedHistoryStore("x.txt", "test") { FilePath = file };
                Check.Equal("ll|devs", string.Join("|", store.Items("com3")), "bozuk satırlar atlanır, tekrar edenin en yenisi kalır, anahtar büyük/küçük harf duyarsız");

                for (int i = 0; i < KeyedHistoryStore.MaxPerKey + 10; i++) store.Add("COM3", "k" + i);
                Check.Equal(KeyedHistoryStore.MaxPerKey, store.Items("COM3").Count, "kaynak başına sınır");
                Check.Equal("k" + (KeyedHistoryStore.MaxPerKey + 9), store.Items("COM3").Last(), "en yeni kalır");

                for (int i = 0; i < KeyedHistoryStore.MaxKeys + 3; i++) store.Add("10.0.1." + i, "version");
                Check.Equal(0, store.Items("COM3").Count, "en uzun süredir kullanılmayan kaynak silinir");
                var reopened = new KeyedHistoryStore("x.txt", "test") { FilePath = file };
                Check.Equal(1, reopened.Items("10.0.1." + (KeyedHistoryStore.MaxKeys + 2)).Count, "yeniden açılınca son kaynak var");
                Check.Equal(0, reopened.Items("10.0.1.0").Count, "sınır dışında kalan kaynak yok");
            }
            finally { Cleanup(file); }
        }

        // ---------- Komut Kütüphanesi'nden tamamlama (G61.3) ----------

        private static List<LibraryCompletion> Lib()
        {
            return LibraryCompletions.Build(new[]
            {
                new CommandDoc { Name = "moduleShow", Description = "Yüklü modülleri gösterir: ad, kimlik. Ayrıntı.", Usage = "moduleShow\nmoduleShow \"app.out\"   // yalnız bu modül" },
                new CommandDoc { Name = "devs", Description = "Cihazları listeler.", Usage = "" },
                new CommandDoc { Name = "copy", Description = "Kopyalar.", Usage = "moduleShow\n\n  copy \"a\", \"b\"" },
            });
        }

        [Test]
        public void Kutuphane_SatirlarAciklamalarVeTekrar()
        {
            List<LibraryCompletion> l = Lib();
            Check.Equal("copy \"a\", \"b\"|devs|moduleShow|moduleShow \"app.out\"", string.Join("|", l.Select(x => x.Text)),
                        "yazılış satırları, açıklama kısmı atılmış, tekrarsız, alfabetik; yazılışı olmayanın adı");
            Check.Equal("yalnız bu modül", l.First(x => x.Text == "moduleShow \"app.out\"").Hint, "satırın açıklaması");
            Check.Equal("Yüklü modülleri gösterir: ad, kimlik", l.First(x => x.Text == "moduleShow").Hint, "komutun ilk cümlesi (ilk geçtiği komuttan)");
            Check.Equal("Cihazları listeler", l.First(x => x.Text == "devs").Hint, "yazılışsız komut");
            string longHint = LibraryCompletions.ShortHint(new string('a', 80));
            Check.Equal(LibraryCompletions.MaxHintLength, longHint.Length, "uzun açıklama kısaltılır");
            Check.True(longHint.EndsWith("…"), "… ile");
        }

        [Test]
        public void Kutuphane_GecmistenSonraGelir()
        {
            string file = TempFile();
            try
            {
                CommandHistory a, b; List<string> shared;
                TwoCards(file, out a, out b, out shared);
                a.Library = Lib;
                b.Library = Lib;
                Check.Equal("moduleShow", a.Suggest("mod"), "geçmiş boşken kütüphaneden önerilir");
                Check.Equal("Yüklü modülleri gösterir: ad, kimlik", a.LibraryHint("moduleShow"), "kütüphane önerisinin açıklaması");
                b.Add("moduleShow 0x1234");
                a.Add("moduleShow \"app.out\"");
                Check.Equal("moduleShow \"app.out\"|moduleShow 0x1234|moduleShow", string.Join("|", a.Candidates("mod")),
                            "önce bu kart, sonra ortak geçmiş, en sonda kütüphane; tekrar yok");
                Check.Null(a.LibraryHint("moduleShow \"app.out\""), "geçmişteki komut kütüphane diye işaretlenmez");
                Check.True(!a.Search("").Contains("moduleShow"), "geçmiş penceresinde kütüphane yok");
                Check.Equal("moduleShow \"app.out\"", a.Previous(""), "↑ kütüphaneyi kullanmaz");
                Check.Equal("moduleShow 0x1234", a.Previous(""), "↑");
                Check.Null(a.Previous(""), "↑ kütüphaneye geçmez");
            }
            finally { Cleanup(file); }
        }

        [Test]
        public void Kutuphane_GomuluListe()
        {
            IList<LibraryCompletion> all = LibraryCompletions.All();
            Check.True(all.Count > 100, "gömülü kütüphaneden aday: " + all.Count);
            Check.True(all.Any(x => x.Text == "devs"), "devs var");
            Check.True(all.Any(x => x.Text == "moduleShow \"app.out\""), "örnek yazılış satırı var");
            Check.True(!all.Any(x => x.Text.Contains(" //") || x.Text.Length == 0), "açıklama kısmı ve boş satır yok");
        }

        [Test]
        public void TabDongusu_IleriGeriVeBasaSarma()
        {
            var c = new CompletionCycle();
            Check.True(!c.Active, "başta pasif");
            c.Start("ifShow", new[] { "a", "b", "c" }, true);
            Check.Equal("a", c.Current, "Tab: ilk aday");
            c.Step(true); Check.Equal("b", c.Current, "Tab: ikinci");
            c.Step(true); c.Step(true); Check.Equal("a", c.Current, "sonda başa sarar");
            c.Step(false); Check.Equal("c", c.Current, "Shift+Tab: başta sona sarar");
            Check.Equal("ifShow", c.Prefix, "yazılan metin saklanır (Esc ile dönülür)");
            c.Start("x", new[] { "a", "b" }, false);
            Check.Equal("b", c.Current, "Shift+Tab ile başlarsa son aday");
            c.Stop();
            Check.True(!c.Active && c.Current == null, "durunca pasif");
        }
    }
}
