using System;
using Vision;

namespace VisionTests
{
    /// <summary>Sürüm notları penceresi (G63.2): gömülü notların okunması, ne zaman gösterileceği, atlanan sürümler.</summary>
    public sealed class ReleaseNotesTests
    {
        private const string Sample =
            "# Vision 1.14 — Sürüm notları\n\n**Yayın tarihi:** 10.01.2027\n\nGiriş.\n\n## Kurulum\n\nKopyalayın.\n\n" +
            "## Bu sürümde yeni\n\n- **A.** Birinci.\n- **B.** İkinci.\n\n## Önemli notlar\n\n- Not.\n\n" +
            "## Önceki sürümlerde gelenler\n\n| Sürüm | Değişiklikler |\n|---|---|\n| 1.13 | Üç. |\n| 1.12 | İki. |\n| 1.11 | Bir. |\n";

        [Test]
        public void Notlar_Okunur()
        {
            ReleaseNotes n = ReleaseNotes.Parse(Sample);
            Check.Equal("1.14", n.Version, "sürüm");
            Check.Equal("10.01.2027", n.Date, "tarih");
            Check.Equal("- **A.** Birinci.\n- **B.** İkinci.", n.NewSection.Replace("\r\n", "\n"), "bu sürümde yeni");
            Check.Equal(3, n.Previous.Count, "önceki sürümler (başlık ve ayraç sayılmaz)");
            Check.Equal("1.13", n.Previous[0].Key, "yeniden eskiye");
            Check.True(!n.ForMenu().Contains("Kurulum") && !n.ForMenu().Contains("Önemli notlar"), "yalnız yenilikler ve tablo");
        }

        [Test]
        public void AtlananSurumlerGosterilir()
        {
            ReleaseNotes n = ReleaseNotes.Parse(Sample);
            string fromOld = n.ForUpgrade(new Version(1, 12));
            Check.True(fromOld.Contains("## Vision 1.14") && fromOld.Contains("## Vision 1.13") && fromOld.Contains("Üç."), "1.12'den: 1.14 ve atlanan 1.13");
            Check.True(!fromOld.Contains("İki.") && !fromOld.Contains("Bir."), "kullanılan ve eski sürümler yok");
            string unknown = n.ForUpgrade(null);
            Check.True(unknown.Contains("Birinci.") && !unknown.Contains("Üç."), "önceki sürüm bilinmiyorsa yalnız bu sürüm");
        }

        [Test]
        public void NeZamanGosterilir()
        {
            Check.True(ReleaseNotes.ShouldShow("1.13", "1.14", true), "güncellendi");
            Check.True(!ReleaseNotes.ShouldShow("1.14", "1.14", true), "aynı sürüm: bir kez");
            Check.True(!ReleaseNotes.ShouldShow("1.15", "1.14", true), "eski sürüme dönülünce gösterilmez");
            Check.True(ReleaseNotes.ShouldShow(null, "1.14", true), "kayıt yok ama Vision kullanılmış (1.12'den güncellendi)");
            Check.True(!ReleaseNotes.ShouldShow(null, "1.14", false), "yeni kurulum: gösterilmez");
            Check.True(ReleaseNotes.ShouldShow("1.9", "1.10", true), "1.9 → 1.10 (ondalık değil)");
        }

        [Test]
        public void GomuluNotlarVar()
        {
            ReleaseNotes n = ReleaseNotes.LoadEmbedded();
            Check.NotNull(n, "SurumNotlari.md exe'ye gömülü");
            Check.Equal(AppInfo.Version, n.Version, "gömülü notlar bu sürümün");
            Check.True(n.NewSection.Length > 0, "yenilikler bölümü dolu");
        }
    }
}
