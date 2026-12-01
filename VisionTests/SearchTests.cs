using System.Collections.Generic;
using Vision;

namespace VisionTests
{
    /// <summary>Terminalde arama (G61.5): eşleşmeleri bulma, sonraki / önceki (sarmalı), sayaç metni.</summary>
    public sealed class SearchTests
    {
        private const string Log = "-> ifShow\nERROR: link down\nok\nerror again\n-> ERROR";

        [Test]
        public void Bulma_BuyukKucukHarfDuyarsiz()
        {
            List<int> m = TerminalSearchLogic.FindAll(Log, "error");
            Check.Equal(3, m.Count, "üç eşleşme");
            Check.Equal(Log.IndexOf("ERROR"), m[0], "ilk");
            Check.Equal(Log.IndexOf("error"), m[1], "ikinci");
            Check.Equal(Log.LastIndexOf("ERROR"), m[2], "son");
            Check.Equal(0, TerminalSearchLogic.FindAll(Log, "").Count, "boş sorgu");
            Check.Equal(0, TerminalSearchLogic.FindAll("", "x").Count, "boş metin");
            Check.Equal(0, TerminalSearchLogic.FindAll(Log, "yok").Count, "bulunamadı");
        }

        [Test]
        public void Bulma_UstUsteBinmezVeSinir()
        {
            Check.Equal(2, TerminalSearchLogic.FindAll("aaaa", "aa").Count, "üst üste binen eşleşme sayılmaz");
            Check.Equal(5, TerminalSearchLogic.FindAll(new string('x', 100), "x", 5).Count, "sınır");
        }

        [Test]
        public void Gezinme_SonrakiOncekiSarma()
        {
            var m = new List<int> { 10, 20, 30 };
            Check.Equal(1, TerminalSearchLogic.Step(m, 10, true), "10'dan sonra 20");
            Check.Equal(0, TerminalSearchLogic.Step(m, 30, true), "sondan başa");
            Check.Equal(0, TerminalSearchLogic.Step(m, 15, false), "15'ten önce 10");
            Check.Equal(2, TerminalSearchLogic.Step(m, 10, false), "baştan sona");
            Check.Equal(1, TerminalSearchLogic.Step(m, 30, false), "30'dan önce 20");
            Check.Equal(-1, TerminalSearchLogic.Step(new List<int>(), 0, true), "eşleşme yok");
            Check.Equal(1, TerminalSearchLogic.FirstAtOrAfter(m, 11), "ekranın üstünden sonraki ilk");
            Check.Equal(0, TerminalSearchLogic.FirstAtOrAfter(m, 31), "yoksa başa");
        }

        [Test]
        public void Sayac_Metni()
        {
            Check.Equal("", TerminalSearchLogic.CountText(-1, 0, false), "sorgu yok");
            Check.Equal("Bulunamadı", TerminalSearchLogic.CountText(-1, 0, true), "yok");
            Check.Equal("2 / 5", TerminalSearchLogic.CountText(1, 5, true), "ikinci");
            Check.Equal("– / 5", TerminalSearchLogic.CountText(-1, 5, true), "seçili eşleşme yok");
            Check.Equal("1 / " + TerminalSearchLogic.MaxMatches + "+", TerminalSearchLogic.CountText(0, TerminalSearchLogic.MaxMatches, true), "sınır");
        }
    }
}
