# Yapılacaklar

Kullanıcılardan gelen istekler ve henüz yapılmamış fikirler burada toplanır. Uygulamanın içinde görünmez; yalnız repoda
durur.

**Nasıl kullanılır**

- Gelen her istek kısa bir notla, **kaynağı** (kimden / hangi sürümü kullanırken) ve **tarihiyle** eklenir.
- **Hatalar** (bir şey bozuk ya da işi engelliyor) beklemeden düzeltilip çıkarılır.
- **İyileştirmeler** birbiriyle ilgili olanlar bir araya gelecek şekilde gruplanır. Birkaç hafta toplandıktan sonra
  birlikte öncelik verilir; bir grup (3–5 madde, bir oturumda denenebilecek büyüklükte) bir sürüm olarak yapılır.
- Bir madde yapılınca buradan silinir; ne yapıldığı `Yardim/Gereksinimler.md`'ye (G numarası) ve sürüm notlarına yazılır.
- Bilerek yapılmamasına karar verilenler gerekçesiyle "Yapılmayacaklar"da kalır; aynı istek yeniden gelirse oradan bakılır.

---

## Hatalar

- [ ] **Kart Dosya Gezgini'nde bazı .txt dosyaları çift tıklayınca açılmıyor**
  - *Kaynak:* 1.3 kullanıcıları · 19.11.2026
  - *Nasıl çalışıyor:* **Çift tık / Enter** dosyayı telnet üzerinden okur (`copy "dosya"`) ve Vision'ın metin penceresinde
    gösterir. **Birlikte aç (Ctrl+Enter, sağ tık)** ise dosyayı kartta geçici adla (`_tkt_xxxxxxxx_<ad>`) FTP klasörüne
    kopyalar → indirir → boyutunu doğrular → salt okunur kopyayı Windows uygulamasıyla açar. Kullanıcının hangisini
    kastettiği ve hangi adımda takıldığı henüz bilinmiyor.
  - *Muhtemel nedenler:* 1 MB'tan büyük dosyada "yine de görüntülensin mi?" sorusu; telnet okumasında zaman aşımı; ad
    (Türkçe / özel karakter, boşluk, uzun ad) kartta farklı görünüp `copy`'nin başarısız olması; içerikte çok kontrol
    karakteri (renk kodlu log, UTF-16 metin) → "İkili dosya" uyarısında İptal; FTP bilgisi alınamaması.
  - *1.11'de eklenen:* Dosya açılamadığında `logs\hatalar.log`'a "DOSYA AÇILAMADI" kaydı yazılıyor (dosya yolu, boyut,
    tür, adda ASCII dışı karakter, komut, dönüş değeri, zaman aşımı, kartın cevabının ilk satırları; ikili dosya
    uyarısında vazgeçme ve FTP bilgisi alınamaması da). `FileBrowser.LogOpenFailure`.
  - *Gereken bilgi:* Kullanıcı 1.11 ile aynı dosyayı yeniden açmayı denesin; `logs\hatalar.log`'u ve dosyayı nasıl açmaya
    çalıştığını (çift tık mı, Birlikte aç mı) göndersin.
  - *Öncelik:* Hata — gruplanmayı beklemeden, bilgi gelince düzeltilir.

---

## Planlanan gruplar

### ⭐ ÖNCELİKLİ — Sürüm ve ayar taşıma (1.13)

*Kaynak:* Ali · 04.12.2026 · **Onaylandı; 1.12 mergelendikten sonra ilk iş olarak yapılacak.** Kararlar aşağıda
kesinleşmiştir, yeniden sorulmaz. Önerilen sıra: 2, 1, 3. Yeni düğme eklenmez; her şey mevcut **Yardım** menüsünde
(`MainForm.BuildHeaderButtons`).

- [ ] **1) Güncellemeden sonra "Bu sürümde neler yeni" penceresi.**
  - Sürüm notları (`release/SurumNotlari.md`) kullanım kılavuzu gibi exe'ye gömülür (bkz. `HelpDialog`, G32).
  - Son gösterilen sürüm `config.xml`'de (`AppSettings`) tutulur. Açılışta sürüm değişmişse pencere **bir kez** açılır;
    birkaç sürüm atlandıysa atlananların notları da gösterilir. Kullanıcı kapatıp devam eder.
  - Yeni kurulumda açılmaz. Ayar alanı ilk kez eklendiğinde (1.12'den güncellenen) `kartlar.xml` ya da eski ayarlar
    varsa güncelleme sayılır ve gösterilir.
  - Yardım menüsüne **Sürüm notları** satırı (isteyen sonra yine açar).
- [ ] **2) Açık kalan Vision'da yeni sürüm uyarısı.**
  - Vision açıkken arka planda ara ara (ör. 30 dk) güncelleme klasörüne bakılır (`AppUpdater.FindNewer`, açılıştaki
    denetimle aynı; erişilemezse sessiz). Kullanıcı bekletilmez.
  - Yeni sürüm varsa **Yardım** düğmesinin köşesinde telefondaki bildirim gibi **sarı nokta**. Açılır pencere yok.
  - Yardım menüsünün başında **"Yeni sürüm var: X — Güncelle…"**: bugünkü Güncelle / Şimdi değil penceresi
    (`AppUpdater.CheckAfterShown` içindeki `UpdateDialog`) açılır.
  - Menüde ayrıca **Güncellemeleri denetle** (elle).
