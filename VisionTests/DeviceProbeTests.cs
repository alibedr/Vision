using System;
using System.Linq;
using System.Threading.Tasks;
using Vision;

namespace VisionTests
{
    /// <summary>
    /// Kart Dosya Gezgini'nde cihazların arka planda denetlenmesi (G62.5): erişilemeyen cihaz listeden kaldırılır ve
    /// cihazlar yeniden listelense de gizli kalır; Yenile (F5) ya da kart yeniden yüklenince yeniden gösterilip denetlenir.
    /// </summary>
    public sealed class DeviceProbeTests
    {
        private static async Task<FileBrowser> Loaded(FakeCard card)
        {
            var b = new FileBrowser(card);
            bool ok = await b.LoadDevicesAsync();
            Check.True(ok, "cihazlar listelenmeli");
            return b;
        }

        private static string Names(FileBrowser b)
        {
            return string.Join(",", b.Entries.Select(e => e.FullPath));
        }

        [Test]
        public void BilinenDosyaSistemiOlmayanCihazlar()
        {
            foreach (string d in new[] { "/null", "/tyCo/0", "/tyCo/1", "/pty/rlogin.S", "/vio", "/tgtsvr" })
                Check.True(FileBrowser.IsKnownNonFileSystem(d), d + " dosya sistemi değil sayılmalı");
            foreach (string d in new[] { "/ata0a", "/ram0", "/host.host", "/usb0", "/bd0", "", null })
                Check.True(!FileBrowser.IsKnownNonFileSystem(d), (d ?? "null") + " gizlenmemeli");
        }

        [Test]
        public async Task ErisilemeyenCihazListedenKalkarErisilenKalir()
        {
            var card = new FakeCard();
            card.Devices.AddRange(new[] { "/ata0a", "/ram0", "/bozuk" });
            FileBrowser b = await Loaded(card);
            Check.Equal("/ata0a,/ram0,/bozuk", Names(b), "ilk liste");
            Check.Equal("/ata0a,/ram0,/bozuk", string.Join(",", b.DevicesToProbe()), "denetlenecekler");

            int g = b.ProbeGeneration;
            b.ReportDeviceProbe(g, "/ata0a", true);
            b.ReportDeviceProbe(g, "/bozuk", false);
            Check.Equal("/ata0a,/ram0", Names(b), "erişilemeyen hemen kalkmalı");
            Check.Equal("/ram0", string.Join(",", b.DevicesToProbe()), "yalnız denetlenmemiş kalmalı");
            Check.Equal("/bozuk", string.Join(",", b.HiddenDevices), "gizlenenler");
        }

        [Test]
        public async Task GizlenenCihazYenidenListelenincedeGizliKalir()
        {
            var card = new FakeCard();
            card.Devices.AddRange(new[] { "/ata0a", "/bozuk" });
            FileBrowser b = await Loaded(card);
            b.ReportDeviceProbe(b.ProbeGeneration, "/bozuk", false);
            card.CardFiles["/ata0a/a.txt"] = new byte[1];
            Check.True(await b.OpenAsync(b.Entries.First(e => e.FullPath == "/ata0a")), "cihaza girilmeli");
            Check.True(await b.GoToAsync(FsLocation.Root), "cihazlara dönülmeli");
            Check.Equal("/ata0a", Names(b), "cihazlara dönüldüğünde de gizli kalmalı");
        }

        [Test]
        public async Task YenileGizlenenleriGeriGetirirEskiSonucuYokSayar()
        {
            var card = new FakeCard();
            card.Devices.AddRange(new[] { "/ata0a", "/bozuk" });
            FileBrowser b = await Loaded(card);
            int eski = b.ProbeGeneration;
            b.ReportDeviceProbe(eski, "/bozuk", false);
            Check.Equal("/ata0a", Names(b), "gizlendi");

            await b.RefreshAsync();
            Check.Equal("/ata0a,/bozuk", Names(b), "Yenile sonrası yeniden görünmeli");
            Check.True(b.ProbeGeneration != eski, "denetim kuşağı değişmeli");
            b.ReportDeviceProbe(eski, "/bozuk", false);   // Yenile'den önce başlamış denetimin geç gelen sonucu
            Check.Equal("/ata0a,/bozuk", Names(b), "eski denetimin sonucu yok sayılmalı");
            Check.Equal(2, b.DevicesToProbe().Count, "hepsi yeniden denetlenmeli");
        }

