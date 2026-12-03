using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Vision;

namespace VisionTests
{
    /// <summary>
    /// Boot ayarları için arka (ikinci) telnet bağlantısı (G62): yerel bir TCP portunda bspBootChange'i taklit eden sahte
    /// kart. Bütün alanlar beklemeden okunur, değişenler yazılır, bağlantı logout ile kapanır.
    /// </summary>
    public sealed class BootBackgroundTests
    {
        private sealed class BootServer : IDisposable
        {
            private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
            public readonly List<KeyValuePair<string, string>> Fields = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("boot device", "motetsec0"),
                new KeyValuePair<string, string>("processor number", "0"),
                new KeyValuePair<string, string>("host name", "host"),
                new KeyValuePair<string, string>("file name", "/ata0a/vxWorks"),
                new KeyValuePair<string, string>("inet on ethernet (e)", "10.0.0.5:ffffff00"),
                new KeyValuePair<string, string>("inet on backplane (b)", ""),
                new KeyValuePair<string, string>("host inet (h)", "10.0.0.1"),
                new KeyValuePair<string, string>("gateway inet (g)", ""),
                new KeyValuePair<string, string>("user (u)", "target"),
                new KeyValuePair<string, string>("ftp password (pw) (blank = use rsh)", "gizli"),
                new KeyValuePair<string, string>("flags (f)", "0x0"),
                new KeyValuePair<string, string>("target name (tn)", "kart5"),
                new KeyValuePair<string, string>("startup script (s)", ""),
                new KeyValuePair<string, string>("other (o)", ""),
            };
            public readonly List<string> Lines = new List<string>();
            public int Connections;
            public int BootRuns;
            /// <summary>Boot dışı komutun cevabı (istem dahil); null: yalnız istem, <see cref="Hang"/>: hiç cevap yok.</summary>
            public Func<string, string> Exec;
            public const string Hang = "<takıl>";
            /// <summary>Cevabın içinde: burada 300 ms beklenir.</summary>
            public const string Pause = "<bekle>";
            private volatile bool _stop;

            public BootServer()
            {
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                Task.Run(AcceptLoop);
            }

            public int Port { get; private set; }

            private async Task AcceptLoop()
            {
                while (!_stop)
                {
                    TcpClient c;
                    try { c = await _listener.AcceptTcpClientAsync(); } catch { return; }
                    Interlocked.Increment(ref Connections);
                    var t = Task.Run(() => Handle(c));
                }
            }

            private static string Prompt(KeyValuePair<string, string> f)
            {
                return f.Key.PadRight(21) + ": " + (f.Value.Length > 0 ? f.Value + " " : "");
            }

            private void Handle(TcpClient c)
            {
                using (c)
                {
                    NetworkStream s = c.GetStream();
                    Action<string> send = text => { byte[] b = Encoding.ASCII.GetBytes(text); s.Write(b, 0, b.Length); };
                    send("\r\n\r\n-> ");
                    var line = new StringBuilder();
                    bool inBoot = false, lastCr = false;
                    int idx = 0;
                    var buf = new byte[1];
                    while (!_stop)
                    {
                        int n;
                        try { n = s.Read(buf, 0, 1); } catch { return; }
                        if (n <= 0) return;
                        byte b0 = buf[0];
                        if (b0 == 255) { s.Read(buf, 0, 1); if (buf[0] >= 251) s.Read(buf, 0, 1); continue; }   // telnet komutu
                        char ch = (char)b0;
                        if (ch == '\n' && lastCr) { lastCr = false; continue; }
                        lastCr = ch == '\r';
                        if (ch != '\r' && ch != '\n') { line.Append(ch); continue; }
                        string text = line.ToString();
                        line.Clear();
                        lock (Lines) Lines.Add(text);
                        if (!inBoot)
                        {
                            string t = text.Trim();
                            if (t == "logout") return;
                            if (t == "bspBootChange")
                            {
                                Interlocked.Increment(ref BootRuns);
                                inBoot = true;
                                idx = 0;
                                send("\r\n'.' = clear field;  '-' = go to previous field;  ^D = quit\r\n\r\n" + Prompt(Fields[0]));
                            }
                            else
                            {
                                string reply = Exec != null ? Exec(t) : null;
                                if (reply == Hang) continue;
                                string[] parts = (reply ?? "\r\n-> ").Split(new[] { Pause }, StringSplitOptions.None);
                                for (int i = 0; i < parts.Length; i++) { if (i > 0) Thread.Sleep(300); send(parts[i]); }
                            }
                            continue;
                        }
                        lock (Fields)
                        {
                            if (text == "-") { idx = Math.Max(0, idx - 1); send("\r\n" + Prompt(Fields[idx])); continue; }
                            if (text == ".") Fields[idx] = new KeyValuePair<string, string>(Fields[idx].Key, "");
                            else if (text.Length > 0) Fields[idx] = new KeyValuePair<string, string>(Fields[idx].Key, text.Trim());
                            idx++;
                            if (idx >= Fields.Count) { inBoot = false; send("\r\nvalue = 0 = 0x0\r\n-> "); }
                            else send("\r\n" + Prompt(Fields[idx]));
                        }
                    }
                }
            }