- [ ] **3) Ayarları dışa / içe aktar** (Yardım menüsü: **Ayarları dışa aktar…**, **Ayarları içe aktar…**).
  - **Dışa aktar:** `%APPDATA%\TelnetCards` içindeki **bütün xml ve txt dosyaları** (Vision ayarları `config.xml`,
    `kartlar.xml`, `boot-kayitlari.xml`, komut geçmişleri `*.txt`) tek dosyada: `kullanici_ayarlari_YYYY-AA-GG.zip`.
    Kayıt penceresi Vision'ın klasöründe açılır. `.onceki` / `.bozuk` / `.tasinmadan-once` alınmaz.
  - **İçe aktar:** dosya seçilir; biçimi ve içindeki xml'ler denetlenir (`ConfigStore` ile okunabiliyor mu). Uygun
    değilse hata verilir ve **hiçbir şeye dokunulmaz**. Uygunsa özet gösterilir ("3 grup, 24 kart, 11 boot kaydı").
  - İçe aktarmadan önce mevcut ayarlar kendiliğinden dışa aktarılır (geri dönülebilsin).
  - **Kartlar birleştirilir:** eksik grup / kart / boot kaydı eklenir, var olanlar korunur (`ConfigStore.MergeGroups`
    ile aynı kural: grup adı + port, kart IP'si, kayıt adı).
  - **Vision ayarları da alınır** (kullanıcı kendi ayarlarını istiyor). **Komut geçmişleri de alınır** (birleştirme
    kuralı: kart başına geçmişler eklenir, yinelenen satır alınmaz).
  - Sonra Vision kendini yeniden başlatır (`AppUpdater.RestartAfterExit` gibi).

### Dosya aktarımı (1.12 adayı)

İki istek de Kart Dosya Gezgini'ndeki yükleme akışını değiştiriyor; birlikte tasarlanmalı.

- [ ] **Kart Dosya Gezgini'nde Ctrl+C / Ctrl+V ile dosya aktarımı**
  - *Kaynak:* 1.3 kullanıcıları · 19.11.2026
  - *Karar (Ali, 03.12.2026):* 1.11'e alınmadı. Sürükle-bırak ve "Bilgisayara kaydet" ihtiyacın çoğunu karşılıyor;
    otomatik güncellemeden sonra kullanıcılara hâlâ gerekli mi diye sorulacak. Konuşulan tasarım: kartta Ctrl+C
    100 MB altını hemen indirir (üstü sorulur), Vision'da Ctrl+V aynı kartta kartın `copy`'siyle, başka kartta
    indir + yükle; Ctrl+X yok.
  - *İstek:* Sürükle-bırak dışında, Windows Gezgini'nde kopyalanan dosya / klasör Vision'da Ctrl+V ile karta yüklensin;
    kartta seçilen dosyalar Ctrl+C ile kopyalanıp bilgisayarda istenen klasöre Ctrl+V ile alınsın.
  - *Not:* Karttan alma yönünde dosyanın önce karttan indirilmesi gerekir; Windows ancak ondan sonra yapıştırabilir.
    Büyük dosyada indirme ilerlemesi gösterilmeli.
- [ ] **Aynı dosyaları birden çok karta tek seferde yükleme**
  - *Kaynak:* 1.3 kullanıcıları · 19.11.2026
  - *İstek:* 5, 8 … kartı seçip dosya / klasörü bir kez bırakınca hepsine yüklensin; tek tek uğraşılmasın.
  - *Not:* Dosya FTP'ye bir kez gönderilir, her kart kendi kopyasını oradan alır (tek tek yüklemekten çok daha hızlı).
    İlerleme ve sonuç kart kart gösterilmeli; bir kartta sorun çıkarsa diğerleri devam etmeli; her kartın olay
    günlüğüne yazılmalı.
  - *Durum:* 1.10.1'den beri aynı dosya / klasör tek tek aynı anda birden çok karta atılabiliyor (FTP'de her yüklemeye
    özel geçici ad, G60). Kalan fayda: büyük dosyanın FTP'ye bir kez gitmesi ve tek bırakma. Kullanıcılara 1.10.1
    verildikten sonra hâlâ istenip istenmediği sorulacak.

### Terminalde kolaylık

- [ ] **Kütüphaneden tamamlama seri komut satırında da olsun mu?**
  - *Kaynak:* 1.11 çalışması · 01.12.2026
  - *Not:* Şimdilik yalnız Telnet (kart komut satırı ve genel komut çubuğu). Seri port çoğunlukla BIOS / boot için
    kullanılıyorsa öneriler yanıltabilir; kart açıldıktan sonra seriden VxWorks komutu yazılıyorsa işe yarar. Karar
    verilince `SerialHistoryStore.For` içinde `Library` atanır.

