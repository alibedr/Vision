# Vision 1.12 — Sürüm notları

**Yayın tarihi:** 04.12.2026

Bu klasörde Vision'ın yalnız **güncel sürümü** bulunur. Eski sürümler kullanılmamalıdır: her sürüm, öncekilerin hatalarını
düzeltip iyileştirmelerini içerir.

## Kurulum

1. `Vision` klasörünü bütün olarak istediğiniz yere kopyalayın.
2. `Vision.exe`'yi çalıştırın. Kurulum gerekmez.
3. İlk açılışta uygulama turu Vision'ı adım adım tanıtır (sonra **Yardım → Uygulama turu** ile yeniden açılır).

`lib` klasörü `Vision.exe`'nin yanında kalmalıdır (Sentinel sayfası için Edge WebView2 dosyaları).

**Gereksinimler:** Windows 10/11, .NET Framework 4.6.1 veya üstü. Sentinel sayfası için Microsoft Edge WebView2 Runtime
(Windows 10/11'de genellikle yüklüdür; yoksa sayfa eski görüntüleyiciyle açılır).

Önceki bir sürümü kullanıyorsanız yeni `Vision` klasörünü eskisinin yerine koymanız yeterlidir; ayarlar, kartlar, komut
geçmişi ve boot ayarı kayıtları `%APPDATA%\TelnetCards` altında tutulduğu için korunur. Hata kayıtları ve kartların olay
günlükleri ise `Vision.exe`'nin yanındaki `logs` klasöründedir; bunları saklamak isterseniz eski `logs` klasörünü yeni
`Vision` klasörüne taşıyın.

## Bu sürümde yeni

- **Boot ayarları ikinci, görünmeyen bağlantıdan.** `bspBootChange` / `bootChange` yazınca komut terminale gitmez, Boot
  ayarları penceresi açılır. Vision karta ayrı bir telnet bağlantısı açar; kartın logları araya girmez. Bütün alanlar
  (boş olanlar dahil) önce hızlıca okunur; değere tıklayıp yerinde düzenlersiniz. **Karta uygula (Ctrl+S)** yalnız
  değişen alanları yazar, kartı yeniden okuyup doğrular. Genel komut çubuğundan açılan çok kartlı pencere de böyle.
- **Uygulamadan sonra yeniden başlatma sorusu.** Ayar doğrulanınca **Şimdi değil / Yeniden başlat / Temizleyip yeniden
  başlat** sorulur; yeniden başlatılacaksa **reboot** mu **reboot 2** mi gideceğini siz seçersiniz. Boot ayarı
  kayıtlarında da aynı.
- **Boot ayarı kayıtları daha hızlı.** "Karttaki (şu an)" sütunu, karta yazma ve kontrol etme de ikinci bağlantıyı
  kullanır.
- **Ayarlar üç dosyada.** `config.xml` (Vision ayarları), `kartlar.xml` (gruplar ve kartlar), `boot-kayitlari.xml`
  (kaydedilmiş boot ayarları). Yalnız değişen dosya yazılır; biri bozulsa diğerleri etkilenmez. Eski `config.xml`'deki
  kartlar ve kayıtlar ilk açılışta kendiliğinden taşınır (eski dosya `config.xml.tasinmadan-once` olarak saklanır).
- **Ayar yedeği.** Her dosyanın bir önceki hali (`.onceki`) saklanır; bir dosya okunamazsa Vision onu yedeğinden
  kendiliğinden geri yükler ve durum çubuğunda bildirir.
- **Güncelleme önce sorar.** Yeni sürüm bulununca **Güncelle** / **Şimdi değil** sorulur; "Şimdi değil" derseniz her
  açılışta yeniden sorar. Güncellemede ilerleme çubuğu görünür, bitince Vision kendiliğinden kapanıp yeniden açılır.
- **Yeni güncelleme klasörü:** `\\18.210.6.81\HSEIR\Vision\` (eski klasör ayarlarda yazıyorsa kendiliğinden değişir;
  büyük / küçük harf fark etmez).
- **Kart Dosya Gezgini'nde erişilemeyen cihazlar listeden kalkar.** Liste yine beklemeden gelir; ardından cihazlar arka
  planda, ikinci bağlantıdan denenir ve girilemeyenler birer birer kalkar. Alt satırda kaç cihazın gizlendiği yazar
  (üzerine gelince adları ve dönüş değerleri). **Yenile (F5)** yeniden denetler.
- **Dönüş değeri doğru okunuyor.** Kartın `value = 4294967295 = 0xffffffff` diye yazdığı `-1` artık okunuyor;
  "kartın cevabında dönüş değeri bulunamadı" yerine gerçek hata kodu görünür.
- **Sentinel log basmıyor.** Sentinel başlatılınca kartın sayfası arka planda açık tutulur (en fazla 8 kart); kart
  terminale "Browser bağlandı / bağlantısı kapandı" yazmaz. Sentinel sekmesine geçince sayfa hemen görünür.
- **Düzeltmeler:** Komut geçmişi penceresinde (Ctrl+R) sayaç yazısı düğmelerin üstüne binmez; uygulama turunun karta
  bağlanma adımı düzeltildi.

## Önemli notlar

- Vision'ı ağ klasöründen doğrudan çalıştırmayın; `Vision` klasörünü kendi bilgisayarınızda yerel bir klasöre (ör.
  Masaüstü ya da `C:\Araclar\Vision`) kopyalayıp oradan açın. Otomatik güncelleme için bu klasöre yazma izniniz olmalı
  (Program Files olmamalı).
- Seri port aynı anda yalnız bir programda açılabilir: port TeraTerm'de açıksa Vision açamaz ve bunu söyler.
- "Dosyaya kaydet" kayıtları artık `logs\TelnetLoglari` ve `logs\SeriKanalLoglari` altına gider; eski kayıtlar `logs`
  içinde kalır.
- Boot ayarı kayıtları, FTP parolası dahil kartın tüm boot alanlarını `boot-kayitlari.xml` içinde düz metin olarak
  saklar.
- Sorun bildirirken `logs\hatalar.log` dosyasını eklemeniz sorunun bulunmasını kolaylaştırır (Yardım → Log klasörünü aç).
  Kartla ilgili olayların zaman çizelgesi için terminalde sağ tık → **Olay günlüğü…**

## Önceki sürümlerde gelenler

| Sürüm | Değişiklikler |
|---|---|
| 1.11 | Otomatik güncelleme (paylaşılan klasörden açılışta); tamamlama, ↑ / ↓ ve geçmiş önce o kartın geçmişinden (kart başına kalıcı), Tab ile eşleşmeler arasında gezinme, Komut Kütüphanesi'nden öneri; terminalde arama (Ctrl+F); Kart Dosya Gezgini'nde sütuna göre sıralama ve klasörde arama; klasör silme / taşımada EFI taraması kaldırıldı; "Seri Kanal"; açılamayan dosyalar hatalar.log'a. |
| 1.10.1 | 1.10'un hata düzeltmesi: aynı dosya / klasör aynı anda birden çok karta yüklenebiliyor (FTP'de her yüklemeye özel geçici ad); aktarım pencerelerinde kartın IP'si ve adı. |
| 1.10 | Seri sekmesi TeraTerm'e yaklaştı: BIOS / boot manager tam ekran görünür (Ekran görünümü), Telnet'teki gibi alt komut satırı, F1–F12 / Home / End / PgUp / PgDn karta gider, Delete = DEL, Backspace = BS, Ctrl+C / Ctrl+V, yukarıdayken ekran kaymaz, UTF-8, çok satırlı yapıştırmada onay; ekran kayıtları `logs\TelnetLoglari` ve `logs\SeriKanalLoglari` altında; Tamam / Vazgeç pencerelerinde Enter ve Esc. |
| 1.9 | Beta geri bildirimi: bütün kartlara bspBootChange tek pencerede (kart listesi + seçilen kartın boot ekranı), boot ayarı sürerken kilitler, Çık (Ctrl+D) her zaman görünür, Temizle onayı, komut satırında tekerlekle geçmiş, ızgarada grup ve IP sırası, Yardım'da log klasörleri, ad pencerelerinde Enter, Ctrl+Shift+L kaldırıldı. |
| 1.8 | Seri sekmesi: COM portundan karta bağlantı (en fazla 12 port ızgarada, port başına ayarlar ve ad, doğrudan yazma, ayrı seri komut geçmişi). Sekmeye göre değişen ve her sekmede ayrı hatırlanan sol menü; yeni sekme sırası (Ctrl+3 Seri, Ctrl+4 Sentinel, Ctrl+5 Komut Kütüphanesi). Klasör yüklemede gidemeyen dosyalar atlanır, boyutlar doğrulanır, yüklenemeyenler olay günlüğünde tam listelenir. |
| 1.7 | Kart açılınca loglar reboot'u atana gelir: reboot'u gönderen Vision 2 sn'de bir, habersiz kopan diğerleri 30 sn bekleyip 15 sn'de bir dener. Düzeltmeler: Bağlan / Kes art arda basılınca arka planda bağlantı açık kalması; Boot ayarı kayıtları penceresi genişletilince satırların kayması. |
| 1.6 | Boot ayarı kayıtları: kartın boot ayarlarını adıyla kaydetme (kart başına en fazla 5), şu anki ayarlarla karşılaştırma, önizleme + onayla aynı ya da başka karta geri yükleme (başka kartta IP alanları atlanır), doğrulama ve yeniden başlatma önerisi; Boot ayarları penceresinden "Bu ayarları kaydet…" ve "Boot ayarı kayıtları…". Kendi gönderdiğimiz reboot'ta kırmızı uyarı yerine sarı "yeniden başlatılıyor"; kesinti ekrana ve olay günlüğüne yalnız bir kez, bağlantı gelince toplam süreyle yazılır. |
| 1.5 | Otomatik testler (her derlemede çalışır); kart başına olay günlüğü (bağlantı, reboot, boot ayarı değişiklikleri, Sentinel, dosya işlemleri, aktarımlar — süzme, arama, CSV); reboot onayında "Temizleyip yeniden başlat". |
| 1.4 | Yüksek kontrast temasından başka temaya geçişteki renk sorunu düzeltildi; reboot onay ister; kartta ve genel komut çubuğunda en fazla 5 hızlı komut; Dosya Gezgini'nde çoklu seçim (Ctrl+A, Ctrl / Shift + tık) ile toplu silme, kaydetme, taşıma / kopyalama ve sürükleme. |
| 1.3 | Klasör içindeki büyük dosyalar da parça parça yüklenir; kart içi kopyalama / taşımada ilerleme ve iptal; disk yeri denetimleri; aktarım güvenliği (aktarım sürerken komut engeli, boyut doğrulaması, bağlantı kopması ve kapanışta kartta kalanların temizlenmesi); beklenmeyen hatalarda Türkçe bildirim ve log. |
| 1.2 | Karttan büyük dosya alma (parçalı), anında iptal, anlık hıza göre kalan süre, indirmede ilerleme penceresi. |
| 1.1 | Büyük dosya yükleme: büyük dosyalar parça parça aktarılır, kopyalama süresi dosya boyutuna göre, yüklemeden önce boş alan denetimi, FAT 4 GB sınırı, yükleme ilerleme penceresi. |
| 1.0 | İlk resmî sürüm: çoklu kart telnet terminali, grup tabanlı kart yönetimi, genel komut çubuğu, bağlantı izleme ve otomatik yeniden bağlanma, Kart Dosya Gezgini, Komut Kütüphanesi, Boot ayarları penceresi, Sentinel sayfası, temalar, uygulama turu. |
