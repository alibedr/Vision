using System;
using Vision;

namespace VisionTests
{
    /// <summary>Sentinel durumu: arka planda açık tutulan sayfanın yüklenmesi başlatmayı tamamlar (G28.8).</summary>
    public sealed class SentinelTrackerTests
    {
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
