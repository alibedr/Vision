using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Boot ayarı karta uygulandıktan sonra sorulan "Kartı yeniden başlat" penceresi (G62.8): kullanıcı reboot atmadan
    /// devam edebilir ya da reboot / reboot 2 seçer. Komut kartın ana bağlantısından (terminalde görünür) gönderilir.
    /// Boot ayarları penceresinde (tek ve çok kartlı) ve Boot ayarı kayıtları penceresinde kullanılır.
    /// </summary>
    internal static class RebootOffer
    {
        /// <summary>
        /// Sorar; seçilirse komutu gönderir ve gönderilen komutu döndürür ("reboot" / "reboot 2"), reboot istenmezse null.
        /// Gönderilemezse hata fırlatır.
        /// </summary>
        public static async Task<string> AskAsync(IWin32Window owner, CardSession s, string done, string source)
        {
            if (s == null || s.State != CardState.Connected) return null;
            string usual = RebootCommands.CommandFor(s.Card.RebootOption);
            int c = ChoiceDialog.Ask(owner, "Kartı yeniden başlat",
                done + " Kart şimdi yeniden başlatılsın mı?",
                s.Card.DisplayName + "\n\nYeni boot ayarları genellikle kart yeniden başlayınca geçerli olur. Kart yeniden başlarken " +
                "bağlantı kopar; kart açılınca Vision kendiliğinden yeniden bağlanır.\n\nBu kartın reboot düğmesindeki seçim: \"" + usual + "\".",
                new[] { "Reboot atma", "reboot", "reboot 2" }, 0, new[] { 1, 2 });
            if (c != 1 && c != 2) return null;
            string cmd = c == 1 ? "reboot" : "reboot 2";
            if (s.State != CardState.Connected) throw new InvalidOperationException("kart bağlı değil");
            s.LogEvent(CardEventLog.Reboot, "\"" + cmd + "\" gönderildi (" + source + ").");
            await s.SendCommandAsync(cmd, source);
            return cmd;
        }
    }
}
