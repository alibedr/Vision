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

Şu an açık hata yok.

---

## Planlanan gruplar

### Telnet girişi: kullanıcı adı / parola (1.15, ilk öncelik)

- [ ] **Kart telnet bağlantısında kullanıcı adı / şifre sorduğunda kayıtlı hesapla otomatik giriş** — *yapıldı (surum/1.15, G65); gerçek kartla deneme bekliyor*
  - *Kaynak:* Kart tarafına güvenlik için telnet girişi eklendi (Ali ve imajı hazırlayan ekip arkadaşı) · 16–18.12.2026
  - *Kart tarafı (ekip arkadaşı, 18.12.2026):* İmajı güncellenen kartlar bağlanınca önce `Kullanici:` yazar; kullanıcı
    adı + Enter'dan sonra alt satırda `Password:`; doğru şifreyle giriş olur. Kullanıcı adı / şifre verilmezse kart
    bağlanmaz, bekler. 3 yanlış girişte bağlantıyı keser (bu sayı ileride değişebilir). İmajı güncellenmeyen kartlar
    hiçbir şey sormaz: Vision onlarda bugünkü gibi çalışır.
  - *Neden öncelikli:* Bugün böyle bir kartta kullanıcı adı / şifre komut satırından elle yazılmak zorunda; şifre
    kalıcı komut geçmişine yazılır, ↑ ve otomatik tamamlamada geri gelir. Vision'ın arka planda açtığı ikinci bağlantı
    (Boot ayarları, `BootBackground`) girişte takılır.
  - *Hesaplar (kararlar, Ali, 18.12.2026):*
    - Sayı sınırı yok (bugün 3, ileride 5 olabilir). Biri **varsayılan**; Vision kartlara bununla girer, seçim kapanıp
      açınca hatırlanır.
    - Kullanıcı adları **şifrelenmez** (ne olduğu görülebilsin); `config.xml`'de, varsayılan seçimiyle birlikte.
      Şifreler Windows'un kullanıcıya özel şifrelemesiyle (DPAPI, CurrentUser) saklanır; hash değil (Vision şifrenin
      kendisini göndermek zorunda). Hepsi `%APPDATA%\TelnetCards`'ta; Hangar dokunmaz.
    - Şifre her yerde, uzunluğundan bağımsız **sabit sayıda** yıldızla gösterilir (`••••••••`); düzenlerken alan boş
      gelir ("boş bırakılırsa aynı kalır"), kayıtlı şifre açık hâliyle hiçbir yerde gösterilmez.
    - Giriş metinleri (`Kullanici:`, `Password:`) ayar; aynı pencereden değiştirilir (imaj değişince yazılım
      değişmeden).
  - *Arayüz (karar):* Sekme değil, **"Kullanıcı Hesapları" penceresi**. Telnet sekmesinin üst çubuğunda simge + yazılı
    düğme ("Kullanıcı Hesapları"); kart penceresindeki giriş şeridinde "Hesapları aç…" bağlantısı. Pencerede: liste
    (varsayılan, kullanıcı adı, şifre ••••••••), Ekle / Düzenle / Sil, katlanır "Kartın giriş metinleri" bölümü.
  - *Giriş akışı:*
    - Bağlantının başında kullanıcı adı istemi aranır: satır başında, satır bitmemiş (kart imleçle bekliyor), büyük /
      küçük harf ve sondaki boşluk önemsiz; log satırı içinde geçen kelimeyle karışmaz. İstem gelmezse hiçbir şey
      yapılmaz.
    - Varsayılan hesap varsa kullanıcı adı, `Password:` gelince şifre gönderilir; kart penceresinde kısa "Giriş
      yapılıyor (ad)…".
    - Kayıtlı hesap yoksa hiçbir şey gönderilmez, kart bekler; sarı şerit: "Kart kullanıcı adı / şifre istiyor; kayıtlı
      hesap yok — Hesapları aç…".
    - Yanlış şifre (istem yeniden geldi): Vision her bağlantıda kendiliğinden **en fazla bir** deneme yapar, ikinciyi
      yalnız kullanıcı başka hesap seçince; kırmızı şerit "Giriş reddedildi (ad) — Başka hesapla dene…". **Kalan
      deneme hakkı yazılmaz** (kartın sınırı değişebilir).
    - Şifre ekrana, komut geçmişine, log dosyalarına, olay günlüğüne yazılmaz; olay günlüğünde yalnız "Giriş yapıldı /
      reddedildi (ad)".
    - Kopma / reboot sonrası yeniden bağlanmada giriş sessizce otomatik; Boot ayarlarının ikinci bağlantısı da aynı
      hesapla girer. Seri kanal kapsam dışı.
    - Ayar dışa aktarmada kullanıcı adları, varsayılan seçimi ve giriş metinleri gider; şifreler gitmez (başka
      bilgisayarda çözülemez).
  - *Adımlar:* (1) saklama + pencere, (2) giriş akışı + sahte kartla testler, (3) kart penceresi şeritleri,
    (4) Boot ayarları bağlantısı, dışa aktarma, belgeler, (5) gerçek kartla deneme.
  - *Açık sorular → kararlar (Ali, 18.12.2026):* Şimdilik tek hesap kümesi; kart / grup bazında gerekirse söylenecek.
    Kartın şifreyi ekrana geri yazıp yazmadığı bilinmiyor; şimdilik ele alınmadı. Doğru girişten sonra ek bir şey
    yapılmaz; yanlış girişte uyarı yeterli.
  - *Bilinmesi gereken:* Telnet kullanıcı adı / şifreyi ağda şifresiz gönderir; diskteki şifreleme bunu kapatmaz.

