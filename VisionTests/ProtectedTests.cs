using System.Linq;
using System.Threading.Tasks;
using Vision;

namespace VisionTests
{
    /// <summary>
    /// EFI koruması (G21.3) ve klasör işlemlerinin hızı (1.11): EFI ve içindekiler yoldan tanınıp karta komut
    /// gönderilmeden reddedilir; diğer klasörler silinirken / taşınırken / yeniden adlandırılırken içleri EFI için
    /// taranmaz (eskiden her alt klasör için ayrı "ll" gidiyordu, içindekilerle silme bu yüzden yavaştı).
    /// </summary>
    public sealed class ProtectedTests
    {
        private static FsEntry Folder(string path)
        {
            return new FsEntry { Name = path.Substring(path.LastIndexOf('/') + 1), FullPath = path, Kind = FsKind.Folder };
        }

        private static FakeCard CardWithTree()
        {
            var card = new FakeCard();
            card.CardFiles["/ata0a/loglar/a.txt"] = new byte[10];
            card.CardFiles["/ata0a/loglar/eski/b.txt"] = new byte[20];
            card.CardFiles["/ata0a/EFI/BOOT/bootx64.efi"] = new byte[30];
            return card;
        }

        [Test]
        public async Task Silme_IcindekilerleSilmeOncesiTaramaYok()
        {
            FakeCard card = CardWithTree();
            var b = new FileBrowser(card);
            OpResult r = await b.DeleteAsync(Folder("/ata0a/loglar"), true);
            Check.True(r.Ok, "silme başarılı olmalı: " + r.Message);
            Check.Equal("xdelete \"/ata0a/loglar\"", card.Commands[0], "ilk komut doğrudan xdelete olmalı (önce ll taraması yok)");
        }

        [Test]
        public async Task CokluSilme_TaramaYokEfiAtlanir()
        {
            FakeCard card = CardWithTree();
            var b = new FileBrowser(card);
            OpResult r = await b.DeleteManyAsync(new[] { Folder("/ata0a/loglar"), Folder("/ata0a/EFI") }, true);
            Check.True(!r.Ok, "EFI silinemediği için sonuç tam başarılı değil");
            Check.Equal("xdelete \"/ata0a/loglar\"", card.Commands[0], "ilk komut doğrudan xdelete olmalı");
            Check.True(!card.Commands.Any(c => c.Contains("/ata0a/EFI")), "EFI için karta hiç komut gitmemeli");
            Check.True(r.Message.Contains("EFI (korumalı)"), "EFI sonuçta korumalı diye listelenmeli: " + r.Message);
        }

        [Test]
        public async Task CokluSilme_KartinGercekCevabiGosterilir()
        {
            var card = new FakeCard();
            card.RawReplies["rmdir \"/bd0a/RRR\""] = "rmdir: S_dosFsLib_DIR_NOT_EMPTY\nvalue = -1 = 0xffffffff\n-> ";
            card.RawReplies["rm \"/bd0a/a.txt\""] = "-> ";   // dönüş değeri basılmadı
            var b = new FileBrowser(card);
            var file = new FsEntry { Name = "a.txt", FullPath = "/bd0a/a.txt", Kind = FsKind.File };
            OpResult r = await b.DeleteManyAsync(new[] { Folder("/bd0a/RRR"), file }, false);
            Check.True(!r.Ok, "silinemedi");
            Check.True(r.Message.Contains("RRR (dönüş değeri -1; kartın cevabı: rmdir: S_dosFsLib_DIR_NOT_EMPTY)"), "kartın cevabı: " + r.Message);
            Check.True(r.Message.Contains("a.txt (dönüş değeri gelmedi; silinip silinmediği denetlenemedi)"), "dönüş değeri yok: " + r.Message);
            Check.True(card.Events.Any(e => e.Contains("S_dosFsLib_DIR_NOT_EMPTY")), "olay günlüğünde de olmalı");
        }

        [Test]
        public async Task CokluSilme_BosDegilDiyeTahminEdilmez()
        {
            var card = new FakeCard();
            card.RawReplies["rmdir \"/bd0a/x\""] = "value = -1 = 0xffffffff\n-> ";
            var b = new FileBrowser(card);
            var unknown = new FsEntry { Name = "x", FullPath = "/bd0a/x", Kind = FsKind.Unknown };
            OpResult r = await b.DeleteManyAsync(new[] { unknown }, false);
            Check.Equal("0 öğe silindi; 1 silinemedi: x (dönüş değeri -1).", r.Message, "neden uydurulmamalı");
        }

        [Test]
        public async Task Silme_HatadaKartinCevabiGosterilir()
        {
            var card = new FakeCard();
            card.RawReplies["xdelete \"/bd0a/RRR\""] = "Can't remove /bd0a/RRR/dosya\n-> ";
            var b = new FileBrowser(card);
            OpResult r = await b.DeleteAsync(Folder("/bd0a/RRR"), true);
            Check.True(!r.Ok, "silinemedi");
            Check.True(r.Message.Contains("Kartın cevabı: Can't remove /bd0a/RRR/dosya"), "kartın cevabı: " + r.Message);
        }

