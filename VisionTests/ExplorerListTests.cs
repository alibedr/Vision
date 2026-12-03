using System;
using System.Collections.Generic;
using System.Linq;
using Vision;

namespace VisionTests
{
    /// <summary>Kart Dosya Gezgini: sütuna göre sıralama (G61.6) ve klasörde ada göre arama (G61.7).</summary>
    public sealed class ExplorerListTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 3, 10, 0, 0);

        private static FsEntry F(string name, long? size, string modified)
        {
            return new FsEntry { Name = name, FullPath = "/bd0/" + name, Kind = FsKind.File, Size = size, Modified = modified };
        }

        private static FsEntry D(string name)
        {
            return new FsEntry { Name = name, FullPath = "/bd0/" + name, Kind = FsKind.Folder };
        }

        private static List<FsEntry> Sample()
        {
            return new List<FsEntry>
            {
                F("log10.txt", 300, "Dec 2 09:15"),
                D("kayitlar"),
                F("Log2.txt", 100, "Nov 30 2025"),
                F("bilinmiyor.bin", null, null),
                D("arsiv"),
                F("log1.txt", 200, "Dec 1 23:59"),
            };
        }

        private static string Names(IEnumerable<FsEntry> l) { return string.Join(",", l.Select(e => e.Name)); }

        [Test]
        public void Siralama_VarsayilanKartinSirasi()
        {
            List<FsEntry> s = Sample();
            Check.Equal(Names(s), Names(FileListOrder.Sort(s, FileSortColumn.None, false, Now)), "sıralama yoksa kartın sırası");
        }

        [Test]
        public void Siralama_AdDogalVeKlasorlerUstte()
        {
            Check.Equal("arsiv,kayitlar,bilinmiyor.bin,log1.txt,Log2.txt,log10.txt",
                        Names(FileListOrder.Sort(Sample(), FileSortColumn.Name, false, Now)), "artan: klasörler üstte, log2 < log10");
            Check.Equal("kayitlar,arsiv,log10.txt,Log2.txt,log1.txt,bilinmiyor.bin",
                        Names(FileListOrder.Sort(Sample(), FileSortColumn.Name, true, Now)), "azalan: klasörler yine üstte");
        }

        [Test]
        public void Siralama_BoyutVeBilinmeyenSonda()
        {
            Check.Equal("arsiv,kayitlar,Log2.txt,log1.txt,log10.txt,bilinmiyor.bin",
                        Names(FileListOrder.Sort(Sample(), FileSortColumn.Size, false, Now)), "artan");
            Check.Equal("arsiv,kayitlar,log10.txt,log1.txt,Log2.txt,bilinmiyor.bin",
                        Names(FileListOrder.Sort(Sample(), FileSortColumn.Size, true, Now)), "azalan; boyutu bilinmeyen yine sonda");
        }

        [Test]
        public void Siralama_Tarih()
        {
            Check.Equal("arsiv,kayitlar,Log2.txt,log1.txt,log10.txt,bilinmiyor.bin",
                        Names(FileListOrder.Sort(Sample(), FileSortColumn.Modified, false, Now)), "eskiden yeniye");
            Check.Equal("arsiv,kayitlar,log10.txt,log1.txt,Log2.txt,bilinmiyor.bin",
                        Names(FileListOrder.Sort(Sample(), FileSortColumn.Modified, true, Now)), "yeniden eskiye");
        }

        [Test]
        public void Tarih_Okuma()
        {
            Check.Equal(new DateTime(2026, 12, 2, 9, 15, 0), FileListOrder.ParseModified("Dec 2 09:15", Now), "yıl yok: bu yıl");
            Check.Equal(new DateTime(2025, 12, 20, 8, 0, 0), FileListOrder.ParseModified("Dec 20 08:00", Now), "ileride kalıyorsa geçen yıl");
            Check.Equal(new DateTime(2024, 6, 12, 0, 0, 0), FileListOrder.ParseModified("Jun 12 2024", Now), "yıllı");
            Check.Null(FileListOrder.ParseModified("bozuk", Now), "okunamaz");
            Check.Null(FileListOrder.ParseModified("Feb 30 2024", Now), "geçersiz gün");
        }

        [Test]
        public void DogalSiralama()
        {
            Check.True(FileListOrder.NaturalCompare("log2", "log10") < 0, "2 < 10");
            Check.True(FileListOrder.NaturalCompare("LOG2", "log2") == 0, "harf büyüklüğü fark etmez");
            Check.True(FileListOrder.NaturalCompare("20261201_1", "20261201_01") < 0, "baştaki sıfır: değer eşitse kısa olan önce");
            Check.True(FileListOrder.NaturalCompare("a", "ab") < 0, "kısa önce");
            Check.True(FileListOrder.NaturalCompare("20261130.log", "20261201.log") < 0, "tarihli adlar");
        }

        [Test]
        public void Arama_AdaGore()
        {
            List<FsEntry> s = Sample();
            Check.Equal("0,2,5", string.Join(",", FileListOrder.NameMatches(s, "LOG")), "büyük / küçük harf duyarsız, adın herhangi bir yeri");
            Check.Equal("1", string.Join(",", FileListOrder.NameMatches(s, "kayit")), "klasör de bulunur");
            Check.Equal(0, FileListOrder.NameMatches(s, "").Count, "boş sorgu");
            Check.Equal(0, FileListOrder.NameMatches(s, "yok").Count, "bulunamadı");
        }
    }
}