### Dosya aktarımı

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

- [ ] **(Ekibe sorulacak) "Dönüş değerlerini ayır" paneliyle birlikte kaldırılsın mı?**
  - *Kaynak:* Ali · 11.12.2026
  - *Durum:* Ali kapalı kullanıyor, son dönemde ihtiyaç duymadı. Varsayılan açık olduğu için başkaları farkında
    olmadan kullanıyor olabilir.
  - *Önce:* Ekibe sorulacak: "Kart penceresindeki Dönüş paneline bakan var mı?"
  - *Kimse kullanmıyorsa:* Düğme, kart başına Dönüş paneli ve ayıklama (`CommandResponses`,
    `SeparateReturnValues`, G17.8) kaldırılır; `config.xml`'deki değer yok sayılır. Dönüş değerleri terminalde
    komutun altında kalır.
  - *Kullanan çıkarsa:* Özellik kalır, düğme üst çubuktan Dönüş panelinin içine taşınır.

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
  - *Durum (Ali, 18.12.2026):* Bekliyor. Şalter ayrı uygulama olarak mı kalacak, Vision'a mı alınacak, ileride karar
    verilecek.

### Güncelleme (1.15, telnet girişinden sonra)

- [ ] **Otomatik güncellemeyi kaldırmak (uygulamalar Hangar'dan dağıtılacak)**
  - *Kaynak:* Ali · 18.12.2026
  - *Karar:* Bütün uygulamalar insanlara Hangar üzerinden dağıtılacak; güncellemeyi de Hangar yapacak. Vision'a güncelleme
    için ek bir şey konmayacak. 1.15'te Hangar 1.0 ile birlikte duyurulacak. **Sıra:** önce telnet girişi, sonra bu.
  - *Hangar nasıl çalışıyor (Hangar reposu, `ilk-surum` dalı):* ortak klasördeki uygulama klasörünü
    (`\\18.210.6.81\HangarUygulamalari\Vision`: içinde doğrudan `Vision.exe` ve `lib`) `%LOCALAPPDATA%\Hangar\Uygulamalar\vision`'a
    kopyalar; güncellemede klasörün **tamamını** yenisiyle değiştirir, eskisini yedeğe alır ("Önceki sürüme dön", bir
    adım). Uygulama açıkken güncellemez ("önce kapatın"); yeni sürümü bildirimle haber verir, isteyen günceller.
    Ayarlar `%APPDATA%\TelnetCards`'ta olduğu için etkilenmez.
  - *Kaldırılacaklar (G61 ve sonrası):*
    - Açılışta ve günde bir `\\18.210.6.81\HSEIR\Vision\`'da yeni sürüm arama (`AppUpdate.cs`: `AppUpdater`,
      `UpdateWatcher`).
    - "Vision 1.x hazır, şimdi güncellensin mi?" sorusu, ilerleme penceresi, dosyaları kopyalayıp değiştirme, `.eski`
      temizliği, güncellemeden sonra yeniden başlatma (`--bekle=`).
    - **Yardım → Güncellemeleri denetle**, menüdeki "Yeni sürüm var — Güncelle…" satırı, Yardım düğmesindeki sarı nokta.
    - `config.xml`'deki `GuncellemeKlasoru` (okunurken yok sayılır, açılışta artık yazılmaz).
    - `UpdateTests`, kılavuzdaki "Güncelleme" bölümü, turdaki ilgili cümleler.
  - *Kalacaklar:*
    - **"Bu sürümde neler yeni" penceresi** ve **Yardım → Sürüm notları** (Ali, 18.12.2026): sürüm notları
      (`release/SurumNotlari.md`) bugünkü gibi exe'nin içine gömülü; pencere yalnız sürüm numarasının değiştiğine
      bakıyor, Hangar'la gelen sürümde de açılır.
    - **Ayarları dışa / içe aktarma** ve içe aktardıktan sonra Vision'ın kendini yeniden başlatması (Ali, 18.12.2026:
      güncellemeye bağlı olmamalı). Bugün güncelleyicinin yeniden başlatma kodunu (`AppUpdater.RestartAfterExit`,
      `RestartIfRequested`, `--bekle=`) kullanıyor; bu parça güncelleyiciden ayrılıp ayar aktarmanın içinde tutulur.
  - *Exe'nin yanından taşınacaklar* (Hangar klasörü her güncellemede değiştirdiği için; Ali, 18.12.2026: onaylandı):
    - `logs` klasörü: `hatalar.log`, kartların **olay günlükleri** (`logs\olaylar`), terminal kayıtları →
      `%APPDATA%\TelnetCards\logs`.
    - Ayar içe aktarmadan önce alınan otomatik yedek (bugün exe'nin yanına yazılıyor) → aynı yere.
    - İlk açılışta exe'nin yanında eski `logs` varsa içindekiler yeni yere kopyalanır; aynı adlı dosyanın üzerine
      yazılmaz, eskisi yerinde bırakılır.
    - **Yardım → Log klasörünü aç / Olay günlükleri klasörünü aç** yeni yeri açar.
    - Not: kullanıcının eskiden kendi koyduğu ayrı klasördeki Vision'ın logları orada kalır (Hangar'dan kurulan Vision
      o klasörü bilemez); gerekirse elle kopyalanır — Hangar duyurusunda bir satır.
  - *Belgeler:* `release-process.md`: zip'in içeriği `\\18.210.6.81\HangarUygulamalari\Vision`'a doğrudan konur
    (sürüm alt klasörü yok). Gereksinimler'e yeni G bölümü, G61 maddeleri "kaldırıldı". Sürüm notlarına: "Vision artık
    Hangar üzerinden güncelleniyor."
  - *Geçiş planı (konuşuldu, 18.12.2026):*
    - Hangar duyurusundan önce ortak klasöre **1.14.1** konur; ilk kurulum 1.14.1 olur, 1.15 bunun üzerine güncelleme
      olarak gelir — böylece 1.15'te sorun çıkarsa Hangar'ın "Önceki sürüme dön"ü baştan çalışır (ilk kurulumda yedek
      yok). 1.14.1'in kendi güncelleyicisi eski klasöre bakar, orada yenisi olmadığı için zararsız.
    - Eski paylaşılan klasör (`HSEIR\Vision`) 1.14.1'de bırakılır, oraya 1.15 konmaz: eski kopyalar sessizce
      güncellenmez, kullanıcılar Hangar'a yönelir. Ayarlar `%APPDATA%`'da olduğu için Hangar'dan kurulan Vision onları
      olduğu gibi görür.
    - Duyurudan önce 2–3 kişiyle pilot: Hangar'ı kur, Vision'ı aç, ayarlar geldi mi, bir güncelleme ve "önceki sürüme
      dön".
    - Telnet girişi gecikirse bu iş tek başına 1.15 olabilir, giriş 1.16'ya kalır (Hangar duyurusu beklemesin).
  - *Hazırlık:* Vision'ın kendi güncellemesi Hangar dağıtıma hazır olduğunda kaldırılır; önce kaldırılırsa arada kalan
    kullanıcılar yeni sürüme ulaşamaz, Hangar'dan kurulan bir Vision'ın kendini güncellemeye çalışması da Hangar'ın
    klasörüyle çakışır.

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

- **Kart Dosya Gezgini'nde Ctrl+C / Ctrl+V ile dosya aktarımı** — 1.3 kullanıcı isteği; sürükle-bırak ve "Bilgisayara
  kaydet" yetiyor. (Ali, 18.12.2026)
- **Kart Dosya Gezgini'nde alt klasörler dahil dosya adıyla arama** — içinde bulunulan klasörde arama (Ctrl+F) yetiyor;
  kartta `find` olmadığı için her klasör ayrı taranmak zorundaydı. (Ali, 18.12.2026)
- **Seri komut satırında kütüphaneden tamamlama** — tamamlama yalnız Telnet'te (kart komut satırı, genel komut çubuğu)
  kalıyor. (Ali, 18.12.2026)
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