            public string Value(string label) { lock (Fields) return Fields.First(f => f.Key.StartsWith(label)).Value; }

            public void Dispose()
            {
                _stop = true;
                try { _listener.Stop(); } catch { }
            }
        }

        private static CardSession Session(int port, out string folder)
        {
            folder = Path.Combine(Path.GetTempPath(), "VisionBoot_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            CardEventLog.FolderOverride = folder;
            var group = new CardGroup { Name = "Test", Port = port };
            var card = new CardConfig { Ip = "127.0.0.1", Group = group };
            group.Cards.Add(card);
            var settings = new AppSettings { LogToFile = false };
            return new CardSession(card, settings);
        }

        private static async Task WaitFor(Func<bool> cond, int ms, string what)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            while (!cond())
            {
                if (DateTime.UtcNow > end) throw new CheckFailedException("Beklenen durum gelmedi: " + what);
                await Task.Delay(20);
            }
        }

        [Test]
        public async Task ArkaBaglanti_BosAlanlarDahilHizliOkunur()
        {
            using (var server = new BootServer())
            {
                string folder;
                CardSession s = Session(server.Port, out folder);
                try
                {
                    DateTime t0 = DateTime.UtcNow;
                    BootRunResult r = await BackgroundBootConsole.RunAsync(s, c => BootChangeRunner.ReadAsync(c, "bspBootChange", CancellationToken.None));
                    double secs = (DateTime.UtcNow - t0).TotalSeconds;
                    Check.True(r.Ok, "okundu: " + r.Error);
                    Check.Equal(server.Fields.Count, r.Fields.Count, "boş olanlar dahil bütün alanlar");
                    Check.Equal("10.0.0.1", r.Fields.First(f => f.Label.StartsWith("host inet")).CardValue.Trim(), "değer");
                    Check.Equal("", r.Fields.First(f => f.Label.StartsWith("gateway inet")).CardValue.Trim(), "boş alan");
                    Check.True(r.Uncertain.Count == 0, "okunamayan alan yok");
                    Check.True(secs < 4, "beklemeden okunur (" + secs.ToString("0.0") + " sn)");
                    await WaitFor(() => { lock (server.Lines) return server.Lines.Contains("logout"); }, 2000, "logout gönderildi");
                    Check.Equal(1, server.Connections, "tek arka bağlantı");
                    Check.Equal("10.0.0.1", server.Value("host inet"), "okuma kartta bir şey değiştirmedi");
                }
                finally { s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
            }
        }

        [Test]
        public async Task ArkaBaglanti_DegisenAlanlarYazilir()
        {
            using (var server = new BootServer())
            {
                string folder;
                CardSession s = Session(server.Port, out folder);
                try
                {
                    var changes = new Dictionary<string, string> { { "host inet (h)", "10.0.0.9" }, { "ftp password (pw) (blank = use rsh)", "." }, { "other (o)", "deneme" } };
                    BootRunResult w = await BackgroundBootConsole.RunAsync(s, c => BootChangeRunner.RunAsync(c, "bspBootChange",
                        f => { string v; return changes.TryGetValue(f.Label, out v) ? v : ""; }, CancellationToken.None));
                    Check.True(w.Ok, "yazıldı: " + w.Error);
                    Check.Equal("10.0.0.9", server.Value("host inet"), "yeni değer");
                    Check.Equal("", server.Value("ftp password"), "\".\" alanı boşalttı");
                    Check.Equal("deneme", server.Value("other"), "boş alana değer");
                    Check.Equal("motetsec0", server.Value("boot device"), "diğerleri değişmedi");
                    Check.Equal("target", server.Value("user"), "diğerleri değişmedi");
                }
                finally { s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
            }
        }

        [Test]
        public async Task ArkaBaglanti_AcilamazsaAnlasilirHata()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();   // port kapalı: bağlantı reddedilir
            string folder;
            CardSession s = Session(port, out folder);
            try
            {
                string msg = null;
                try { await BackgroundBootConsole.OpenAsync(s); }
                catch (InvalidOperationException ex) { msg = ex.Message; }
                Check.NotNull(msg, "hata fırlatılmalı");
                Check.True(msg.Contains("ikinci bağlantı"), "anlaşılır mesaj: " + msg);
            }
            finally { s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
        }

        [Test]
        public async Task ArkaBaglanti_AyniKartaAyniAndaTekIs()
        {
            using (var server = new BootServer())
            {
                string folder;
                CardSession s = Session(server.Port, out folder);
                BackgroundBootConsole c = await BackgroundBootConsole.AcquireAsync(s);   // pencere bağlantıyı tutuyor
                try
                {
                    Task<BootRunResult> first = c.UseAsync(x => BootChangeRunner.ReadAsync(x, "bspBootChange", CancellationToken.None));
                    Check.True(BackgroundBootConsole.IsBusy(s), "okuma sürerken meşgul");
                    string msg = null;
                    try { await BackgroundBootConsole.RunAsync(s, x => BootChangeRunner.ReadAsync(x, "bspBootChange", CancellationToken.None)); }
                    catch (InvalidOperationException ex) { msg = ex.Message; }
                    Check.NotNull(msg, "ikinci iş reddedilir (kayıtlar pencereyle çakışmaz)");
                    BootRunResult r = await first;
                    Check.True(r.Ok, "ilk okuma bitti");
                    Check.True(!BackgroundBootConsole.IsBusy(s), "bitince serbest");
                    BootRunResult r2 = await BackgroundBootConsole.RunAsync(s, x => BootChangeRunner.ReadAsync(x, "bspBootChange", CancellationToken.None));
                    Check.True(r2.Ok, "pencerenin bağlantısı paylaşılır");
                    Check.Equal(1, server.Connections, "üçüncü bağlantı açılmadı");
                }
                finally { c.Release(); s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
            }
        }

        [Test]
        public async Task ArkaBaglanti_SonKullananBirakincaKapanir()
        {
            using (var server = new BootServer())
            {
                string folder;
                CardSession s = Session(server.Port, out folder);
                try
                {
                    BackgroundBootConsole a = await BackgroundBootConsole.AcquireAsync(s);   // boot penceresi
                    BackgroundBootConsole b = await BackgroundBootConsole.AcquireAsync(s);   // kayıtlar penceresi
                    Check.True(a == b, "aynı bağlantı");
                    b.Release();
                    await Task.Delay(300);
                    Check.True(a.Connected, "biri hâlâ kullanıyor: açık");
                    a.Release();
                    await WaitFor(() => { lock (server.Lines) return server.Lines.Contains("logout"); }, 3000, "son bırakınca logout");
                    BackgroundBootConsole c = await BackgroundBootConsole.AcquireAsync(s);
                    Check.True(c != a && c.Connected, "yeniden alınınca yeni bağlantı");
                    c.Release();
                    Check.Equal(2, server.Connections, "toplam iki bağlantı");
                }
                finally { s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
            }
        }

        /// <summary>Gerçek kart gibi: komutun ekosu, çıktı, dönüş değeri, istem.</summary>
        private static string Ll(string cmd, int rc, string output = "")
        {
            return cmd + "\r\n" + output + "value = " + rc + " = 0x" + unchecked((uint)rc).ToString("x") + "\r\n-> ";
        }

        [Test]
        public async Task ArkaBaglanti_TekKomutDonusDegeriOkunur()
        {
            using (var server = new BootServer())
            {
                server.Exec = t => t == "ll \"/ata0a\"" ? Ll(t, 0, "drwxrwxrwx 1 0 0 512 Dec 3 2026 EFI/\r\n")
                                 : t == "ll \"/bozuk\"" ? Ll(t, -1, "ll: can't open \"/bozuk\"\r\n") : null;
                string folder;
                CardSession s = Session(server.Port, out folder);
                BackgroundBootConsole c = await BackgroundBootConsole.AcquireAsync(s);
                try
                {
                    ShellResponse ok = await c.UseAsync(x => c.ExecAsync("ll \"/ata0a\"", 3000));
                    Check.NotNull(ok, "cevap geldi");
                    Check.Equal(0, ok.ReturnCode ?? 99, "erişilebilen cihaz 0");
                    ShellResponse bad = await c.UseAsync(x => c.ExecAsync("ll \"/bozuk\"", 3000));
                    Check.NotNull(bad, "cevap geldi");
                    Check.Equal(-1, bad.ReturnCode ?? 99, "erişilemeyen cihaz -1");
                    Check.True(c.Connected, "bağlantı kullanılabilir kaldı");
                }
                finally { c.Release(); s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
            }
        }

        [Test]
        public async Task ArkaBaglanti_TakilanKomuttanSonraYeniBaglantiAcilir()
        {
            using (var server = new BootServer())
            {
                server.Exec = t => t == "ll \"/nfs\"" ? BootServer.Hang : Ll(t, 0);
                string folder;
                CardSession s = Session(server.Port, out folder);
                BackgroundBootConsole c = await BackgroundBootConsole.AcquireAsync(s);
                try
                {
                    ShellResponse r = await c.UseAsync(x => c.ExecAsync("ll \"/nfs\"", 500));
                    Check.True(r == null, "cevap gelmeyince null");
                    Check.True(!c.Connected, "takılan bağlantı bir daha kullanılmaz");
                    c.Release();
                    c = await BackgroundBootConsole.AcquireAsync(s);
                    Check.True(c.Connected, "yeni bağlantı açıldı");
                    ShellResponse r2 = await c.UseAsync(x => c.ExecAsync("ll \"/ata0a\"", 3000));
                    Check.NotNull(r2, "sonraki cihaz denetlenebildi");
                    Check.Equal(0, r2.ReturnCode ?? 99, "dönüş değeri");
                    Check.Equal(2, server.Connections, "ikinci bağlantı");
                }
                finally { c.Release(); s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
            }
        }

        [Test]
        public async Task ArkaBaglanti_ArayaGirenIstemCevabinSonuSayilmaz()
        {
            using (var server = new BootServer())
            {
                // Gerçek kartta görülen: komuttan önce geç gelen boş bir istem, ardından asıl cevap (hata ve dönüş değeri)
                server.Exec = t => "\r\n-> " + BootServer.Pause + Ll(t, -1, "ll: Can't open \"/bozuk\".\r\n");
                string folder;
                CardSession s = Session(server.Port, out folder);
                BackgroundBootConsole c = await BackgroundBootConsole.AcquireAsync(s);
                try
                {
                    ShellResponse r = await c.UseAsync(x => c.ExecAsync("ll \"/bozuk\"", 3000));
                    Check.NotNull(r, "cevap geldi");
                    Check.Equal(-1, r.ReturnCode ?? 99, "dönüş değeri istemden sonra gelse de okunur");
                }
                finally { c.Release(); s.Dispose(); try { Directory.Delete(folder, true); } catch { } }
            }
        }
    }
}