        [Test]
        public async Task DurumSatiriGizlenenleriVeSorunuSoyler()
        {
            var card = new FakeCard();
            card.Devices.AddRange(new[] { "/ata0a", "/null", "/bozuk" });
            FileBrowser b = await Loaded(card);
            int g = b.ProbeGeneration;
            b.SetProbeState(g, true, null);
            Check.Equal("erişim denetleniyor…", b.ProbeSummary(), "sürerken");
            b.ReportDeviceProbe(g, "/null", false);
            b.ReportDeviceProbe(g, "/bozuk", false);
            b.SetProbeState(g, false, "1 cihaz cevap vermedi: /nfs");
            Check.Equal("2 erişilemeyen cihaz gizlendi  ·  1 cihaz cevap vermedi: /nfs", b.ProbeSummary(), "bitince");
            await b.RefreshAsync();
            Check.Equal("", b.ProbeSummary(), "Yenile sonrası sıfır");
            b.SetProbeState(g, true, null);   // eski denetimin bildirimi
            Check.Equal("", b.ProbeSummary(), "eski kuşak yok sayılır");
        }

        private static Func<string, Task<ShellResponse>> Exec(FakeCard card, params string[] silent)
        {
            return async cmd =>
            {
                if (silent.Any(d => cmd.EndsWith("\"" + d + "\""))) return null;   // cevap gelmedi
                return await card.ExecuteAsync(cmd, 4, false);
            };
        }

        [Test]
        public async Task Denetim_CiftTiklamaIleAyniKarar()
        {
            var card = new FakeCard();
            card.Devices.AddRange(new[] { "/ata0a", "/null", "/tyCo/0", "/ram0", "/bozuk1", "/bozuk2", "/host.host" });
            card.BadDevices.AddRange(new[] { "/bozuk1", "/bozuk2" });
            FileBrowser b = await Loaded(card);
            card.Commands.Clear();
            bool done = await b.ProbeDevicesAsync(Exec(card));
            Check.True(done, "denetim bitti");
            Check.Equal("/ata0a,/ram0,/host.host", Names(b), "erişilemeyenler kalktı");
            Check.Equal(5, card.Commands.Count, "adından elenenler için komut gitmedi");
            Check.True(card.Commands.All(c => c.StartsWith("ll \"")), "ll ile denendi");
            Check.True(b.ProbeResults.Contains("/bozuk1: -1 → gizlendi"), "sonuç kaydı: " + string.Join("; ", b.ProbeResults));
            Check.True(!b.ProbeRunning, "bitti");
            Check.Equal("4 erişilemeyen cihaz gizlendi", b.ProbeSummary(), "durum satırı");
        }

        [Test]
        public async Task Denetim_CevapVermeyenListedeKalirDigerleriSurer()
        {
            var card = new FakeCard();
            card.Devices.AddRange(new[] { "/nfs", "/ata0a", "/bozuk" });
            card.BadDevices.Add("/bozuk");
            FileBrowser b = await Loaded(card);
            await b.ProbeDevicesAsync(Exec(card, "/nfs"));
            Check.Equal("/nfs,/ata0a", Names(b), "takılan kaldı, sonraki erişilemeyen kalktı");
            Check.Equal("1 erişilemeyen cihaz gizlendi  ·  1 cihaz cevap vermedi", b.ProbeSummary(), "durum satırı");
        }

        [Test]
        public async Task Denetim_ListeYenilenirseYaridaBirakir()
        {
            var card = new FakeCard();
            card.Devices.AddRange(new[] { "/a", "/b", "/c" });
            FileBrowser b = await Loaded(card);
            bool refreshed = false;
            Func<string, Task<ShellResponse>> exec = async cmd =>
            {
                ShellResponse r = await card.ExecuteAsync(cmd, 4, false);
                if (!refreshed) { refreshed = true; await b.RefreshAsync(); }
                return r;
            };
            bool done = await b.ProbeDevicesAsync(exec);
            Check.True(!done, "yarıda bırakıldı (yeniden başlatılacak)");
            Check.Equal(3, b.DevicesToProbe().Count, "yeni liste baştan denetlenecek");
        }
    }
}
