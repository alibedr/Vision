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
- [ ] **Reboot gönderilince ekran hemen "yeniden başlatılıyor" durumuna geçmeli**
  - *Kaynak:* Ali · 11.12.2026
  - *Sorun:* Reboot düğmesine basılınca ekran bir süre daha açık kalıyor, bağlantı denetimi sürüyor; bağlantının
    düştüğü anlaşılınca "yeniden başlatılıyor" uyarısıyla ekran dokunulmaz oluyor. Oysa kart reboot'u alınca doğrudan
    soft reset atar, bağlantı o an gider.
  - *Nasıl çalışıyor:* `CardSession` reboot komutunun gönderildiği anı zaten saklıyor (`_plannedRebootUtc`, G52.1),
    ama `CardState.Rebooting`'e ancak TCP bağlantısı düşünce (`OnClientDisconnected`) geçiyor.
  - *İstenen:* Komut gönderilir gönderilmez durum "yeniden başlatılıyor" olur, giriş kapanır ve karttan gelen veri
    artık ekrana yazılmaz (kartın kapanırken bastıkları akmaz).
  - *Dikkat:* Yeniden bağlanma denemeleri (G53) yine bağlantı gerçekten düştükten sonra başlar; yoksa daha kapanmamış
    karta bağlanılabilir. Komut gidip kart kopmazsa (ör. reboot o kabukta çalışmadı) ~20 sn sonra "reboot gönderildi
    ama kart yeniden başlamadı" uyarısıyla normale dönülür ve o arada karttan gelen çıktı ekrana basılır.
  - *Kapsam:* Kart reboot düğmesi, genel komut çubuğundaki reboot, terminalden / hızlı komuttan yazılan reboot
    komutları (`IsRebootCommand`).
- [ ] **"Temizleyip yeniden başlat"ta ekranda `reboot` yazısı kalıyor**
  - *Kaynak:* Ali · 11.12.2026
  - *Sorun:* `CardView.RunRebootAsync` önce ekranı temizliyor (`ClearTerminal`), sonra reboot'u gönderiyor; kartın
    yankıladığı `reboot` satırı temiz ekrana düşüyor.
  - *İstenen:* Önce reboot gönderilir (ekran bir üstteki maddedeki gibi veri yazmayı bırakır), sonra temizlenir.
    Genel komut çubuğunda da aynı sıra (`GlobalCommandBar.RunRebootAsync`, G50.2). Bir üstteki maddeyle birlikte
    yapılmalı.
- [ ] **Fareyle seçim yaparken yeni satır gelince seçim bozuluyor (Telnet ekranı)**
  - *Kaynak:* Ali · 14.12.2026
  - *Sorun:* Kopyalamak için sol tık basılı satırlar seçilirken karta yeni satır düşerse ekran kaymıyor, alttaki
    "yeni satırlar" sayacı artıyor, ama o ana kadarki seçim gidiyor ve seçim farenin son kaldığı yerden yeniden
    başlıyor. Satırlar art arda gelince seçim her seferinde yarım kalıyor ya da sıfırlanıyor.
  - *Nedeni:* `CardView.AppendOutputInner` ekleme sırasında seçimi kaydedip programla geri koyuyor
    (`_output.Select`); fare tuşu basılıyken bu, Windows'un sürükleyerek seçme durumunu (seçimin başlangıç noktası)
    sıfırlıyor.
  - *İstenen:* Fare tuşu terminalde basılı tutulurken gelen veri ekrana eklenmez, bekletilir; fare bırakılınca
    birlikte eklenir (hiçbir şey kaybolmaz; terminal log dosyası bağlantı tarafında yazıldığı için etkilenmez).
    Bekleyen satırlar "↓ Yeni satırlar (N)" göstergesinde sayılmaya devam eder.
  - *Ayrıca:* Seri terminalde de aynı durum var mı bakılmalı.
