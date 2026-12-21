using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Vision;

namespace VisionTests
{
    /// <summary>
    /// lib klasöründeki WebView2 DLL'lerinin yüklenmesi (G66.3). Windows'un "başka bilgisayardan geldi" işareti
    /// (Zone.Identifier) gerçekten konur; Vision'ın paket düzeni geçici klasörde kurulup ayrı bir AppDomain'de denenir.
    /// </summary>
    public sealed class LibFolderTests
    {
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);

        /// <summary>Dosyayı internetten gelmiş gibi işaretler (File sınıfı ":" içeren yolu kabul etmez).</summary>
        private static void MarkAsDownloaded(string path)
        {
            using (SafeFileHandle h = CreateFile(path + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) throw new System.ComponentModel.Win32Exception();
                using (var f = new FileStream(h, FileAccess.Write))
                {
                    byte[] b = Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");
                    f.Write(b, 0, b.Length);
                }
            }
        }

        /// <summary>Geçici klasördeki Vision düzeninde çalışan parça.</summary>
        public sealed class Probe : MarshalByRefObject
        {
            /// <summary>İşaret gerçekten etkili mi: DLL dosya yolundan yüklenemiyor olmalı.</summary>
            public string LoadFromError(string dll)
            {
                try { Assembly.LoadFrom(dll); return null; }
                catch (Exception ex) { return ex.GetType().Name + " 0x" + Marshal.GetHRForException(ex).ToString("x8"); }
            }

            public string Run()
            {
                LibFolder.Setup();
                const string v = ", Version=1.0.1072.54, Culture=neutral, PublicKeyToken=2a8ab48044d2601e";
                Type web = Type.GetType("Microsoft.Web.WebView2.WinForms.WebView2, Microsoft.Web.WebView2.WinForms" + v, true);
                Type core = Type.GetType("Microsoft.Web.WebView2.Core.CoreWebView2, Microsoft.Web.WebView2.Core" + v, true);
                if (web.GetProperty("CoreWebView2").PropertyType != core) return "Core iki kez yüklendi";
                // Yerel yükleyici (WebView2Loader.dll) da bulunmalı: sürüm sorusu ona gider
                Type env = core.Assembly.GetType("Microsoft.Web.WebView2.Core.CoreWebView2Environment", true);
                MethodInfo m = env.GetMethods().First(x => x.Name == "GetAvailableBrowserVersionString");
                try { m.Invoke(null, m.GetParameters().Select(p => (object)null).ToArray()); }
                catch (TargetInvocationException ex)
                {
                    // Bilgisayarda Runtime yoksa bu hata beklenir; yükleyici bulunmuş demektir
                    if (ex.InnerException.GetType().Name != "WebView2RuntimeNotFoundException") return "yükleyici: " + ex.InnerException;
                }
                return "tamam " + (web.Assembly.Location.Length == 0 ? "bellekten" : "dosyadan");
            }
        }

        private static string FindRuntimes(string from)
        {
            for (DirectoryInfo d = new DirectoryInfo(from); d != null; d = d.Parent)
            {
                string packages = Path.Combine(d.FullName, "packages");
                if (!Directory.Exists(packages)) continue;
                string p = Directory.GetDirectories(packages, "Microsoft.Web.WebView2.*").Select(x => Path.Combine(x, "runtimes")).FirstOrDefault(Directory.Exists);
                if (p != null) return p;
            }
            throw new CheckFailedException("WebView2 paketi bulunamadı");
        }

        private static void InPackage(bool marked, Action<Probe, string> run)
        {
            string bin = AppDomain.CurrentDomain.BaseDirectory;
            string root = Path.Combine(Path.GetTempPath(), "VisionTests_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string lib = Path.Combine(root, "lib");
            Directory.CreateDirectory(lib);
            foreach (string f in new[] { "Vision.exe", "VisionTests.exe" }) File.Copy(Path.Combine(bin, f), Path.Combine(root, f));
            foreach (string f in Directory.GetFiles(bin, "Microsoft.Web.WebView2.*.dll")) File.Copy(f, Path.Combine(lib, Path.GetFileName(f)));
            string runtimes = FindRuntimes(bin);
            foreach (string f in Directory.GetFiles(runtimes, "WebView2Loader.dll", SearchOption.AllDirectories))
            {
                string to = Path.Combine(lib, "runtimes" + f.Substring(runtimes.Length));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(f, to);
            }
            if (marked) foreach (string f in Directory.GetFiles(lib, "*.dll", SearchOption.AllDirectories)) MarkAsDownloaded(f);
            AppDomain domain = AppDomain.CreateDomain("paket", null, new AppDomainSetup { ApplicationBase = root });
            try { run((Probe)domain.CreateInstanceAndUnwrap(typeof(Probe).Assembly.FullName, typeof(Probe).FullName), lib); }
            finally
            {
                AppDomain.Unload(domain);
                try { Directory.Delete(root, true); } catch { }   // yerel yükleyici süreç bitene kadar kilitli kalır
            }
        }

        [Test]
        public void Lib_IsaretliDllYuklenir()
        {
            InPackage(true, (p, lib) => Check.Equal("FileLoadException 0x80131515",
                p.LoadFromError(Path.Combine(lib, "Microsoft.Web.WebView2.WinForms.dll")), "işaretli DLL dosya yolundan yüklenemez (geri bildirimdeki hata)"));
            InPackage(true, (p, lib) => Check.Equal("tamam bellekten", p.Run(), "işaretli paket"));
        }

        [Test]
        public void Lib_IsaretsizDllDosyadanYuklenir()
        {
            InPackage(false, (p, lib) => Check.Equal("tamam dosyadan", p.Run(), "işaretsiz paket"));
        }
    }
}
