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

### Telnet girişi: kullanıcı adı / parola (1.15 adayı, 1.14'ten sonra)

- [ ] **Kart telnet bağlantısında kullanıcı adı / parola sorduğunda kayıtlı bilgiyle otomatik giriş**
  - *Kaynak:* Kart tarafına güvenlik için telnet girişi eklendi; Vision'a entegre edilmesi istendi · 16.12.2026
  - *Neden öncelikli:* Bugün böyle bir kartta kullanıcı adı / parola komut satırından elle yazılmak zorunda; parola
    düz metin olarak kalıcı komut geçmişine yazılır, ↑ ve otomatik tamamlamada geri gelir. Vision'ın arka planda
    açtığı ikinci bağlantı (Boot ayarları, `BootBackground`) girişte takılır ve hata verir.
  - *Saklama:*
    - Kart başına kullanıcı adı / parola; grup başına varsayılan, kart kendi bilgisiyle ezebilir.
    - Ayrı bir dosyada (ör. `kimlik.dat`), Windows'un kullanıcıya özel şifrelemesiyle (DPAPI, `ProtectedData`,
      CurrentUser): dosyayı başka bilgisayara / Windows kullanıcısına kopyalayan çözemez. `config.xml` /
      `kartlar.xml`'e düz metin yazılmaz.
    - Hash kullanılmaz: hash tek yönlüdür, Vision parolanın kendisini karta göndermek zorunda.
    - Parola alanı yıldızlı; kaydedildikten sonra açık hâli gösterilmez, yalnız değiştirilir.
  - *Giriş akışı:*
    - Bağlantının ilk saniyelerinde giriş istemi aranır (kullanıcı adı, sonra parola istemi); kayıtlı bilgi
      gönderilir. Sormayan kartta hiçbir şey yapılmaz (bugünkü kartlar etkilenmez).
    - Kayıtlı bilgi yoksa küçük bir pencere: kullanıcı adı, parola, "bu kart için kaydet". Parola komut satırından
      geçmez.
    - Parola ekrana, komut geçmişine, terminal log dosyasına, olay günlüğüne, `hatalar.log`'a yazılmaz; olay
      günlüğünde yalnız "giriş yapıldı / reddedildi".
    - Yanlış parola: istem yeniden gelirse ikinci kez denenmez; bağlantı durur, "parola reddedildi" uyarısı ve
      pencere. Sürekli parola gönderme / kartta hesap kilitleme olmamalı (AxisView'daki durum).
    - Kendiliğinden yeniden bağlanmada (reboot sonrası dahil) giriş sessizce, otomatik yapılır.
    - Bütün telnet bağlantıları aynı giriş kodunu kullanır: `CardSession` ve `BootBackground`.
  - *Kenar durumları:* Ayar dışa aktarmada (`SettingsTransfer`) parolalar pakete konmaz (başka bilgisayarda
    çözülemez), kullanıcı adları gider; parola ilk bağlantıda sorulur. Seri kanal kapsam dışı.
  - *Testler:* Sahte telnet sunucusuna giriş istemi: doğru parolayla giriş, yanlışta tek deneme ve durma, yeniden
    bağlanmada otomatik giriş, ikinci bağlantıda giriş, parolanın hiçbir çıktıda görünmemesi.
  - *Önce gereken:* Gerçek kartın giriş ekranı örneği (Ali paylaşacak): istemlerin tam metni, yanlış parolada kartın
    cevabı, kaç denemeden sonra bağlantıyı kestiği.
  - *Açık soru:* Bilgiler kart ekle / düzenle ve grup penceresinde mi (önerilen, az düğme), yoksa ayrı bir "Kimlik
    bilgileri" panelinde mi tutulsun?
  - *Bilinmesi gereken:* Telnet kullanıcı adı / parolayı ağda şifresiz gönderir; diskteki şifreleme bunu kapatmaz.
  - *Kapsam dışı:* Boot kayıtlarındaki FTP parolasının şifrelenmesi (Fikirler'de) — ayrı iş, sonra.
  - *Dipnot:* Taslak madde (16.12.2026). Gerçek kart örneği ve ekipten gelecek geri bildirimlerle üzerinde
    düzeltmeler ve güncellemeler yapılacak; işe başlamadan önce son hâli birlikte gözden geçirilecek.

### Dosya aktarımı (1.12 adayı)

İlk iki istek Kart Dosya Gezgini'ndeki yükleme akışını değiştiriyor; birlikte tasarlanmalı.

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
- [ ] **Karttan almada cevabı okunamayan kopya yeniden denensin; çoklu almada hatalı dosya atlanıp devam edilsin**
  - *Kaynak:* Kod incelemesi (Ali) · 22.12.2026; 1.10.1 kullanan bir kullanıcının çoklu dosya **yükleme** sorununa
    bakılırken görüldü. Kullanıcının sorunu bu değil: o yükleme yönünde, bu madde karttan bilgisayara alma yönünde.
  - *Bugün (1.15):*
    - Yüklemede kartın `copy` cevabında dönüş değeri okunamazsa kopya bir kez daha denenir (`ExecCopyAsync`, G66.5).
      Karttan almada (`FetchCopyCoreAsync`) bu yok: ilk seferde "FTP konumuna kopyalanamadı: kartın cevabında dönüş
      değeri bulunamadı" hatası verilir.
    - Birden çok dosya / klasör alınırken ilk hatada durulur, kalan dosyalar alınmaz (`DownloadManyToAsync`; klasör
      sürüklemede `FileExplorerView.DragOut.cs`).
  - *İstek:* Karttan almada da `ExecCopyAsync` kullanılsın. Çoklu almada alınamayan dosya atlansın, kalanlar alınsın;
    sonunda yüklemedeki gibi alınamayanlar nedenleriyle listelensin.
  - *Dikkat:* İptal ve bağlantı kopması yine hepsini durdurmalı. Eksik klasör tam alınmış gibi gösterilmemeli.
    Kopya başarısız olursa FTP'de yarım `_tkt_…` dosyası kalabilir (bugün yalnız başarılı kopyadan sonra siliniyor);
    o da temizlenmeli.
  - *Testler:* Sahte kartla: ilk cevapta dönüş değeri yok, ikincide var; üç dosyadan ortadaki alınamıyor.

### Terminalde kolaylık

- [ ] **Kütüphaneden tamamlama seri komut satırında da olsun mu?**
  - *Kaynak:* 1.11 çalışması · 01.12.2026
  - *Not:* Şimdilik yalnız Telnet (kart komut satırı ve genel komut çubuğu). Seri port çoğunlukla BIOS / boot için
    kullanılıyorsa öneriler yanıltabilir; kart açıldıktan sonra seriden VxWorks komutu yazılıyorsa işe yarar. Karar
    verilince `SerialHistoryStore.For` içinde `Library` atanır.


- [ ] **(Ekibe sorulacak) "Dönüş değerlerini ayır" paneliyle birlikte kaldırılsın mı?**
  - *Kaynak:* Ali · 11.12.2026
  - *Durum:* Ali kapalı kullanıyor, son dönemde ihtiyaç duymadı. Varsayılan açık olduğu için başkaları farkında
    olmadan kullanıyor olabilir.
  - *Önce:* Ekibe sorulacak: "Kart penceresindeki Dönüş paneline bakan var mı?"
  - *Kimse kullanmıyorsa:* Düğme, kart başına Dönüş paneli ve ayıklama (`CommandResponses`,
    `SeparateReturnValues`, G17.8) kaldırılır; `config.xml`'deki değer yok sayılır. Dönüş değerleri terminalde
    komutun altında kalır.
  - *Kullanan çıkarsa:* Özellik kalır, düğme üst çubuktan Dönüş panelinin içine taşınır.

### Kart Dosya Gezgini

- [ ] **Dosya Gezgini komutları kendi telnet bağlantısından gitsin**
  - *Kaynak:* Ali · 24.12.2026
  - *Sorun:* Kartta bir şey çalışırken Dosya Gezgini'nde işlem yapılınca bazen dönüş değeri gelmiyor. Bugün gezgin
    terminalle aynı bağlantıyı kullanıyor (`CardSession.ExecuteAsync`). Muhtemel nedenler: kartın logları `value = …`
    satırına karışıyor; terminaldeki uzun komut yüzünden kabuk meşgul. Hangisi olduğu henüz doğrulanmadı.
  - *Tasarım:*
    - Gezginin bütün komutları görünmeyen ayrı bir bağlantıdan gider; terminal ana bağlantıda kalır. Kartın logları
      ilk oturuma gittiği için gezginin cevaplarına karışmaz (boot ayarlarında gerçek kartta görüldü, G62.1).
    - Karta bağlanınca, ana bağlantının hemen ardından arka planda kendiliğinden açılır (karar: Ali, 24.12.2026); kart
      kopana / bağlantı kesilene kadar açık kalır, kapanırken `logout` gönderilir.
    - Her zaman önce ana bağlantı kurulur. Ana bağlantı kopunca gezgininki de kapatılır; yoksa kartın logları ona
      gidebilir (G53).
    - Aktarım sürerken terminal kilidi (`TransferActive`, G42.10) aynen kalır (karar: Ali).
    - Boot ayarları ve cihaz denetimi (`BackgroundBootConsole`) ayrı bağlantısında kalır; üçüncü oturum açılabilir
      (karar: Ali). Oturum sayısı sorun değil: aynı karta aynı anda 7–8 oturum açılıp denendi (Ali).
    - Ayrı bağlantı açılamazsa bugünkü gibi ana bağlantı kullanılır.
    - Zaman aşımında silme / kopyalama körlemesine yinelenmez; önce kartta sonucu denetlenir (G66.5, G66.6).
  - *Dikkat:* Yarım kalan aktarımın temizliği (`AddCleanup`, G42.8) gezginin bağlantısı tek başına koparsa da çalışmalı.
    Telnet girişi (kullanıcı adı / parola) maddesi yapılırsa bu bağlantı da aynı giriş kodunu kullanmalı.
  - *Önce kartta denenecek:* Terminalde uzun bir komut çalışırken ve yoğun log akarken ikinci oturumdan `ll` cevap
    veriyor mu, `value = …` satırı temiz geliyor mu? Kartın işlemcisi / diski tamamen meşgulse ayrı bağlantı çözmez.
  - *Testler:* Sahte kartla: ana oturumda log akarken ve komut sürerken gezgin komutu; ikinci bağlantı reddedilince ana
    bağlantıya dönüş; ana bağlantı kopunca ikincinin kapanması; yeniden bağlanmada sıra.
  - *Belgeler:* D1 kararı, `AGENTS.md`'deki tek bağlantı kuralı ve kullanım kılavuzundaki "ayrı bağlantı açmaz" notu
    güncellenecek.
- [ ] **(Belki) Alt klasörler dahil dosya adıyla arama**
  - *Kaynak:* Kullanıcı isteği · 03.12.2026 (60 GB'lık diske tarihli adlarla kayıt alan kullanıcı)
  - *Durum:* Ek istek gelirse ele alınacak (içinde bulunulan klasörde arama zaten var: Ctrl+F).
  - *Not:* Kartın kabuğunda `find` yok; her klasör ayrı `ll` (klasör başına bir telnet gidiş-dönüşü). Sonuçlar
    geldikçe listede (Yol sütunuyla), durdurulabilir, taranan klasör sayısı şeritte. Önce sorulacak: kayıtlar tek
    klasörde mi, gün / ay alt klasörlerinde mi; dosya adı örneği; klasör başına dosya sayısı; tarih aralığıyla arama
    gerekiyor mu.

### PDU sekmesi (Şalter'in Vision'a taşınması)

- [ ] **Şalter'in yaptıklarını Vision'da ayrı bir "PDU" sekmesine almak; Şalter'i kaldırmak**
  - *Kaynak:* Ekip içi görüşme (Ali) · 11.12.2026
  - *İstek:* Vision'da kartlarla çalışırken PDU üzerinden güç açıp kapatmak için ayrı bir uygulama (Şalter) açılmasın.
    Hangar bütün uygulamaları bir arada gösteriyor; buna rağmen kart işiyle güç işini tek yerde toplamak isteniyor.
  - *Kapsam:* Sentinel ve Kart Dosya Gezgini gibi ayrı bir sekme. Şalter'deki mantık birebir gösterilir; yeni özellik
    eklenmez. Telnet ekranına dokunulmaz (kart penceresine güç düğmesi eklenmez).
  - *Tasarım notları:*
    - PDU kodu Vision içinde ayrı bir modül olarak durur; Vision'ın geri kalanına bağımlı olmaz.
    - Şalter'den önceki PDU uygulaması sürekli exception verip kapanıyordu; Şalter bu yüzden yazıldı. PDU modülündeki
      bir hata Vision'ı (açık telnet / seri oturumlarını) düşürmemeli: her PDU işlemi kendi hata yakalamasıyla, hata
      sekmede mesaj olarak görünür.
    - PDU bağlantıları zaman aşımlı ve arka planda; erişilemeyen bir PDU arayüzü dondurmamalı.
    - Yetki tanımı yok: herkes kendi PDU'suna bağlanıp kontrol eder.
    - Kapatma / power cycle öncesinde PDU adı (IP) ve priz numarasını gösteren onay penceresi (yanlış PDU / prize işlem
      yapmayı önlemek için).
  - *Geçiş:* Bir süre Şalter ile birlikte kullanılır; sekme sorunsuz çalışınca Hangar'daki Şalter kaldırılır.
  - *Açık soru:* PDU işlemleri için olay günlüğü (kim, ne zaman, hangi PDU / prizde ne yaptı) tutulsun mu? Karar
    verilmedi.
  - *Önce gereken:* Şalter'in kaynak kodu ve kullandığı PDU modeli / bağlantı yöntemi (Vision reposunda yok).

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