        /// <summary>Kartın cevabı okunamadı ama öğe artık listede yok: silindi (G66.6).</summary>
        [Test]
        public async Task Silme_CevapOkunamazsaKarttanBakilir()
        {
            var card = new FakeCard();
            card.CardFiles["/bd0a/diger.txt"] = new byte[5];
            card.RawReplies["xdelete \"/bd0a/RRR\""] = "value = 0 =[log] task 0x0\n-> ";
            var b = new FileBrowser(card);
            OpResult r = await b.DeleteAsync(Folder("/bd0a/RRR"), true);
            Check.True(r.Ok, "listede yok: silindi — " + r.Message);
            Check.Equal(1, card.Commands.Count(c => c.StartsWith("xdelete ")), "silme komutu yeniden gönderilmemeli");
            r = await b.DeleteManyAsync(new[] { Folder("/bd0a/RRR") }, true);
            Check.True(r.Ok && r.Message.StartsWith("1 öğe silindi"), "çoklu silmede de: " + r.Message);
        }

        [Test]
        public async Task Silme_CevapOkunamazOgeDuruyorsaSilinmediDenir()
        {
            var card = new FakeCard();
            card.CardFiles["/bd0a/a.txt"] = new byte[5];
            card.RawReplies["rm \"/bd0a/a.txt\""] = "-> ";
            var file = new FsEntry { Name = "a.txt", FullPath = "/bd0a/a.txt", Kind = FsKind.File };
            var b = new FileBrowser(card);
            OpResult r = await b.DeleteAsync(file, false);
            Check.True(!r.Ok && r.Message.Contains("hâlâ kartta"), "duruyor: " + r.Message);
            r = await b.DeleteManyAsync(new[] { file }, false);
            Check.True(!r.Ok && r.Message.Contains("hâlâ kartta"), "çoklu silmede de: " + r.Message);
            Check.Equal(2, card.Commands.Count(c => c.StartsWith("rm ")), "silme komutu yeniden gönderilmemeli");
        }

        /// <summary>Boş cevap (silmenin gecikmiş dönüş değeri olabilir) "silindi" kanıtı değildir.</summary>
        [Test]
        public async Task Silme_ListeAlinamazsaSilindiDenmez()
        {
            var card = new FakeCard();
            card.RawReplies["xdelete \"/bd0a/RRR\""] = "-> ";
            card.RawReplies["ll \"/bd0a\""] = "value = 0 = 0x0\n-> ";
            OpResult r = await new FileBrowser(card).DeleteAsync(Folder("/bd0a/RRR"), true);
            Check.True(!r.Ok && r.Message.Contains("denetlenemedi"), "kesin olmayan sonuç: " + r.Message);
        }

        [Test]
        public async Task YenidenAdlandirma_TaramaYok()
        {
            FakeCard card = CardWithTree();
            var b = new FileBrowser(card);
            OpResult r = await b.RenameAsync(Folder("/ata0a/loglar"), "loglar2");
            Check.True(r.Ok, "yeniden adlandırma başarılı olmalı: " + r.Message);
            Check.Equal("mv \"/ata0a/loglar\", \"/ata0a/loglar2\"", card.Commands[0], "ilk komut doğrudan mv olmalı");
        }

        [Test]
        public async Task Tasima_AyniDiskteTaramaYok()
        {
            FakeCard card = CardWithTree();
            var b = new FileBrowser(card);
            OpResult r = await b.TransferAsync(Folder("/ata0a/loglar"), "/ata0a/arsiv", false);
            Check.True(r.Ok, "taşıma başarılı olmalı: " + r.Message);
            Check.True(card.Commands[0].StartsWith("mv \"/ata0a/loglar\""), "ilk komut doğrudan mv olmalı: " + card.Commands[0]);
        }

        [Test]
        public async Task Efi_KendisiVeIcindekilerKomutGondermedenReddedilir()
        {
            FakeCard card = CardWithTree();
            var b = new FileBrowser(card);
            FsEntry efi = Folder("/ata0a/EFI");
            FsEntry boot = Folder("/ata0a/EFI/BOOT");
            FsEntry file = new FsEntry { Name = "bootx64.efi", FullPath = "/ata0a/EFI/BOOT/bootx64.efi", Kind = FsKind.File };

            Check.True(!(await b.DeleteAsync(efi, true)).Ok, "EFI silinemez");
            Check.True(!(await b.DeleteAsync(boot, true)).Ok, "EFI içindeki klasör silinemez");
            Check.True(!(await b.DeleteAsync(file, false)).Ok, "EFI içindeki dosya silinemez");
            Check.True(!(await b.RenameAsync(efi, "EFI2")).Ok, "EFI yeniden adlandırılamaz");
            Check.True(!(await b.TransferAsync(boot, "/ata0a/arsiv", false)).Ok, "EFI içindeki klasör taşınamaz");
            Check.Equal(0, card.Commands.Count, "karta hiç komut gitmemeli");
            Check.True(card.CardFiles.ContainsKey("/ata0a/EFI/BOOT/bootx64.efi"), "EFI dosyası yerinde");
        }
    }
}