### Kart Dosya Gezgini

- [ ] **(Belki) Alt klasörler dahil dosya adıyla arama**
  - *Kaynak:* Kullanıcı isteği · 03.12.2026 (60 GB'lık diske tarihli adlarla kayıt alan kullanıcı)
  - *Durum:* Ek istek gelirse ele alınacak (içinde bulunulan klasörde arama zaten var: Ctrl+F).
  - *Not:* Kartın kabuğunda `find` yok; her klasör ayrı `ll` (klasör başına bir telnet gidiş-dönüşü). Sonuçlar
    geldikçe listede (Yol sütunuyla), durdurulabilir, taranan klasör sayısı şeritte. Önce sorulacak: kayıtlar tek
    klasörde mi, gün / ay alt klasörlerinde mi; dosya adı örneği; klasör başına dosya sayısı; tarih aralığıyla arama
    gerekiyor mu.

### Altyapı

- [ ] **Çok kartlı kullanımda performans**
  - *Kaynak:* Kullanıcı sorusu (tek kartta yük yok, Görev Yöneticisi'nde %0,1–0,2) · 20.11.2026
  - *İstek:* Çok kart aynı anda log basınca ekran çizimi ağırlaşmasın.
  - *Not:* Kodda bulunanlar: (1) yeni veri gelen her kartın terminali 40 ms'de bir baştan çiziliyor; (2) terminal satır
    sınırına ulaşınca her eklemede eski satırlar siliniyor (geçmişte %10 pay var, ekranda yok). Öneriler: ekranda da %10
    pay; pencere küçültülmüşken çizmemek; görünmeyen kartları daha seyrek çizmek; Sentinel sekmesi görünmüyorken
    sayfayı askıya almak. Önce 20 kartlık sahte log akışıyla ölçülmeli.

---

## Fikirler (henüz istenmedi, değerlendirilecek)

- **Break sinyali (seri):** TeraTerm'deki Control → Send break (Alt+B). Bazı kartlarda bootloader'a düşmek için
  kullanılır. Kullanılıyor mu diye soruldu, cevap bekleniyor.
- **Gerçek BIOS kaydıyla test:** TeraTerm'in ikili (binary) log kaydıyla kartın BIOS / boot manager çıktısı alınıp seri
  Ekran görünümünün testlerine eklensin.
- **Gerçek kart çıktılarıyla test:** bspBootChange, `ll` gibi komutların gerçek kart çıktıları testlere örnek olarak
  eklensin.
- **Seri pencerenin tamamı tek terminal:** Günlük / Ekran ayrımı olmadan, geçmişi tutan tek bir terminal yüzeyi
  (TeraTerm gibi). Bugünkü Ekran görünümü yetmezse değerlendirilecek; büyük iş.
- **Reboot'u kimin attığını ayırt etme:** Kartın kendi yeniden başlamasıyla başkasının attığı reboot'u ayırmak için kartta
  bir iz dosyası.
- **FTP parolasını şifreli saklama:** Boot ayarı kayıtlarındaki FTP parolası bugün `config.xml`'de düz metin; Windows'un
  kullanıcıya özel şifrelemesiyle (DPAPI) saklanabilir. Not: kayıtların başka bilgisayara taşınmasını zorlaştırır.
- **İç ağda derleme betiği:** GitHub Actions olmadan iç ağda exe'yi üretecek bir betik.

---

## Yapılmayacaklar (karar verildi)

- **Kart pencerelerini taşıma / boyutlandırma** — 1.9 beta geri bildirimi. Serbest yerleşim düzen saklama, çakışma ve
  çözünürlük sorunları getiriyor; kartlar grup ve IP sırasıyla ızgarada kalıyor, odaklanmak için Büyüt. (G58.5)
- **Yardım menüsünde ayar klasörü** — ayarlar uygulamadan değiştirilir; elle düzenlenen `config.xml` bozulup kart listesi
  boş açılabilir. (G58.6)
- **Ctrl+Shift+L tema kısayolu** — kaldırıldı; tema menüden seçilir. (G58.8)
- **Seri pencerede sağ tıkla yapıştırma (TeraTerm gibi)** — sağ tık menü açmaya devam ediyor (Telnet tarafıyla aynı,
  yanlışlıkla yapıştırmayı önler); yapıştırma Ctrl+V / Shift+Insert. (G59.9)
- **Seri pencerede hızlı tuşlar menüsü** (F2, Del, F10 … düğmeleri) — gereksiz düğme kalabalığı; tuşlar klavyeden karta
  gidiyor. (G59.5)
- **Backspace / Delete kodunun ayardan seçilmesi** — TeraTerm varsayılanlarıyla sabit (Backspace = BS, Delete = DEL).
  (G59.6)
