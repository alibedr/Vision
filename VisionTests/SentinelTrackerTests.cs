using System;
using Vision;

namespace VisionTests
{
    /// <summary>Sentinel durumu: arka planda açık tutulan sayfanın yüklenmesi başlatmayı tamamlar (G28.8).</summary>
    public sealed class SentinelTrackerTests
    {
        [Test]
        public void KartKopunca_SayfaSonHaliyleKalir()
        {
            // G64.8: beklenmeyen kopma, reboot, yeniden bağlanma, otomatik bağlanma kapalıyken kopma: sayfa donar
            foreach (CardState st in new[] { CardState.Recovering, CardState.Rebooting, CardState.Error, CardState.Connecting })
                Check.Equal(SentinelSlotAction.Freeze, SentinelFreeze.Decide(false, true, true, st, SentinelStatus.Stopped), "donar: " + st);
            Check.Equal(SentinelSlotAction.Close, SentinelFreeze.Decide(false, false, true, CardState.Recovering, SentinelStatus.Stopped),
                        "hiç yüklenmemiş sayfanın son görüntüsü yok: kapanır");
            Check.Equal(SentinelSlotAction.Close, SentinelFreeze.Decide(false, true, true, CardState.Disconnected, SentinelStatus.Stopped),
                        "bağlantıyı kullanıcı kesti: kapanır");
            Check.Equal(SentinelSlotAction.Close, SentinelFreeze.Decide(false, true, true, CardState.Connected, SentinelStatus.Stopped),
                        "kart bağlıyken Sentinel durdu (kullanıcı durdurdu): bugünkü gibi kapanır");
            Check.Equal(SentinelSlotAction.Close, SentinelFreeze.Decide(false, true, true, CardState.Connected, SentinelStatus.Stopping),
                        "durduruluyor: kapanır");
            Check.Equal(SentinelSlotAction.Keep, SentinelFreeze.Decide(false, true, true, CardState.Connected, SentinelStatus.Running),
                        "canlı sayfa sürer");
        }

        [Test]
        public void DonmusSayfa_KendiligindenYenilenmez()
        {
            // G64.8: kart geri gelince son görüntü kalır; Sentinel yeniden başlatılınca canlıya dönülür
            Check.Equal(SentinelSlotAction.Keep, SentinelFreeze.Decide(true, true, true, CardState.Connected, SentinelStatus.Stopped),
                        "kart geri geldi, Sentinel çalışmıyor: son görüntü kalır");
            Check.Equal(SentinelSlotAction.Keep, SentinelFreeze.Decide(true, true, true, CardState.Connected, SentinelStatus.Running),
                        "Sentinel kendiliğinden açık görünse de sayfa kendiliğinden yenilenmez");
            Check.Equal(SentinelSlotAction.Unfreeze, SentinelFreeze.Decide(true, true, true, CardState.Connected, SentinelStatus.Starting),
                        "Sentinel başlatıldı: canlıya dönülür");
            Check.Equal(SentinelSlotAction.Keep, SentinelFreeze.Decide(true, true, true, CardState.Recovering, SentinelStatus.Stopped),
                        "kart hâlâ yok: kalır");
            Check.Equal(SentinelSlotAction.Close, SentinelFreeze.Decide(true, true, true, CardState.Disconnected, SentinelStatus.Stopped),
                        "bağlantı kesildi: kapanır");
            Check.Equal(SentinelSlotAction.Close, SentinelFreeze.Decide(true, true, false, CardState.Recovering, SentinelStatus.Stopped),
                        "kart listeden silindi: kapanır");
            Check.Equal(SentinelSlotAction.Close, SentinelFreeze.Decide(true, true, true, null, SentinelStatus.Stopped),
                        "oturum yok: kapanır");
        }

        [Test]
        public void SayfaYuklenince_BaslatmaTamamlanir()
        {
            var t = new SentinelTracker();
            DateTime now = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);
            t.Tick(now, true, "");   // bağlı kart (IP yok: port denenmez)
            t.BeginStart(now);
            Check.Equal(SentinelStatus.Starting, t.Status, "başlatılıyor");
            t.ReportPageLoaded(now.AddSeconds(3));
            Check.Equal(SentinelStatus.Running, t.Status, "sayfa yüklendi: çalışıyor");
            t.Tick(now.AddSeconds(30), true, "");
            Check.Equal(SentinelStatus.Running, t.Status, "20 sn zaman aşımı uygulanmaz");
        }

        [Test]
        public void SayfaYuklenmesi_DurdurmayiGeriAlmaz()
        {
            var t = new SentinelTracker();
            DateTime now = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);
            t.Tick(now, true, "");
            t.ReportPageLoaded(now);
            t.BeginStop(now.AddSeconds(1));
            t.ReportPageLoaded(now.AddSeconds(2));   // kapanmadan önce gelen geç yükleme
            Check.Equal(SentinelStatus.Stopping, t.Status, "durduruluyor kalır");
        }

        [Test]
        public void BagliDegilken_SayfaYuklenmesiSayilmaz()
        {
            var t = new SentinelTracker();
            t.ReportPageLoaded(DateTime.UtcNow);
            Check.Equal(SentinelStatus.Stopped, t.Status, "bağlı değil");
        }
    }
}