- [ ] **Sol menü listelerinde yanıp sönme (Komut Kütüphanesi ve Telnet kart ağacı)**
  - *Kaynak:* Ali · 14.12.2026
  - *Sorun:* Komut Kütüphanesi'nde seçili komut varken fare diğer komutların üzerinde gezdirilince seçili satır
    yanıp sönüyor gibi görünüyor. Telnet sekmesinde sol menüde başka bir gruba / karta tıklanınca hem önceki seçili
    hem yeni tıklanan yanıp sönüyor; geçiş yumuşak değil.
  - *Muhtemel nedeni:* İki liste de sahibi çizilen (owner-draw) Windows denetimi; satır yeniden çizilirken önce zemin
    siliniyor sonra çiziliyor, arada çift tampon yok.
    - Kart ağacı (`CardExplorer.ExplorerTree`): `SetStyle(OptimizedDoubleBuffer)` TreeView'da etkisiz; TreeView'ın
      kendi çift tamponu (`TVS_EX_DOUBLEBUFFER`, `TVM_SETEXTENDEDSTYLE`) açılmalı.
    - Komut Kütüphanesi (`CommandLibraryView.TreeListBox`): liste kutusunda çift tampon yok; eklenmeli ve fare
      gezerken yalnız değişen satırların (eski / yeni üzerine gelinen) çizildiği doğrulanmalı.
  - *Not:* Aynı yöntemle birlikte yapılır. Titreme Windows'a özgü; düzeltme gerçek bilgisayarda gözle doğrulanmalı.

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
- [ ] **Ctrl+Backspace ile kelime silme (ve Ctrl+Delete)**
  - *Kaynak:* Ali · 11.12.2026
  - *İstek:* Komut yazma ve arama satırlarında Ctrl+Backspace imlecin solundaki kelimeyi silsin; Ctrl+Delete de
    sağındakini.
  - *Not:* Windows metin kutusu bunu kendisi yapmıyor, kutucuk gibi görünen bir karakter ekliyor; ayrıca ele alınmalı.
    Kelime sınırı yalnız boşluk değil: `/`, `\`, `.`, `"` gibi işaretlerde de durur (VS Code / Windows Gezgini gibi),
    böylece `cd /ata0a/loglar/2026`'da yol parça parça silinir.
  - *Kapsam:* Kart komut satırı, genel komut çubuğu, seri komut satırı, bütün arama kutuları (terminal Ctrl+F, Dosya
    Gezgini araması, geçmiş penceresi). Seri ekran görünümü hariç: orada tuşlar doğrudan karta gidiyor.


- [ ] **"Yerel eko" düğmesi kaldırılsın; davranış her zaman kapalı**
  - *Kaynak:* Ali · 11.12.2026
  - *Neden:* Düğme, komutu yankılamayan cihazlar için (klasik terminal ayarı). Kartlar komutu kendisi yankılıyor;
    Ali hep kapalı kullanıyor, ekran düzgün. Kapalıyken ekranda kartın gerçekten aldığı görünür, Vision'ın ayıklama
    katmanı (`EchoFilter`, G4.3) devreye girmez.
  - *Önce:* Varsayılan bugün açık. Bir iki kişi kendi kartında kapatıp denesin (komut ekranda bir kez görünüyor mu).
  - *Yapılacak:* Üst çubuktan `_echo` kalkar; `config.xml`'deki `LocalEcho` okunur ama yok sayılır (eski ayarlar
    bozulmaz). Kullanım kılavuzu ("Yerel eko" bölümü, sorun giderme satırı) ve tur güncellenir. Zaman damgası
    düğmesi yerinde kalır.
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

### Sentinel

- [ ] **Kart bağlantısı kopunca Sentinel sayfası kapanmasın, son hâliyle kalsın**
  - *Kaynak:* Ali ve ekip arkadaşı denedi · 11.12.2026
  - *İstek:* Sentinel'in asıl işi karta bir şey olduğunda bakabilmek. Edge'de açılan Sentinel sayfası kart gidince
    açık kalıyor; oturum sürmese de sayfada gezilip soketlere, task durumlarına, en son kalan bilgiye bakılabiliyor.
    Vision'da ise kart kopunca sayfa da gidiyor. Vision'da da Edge'deki gibi olmalı.
  - *Nasıl çalışıyor:* `SentinelView.ManagePages` yalnız bağlı kartların sayfasını açık tutuyor; kopan kartın sayfası
    `CloseSlot` ile kapanıyor, kart listeden de çıkıyor (`ConnectedRows`). Vision da Edge motorunu (WebView2)
    kullandığı için sayfa kapatılmazsa Edge'deki davranış elde edilir.
  - *İstenen:*
    - Beklenmeyen kopmada ve reboot'ta sayfa kapatılmaz; üstünde "Kart bağlantısı koptu — ss:dd:sn'deki son görüntü"
      şeridi görünür (donmuş veri canlı sanılmasın).
    - Kart listede "koptu" durumuyla kalır.
    - Kart geri gelince sayfa kendiliğinden yenilenmez (hatanın izi kaybolmasın); Sentinel yeniden başlatılınca ya da
      elle yenileyince (F5) canlı sayfaya dönülür.
    - Eski görüntüleyicide (WebView2 yok) 2 sn'lik yeniden yükleme kopmadan sonra durur, yoksa sayfa boşalır.
    - Kullanıcı Sentinel'i kendisi durdurursa sayfa bugünkü gibi kapanır.
  - *İlgili:* G28.6, G28.8 (arka planda en fazla 8 sayfa; donmuş sayfaların bu sınıra nasıl sayılacağı belirlenmeli).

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
