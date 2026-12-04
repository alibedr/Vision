using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Boot ayarı karta uygulandıktan sonra sorulan "Kartı yeniden başlat" penceresi (G62.8). Kart penceresindeki reboot
    /// onayıyla aynı seçenekler: Şimdi değil / Yeniden başlat / Temizleyip yeniden başlat; ayrıca hangi komutun (reboot ya da
    /// reboot 2) gönderileceği seçilir (öntanımlı: kartın reboot düğmesindeki seçim). Komut kartın ana bağlantısından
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
            int choice, option;
            using (var d = new ChoiceDialog("Kartı yeniden başlat",
                done + " Kart şimdi yeniden başlatılsın mı?",
                s.Card.DisplayName + "\n\nYeni boot ayarları genellikle kart yeniden başlayınca geçerli olur. Kart yeniden başlarken " +
                "bağlantı kopar; kart açılınca Vision kendiliğinden yeniden bağlanır.\n" +
                "\"Temizleyip yeniden başlat\" önce kartın ekranını temizler (Temizle düğmesiyle aynı).",
                new[] { "Şimdi değil", "Yeniden başlat", "Temizleyip yeniden başlat" }, 0, new[] { 1, 2 },
                "Komut:", new[] { "reboot", "reboot 2" }, s.Card.RebootOption == RebootOption.Reboot2 ? 1 : 0))
            {
                choice = d.ShowDialog(owner) == DialogResult.OK ? d.Choice : -1;
                option = d.OptionIndex;
            }
            if (choice != 1 && choice != 2) return null;
            string cmd = option == 1 ? "reboot 2" : "reboot";
            bool clear = choice == 2;
            if (s.State != CardState.Connected) throw new InvalidOperationException("kart bağlı değil");
            if (clear)
            {
                s.ClearHistory();   // kart penceresi açık değilse de açılınca eski çıktı gelmesin
                Action<CardSession> h = ClearScreenRequested;
                if (h != null) h(s);
            }
            s.LogEvent(CardEventLog.Reboot, "\"" + cmd + "\" gönderildi (" + source + (clear ? ", ekran temizlenerek" : "") + ").");
            await s.SendCommandAsync(cmd, source);
            return cmd;
        }
    }
}
