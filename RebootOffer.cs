using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Boot ayarı karta uygulandıktan sonra sorulan "Kartı yeniden başlat" penceresi (G62.8). Kart penceresindeki reboot
    /// onayıyla aynı seçenekler: Şimdi değil / Yeniden başlat / Temizleyip yeniden başlat. Yeniden başlatılacaksa ikinci pencere
    /// hangi komutun (reboot ya da reboot 2) gönderileceğini sorar (öntanımlı: kartın reboot düğmesindeki seçim). Komut kartın ana bağlantısından
    /// (terminalde görünür) gönderilir. Boot ayarları penceresinde (tek ve çok kartlı) ve Boot ayarı kayıtları penceresinde.
    /// </summary>
    internal static class RebootOffer
    {
        /// <summary>
        /// "Temizleyip yeniden başlat": kartın ekranı temizlensin (Temizle düğmesiyle aynı). Açık kart penceresi dinler.
        /// </summary>
        public static event Action<CardSession> ClearScreenRequested;

        /// <summary>
        /// Sorar; seçilirse komutu gönderir ve gönderilen komutu döndürür ("reboot" / "reboot 2"), yeniden başlatılmazsa null.
        /// Gönderilemezse hata fırlatır.
        /// </summary>
        public static async Task<string> AskAsync(IWin32Window owner, CardSession s, string done, string source)
        {
            if (s == null || s.State != CardState.Connected) return null;
            int choice = ChoiceDialog.Ask(owner, "Kartı yeniden başlat",
                done + " Kart şimdi yeniden başlatılsın mı?",
                s.Card.DisplayName + "\n\nYeni boot ayarları genellikle kart yeniden başlayınca geçerli olur. Kart yeniden başlarken " +
                "bağlantı kopar; kart açılınca Vision kendiliğinden yeniden bağlanır.\n" +
                "\"Temizleyip yeniden başlat\" reboot'u gönderdikten sonra kartın ekranını temizler (Temizle düğmesiyle aynı).",
                new[] { "Şimdi değil", "Yeniden başlat", "Temizleyip yeniden başlat" }, 0, new[] { 1, 2 });
            if (choice != 1 && choice != 2) return null;
            // Ardından hangi komut: reboot ya da reboot 2 (öntanımlı: kartın reboot düğmesindeki seçim)
            int usual = s.Card.RebootOption == RebootOption.Reboot2 ? 2 : 1;
            int which = ChoiceDialog.Ask(owner, "Kartı yeniden başlat",
                "Hangi komut gönderilsin?",
                s.Card.DisplayName + "\n\nBu kartın reboot düğmesindeki seçim: \"" + RebootCommands.CommandFor(s.Card.RebootOption) + "\".",
                new[] { "Vazgeç", "reboot", "reboot 2" }, usual, -1);
            if (which != 1 && which != 2) return null;
            string cmd = which == 2 ? "reboot 2" : "reboot";
            bool clear = choice == 2;
            if (s.State != CardState.Connected) throw new InvalidOperationException("kart bağlı değil");
            s.LogEvent(CardEventLog.Reboot, "\"" + cmd + "\" gönderildi (" + source + (clear ? ", ekran temizlenerek" : "") + ").");
            if (clear) s.ExpectEcho(cmd);   // kartın ekoladığı "reboot" temizlenmiş ekrana düşmesin (G64.2)
            await s.SendCommandAsync(cmd, source);
            // Temizlik reboot gönderildikten SONRA (G64.2): önce temizlenince kartın ekoladığı "reboot" temiz ekranda kalıyordu
            if (clear)
            {
                s.ClearHistory();   // kart penceresi açık değilse de açılınca eski çıktı gelmesin
                Action<CardSession> h = ClearScreenRequested;
                if (h != null) h(s);
            }
            return cmd;
        }
    }
}
