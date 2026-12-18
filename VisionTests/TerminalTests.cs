using System;
using System.Reflection;
using Vision;

namespace VisionTests
{
    /// <summary>
    /// 1.14 terminal kolaylıkları: Ctrl+Backspace / Ctrl+Delete kelime silme kuralı (G64.5), fareyle seçim sürerken
    /// bekletilen satırların göstergede sayılması (G64.3).
    /// </summary>
    public sealed class TerminalTests
    {
        private static string DeleteLeft(string text, int caret)
        {
            int start, length;
            WordEdit.Range(text, caret, 0, true, false, out start, out length);
            return text.Remove(start, length);
        }

        private static string DeleteRight(string text, int caret)
        {
            int start, length;
            WordEdit.Range(text, caret, 0, false, false, out start, out length);
            return text.Remove(start, length);
        }

        [Test]
        public void KelimeSil_YolParcaParcaSilinir()
        {
            string t = "cd /ata0a/loglar/2026";
            t = DeleteLeft(t, t.Length); Check.Equal("cd /ata0a/loglar/", t, "önce son kelime");
            t = DeleteLeft(t, t.Length); Check.Equal("cd /ata0a/", t, "işaret ve önceki kelime birlikte");
            t = DeleteLeft(t, t.Length); Check.Equal("cd /", t, "sonraki parça");
            t = DeleteLeft(t, t.Length); Check.Equal("cd ", t, "baştaki işaret");
            t = DeleteLeft(t, t.Length); Check.Equal("", t, "boşluk ve komut");
            Check.Equal("", DeleteLeft("", 0), "boş metin");
        }

        [Test]
        public void KelimeSil_ImlecOrtadaVeTirnakNokta()
        {
            Check.Equal("ll \"/ata0a/x.", DeleteLeft("ll \"/ata0a/x.txt\"", 17), "kapanan tırnak ve uzantı birlikte");
            Check.Equal("ll \"/ata0a/x.\"", DeleteLeft("ll \"/ata0a/x.txt\"", 16), "imleç tırnaktan önce: yalnız uzantı");
            Check.Equal("version", DeleteLeft("bspBootChange version", 14), "imleç ortada: soldaki kelime ve boşluk");
            Check.Equal("x = ", DeleteLeft("x = 0x1f", 8), "0x1f tek kelime");
            Check.Equal("eski ", DeleteLeft("eski dosya_adi", 14), "alt çizgi kelimeye dahil");
        }

        [Test]
        public void KelimeSil_SagaDogru()
        {
            string t = "cd /ata0a/loglar";
            t = DeleteRight(t, 0); Check.Equal("/ata0a/loglar", t, "kelime ve ardındaki boşluk");
            t = DeleteRight(t, 0); Check.Equal("ata0a/loglar", t, "işaret");
            t = DeleteRight(t, 0); Check.Equal("/loglar", t, "kelime");
            Check.Equal("abc", DeleteRight("abc", 3), "sonda: değişmez");
        }

        [Test]
        public void KelimeSil_SecimVeParola()
        {
            int start, length;
            WordEdit.Range("cd /ata0a", 3, 3, true, false, out start, out length);
            Check.Equal(3, start, "seçim varsa yalnız seçim");
            Check.Equal(3, length, "seçim uzunluğu");
            WordEdit.Range("gizli parola1", 13, 0, true, true, out start, out length);
            Check.Equal(0, start, "parola kutusunda kelime sınırı belli edilmez: hepsi");
            Check.Equal(13, length, "parola: imlecin solundaki her şey");
            WordEdit.Range("gizli", 2, 0, false, true, out start, out length);
            Check.Equal(2, start, "parola sağa: imleçten");
            Check.Equal(3, length, "parola sağa: sona kadar");
        }

        [Test]
        public void TemizleyipReboot_EkoSatiriCikarilir()
        {
            // G64.2 (1.14.1): kartın ekoladığı "reboot" satırı bir kez çıkarılır; arada gelen loglar ve sonraki çıktı kalır
            bool removed;
            Check.Equal("LOG 1\nkapanıyor\n", CardSession.RemoveEchoLine("reboot\nLOG 1\nkapanıyor\n", "reboot\n", out removed), "baştaki eko");
            Check.True(removed, "çıkarıldı");
            Check.Equal("LOG 1\nLOG 2\n", CardSession.RemoveEchoLine("LOG 1\nreboot\nLOG 2\n", "reboot\n", out removed), "loglar arasındaki eko");
            Check.Equal("x reboot\n", CardSession.RemoveEchoLine("x reboot\n", "reboot\n", out removed), "satır ortasındaki metne dokunulmaz");
            Check.True(!removed, "çıkarılmadı");
            Check.Equal("reboot 2\n", CardSession.RemoveEchoLine("reboot 2\n", "reboot\n", out removed), "başka komut");
            Check.Equal("reboot\n", CardSession.RemoveEchoLine("reboot\nreboot\n", "reboot\n", out removed), "yalnız bir kez");
        }

        [Test]
        public void YeniSatirGostergesi_BekletilenSatirlarSayilir()
        {
            var ind = new NewLinesIndicator();
            Check.True(!ind.Visible, "başta görünmez");
            ind.SetHeld(4);
            Check.True(ind.Visible, "seçim sürerken bekleyen satır varsa görünür");
            Check.True(ind.Text.Contains("(4)"), "bekleyenler sayılır: " + ind.Text);
            ind.OnScroll(true);
            Check.True(ind.Visible, "en alta inmek bekleyenleri sıfırlamaz (henüz ekranda değiller)");
            // Fare bırakıldı: bekleyenler eklenir (kullanıcı yukarıdaydı)
            ind.SetHeld(0);
            ind.BeginAppend();
            ind.EndAppend(4, false);
            Check.True(ind.Text.Contains("(4)"), "eklenince aynı sayı: " + ind.Text);
            ind.SetHeld(2);
            Check.True(ind.Text.Contains("(6)"), "eklenmiş + bekleyen: " + ind.Text);
            ind.SetHeld(0);
            ind.OnScroll(true);
            Check.True(!ind.Visible, "en alta inince kapanır");
        }

        [Test]
        public void Oturum_BekleyenSatirSayisi()
        {
            var group = new CardGroup { Name = "Test", Port = 23 };
            var card = new CardConfig { Ip = "127.0.0.1", Group = group };
            group.Cards.Add(card);
            var settings = new AppSettings();
            settings.LogToFile = false;
            using (var s = new CardSession(card, settings))
            {
                s.AttachView();
                MethodInfo append = typeof(CardSession).GetMethod("Append", BindingFlags.NonPublic | BindingFlags.Instance);
                append.Invoke(s, new object[] { "bir\niki\nüç" });
                Check.Equal(2, s.PendingLineCount, "görünümün almadığı satırlar");
                append.Invoke(s, new object[] { "\ndört\n" });
                Check.Equal(4, s.PendingLineCount, "birikir");
                string taken = s.TakePending();
                Check.True(taken != null && taken.Contains("dört"), "metin kaybolmaz");
                Check.Equal(0, s.PendingLineCount, "alınınca sıfır");
                append.Invoke(s, new object[] { "beş\n" });
                s.ClearHistory();
                Check.Equal(0, s.PendingLineCount, "temizlenince sıfır");
            }
        }
    }
}
