using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Vision
{
    /// <summary>
    /// Vision'ın yanında gelen DLL'ler exe ile aynı yerde değil, "lib" klasöründe durur (G30.3):
    /// <code>
    /// Vision\
    ///   Vision.exe
    ///   lib\Microsoft.Web.WebView2.Core.dll, Microsoft.Web.WebView2.WinForms.dll
    ///   lib\runtimes\win-x86|win-x64|win-arm64\native\WebView2Loader.dll
    /// </code>
    /// .NET yalnız exe'nin yanına baktığı için yönetilen DLL'ler buradan yüklenir (AssemblyResolve) ve Edge'in yerel
    /// yükleyicisi (WebView2Loader.dll) işlemin mimarisine göre önceden yüklenir. lib klasörü yoksa (ör. Visual Studio'dan
    /// çalıştırılırken DLL'ler exe'nin yanındadır) hiçbir şey değişmez.
    /// Program açılırken, WebView2 türlerine dokunulmadan ÖNCE bir kez çağrılmalıdır.
    /// </summary>
    internal static class LibFolder
    {
        public const string Name = "lib";

        private static string _dir;
        private static bool _blocked;   // DLL yerinde ama Windows / .NET yüklemeye izin vermedi

        public static void Setup()
        {
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string dir = Path.Combine(exeDir, Name);
                if (!Directory.Exists(dir)) return;
                _dir = dir;
                AppDomain.CurrentDomain.AssemblyResolve += Resolve;
                PreloadWebView2Loader(dir);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("lib klasörü", ex);
            }
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            try
            {
                string name = new AssemblyName(args.Name).Name;
                string path = Path.Combine(_dir, name + ".dll");
                return File.Exists(path) ? Load(path, args.Name) : null;
            }
            catch (Exception ex)
            {
                // Sessiz geçilirse .NET yalnız "dosya bulunamadı" der, asıl neden görünmez (G66.3)
                _blocked = true;
                ErrorText.LogTechnical("lib klasöründen DLL yüklenemedi " + args.Name, ex);
                return null;
            }
        }

        // Bayt olarak yüklenenler: aynı DLL iki kez yüklenirse türleri birbirinden farklı sayılır
        private static readonly Dictionary<string, Assembly> _fromBytes = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// DLL'i yükler. Windows, başka bilgisayardan / internetten kopyalanan dosyaları işaretler (Zone.Identifier); .NET
        /// işaretli DLL'i dosya yolundan yüklemez (FileLoadException 0x80131515). LoadFrom'dan sonra UnsafeLoadFrom da aynı
        /// hatayı verdi (geri bildirim, 21.12.2026). Bunlar Vision'ın kendi paketindeki dosyalardır: içerik okunup bellekten
        /// yüklenir; yalnız istenen DLL (ad, sürüm ve imza anahtarı tutuyorsa) kabul edilir.
        /// </summary>
        private static Assembly Load(string path, string fullName)
        {
            lock (_fromBytes)
            {
                Assembly a;
                if (_fromBytes.TryGetValue(path, out a)) return a;
                try { return Assembly.LoadFrom(path); }
                catch (FileLoadException ex)
                {
                    string found = AssemblyName.GetAssemblyName(path).FullName;
                    if (!string.Equals(found, new AssemblyName(fullName).FullName, StringComparison.OrdinalIgnoreCase))
                        throw new FileLoadException("Beklenen DLL değil: " + found, path, ex);
                    a = Assembly.Load(File.ReadAllBytes(path));
                    _fromBytes[path] = a;
                    ErrorText.LogTechnical("lib: DLL başka bilgisayardan geldiği için işaretli, bellekten yüklendi " + path, ex);
                    return a;
                }
            }
        }

        /// <summary>
        /// Edge görüntüleyicisi neden açılamadı: üst çubuk için kısa, ipucu için açıklama + ne yapılacağı (G66.3). Eskiden her
        /// hatada "WebView2 Runtime bulunamadı" yazıyordu; lib klasörü eksik olunca da kullanıcı yanlış yere yönleniyordu.
        /// </summary>
        public static string ExplainEdgeFailure(Exception ex, out string details)
        {
            return ExplainEdgeFailure(ex, _blocked, out details);
        }

        internal static string ExplainEdgeFailure(Exception ex, bool blocked, out string details)
        {
            for (Exception e = ex; e != null; e = e.InnerException)
            {
                // Tür adıyla bakılır: WebView2 kitaplığı yüklenememiş olabilir. Runtime hatası FileNotFoundException'dan
                // türeyebildiği için önce denetlenir.
                if (e.GetType().Name == "WebView2RuntimeNotFoundException")
                {
                    details = "Bu bilgisayarda Microsoft Edge WebView2 Runtime bulunamadı.\n" +
                              "Microsoft'un \"WebView2 Runtime\" kurulumu yapılırsa sayfa tam çalışır.";
                    return "WebView2 Runtime yok";
                }
                if (e is FileNotFoundException || e is FileLoadException || e is BadImageFormatException || e is DllNotFoundException)
                {
                    details = blocked
                        ? "Vision'ın \"lib\" klasöründeki dosyalar yüklenemedi (Windows engellemiş ya da dosya bozuk olabilir).\n" +
                          "Vision'ı kapatın, paketi yeniden indirip bütün klasörü bu bilgisayarın diskine kopyalayın."
                        : "Vision.exe'nin yanındaki \"lib\" klasörü eksik (yalnız Vision.exe kopyalanmış olabilir).\n" +
                          "Vision'ı kapatın, paketteki Vision klasörünü lib ile birlikte, bütün olarak kopyalayın.";
                    return blocked ? "lib dosyaları yüklenemedi" : "lib klasörü eksik";
                }
            }
            details = "Edge görüntüleyicisi başlatılamadı. Vision'ı kapatıp yeniden açın.";
            return "Edge başlatılamadı";
        }

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string path);

        /// <summary>
        /// WebView2Loader.dll'yi işlemin mimarisine göre lib\runtimes\…\native'den yükler. Windows aynı adlı DLL'i
        /// tekrar aramaz; WebView2 kitaplığı daha sonra bu yüklenmiş olanı kullanır.
        /// </summary>
        private static void PreloadWebView2Loader(string dir)
        {
            string arch = (Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "").ToUpperInvariant();
            string rid = arch == "ARM64" ? "win-arm64" : Environment.Is64BitProcess ? "win-x64" : "win-x86";
            string path = Path.Combine(dir, "runtimes", rid, "native", "WebView2Loader.dll");
            if (File.Exists(path) && LoadLibrary(path) == IntPtr.Zero)
                ErrorText.LogTechnical("lib: WebView2Loader.dll yüklenemedi " + path, new System.ComponentModel.Win32Exception());
        }
    }
}
