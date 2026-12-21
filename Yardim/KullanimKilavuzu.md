# Kullanım Kılavuzu

Vision; donanım kartlarına telnet ile bağlanmak, kartlara komut göndermek, birden çok kartın çıktısını aynı anda izlemek ve kartların dosya sistemini gezmek için geliştirilmiş bir masaüstü uygulamasıdır.

> Bu belge uygulamanın içine gömülüdür; her Vision sürümü kendi kılavuzunu gösterir. Kaynağı projede `Yardim\KullanimKilavuzu.md` dosyasıdır.

## Uygulama turu

Vision ilk açıldığında **uygulama turu** başlar: ekran kararır, anlatılan bölüm aydınlık kalıp çerçevelenir ve yanında bir açıklama balonu çıkar. Tur uygulamayı **adım adım, sizinle birlikte** gezer:

1. **Kart ekleme:** Kart Ekle'ye basmanız istenir; açılan pencerede grup adı, Telnet portu, başlangıç IP'si, kart sayısı, Sıralı doldur ve IP listesi tek tek anlatılır; alanları kendi kartınıza göre doldurup **Grubu Oluştur**'a basarsınız.
2. **Bağlanma:** Kart Gezgini anlatılır, eklediğiniz karta çift tıklayıp bağlanmanız istenir.
3. **Kart penceresi:** ad / grup, bağlı kalma süresi, RX / TX ışıkları, durum şeridi, Bağlan / Kes, Dosyaya kaydet, Temizle, Büyüt, Kapat, çıktı alanı, dönüş değerleri, komut satırı, komut geçmişi, Gönder, hızlı komut, reboot ve Sentinel düğmeleri tek tek gösterilir; durum renkleri (reboot sonrası sarı "yeniden başlatılıyor" dahil) ve kopmanın bir kez yazılıp toplam sürenin verildiği anlatılır.
4. **Boot ayarları:** kartınıza uygun olarak `bspBootChange` ya da `bootChange` yazmanız istenir; açılan Boot ayarları penceresinin bölümleri (durum, sorulan alan, yeni değer, alan düğmeleri, alan listesi, araya giren loglar) anlatılır; alt banttaki **Bu ayarları kaydet…** ve **Boot ayarı kayıtları…** düğmeleri gösterilir, pencereyi kapatınca tur sürer.
5. **Renklendirme ve sağ tık menüsü:** terminalde bir kelime seçip sağ tık → Renklendir ile bir renk seçmeniz istenir; ardından aynı menüdeki **Boot ayarı kayıtları…** (kaydet, karşılaştır, geri yükle) ve **Olay günlüğü…** (kartın zaman çizelgesi) ayrı adımlarda anlatılır; ikisinin Kart Gezgini'nde karta sağ tıklayınca da açıldığı söylenir.
6. Terminal ayarları ve genel komut çubuğu (genel bspBootChange penceresi dahil).
7. **Kart Dosya Gezgini** bağlandığınız kartla açılır: kart seçimi, adres çubuğu / Geri / Yenile, cihaz listesi ve disk alanı, Yeni klasör, Yükle, FTP ayarları, Ham cevap; bir öğeye sağ tıklamanız istenir ve **Yeniden adlandır / Sil / Bilgisayara kaydet** anlatılır; karta ve bilgisayara sürükle-bırak, klasör yüklemede yüklenemeyen dosyaların atlanıp sonda listelenmesi açıklanır.
8. **Seri Kanal:** soldaki seri port listesi, Aç / Ayarlar… ve seri pencereleri (doğrudan yazma, kopyala / yapıştır, seri komut geçmişi) anlatılır.
9. **Sentinel:** kartınızdaki güncel imajın **Voltran** olup olmadığı sorulur. **Evet** derseniz nabız düğmesiyle Sentinel web sunucusunu başlatmanız istenir ve Sentinel sekmesi (kartlar, sayfa çubuğu, sayfa) kendi kartınızın sayfasıyla anlatılır; **Hayır** derseniz Sentinel genel hatlarıyla anlatılır.
10. **Komut Kütüphanesi:** liste, arama, komut sayfası ve Karta aktar.
11. Temalar, yardım ve kısayollar.

- Sizden bir işlem beklenen adımlarda balonda **▶ Şimdi siz:** ile ne yapacağınız yazar; işlemi yapınca tur **kendiliğinden ilerler**. Yapmak istemezseniz (ör. kart şu an erişilemiyor) **Bu adımı geç**. Karta bağlanılmadıysa bağlantı gerektiren adımlar atlanır.
- Diğer adımlarda **İleri / Geri** (ya da → / ←, Enter); **Turu kapat** ya da **Esc** ile çıkılır. Tur gerektiğinde ilgili sekmeye kendisi geçer, bitince bulunduğunuz sekmeye döner. Kart Ekle ve Boot ayarları pencerelerinde balon pencerenin yanında durur.
- **Bir daha gösterme** işaretlenirse ya da tur sonuna kadar izlenirse bir daha kendiliğinden açılmaz. İşaretlemeden kapatırsanız sonraki açılışta yeniden gelir.
- Turu istediğiniz zaman **Yardım → Uygulama turu** ile yeniden açabilirsiniz.
- Tur kendisi hiçbir ayarı değiştirmez; kart ekleme, bağlanma, renklendirme, Sentinel'i başlatma gibi işlemleri yalnız siz yaparsınız. Vurgulanan bölüm tur sırasında kullanılabilir.
- Henüz açık kart yoksa kart penceresine ait adımlar kart ızgarasını gösterir ve bu bölümün kart açınca görüneceğini söyler.

## Ekranın bölümleri

| Bölüm | Konum | Ne işe yarar |
|---|---|---|
| Sol menü | Sol kenar | **Sekmeye göre değişir:** Telnet ve Kart Dosya Gezgini'nde **Kart Gezgini** (grupları ve kartları listeler; kart ekleme, seçme, bağlanma ve gösterme buradan yapılır), Seri Kanal'da **seri portlar**, Sentinel'de **bağlı kartlar** listesi, Komut Kütüphanesi'nde **arama ve modül / komut listesi**. Sekme şeridinin en solundaki kenar çubuğu düğmesi (Ctrl+B) o sekmenin menüsünü gizler / gösterir; açık / kapalı durumu **her sekme için ayrı** hatırlanır (Vision kapanıp açılınca da). Genişlik bütün sekmelerde aynıdır. |
| Sekmeler | Sağ alanın üstü | **Telnet** (kart terminalleri), **Kart Dosya Gezgini**, **Seri Kanal** (COM portundan bağlantı), **Sentinel** ve **Komut Kütüphanesi** arasında geçiş (Ctrl+1 / 2 / 3 / 4 / 5). Aynı şeridin en sağında **Yardım** (Kullanım Kılavuzu, Uygulama turu, Log klasörünü aç, Olay günlükleri klasörünü aç, Hakkında) ve **Temalar** menüsü (hazır temalar ve özelleştirme; aşağıya bakın) bulunur. |
| Telnet sekmesi | Sağ alan | Seçilen kartların terminal pencereleri ızgara düzeninde görünür (en fazla 24 kart). |
| Terminal ayarları | Telnet sekmesinin üst çubuğu | Satır sonu, zaman damgası, dönüş değerlerini ayır, satır sınırı, yazı boyutu ve "Tümünü kapat". |
| Genel komut çubuğu | Telnet sekmesinin altı | Bir komutu ekrandaki tüm kartlara aynı anda gönderir. |
| Durum çubuğu | Pencerenin en altı | Grup, kart ve bağlı kart sayıları; kısayol ipuçları ve geliştirici imzası. |

### Temalar

Sekme şeridinin en sağındaki **Temalar** düğmesi (Yardım'ın yanında, palet simgesi) hazır temaları listeler. Seçili tema işaretlidir; her temanın yanında küçük bir renk örneği görünür.

Temalar menüde iki başlık altında listelenir.

**Vision temaları**

| Tema | Görünüm |
|---|---|
| Koyu | Vision'ın varsayılan koyu teması |
| Açık | Aydınlık ortamlar için açık tema |
| Yüksek kontrast | En yüksek okunabilirlik: siyah zemin, parlak yazı |
| Matrix | Siyah zemin üzerinde yeşil fosforlu, Matrix tarzı görünüm |

**Popüler editör temaları** — kod düzenleyicilerden tanıdık temalar, kendi renk paletleriyle

| Tema | Görünüm |
|---|---|
| Dark Modern | Visual Studio Code'un varsayılan koyu teması |
| Light Modern | Visual Studio Code'un varsayılan açık teması |
| Dark+ | Klasik koyu editör teması (Dark+) |
| Monokai | Kod düzenleyicilerden tanıdık sıcak koyu tema |
| Solarized Dark | Göz yormayan, düşük parlaklıkta mavi-yeşil tonlar |
| Solarized Light | Solarized'ın açık, krem zeminli sürümü |
| Dracula | Mor vurgulu, canlı renkli koyu tema |
| One Dark Pro | Atom'un One Dark teması: yumuşak, dengeli koyu |
| GitHub Dark | GitHub'ın koyu teması |
| GitHub Light | GitHub'ın açık teması |
| Nord | Kuzey ışıklarından esinlenen soğuk mavi-gri tonlar |
| Night Owl | Gece çalışması için derin lacivert tema |
| Tokyo Night | Tokyo gece ışıklarından esinlenen koyu tema |
| Catppuccin Mocha | Pastel tonlu, yumuşak koyu tema |
| Gruvbox Dark | Sıcak, retro tonlu koyu tema |
| Material Theme | Material Design renkleriyle koyu tema |
| Ayu Dark | Turuncu vurgulu, çok koyu sade tema |

- Geçiş anında olur: açık tüm pencereler (kart terminalleri, Dosya Gezgini, Komut Kütüphanesi, başlık ve kaydırma çubukları) yeni temaya geçer. Bağlantılar kesilmez, terminal içerikleri silinmez.
- Tema yalnız **Temalar** menüsünden seçilir; seçili tema menüde işaretli görünür. (Eski **Ctrl+Shift+L** kısayolu 1.9'da kaldırıldı: yanlışlıkla basılınca bütün görünüm değişiyor, hangi temaya geçildiği anlaşılmıyordu.)
- Seçim ayarlarla birlikte kaydedilir; uygulama bir sonraki açılışta aynı temayla açılır. Her kullanıcının seçimi kendi bilgisayarındadır.
- Yardım sayfası da açıldığında o anki temanın renkleriyle gösterilir.

### Temayı özelleştirme

**Temalar → Temayı özelleştir…** düzenleyiciyi açar:

1. Üstteki listeden düzenlemek istediğiniz temayı seçin (seçtiğiniz tema hemen uygulanır).
2. **Renkler** listesinde değiştirmek istediğiniz satıra tıklayın ve renk seçiciden yeni rengi seçin. Her temanın 10 rengi düzenlenebilir: arka plan, paneller, kenarlıklar, yazı, vurgu, başarılı / bağlı, uyarı, hata, terminal zemini, terminal yazısı. İkincil yazı, seçim, şerit ve düğme tonları gibi diğer renkler bunlardan otomatik türetilir.
3. Değişiklik **anında** tüm uygulamada ve penceredeki önizlemede görünür. Değiştirilmiş renklerin yanında bir nokta ve vurgu renginde `#RRGGBB` değeri görünür.
4. **Kaydet** seçili temayı ve değişiklikleri kalıcı yapar. **İptal** (ya da pencereyi kapatmak) pencere açılmadan önceki tema ve renklere döner.

- **Varsayılana dön**, görüntülenen temanın tüm renklerini Vision'ın hazır değerlerine döndürür; Kaydet ile kalıcı olur.
- Yazı ile zemin arasındaki kontrast düşükse (4.5:1'in altı) pencere uyarır; bu durumda yazılar zor okunabilir.
- Özelleştirilmiş temalar Temalar menüsünde ve düzenleyicide **(özelleştirildi)** olarak işaretlenir. Birden çok temayı ayrı ayrı özelleştirebilirsiniz; her temanın değişiklikleri kendisine aittir.
- Birincil düğmelerin yazısı beyazdır; seçtiğiniz vurgu rengi çok açıksa düğme zemini okunur kalacak şekilde otomatik koyulaştırılır.

### Düğme simgeleri

Yer kazanmak için sık kullanılan düğmeler yazı yerine simgeyle gösterilir. Fareyi bir simgenin üzerinde bekletince **tam adı ve kısayolu** ipucu olarak görünür; ekran okuyucular da tam adı okur.

| Simge | Düğme | Nerede |
|---|---|---|
| Kâğıt uçak (mavi) | **Gönder** (Enter) | Kart penceresinin komut satırı |
| Yayın dalgaları (mavi) | **Hepsine Gönder** (Enter) | Genel komut çubuğu |
| Fiş (yeşil) | **Bağlantı Kur** | Kart penceresi başlığı · Dosya Gezgini · Kart Gezgini (yazıyla birlikte) |
| Üstü çizili fiş (kırmızı) | **Bağlantıyı Kes** | aynı yerler |
| Silgi | **Temizle** (ekran ve geçmiş) | Kart penceresi başlığı · Genel komut çubuğu (tüm kartlar) |
| Kare / iki kare · ✕ | **Büyüt / Eski boyut** · **Ekrandan kaldır** | Kart penceresi başlığı |
| Sol ok · dönen ok | **Geri** (Backspace) · **Yenile** (F5) | Dosya Gezgini |
| Artılı klasör · yukarı ok · dişli | **Yeni klasör** · **Yükle** · **FTP ayarları** | Dosya Gezgini |
| Kenar çubuklu pencere | **Kart Gezgini'ni gizle / göster** (Ctrl+B) | Sekme şeridinin en solu |
| Disket | **Dosyaya kaydet** (terminalin anlık görüntüsü) | Kart penceresi başlığı · Genel komut çubuğu |
| Şimşek | **Hızlı komut** (atanmış komutu gönderir) | Kart komut satırı · Genel komut çubuğu |
| Geri dönen ok + saat | **Komut geçmişi** (Ctrl+R): yazılmış tüm komutlar ve geriye doğru arama | Kart komut satırının içi (sağda) · Genel komut çubuğu |
| Güç + ⇄ | **reboot / reboot 2** (sol: çalıştır, sağ ⇄: seçimi değiştir) | Kart komut satırı · Genel komut çubuğu |
| − %100 + | **Yazı** (tüm terminallerin ortak yakınlaştırması) | Telnet ayar çubuğu |
| Çöp kutusu | **FTP kopyalarını sil** | Dosya Gezgini |

Pasif (o an kullanılamayan) düğmelerin simgesi soluk gri çizilir.

Terminal ayarlarındaki **Zaman damgası** ve **Dönüş değerlerini ayır** açma / kapama anahtarlarıdır: mavi ve sağa kaymışsa açık, gri ise kapalıdır (tıklayarak ya da odaktayken Boşluk tuşuyla değişir).

### Renkler ve okunabilirlik

Arayüz renkleri WCAG 2.1 AA kontrast ölçütüne göre ölçülüp ayarlanmıştır: normal metin her zeminde en az **4.5:1**, pasif düğme yazıları en az **3:1**. Ölçülen 41 metin / zemin çiftinin hepsi bu sınırı geçer (önceki sürümde 11 çift geçmiyordu).

## Kart ekleme

1. Kart Gezgini'nde **+ Kart Ekle** düğmesine basın (ya da **Ctrl+N**).
2. **Grup adı**, **Port** (varsayılan 23), **Başlangıç IP adresi** ve **Kart sayısı** alanlarını doldurun.
3. Kart sayısı kadar IP alanı otomatik oluşur (sayıyı yazdığınız anda; kutudan çıkmak gerekmez) ve başlangıç IP'sinden sırayla doldurulur (ör. 192.168.1.10, .11, .12). Başlangıç IP'sini değiştirdikçe **Kart 1 dahil** tüm alanlar kendiliğinden güncellenir; düğmeye basmak gerekmez. Bir alanı elle değiştirirseniz o alan artık kendiliğinden değişmez; **Sıralı doldur** elle değiştirilenler dahil tüm alanları yeniden sıralar.
4. **Grubu Oluştur** ile kaydedin.

Doğrulama kuralları: grup adı boş ya da var olan bir grupla aynı olamaz; IP'ler dört bölümlü geçerli IPv4 olmalı ve listede tekrar etmemelidir. Hatalı alanlar kırmızıyla işaretlenir.

Var olan bir gruba kart eklemek için gruba sağ tıklayıp **Gruba kart ekle…** seçin.

Grubun adını değiştirmek için gruba sağ tıklayıp **Grubun adını değiştir…** seçin (ya da grubu seçip **F2**). Kartlar, bağlantılar ve port olduğu gibi kalır; yeni ad her yerde hemen görünür. Aynı adda iki grup olamaz.

### Kartlara ad verme

Kartın ne için kullanıldığını göstermek için isteğe bağlı bir ad verebilirsiniz: karta sağ tıklayıp **Ad ver…** (ya da **F2**). Kart her yerde `IP (Ad)` olarak görünür, ör. `18.5.7.59 (Haberlesme)` ya da `192.168.1.10 (Navigation)`.

- Ad yalnız gösterim içindir; bağlantı ve tüm komutlar her zaman **IP adresiyle** yapılır.
- Ad Kart Gezgini'nde, kart penceresinin başlığında, Kart Dosya Gezgini'nin kart seçiminde ve uyarılarda görünür; Kart Gezgini aramasında da aranır.
- Değiştirmek için yine **Adı değiştir…**; kaldırmak için alanı boş bırakın. Adı yazıp **Enter** (ya da **Tamam**) kaydeder, **Esc** vazgeçer; bu, ad / metin isteyen bütün pencerelerde (grup adı, yeni klasör, yeniden adlandırma, kayıt adı) aynıdır. Tamam / Vazgeç düğmesi olan diğer pencerelerde de (Seri port ayarları, Kart ekle, tema düzenleme …) **Enter** Tamam'a / Kaydet'e, **Esc** Vazgeç'e basar.
- Ad `kartlar.xml` dosyasında saklanır; bağlantı kopsa da, yeniden bağlansa da kartla birlikte kalır.

### Gruplar nerede saklanır?

Gruplar, kartlar ve tüm ayarlar bilgisayarınızda, **`%APPDATA%\TelnetCards`** klasöründe üç dosyada tutulur ve uygulama her açıldığında geri gelir:

- **`config.xml`**: Vision'ın kendi ayarları (terminal, tema, izleme, FTP, güncelleme klasörü, seri portlar…).
- **`kartlar.xml`**: gruplar ve kartlar (adları, hızlı komutları, reboot seçimleri).
- **`boot-kayitlari.xml`**: kartların kaydedilmiş boot ayarları.

Kayıt otomatiktir: grup / kart eklenince veya silinince, ayar değişince ve uygulama kapanınca yazılır; **yalnız içeriği değişen dosya** yazılır. Böylece boot ayarı kayıtları dosyası ancak bir kayıt eklenince, değişince ya da silinince yazılır ve bir ayar dosyası bozulsa bile diğerleri etkilenmez.

1.12'den önceki sürümler her şeyi `config.xml` içinde tutuyordu. Yeni sürüm ilk açılışta `config.xml` içindeki grupları, kartları ve boot ayarı kayıtlarını `kartlar.xml` ve `boot-kayitlari.xml`'e taşır, doğru yazıldığını denetler ve sonra `config.xml`'den siler; taşımadan önceki dosya `config.xml.tasinmadan-once` olarak saklanır. Taşımadan sonra aynı bilgisayarda eski bir sürüm açılırsa kart listesi boş görünür (eski sürüm yeni dosyaları tanımaz); eski sürümde eklenen kartlar yeni sürüm açılınca yeniden taşınıp birleştirilir.

| Geri gelir | Geri gelmez |
|---|---|
| Gruplar (ad, port, açık / kapalı), kartların IP'leri | Telnet sekmesinde açık olan kart pencereleri |
| Satır sonu, zaman damgası, dönüş değerlerini ayır | Bağlantılar (kartlara yeniden bağlanılır) |
| Bağlantı izleme ve FTP ayarları | Terminal çıktıları |
| Komut geçmişi (ayrı dosya: `KomutGecmisi.txt`) | Kart ekranındaki renklendirmeler |

- Dosya exe'den bağımsızdır: yeni bir Vision sürümünü indirip başka bir klasörden çalıştırdığınızda gruplarınız, kartlarınız ve ayarlarınız **aynen gelir**; her sürümde yeniden girmeniz gerekmez.
- Visual Studio'dan çalıştırılan uygulama (`bin\Debug`) ile `HazirExe` klasöründeki uygulama **aynı** ayar dosyasını kullanır.
- Bir önceki sürüm ayarları exe'nin yanındaki `Konfig\config.xml` içinde tutuyordu. `%APPDATA%\TelnetCards\config.xml` henüz yoksa, ilk açılışta exe'nin yanındaki `Konfig\config.xml` oraya **kopyalanır**; eski dosya yedek olarak yerinde kalır.
- **Ayarları başka bir bilgisayara taşımak** için **Yardım → Ayarları dışa aktar…** kullanın: Vision ayarları, kartlar, boot ayarı kayıtları ve komut geçmişleri tek bir dosyada toplanır (`kullanici_ayarlari_YYYY-AA-GG.zip`; kayıt penceresi Vision'ın klasöründe açılır).
- Diğer bilgisayarda **Yardım → Ayarları içe aktar…** ile bu dosyayı seçin. Dosya denetlenir; Vision'ın dışa aktardığı bir dosya değilse ya da bozuksa nedeni söylenir ve hiçbir şeye dokunulmaz. Uygunsa içindekiler özetlenir ve sorulur:
  - **Birleştir** (önerilen): dosyadaki yeni gruplar, kartlar ve boot ayarı kayıtları eklenir, sizinkiler korunur; Vision ayarları dosyadakilerle güncellenir, komut geçmişleri birleşir.
  - **Değiştir**: bu bilgisayardaki bütün ayarlar dosyadakilerle değiştirilir (bir kez daha onay istenir).
  - İki durumda da önce mevcut ayarlarınız Vision klasörüne `kullanici_ayarlari_ice_aktarmadan_once_….zip` olarak kendiliğinden kaydedilir; yanlış seçim yaparsanız onu içe aktararak geri dönebilirsiniz. Ardından Vision yeniden başlar ve sonucu söyler. **FTP parolası** Windows kullanıcınıza bağlı şifrelendiği için başka bir kullanıcıda / bilgisayarda yeniden girilmelidir.
- `%APPDATA%\TelnetCards` klasörüne yazılamıyorsa durum çubuğunda uyarı gösterilir.
- Dosyalardan biri bozulursa uygulama çökmez: bozuk dosya `.bozuk` uzantısıyla saklanır ve o dosya yedeğinden geri yüklenir (yedek yoksa boş açılır).

## Kart Gezgini

- **Gruba tıklamak** grubu açar / kapatır. Grubun yanında `bağlı/toplam` rozeti ve portu görünür.
- **Karta çift tıklamak** kartı Telnet sekmesinde gösterir (bağlantıya dokunmaz).
- **Kutucuklar** ile birden çok kart seçilir. Grup kutucuğu, gruptaki tüm kartları işaretler.
- **Arama kutusu** grup adına veya IP'ye göre süzer.
- Kartın yanındaki renkli nokta bağlantı durumunu, `ekranda` yazısı kartın Telnet sekmesinde açık olduğunu gösterir.

**Seçim kuralı:** İşaretli kutucuk varsa seçili kartlar onlardır. Hiç işaret yoksa ağaçta tıklanmış kart (ya da tıklanmış grubun tüm kartları) seçili sayılır. Alt kısımdaki bilgi satırı seçimi özetler: `6 kart seçili · 4 bağlı · 2 ekranda`.

### Sağ tık menüleri

| Öğe | Seçenekler |
|---|---|
| Grup | Tümünü ekranda göster · Seçilileri ekranda göster · Tümünü bağla · Tümünün bağlantısını kes · Gruba kart ekle… · Grubun adını değiştir… · Grubu sil |
| Kart | Ekranda göster · Bağlan / Bağlantıyı kes · Dosya Gezgininde aç · Boot ayarı kayıtları… · Olay günlüğü… · Adı değiştir… · Kartı kaldır |

Klavye: **Enter** seçili kartı (ya da grubu) ekranda gösterir, **Delete** seçili kartı / grubu siler (onay istenir).

## Bağlantı ve görünüm birbirinden bağımsızdır

Her kartın üç ayrı durumu vardır ve biri diğerini kendiliğinden değiştirmez:

| Durum | Anlamı | Nasıl değişir |
|---|---|---|
| Yapılandırma | Kart listede var mı | Kart Ekle / Kartı kaldır / Grubu sil |
| Bağlantı | Karta bağlı mı | **Bağlantı Kur / Bağlantıyı Kes** |
| Görünüm | Kart Telnet sekmesinde görünüyor mu | **Seçilenleri Göster**, çift tık, kart penceresindeki ✕ |

### Bağlantı Kur / Bağlantıyı Kes

Kart Gezgini'nin altındaki düğme seçili kartların **bağlantı** durumuna göre değişir:

- Bağlantı kurulurken kart en fazla **40 saniye** beklenir (yavaş kartlar için); kart hızlı cevap verirse beklenmez. Birden çok kart seçildiğinde her kart ayrı ve aynı anda bağlanır; yavaş ya da kapalı bir kart diğerlerini bekletmez. Süre `%APPDATA%\TelnetCards\config.xml` içindeki `ConnectTimeoutMs` değeriyle değiştirilebilir (eski sürümlerin 5000 / 10000 varsayılanları açılışta 40000'e yükseltilir).

- Seçili kartların hepsi bağlıysa düğme **Bağlantıyı Kes** olur ve hepsinin bağlantısını keser.
- En az biri bağlı değilse düğme **Bağlantı Kur** olur ve yalnız bağlı olmayanlara bağlanır.
- Bu düğme kartları ekrana eklemez ve ekrandan kaldırmaz.

### Seçilenleri Göster

Telnet sekmesinde **tam olarak** seçili kartları bırakır: seçimden çıkan kartlar ekrandan kalkar (ama bağlı kalır), eksik olanlar eklenir. Bağlantı kurmaz, kesmez.

### Bağlantı durumları ve renkler

| Renk | Durum | Açıklama |
|---|---|---|
| Yeşil | Bağlı | Kart bağlı ve sağlıklı. |
| Sarı | Bağlanıyor | Bağlantı kuruluyor. |
| Kırmızı | Bağlantı kesildi · yeniden bağlanılacak | Bağlıyken habersiz koptu; kart ulaşılabilir olunca otomatik bağlanılacak. |
| Sarı | Yeniden başlatılıyor · açılınca bağlanılacak | Karta reboot gönderildi (gönderildiği anda sarıya döner); kart açılınca otomatik bağlanılacak. |
| Kırmızı | Bağlantı yok | Bağlanılamadı (ör. kart kapalı, port yanlış). |
| Gri | Bağlı değil | Kullanıcı bağlanmadı ya da bağlantıyı kesti. |

## Telnet sekmesi

Açık kartlar pencere boyutuna göre dinamik bir ızgaraya dizilir (2 kart → 2×1, 4 → 2×2, 6 → 3×2 …). Kartlar çok küçülecekse alan kaydırılabilir olur.

**Kartların sırası** her zaman aynıdır: önce gruplar (Kart Gezgini'ndeki sırayla), grup içinde kartlar **IP adresine göre** (sayısal: `.2`, `.10`, `.100`). Kart nasıl açılırsa açılsın (çift tık, **Seçilenleri Göster**, sağ tık menüsü) ve bir kartı kapatıp yeniden gösterseniz de kart en sona değil, bu sıradaki yerine gelir. Kart pencereleri elle taşınmaz ya da boyutlandırılmaz; bir karta odaklanmak için **Büyüt**'ü kullanın.

### En fazla 24 kart

Aynı anda en fazla **24 kart** gösterilebilir (uygulama sınırı; değiştirilemez). Daha fazlası açılmak istendiğinde:

- Boş yer kadar kart açılır; açılamayanlar bir uyarı penceresinde listelenir.
- Ekrandaki kartlar kapatılmaz ve değiştirilmez. Bir kartı kapatmak (✕) yer açar.
- **Seçilenleri Göster** ile 24'ten fazla kart seçilirse, zaten ekranda olan seçili kartlar korunur ve kalan yer seçim sırasıyla doldurulur.
- Sınır tüm açma yollarında geçerlidir: çift tık, Enter, sağ tık → "Tümünü ekranda göster" / "Seçilileri ekranda göster", **Seçilenleri Göster**.

- Kart başlığına **çift tıklamak** (ya da ⬜) kartı büyütür; tekrar çift tıklamak ızgaraya döndürür.
- Kart penceresindeki **✕** kartı yalnız ekrandan kaldırır; bağlantı ve veri akışı arka planda sürer. Kart yeniden gösterildiğinde, kapalıyken gelen veriler de ekrandadır.
- Üst çubuktaki **Tümünü kapat** tüm kart pencerelerini ekrandan kaldırır (bağlantılar sürer).
- **Ctrl+W** seçili kart penceresini kapatır.

### Kart penceresi

| Öğe | Açıklama |
|---|---|
| Renkli nokta ve başlık | Kartın IP'si; altında grup, port ve bağlantı durumu. |
| ⏱ 00:12:34 | Bağlantı süresi. Bağlantının kurulduğu andan başlar, kopunca sıfırlanır. |
| RX / TX | Veri alınırken (yeşil) ve gönderilirken (mavi) yanar. |
| Fiş simgesi | **Bağlantı Kur** (yeşil fiş) / **Bağlantıyı Kes** (kırmızı, üstü çizili fiş): yalnız bu kartın bağlantısını kurar / keser. |
| Silgi simgesi | **Temizle**: kartın ekranını ve geçmişini temizler. Yanlışlıkla basılmasın diye önce sorar (varsayılan **Vazgeç**); silinen ekran geri gelmez, saklamak için önce **Dosyaya kaydet**. |
| Kare / ✕ | Büyüt (büyütülmüşken iki kare: eski boyut) / ekrandan kaldır. |
| Disket simgesi | **Dosyaya kaydet**: terminalde o an görünen içeriği bu kart için ayrı bir dosyaya kaydeder (aşağıya bakın). |
| Kâğıt uçak (komut satırının sağı) | **Gönder** (Enter ile aynı). |
| Saat simgesi (komut alanının içinde, sağda) | **Komut geçmişi** (Ctrl+R): daha önce yazılan tüm komutlar; içinde arama (aşağıya bakın). |
| Terminalde sağ tık | **Kopyala** ve **Renklendir**: seçilen kelimeyi ekranda renkli gösterir (aşağıya bakın). |
| Şimşek düğmesi (komut satırı) | **Hızlı komut**: seçili komutu tek tıkla YALNIZ bu karta gönderir; ▾ ile en fazla 5 komut arasından seçilir (aşağıya bakın). |
| reboot ⇄ (komut satırı) | Sol bölme seçili komutu (`reboot` ya da `reboot 2`) onay alarak YALNIZ bu karta gönderir; sağdaki ⇄ yalnız seçimi değiştirir. |
| **Dönüş** çubuğu (komut satırının üstü) | Komutların dönüş değerleri (`value = …`); tıklayınca liste açılır (aşağıya bakın). |

### Hızlı komut

Her kartın komut satırının sağında iki bölmeli bir **hızlı komut** düğmesi (şimşek) vardır. Her kart için **en fazla 5** hızlı komut tanımlanabilir; biri **seçili**dir ve düğmede onun adı yazar (ör. `i`).

- **Sol bölme**: seçili komutu **yalnız o karta** gönderir; diğer kartlar etkilenmez. Hiç komut yoksa ilk tıklamada komut sorulur.
- **Sağ bölme (▾)** ya da **sağ tık**: komut listesi açılır.
  - Listedeki bir komuta tıklamak onu **seçer** (göndermez; ● seçili olanı gösterir).
  - **Komut ekle…** (5'e kadar; eklenen komut seçili olur), **Seçili komutu düzenle…**, **yukarı / aşağı taşı**, **kaldır**.
- Her kartın hızlı komutları ayrıdır ve kartla birlikte `kartlar.xml`'e kaydedilir. Önceki sürümlerdeki tek hızlı komut listenin ilk komutu olur.
- Kart bağlı değilken düğme pasiftir. Çift tıklama komutu iki kez göndermez.
- Kart penceresi daraldığında düğme yalnız simge olarak görünür (ipucunda komut yazar); çok dar kartlarda gizlenir.

### Sentinel düğmesi

Hızlı komutun solundaki **nabız çizgisi** simgeli düğme, kartın içindeki **Sentinel** web sunucusunu (kartın CPU, task ve socket durumunu gösteren sayfa) başlatır ve durdurur. Düğmede yazı yoktur; ne yapacağı üzerine gelince ipucunda yazar.

- Simgenin rengi sunucunun durumunu gösterir: **soluk** = çalışmıyor, **sarı** = başlatılıyor / durduruluyor, **yeşil** = çalışıyor.
- Çalışmıyorken tıklamak karta `SentinelWebServerBaslat` gönderir. Sunucu açılınca simge yeşile döner ve *"Sentinel çalışıyor — görüntülemek için tıklayın"* bildirimi çıkar; bildirime tıklamak **Sentinel** sekmesini o kartla açar.
- Çalışırken tıklamak karta `SentinelWebServerBitir` gönderir; sunucu kapanınca simge solar.
- Komutlar dönüş değeri basmadığı için Vision sunucunun durumunu kartın **8080** portuna bağlanmayı deneyerek anlar (5 sn'de bir; başlatma / durdurma sonrasında 1 sn'de bir). Sunucu meşgulken cevap vermeyen denemeler "durdu" sayılmaz; "durdu" demek için kartın portu 8 sn boyunca reddetmesi gerekir. Kart reboot olursa ya da sunucu terminalden başlatılıp durdurulursa düğme kendiliğinden doğru duruma geçer. Sunucu 20 sn içinde açılmazsa uyarı çıkar.
- **Sağ tık**: Sentinel sekmesinde aç. Kart bağlı değilken düğme pasiftir.

### reboot / reboot 2

Hızlı komutun yanındaki düğme iki bölmelidir:

- **Sol bölme** (güç simgesi + seçili komut): seçili komutu — `reboot` ya da `reboot 2` — **yalnız bu karta** gönderir.
- **Sağ bölme (⇄)**: seçimi `reboot` ↔ `reboot 2` arasında değiştirir. **Seçimi değiştirmek hiçbir komut göndermez**; çalıştırmak için her zaman sol bölmeye tıklamak gerekir.
- Seçili komut düğmenin üzerinde her zaman yazar ve kartla birlikte kaydedilir.
- **Onay:** sol bölmeye basınca *"… kartına "reboot" gönderilsin mi?"* diye sorulur. Üç seçenek vardır:
  - **Vazgeç** (varsayılan; Enter / Esc de bunu seçer): hiçbir şey gönderilmez.
  - **Yeniden başlat**: reboot komutu gönderilir.
  - **Temizleyip yeniden başlat**: reboot gönderilir, ardından kartın **Temizle** düğmesinin yaptığı yapılır (ekran ve geçmiş temizlenir). Ekranda `reboot` yazısı da kalmaz; kartın açılış çıktısı temiz ekranda görünür.

  Reboot gönderildikten sonra kart penceresi, bağlantı gerçekten kopana kadar olduğu gibi kalır: kartın kapanırken bastıkları ekrana gelir. Bağlantı kopunca sarı **Kart yeniden başlatılıyor** durumuna geçer (aşağıda "Bağlantı koparsa"). **Temizleyip yeniden başlat**'ta ekran reboot gönderildikten hemen sonra temizlenir; kart gidene kadar bastıkları temiz ekrana gelir.

  Genel komut çubuğundaki reboot da kaç kartın yeniden başlayacağını yazarak aynı üç seçenekle onay ister; orada **Temizleyip yeniden başlat** reboot gönderildikten sonra genel **Temizle** düğmesi gibi ekrandaki tüm kartların ekranını temizler.
- Yanlışlıkla art arda tıklamaya karşı: gönderdikten sonra düğme **4 saniye** pasif kalır; bu sürede ikinci kez gönderilmez.

### Komut dönüş değerleri

`sp görev` gibi bir komut çalıştırınca kabuk bir dönüş değeri basar (`task spawned: id = 0x1f2a, name = t1`, `value = 522 = 0x20a`). Canlı loglar akarken bu satırlar terminalin ortasına düşüp okunmayı zorlaştırıyordu. **Dönüş değerlerini ayır** açıkken (varsayılan):

- Bu satırlar terminalden ayrılır; terminalde loglar ve komutun normal çıktısı kesintisiz akar.
- Kart penceresinin altındaki **Dönüş** çubuğu son komutu ve dönüş değerini gösterir: `Dönüş (12): sp görev → value = 522 = 0x20a · 14:02:11`.
- Çubuğa tıklayınca bu kartın komut listesi açılır: her komut, gönderildiği saat ve kendi dönüş satırlarıyla birlikte. Hızlı komut, genel komut ya da reboot ile gönderilenler kaynaklarıyla işaretlenir.
- Silgi simgesi yalnız bu listeyi temizler (terminale dokunmaz). Her kartın listesi ayrıdır.

**Nasıl ayırıyor?** Yalnız siz bir komut gönderdikten sonra ve kabuk yeni istemi (`->`) basana kadar gelen, kabuğun dönüş biçimine **tam uyan** satırlar ayrılır (`value = …`, `task spawned: …`, `new symbol "…" added to … symbol table`). Diğer her satır — loglar, tablolar, `undefined symbol` gibi hata mesajları — terminalde kalır; hiçbir satır kaybolmaz. Komutlar kabukta sırayla çalıştığından her dönüş doğru komutla eşleşir.

**Dönüş değerlerini ayır** kapatılırsa dönüş değerleri eskisi gibi terminalde görünür.

### Komut satırı

- **Enter** komutu gönderir. Boş Enter yalnız satır sonu gönderir.
- **↑ / ↓** ya da komut satırının üzerinde **fare tekerleği** (yukarı: önceki, aşağı: sonraki) komut geçmişinde gezinir: önce **bu kartta** yazdığınız komutlar (en yeni önce), sonra diğer kartlarda yazılanlar gelir. En yeni komutun da ötesine inince, geçmişe girmeden önce yazdığınız metin geri gelir. Boş komut saklanmaz; aynı komut tekrar kullanılırsa yinelenmez, en yeniye taşınır.
- **Geçmiş kalıcıdır ve ortaktır:** Yazdığınız her komut `%APPDATA%\TelnetCards\KomutGecmisi.txt` dosyasına hemen kaydedilir; uygulamayı kapatıp açtığınızda geçmiş ve otomatik tamamlama önerileri geri gelir. Tüm kartlar ve genel komut çubuğu aynı geçmişi kullanır: bir kartta yazdığınız komut diğer kartlarda da ↑ ile ve otomatik tamamlamada bulunur. En fazla 5.000 komut tutulur; dolunca en uzun süredir kullanılmayan silinir.
- **Her kartın kendi geçmişi de vardır:** Bir komutu hangi karta yazdığınız da (kartın **IP**'sine göre) `KartKomutGecmisi.txt` dosyasında saklanır ve uygulama kapanıp açılınca korunur. Otomatik tamamlama, ↑ / ↓ ve geçmiş penceresi **önce o kartta yazılanları** kullanır; o kartta eşleşen komut yoksa diğer kartlarınkiler gelir. Böylece aynı komutu iki kartta farklı sonla yazdıysanız (ör. A'da `ifShow "gei0"`, B'de `ifShow "gei1"`), A'da Tab'a basınca B'de en son yazılan değil, A'da yazdığınız gelir. Genel komut çubuğu birden çok karta gönderdiği için yalnız ortak geçmişi kullanır. Kartın adı değişse de geçmişi kalır; IP'si değişirse yeni IP'nin geçmişi kullanılır.
- **Otomatik tamamlama:** Daha önce yazılmış bir komutun başını yazdığınızda (ör. `mod`), eşleşen komutun eksik kısmı imlecin sağında soluk renkte görünür (`moduleShow`): önce bu kartta en son yazdığınız, yoksa diğer kartlarda en son yazılan. **Tab**, **↓** ya da imleç sondayken **→** öneriyi kabul eder. Birden çok eşleşme varsa **Tab**'a yeniden bastıkça sıradakine geçilir (önce bu kartınkiler, sonra diğerleri; sonda başa döner), **Shift+Tab** öncekine döner; sağda soluk renkte kaçıncı eşleşmede olduğunuz görünür (ör. `2/3`). Eşleşmeler arasında gezinirken **Esc** yazdığınız metne geri döner.
- **Komut Kütüphanesi'nden tamamlama:** Geçmişte eşleşen komut yoksa (ya da Tab ile geçmiştekilerin sonuna gelince) **Komut Kütüphanesi**'ndeki komutlar yazılışlarıyla önerilir; Vision'ı yeni kullanmaya başladığınızda geçmiş boş olsa da `mod` yazınca `moduleShow` gelir. Kütüphaneden gelen önerinin yanında soluk renkte **· Kütüphane:** ve komutun kısa açıklaması görünür. Sıra: önce bu kartta yazdıklarınız, sonra diğer kartlarda yazılanlar, en sonda kütüphane. ↑ / ↓ ve geçmiş penceresinde kütüphane yoktur (orada yalnız yazılmış komutlar). Kart komut satırında ve genel komut çubuğunda çalışır. Kabul etmek komutu **çalıştırmaz**; ardından Enter ile gönderirsiniz. Yazmaya devam edebilir ya da **Esc** ile öneriyi gizleyebilirsiniz. Enter yalnız sizin yazdığınızı gönderir. Büyük / küçük harf duyarsızdır; genel komut çubuğunda da çalışır.
- **Ctrl+R** ya da komut alanının içindeki **saat simgesi** komut geçmişi penceresini açar (aşağıya bakın).
- **Ctrl+C** (metin seçili değilken) karta kesme karakteri (ETX) gönderir.
- **Ctrl+Backspace** imlecin solundaki kelimeyi, **Ctrl+Delete** sağındaki kelimeyi siler. Yollar parça parça silinir: `cd /ata0a/loglar/2026` satırında art arda Ctrl+Backspace önce `2026`'yı, sonra `loglar/`'ı, sonra `ata0a/`'yı siler. Bu kısayollar Vision'daki bütün yazı alanlarında (komut satırları, arama kutuları, pencerelerdeki alanlar) çalışır; seri terminalin kendisinde tuşlar karta gider.
- Komutu ekranda kartın kendi ekosu gösterir; Vision komutu ekrana ayrıca yazmaz.

### Komut geçmişi penceresi ve geriye doğru arama (Ctrl+R)

Komut alanının sağındaki **saat simgesine** tıklayın ya da komut satırındayken **Ctrl+R**'ye basın. Pencerede daha önce yazılmış **tüm** komutlar en yeniden eskiye listelenir.

- Üstteki arama kutusuna yazdıkça yalnız o metni **içeren** komutlar kalır (komutun başında olması gerekmez; büyük / küçük harf duyarsız). Eşleşen kısım sarı zeminle gösterilir ve en yeni eşleşme seçili gelir.
- Pencereyi Ctrl+R ile açarken komut satırında yazılı bir metin varsa arama o metinle başlar.
- **↑ / ↓** (ya da Page Up / Down) seçimi taşır; **Ctrl+R** bir sonraki (daha eski) eşleşmeye, **Ctrl+Shift+R** bir öncekine geçer.
- **Enter**, **çift tık** ya da **Komut satırına al**: seçilen komut komut satırına yazılır, **gönderilmez**; düzenleyip Enter ile gönderirsiniz.
- **Sil** (listede **Delete**, arama kutusunda **Shift+Delete**) seçili komutu geçmişten çıkarır. **Tümünü sil…** onay sorup tüm geçmişi siler.
- **Esc** ya da **Kapat** komut satırına dokunmadan kapatır.
- Kart bağlı değilken kartın geçmiş düğmesi pasiftir (komut satırı yazılamaz).

### Terminalde arama (Ctrl+F)

Kart penceresinin çıktısında bir metni bulmak için komut satırında ya da çıktıda **Ctrl+F**'ye basın; çıktının sağ üstünde küçük bir arama kutusu açılır. Çıktıda kısa bir metin seçiliyse o aranır.

- Yazdıkça çıktıdaki **tüm eşleşmeler çerçeveyle** işaretlenir, ekranın üstünden itibaren ilk eşleşme seçilip gösterilir. Büyük / küçük harf fark etmez.
- **Enter** ya da **F3** sonraki, **Shift+Enter** ya da **Shift+F3** önceki eşleşmeye gider (sonda başa döner); kutudaki ok düğmeleri de aynı işi yapar. Kutunun yanında kaçıncı eşleşmede olduğunuz görünür (ör. `3 / 12`); yoksa **Bulunamadı** yazar.
- **Esc** ya da ✕ aramayı kapatır, odak komut satırına döner.
- Arama açıkken gelen yeni çıktı da kısa aralıkla taranır; sayaç güncellenir. Bir eşleşmeye gidince ekran oraya kayar ve akış izlenmez (yeni satırlar ekranı kaydırmaz; en alta inince akış yeniden izlenir).
- Kart bağlı değilken de çıktıda arama yapılabilir. Renklendirmeler (aşağıda) aramadan etkilenmez.

### Kart ekranında renklendirme

Akan loglar arasında bir kelimeyi (ör. `error`) kolayca görmek için:

1. Terminalde kelimeyi seçin ya da doğrudan **kelimenin üzerine sağ tıklayın** (seçim yoksa tıklanan kelime kendiliğinden seçilir).
2. **Renklendir: "error"** menüsünden bir renk seçin (Sarı, Turuncu, Kırmızı, Pembe, Mor, Mavi, Camgöbeği, Yeşil) ya da **Diğer renk…** ile istediğiniz rengi belirleyin.

- Ekranda o metnin geçtiği **her yer** seçilen renkli zeminle gösterilir; sonradan gelen satırlarda da kendiliğinden boyanır. Eşleşme büyük / küçük harf duyarsızdır (`error`, `Error`, `ERROR`).
- Aynı metni başka renge boyamak rengini değiştirir. Birden çok metin farklı renklerle boyanabilir (en fazla 30).
- Kaldırmak için metnin üzerinde sağ tık → **Renklendirmeyi kaldır**, ya da **Renklendirmeler** alt menüsünden tek tek / **Tüm renklendirmeleri kaldır**.
- Renklendirmeler **o karta** aittir ve yalnız ekrandaki görünümü değiştirir (karta bir şey gönderilmez, kayıt dosyalarına renk yazılmaz). Kart penceresi kapatılıp yeniden açılsa da korunur; uygulama kapanınca silinir.
- Seçim tek satırda olmalıdır (en fazla 200 karakter); baştaki ve sondaki boşluklar yok sayılır.

### Olay günlüğü

Her kartın kendi **olay günlüğü** vardır: kartla ilgili önemli olayların zaman çizelgesi. Terminalde sağ tık → **Olay günlüğü…** ya da Kart Gezgini'nde karta sağ tık → **Olay günlüğü…** ile açılır.

| Tür | Ne kaydedilir |
|---|---|
| Bağlantı | Bağlandı · bağlanılamadı (neden) · bağlantı koptu (neden) · yeniden kuruldu (kesinti süresi) · kullanıcı kesti |
| Yeniden başlatma | reboot / reboot 2 gönderildi — kart penceresinden mi genel çubuktan mı, ekran temizlenerek mi |
| Boot ayarı | `bspBootChange` / `bootChange` tamamlandı: değişen alanlar **eski → yeni** değerleriyle; tamamlanamadıysa nedeni; pencere yarıda kapatıldıysa o ana kadar gönderilenler |
| Sentinel | Sentinel çalışıyor · durdu · süresinde açılmadı / kapanmadı |
| Dosya | Yeni klasör, sil (tek ve çoklu), yeniden adlandır, taşı / kopyala — başarılı ya da başarısız, kullanılan komutla |
| Aktarım | Karta yükleme (dosya adları, boyut), karttan bilgisayara alma (nereye), kart içinde büyük dosya kopyalama / taşıma, iptal, bağlantı kopunca yarım kalan aktarımın temizlenmesi |

- Pencerede **kart**, **tür** ve **arama** ile süzülür; en yeni olay en üsttedir, başarısız olaylar kırmızıdır. Seçili olayın tamamı altta görünür.
- Pencere açıkken yeni olaylar kendiliğinden eklenir; pencere açık dururken Vision'da çalışmaya devam edebilirsiniz.
- **CSV olarak kaydet…** listelenen olayları (süzgeç ve arama uygulanmış) Excel'de açılabilen bir dosyaya kaydeder. **Klasörü aç** günlük dosyalarının klasörünü açar.
- Kart başına en fazla **5 MB** tutulur; dolunca **en eski** olaylar silinir.
- Olay günlüğü kullanıcı içindir; `logs\hatalar.log` ise sorun bildirirken geliştiriciye gönderilecek teknik ayrıntıları (hata kodları, yığın izi) tutar.

### Boot ayarları penceresi (bspBootChange / bootChange)

Kart terminalinde (komut satırı ya da hızlı komut) `bspBootChange` veya `bootChange` yazdığınızda komut **terminale gönderilmez**; **Boot ayarları** penceresi açılır:

- Vision karta **görünmeyen ikinci bir telnet bağlantısı** açar ve komutu orada çalıştırır. Kartın logları ekrandaki terminale akmaya devam eder, boot alanlarına karışmaz. Terminalde bunu belirten bir satır görünür.
- Bütün alanlar (boş olanlar dahil) beklemeden okunur ve listelenir: solda alan adı, sağda kartın değeri.
- **Değiştirmek için değere tıklayın** (ya da satırı seçip **Enter** / **F2**), yazın ve **Enter**'a basın. **Esc** vazgeçer; **Tab** / **↑** / **↓** sonraki ya da önceki alana geçer. Değeri silip onaylamak alanı **boşaltır** (karta `.` gönderilir). Seçili satırda **Delete** o alandaki değişikliği geri alır.
- Değişen alanlar sarı işaretlenir; yeni değerin altında kartın şimdiki değeri görünür. **Değişiklikleri geri al** hepsini bırakır.
- **Karta uygula (Ctrl+S)**: komut yeniden çalıştırılır; değişen alanlara yeni değer, diğerlerine Enter gönderilir. Ardından kart yeniden okunur ve doğrulanır: "✓ N alan karta uygulandı ve doğrulandı" ya da istenen değere getirilemeyen alanlar yazılır. Yeni boot ayarları genellikle kart yeniden başlatılınca geçerli olur.
- Uygulama doğrulanınca **Kartı yeniden başlat** penceresi açılır (kart penceresindeki reboot onayıyla aynı): **Şimdi değil** (olduğu gibi devam edersiniz), **Yeniden başlat** ya da **Temizleyip yeniden başlat** (önce kartın ekranı temizlenir). Yeniden başlatmayı seçerseniz ikinci pencere **reboot** mu **reboot 2** mi gideceğini sorar (öne çıkan, kartın reboot düğmesindeki seçimdir). Komut kartın terminaline gönderilir; kart açılınca Vision kendiliğinden yeniden bağlanır.
- **Yeniden oku (F5)** kartın ayarlarını tekrar getirir.
- Pencere uygulanmamış değişiklikle kapatılırsa sorulur: **Karta uygula ve kapat**, **Uygulamadan kapat** ya da **Vazgeç**. Karta yazma sürerken pencere kapatılırsa yazma bitince kapanır.
- Pencere kapanınca ikinci bağlantı `logout` ile kapatılır. Kart ikinci bağlantıyı kabul etmezse pencere bunu yazar.
- Karta yazılan değişiklikler kartın olay günlüğüne yazılır (eski → yeni).
- **Genel komut çubuğunda** `bspBootChange` yazılınca komut kartların terminaline gönderilmez; **tek pencere** açılır: solda bağlı kartlar durumlarıyla (*Okunuyor…*, *N değişiklik uygulanmadı*, *✓ Uygulandı*, *✕ …*), sağda seçilen kartın ayarları (tek kart penceresiyle aynı). Her kart kendi ikinci bağlantısında okunur; değişiklikleri her kartta **Karta uygula** ile yazın. Pencere uygulanmamış değişiklikle kapatılırsa hepsini kaydedip kapatmak ya da kaydetmeden kapatmak sorulur.
- Bütün kartlara **aynı** ayarları vermek için: bir kartın ayarlarını **Bu ayarları kaydet…** ile kaydedip **Boot ayarı kayıtları** penceresinden diğer kartlara uygulayın (aşağıya bakın).
- **Bu ayarları kaydet…**: kartın okunan boot ayarlarını adıyla saklar (önce değişiklikleri karta uygulayın).
- **Boot ayarı kayıtları…**: bu kartın kayıt penceresini açar.

### Boot ayarı kayıtları (kaydet, karşılaştır, geri yükle)

Kartın boot ayarlarını adıyla saklayıp sonra aynı karta ya da başka bir karta geri yükleyebilirsiniz. Terminalde sağ tık → **Boot ayarı kayıtları…**, Kart Gezgini'nde karta sağ tık → **Boot ayarı kayıtları…** ya da Boot ayarları penceresinin alt bandındaki **Boot ayarı kayıtları…** ile açılır. Boot ayarları penceresinde elle değişiklik yaptıktan sonra o pencerenin **Bu ayarları kaydet…** düğmesiyle de kayıt alınabilir.

- **Komut:** sağ üstte bu kartın boot komutunu seçin (`bspBootChange` ya da `bootChange`); seçim kartla birlikte saklanır.
- **Pencere açılınca kartın şu anki ayarları kendiliğinden okunur** ("Karttaki (şu an)" sütunu dolar); kart bağlı değilse bağlanınca okunur. Boot ayarları penceresinde komut bittiyse oradaki değerler kullanılır, kart yeniden okunmaz — kayıt penceresi açıkken Boot ayarları penceresinde bir değişiklik yapıp bitirirseniz sütun da güncellenir.
- **Kartı oku:** kartın şu anki ayarlarını yeniden okur. Vision komutu gönderir ve kartın sorduğu her alanı **değiştirmeden geçer** — kartta hiçbir şey değişmez. Bu sırada komut ve alanlar terminalde görünür; işlem bitene kadar o karta başka komut gönderilmez. Araya giren log yüzünden bir alan okunamazsa kart bir kez daha okunur.
- **Karttan oku ve kaydet…:** bir ad verirsiniz (ör. "Fabrika ayarı"), kart okunur ve kayıt alınır. Kayıtlar **otomatik alınmaz**; yalnız siz kaydettiğinizde oluşur. Kart başına en fazla **5** kayıt tutulur; doluysa en eski kaydın yerine kaydetmek önerilir. Bir alan güvenle okunamadıysa kayıt alınmaz (tekrar deneyin).
- Kartın sorduğu **her alan** kaydedilir, **FTP parolası** (`ftp password (pw)`) dahil; geri yüklemede o da kayıttaki değere getirilir. Kayıtlar `boot-kayitlari.xml`'de düz metin olarak tutulur.
- **Karşılaştırma:** soldan bir kayıt seçin; sağda her alan için **kayıttaki** ve **karttaki (şu an)** değer yan yana görünür, farklı olanlar vurgulanır. Karttaki değerler pencere açılınca kendiliğinden okunur.
- **Karta uygula…:**
  1. Kart yeniden okunur ve **önizleme** açılır: hangi alanın neyden neye değişeceği, uygulanmayacak alanlar ve kartın sormadığı alanlar. Varsayılan düğme **Vazgeç**.
  2. Onaylarsanız yalnız **farklı olan alanlar** yazılır (kayıtta boş olan alan temizlenir); diğer alanlara dokunulmaz.
  3. Kart yeniden okunup **doğrulanır**; kayıttaki değere gelmeyen alan varsa listelenir.
  4. Başarılıysa **Kartı yeniden başlat** penceresi açılır (kart penceresindeki reboot onayıyla aynı): **Şimdi değil** (olduğu gibi devam), **Yeniden başlat** ya da **Temizleyip yeniden başlat** (önce kartın ekranı temizlenir). Yeniden başlatmayı seçerseniz ikinci pencere hangi komutun gideceğini sorar: **reboot** ya da **reboot 2** (öne çıkan, kartın reboot düğmesindeki seçimdir) ya da **Vazgeç**. Yeni boot ayarları genellikle kart yeniden başlayınca geçerli olur.
- **Başka kartın kaydı:** listede diğer kartların kayıtları da (kartın adıyla, soluk) görünür ve bu karta uygulanabilir. O zaman bu kartın **kendi IP adresi alanları** (`inet on ethernet (e)`, `inet on backplane (b)`) uygulanmaz, kartın adresi korunur.
- Kayıtlar yeniden adlandırılabilir ve silinebilir (yalnız Vision'daki kayıt silinir, kart değişmez). Kaydetme, uygulama, silme ve yeniden adlandırma olay günlüğüne yazılır.
- Kayıtlar `boot-kayitlari.xml`'de kartın grubu, portu ve IP'siyle tutulur.

### Kullanıcı adı / şifre isteyen kartlar (telnet girişi)

İmajı güncellenmiş kartlar bağlanınca önce `Kullanici:` sorar, kullanıcı adından sonra `Password:` ister. Vision bunu kendisi
cevaplar; şifreyi elle yazmanız gerekmez (elle yazılan şifre komut geçmişine düşerdi).

- **Hesaplar:** Telnet sekmesinin üst çubuğundaki **Kullanıcı Hesapları** düğmesi. Ekle… ile kullanıcı adı ve şifre
  girilir; listede biri **varsayılan** olur (ilk eklenen kendiliğinden). Vision kartlara varsayılan hesapla girer.
  Şifre her yerde uzunluğundan bağımsız `••••••••` olarak görünür; Düzenle'de şifre alanı boş gelir, boş bırakılırsa
  şifre değişmez. Kullanıcı adları açık, şifreler Windows kullanıcınıza özel şifreli olarak `%APPDATA%\TelnetCards\config.xml`'de
  saklanır: başka bir bilgisayarda ya da başka bir Windows kullanıcısında çözülemez.
- **Kartın giriş metinleri:** Aynı pencerede, kartın sorduğu metinler (varsayılan `Kullanici:` ve `Password:`). Kartın
  imajı farklı metin yazarsa buradan değiştirin; **Varsayılana dön** eski hâline getirir.
- **Bağlanınca:** Kart istemi yazınca kullanıcı adı, şifre istemi gelince şifre gönderilir. Bu sırada kart penceresinin
  üstünde kısa bir **Giriş yapılıyor (ad)…** şeridi görünür; giriş yapılınca şerit kalkar. Kopma ya da reboot'tan sonra
  yeniden bağlanınca giriş yine kendiliğinden yapılır. Boot ayarları penceresinin açtığı ikinci bağlantı da aynı hesapla
  girer.
- **Kayıtlı hesap yoksa:** Karta hiçbir şey gönderilmez, kart bekler. Sarı şerit: *Kart kullanıcı adı / şifre istiyor;
  kayıtlı hesap yok — Hesapları aç…*. Şeride tıklayıp hesabı ekleyince Vision hemen girer.
- **Giriş reddedilirse** (kart istemi yeniden sorarsa): kırmızı şerit *Giriş reddedildi (ad) — Başka hesapla dene…*.
  Vision **kendiliğinden yeniden denemez** (kart birkaç yanlış girişte bağlantıyı keser); reddedilen hesap, şifresi
  değişene kadar yeniden bağlanmalarda da denenmez. Şeride tıklayınca hesaplar listelenir: birini seçince o hesapla
  denenir; **Hesapları aç…** ile şifreyi düzeltebilirsiniz. Kalan deneme hakkı gösterilmez.
- **Giriş beklerken komut gitmez:** Kart kullanıcı adı / şifre beklerken komut satırı, hızlı komut, reboot düğmesi ve genel
  komut çubuğu o karta komut göndermez (komut kullanıcı adı yerine giderdi); genel komut sonucunda kart "kullanıcı adı /
  şifre bekliyor" olarak listelenir.
- **Şifre hiçbir yere yazılmaz:** ekrana, komut geçmişine, ekran kayıtlarına, hatalar.log'a ve olay günlüğüne. Olay
  günlüğünde (**Giriş** türü) yalnız *Giriş yapıldı / reddedildi (ad)* görünür.
- **Giriş istemeyen kartlar** (imajı güncellenmemiş) hiçbir şey sormaz; Vision onlarda eskisi gibi çalışır. İstem yalnız
  bağlantının ilk 20 saniyesinde aranır ve satırın tamamı olmalıdır; loglarda geçen "Kullanici:" kelimesi istem sayılmaz.
- **Ayarları dışa aktarma:** Kullanıcı adları, varsayılan hesap ve giriş metinleri dosyaya gider; şifreler gitmez. İçe
  aktarınca bu bilgisayardaki hesaplar ve şifreleri korunur; dosyadan gelen yeni hesabın şifresini bir kez girmeniz gerekir.
- Telnet kullanıcı adını ve şifreyi ağda şifresiz gönderir; bilgisayardaki şifreleme bunu değiştirmez.

### Bağlı olmayan kart

Ekranda gösterilen ama bağlı olmayan kart gri tonlarda görünür; komut satırı kilitlenir ("Kart bağlı değil — komut yazılamaz"). Başlığın altındaki şerit durumu açıklar.

### Bağlantı koparsa

Bağlıyken bağlantı koparsa kart anında gri tona geçer ve:

- çıktının üstünde kırmızı **BAĞLANTI KESİLDİ** kutusu çıkar (tıklayınca kapanır),
- konsola kalın kırmızı `!!! BAĞLANTI KESİLDİ (saat): neden` satırı yazılır (her kopmada yalnız bir kez),
- kartın kenarlığı ve durum şeridi kırmızıya döner.

Kart yeniden ulaşılabilir olunca bağlantı otomatik kurulur ve konsola `Bağlantı yeniden kuruldu — kesinti süresi …` yazılır. Ayrıntılar için **Bağlantı izleme** bölümüne bakın.

- **Kesinti bir kez yazılır.** Kopma anında bir kırmızı satır, bağlantı kalıcı olarak gelince bir "yeniden kuruldu — kesinti süresi" satırı yazılır; arada ekrana ve olay günlüğüne başka bir şey yazılmaz. Arka planda yeniden bağlanma denemeleri sürer. Kart açılırken bağlanıp hemen kopan (tutmayan) bağlantılar da sessizdir: bağlantı **5 saniye** tutunca kalıcı sayılır ve toplam süre yazılır (arada kaç kez bağlanıp koptuğu da eklenir).
- **Karta reboot gönderdiyseniz kırmızı uyarı çıkmaz.** Kartın reboot düğmesi, genel komut çubuğundaki reboot, boot ayarı kaydından sonraki reboot ya da terminale / hızlı komuta yazılan `reboot`, `reboot 2` (ve `FPGAGiveBoardReset`) gönderildikten sonraki **60 saniye** içindeki kopma beklenen kopmadır. Gönderimde ekran değişmez (komut geçersiz olabilir, kart kapanmadan önce bilgi basabilir); bağlantı gerçekten kopunca konsola `Kart yeniden başlatılıyor ("reboot", saat) — bağlantı koptu (saat); kart açılınca bağlantı otomatik kurulacak, 3 dk içinde açılmazsa uyarı verilecek` yazılır, durum şeridi sarı **Kart yeniden başlatılıyor** olur ve geçen süreyi gösterir; kenarlık kırmızıya dönmez. Kart açılınca `Kart yeniden başladı, bağlantı kuruldu — "reboot"dan bu yana …` yazılır.
- Reboot gönderildiği hâlde kart reboot yemezse (ör. komut o kabukta geçersiz) bağlantı kopmaz ve kart penceresi bağlı kalır; kartın cevabı ekranda görünür.
- Reboot'tan sonra kart **3 dakika** içinde açılmazsa kırmızı `!!! BAĞLANTI KURULAMADI (saat): kart "reboot"dan sonra 3 dk içinde açılmadı` uyarısı çıkar; kart ulaşılabilir olunca yine otomatik bağlanılır.
- Reboot gönderilmeden kopan bağlantı (kart kendi kendine yeniden başladı, kablo çıktı, ağ gitti) her zamanki gibi kırmızı uyarı verir.

### Yeni satır göstergesi

Eski çıktıyı okumak için yukarı kaydırdığınızda ekran yeni veriyle aşağı kaymaz. Bunun yerine çıktının altında **↓ Yeni Satırlar (N)** göstergesi bir kez belirir ve yalnız sayacı artar. Göstergeye tıklamak ya da elle en alta kaydırmak göstergeyi kapatır ve sayacı sıfırlar. En alttayken akış otomatik izlenir.

**Yukarı kaydırıp okurken ekran sabit kalır.** Yeni gelen satırlar okuduğunuz ekrana eklenmez, göstergede sayılır; böylece satırlar yanıp sönmez ve büyük satır sınırında (ör. 100.000) kaydırma takılmaz. En alta indiğinizde bekleyen satırlar eklenir: bir ekrandan fazlaysa ekran sona atlamaz, kaldığınız yerden aşağı okumaya devam edersiniz. Göstergeye tıklamak ya da komut göndermek doğrudan en sona götürür. Ctrl+F ile arama açılınca bekleyen satırlar da eklenir (konum korunur). Okurken bekleyen satırlar satır sınırı kadar birikirse yine eklenir.

**Fareyle seçerken seçim bozulmaz.** Kopyalamak için sol tuş basılı satırları seçerken gelen yeni satırlar ekrana hemen eklenmez; seçim sürdükçe göstergede sayılır, fareyi bırakınca hepsi birlikte eklenir. Hiçbir satır kaybolmaz. (Seri Kanal'ın günlük görünümünde de aynıdır.)

Akış izlenirken ekran yalnız **dikeyde** en alta iner; **yatay konum değişmez**. Kart penceresinden uzun log satırları ekranı sağa ya da sola kaydırmaz. Uzun bir satırın devamını görmek için alttaki yatay kaydırma çubuğunu kullanın; ekran, yeni satırlar gelse de bıraktığınız konumda kalır. Kart ekranının dikey ve yatay kaydırma çubukları her zaman görünür; son satır yatay çubuğun altında kalmaz.

## Genel komut çubuğu

Telnet sekmesinin altındaki **TÜM AÇIK KARTLARA** çubuğu, yazılan komutu ekranda açık olan tüm kartlara aynı anda gönderir (**Ctrl+G** ile odaklanır).

- Yalnız Telnet sekmesinde açık kartlar komutu alır; listede olup ekranda olmayan kartlar almaz.
- Her kart komutu **tam bir kez** alır.
- Bağlı olmayan açık kartlar atlanır ve sonuçta raporlanır: `⚠ 3/4 karta gönderildi · gönderilemedi: 192.168.1.12 (bağlı değil)`.
- Bir kartın hatası diğer kartlara gönderimi durdurmaz.
- Komut geçmişi kartlarla ortaktır ve kalıcıdır (↑ / ↓ ya da fare tekerleği, otomatik tamamlama, saat simgesi ya da Ctrl+R ile geçmiş penceresi). Bu çubuk Kart Dosya Gezgini sekmesinde görünmez.

Gönder düğmesinin yanında, kart penceresindekilerin genel karşılıkları vardır:

| Düğme | İşlev |
|---|---|
| **Hızlı komut** (şimşek ▾) | Seçili genel hızlı komutu ekrandaki tüm bağlı kartlara birer kez gönderir. Kartlardaki gibi en fazla **5** komut: ▾ ya da sağ tık listeyi açar (komuta tıklamak seçer, göndermez; ekle / düzenle / sırala / kaldır). Kaydedilir. |
| **reboot ⇄** | Sol: seçili `reboot` / `reboot 2` komutunu (onay alarak; isterseniz önce tüm ekranları temizleyerek) ekrandaki tüm bağlı kartlara birer kez gönderir. Sağ ⇄: yalnız seçimi değiştirir (göndermez). Gönderdikten sonra 4 sn pasif. |
| **Dosyaya kaydet** (disket) | Ekrandaki **her** kartın terminal içeriğini o anda alır ve **her kartı kendi dosyasına** kaydeder (aşağıya bakın). |
| **Tümünü temizle** (silgi) | Ekrandaki **her** kartın terminal ekranını ve geçmişini bir kerede temizler (kart başlığındaki silgiyle aynı iş; karta komut gönderilmez). Önce kaç kartın temizleneceğini yazarak sorar (varsayılan **Vazgeç**). |

Sonuç her zaman çubuğun sağında yazar; kaydetmede ayrıntı (hangi kart hangi dosyaya) ipucundadır.

## Terminal ayarları

Anahtarlar, satır sonu, satır sınırı ve yazı boyutu tüm kartlar için ortaktır, anında geçerli olur ve kaydedilir. Hiçbiri karta gönderilen komutu ya da bağlantıyı etkilemez; yalnız ekranda ne gördüğünüzü ve neyin kaydedildiğini değiştirir.

### Satır sonu (Enter)

Enter'a basınca komutun sonuna eklenip karta gönderilen görünmez karakter:

| Seçenek | Gönderilen | Ne zaman |
|---|---|---|
| **CR+LF (varsayılan)** | Satır başı + Yeni satır (`\r\n`) | Telnet standardı; çoğu cihaz bununla çalışır. |
| CR | Yalnız Satır başı (`\r`) | Her Enter'da iki istem (`->`) geliyorsa. |
| LF | Yalnız Yeni satır (`\n`) | Linux/Unix tarzı cihazlar; komut gidip çalışmıyorsa. |
| Yok | Hiçbir şey | Yazılan metin olduğu gibi gider. |

### Satır sınırı (varsayılan: 1.000)

Her kartın terminalinde tutulan en fazla satır sayısı (100 – 100.000). Sınıra ulaşıldığında çıktı gelmeye devam eder: her yeni satırda **en eski satır silinir**, en yeni satırlar hep görünür. Terminal hiçbir zaman tümden temizlenmez.

- Sınır her karta ayrı uygulanır; Telnet sekmesinde görünmeyen kartların arka plandaki geçmişi de sınırlıdır (bellek şişmez).
- Değiştirdiğinizde açık ve kapalı tüm kartlara hemen uygulanır.
- Eski çıktıyı okumak için yukarı kaydırdıysanız, en eski satırlar silinse de okuduğunuz yer korunur; **↓ Yeni Satırlar** göstergesi eskisi gibi çalışır.
- **Dosyaya kaydet** terminalde o an tutulan satırları (en çok bu sınır kadar) kaydeder.

### Zaman damgası (varsayılan: açık)

Ekrana düşen her yeni satırın başına `[14:32:05.123]` biçiminde saat ekler. Varsayılan olarak açıktır; kapatırsanız tercihiniz hatırlanır. Saat, satırın bilgisayara ulaştığı andır (kartın saati değil). Yalnız açıldıktan sonra gelen satırlara eklenir; anlık kayıtta da görünür.

### Dönüş değerlerini ayır (varsayılan: açık)

Komut dönüş değerlerini canlı loglardan ayırır ve kartın **Dönüş** panelinde gösterir (yukarıda "Komut dönüş değerleri"). Kapalıyken dönüş değerleri eskisi gibi terminalde görünür.

### Yazı (ortak yakınlaştırma, varsayılan: %100)

Ayar çubuğundaki **− %100 +** tüm kart terminallerinin yazı boyutunu **birlikte** değiştirir (%60 – %250). Yüzdeye tıklamak varsayılana (%100) döndürür.

- Yeni açılan kartlar da aynı boyutla açılır; tercih kaydedilir.
- Bir kartın terminalinde **Ctrl + fare tekerleği** artık yalnız o kartı değil, **tüm kartları** birlikte büyütür / küçültür.
- Klavye (Telnet sekmesinde): **Ctrl + +** büyüt, **Ctrl + −** küçült, **Ctrl + 0** %100.
- Kaydırma konumu, seçim ve renkli uyarı satırları korunur; en alttaysanız akışı izlemeye devam edersiniz.

### Dosyaya kaydet (anlık görüntü)

Önceki sürümlerdeki sürekli kayıt anahtarı yerine artık **tıklanan bir kayıt düğmesi** vardır. Sürekli kayıt (açık kaldıkça her satırı yazma) yoktur; eski ayar dosyasında açık kalmışsa açılışta kapatılır.

- **Kart başlığındaki disket**: o kartın terminalinde **tıklandığı anda** görünen içeriğin tamamını (satır sınırında tutulan tüm satırlar) bir dosyaya yazar.
- **Genel komut çubuğundaki disket**: ekrandaki **her kartın** içeriğini aynı anda alır ve **her kartı kendi dosyasına** kaydeder (çıktılar tek dosyada birleştirilmez). Ekranda olmayan kartlar kaydedilmez. Bir kartın kaydı başarısız olsa da diğerleri kaydedilir; sonuç kart kart raporlanır. Boş terminali olan kart "içerik yok" olarak raporlanır.
- Dosya: exe'nin yanındaki `logs\TelnetLoglari` klasörü (yoksa ilk kayıtta oluşur; seri pencerelerin kayıtları ayrı `logs\SeriKanalLoglari` klasörüne gider), ad: `GrupAdı_IP[_KartAdı]_anlik_yyyyMMdd_HHmmss_fff.log` (UTF-8). Her tıklama **yeni dosya** oluşturur; var olan dosyanın üzerine yazılmaz.
- Kaydetme arka planda yapılır: canlı çıktı, komut gönderme ve kaydırma kesilmez. Kartın üstünde yeşil (başarılı) ya da kırmızı (hata) bildirim çıkar; bildirime tıklamak dosyanın klasörünü açar.
- Dönüş değerleri ayrı paneldedir; kayıt **terminalde görüneni** içerir.

## Kart Dosya Gezgini

**Kart Dosya Gezgini** sekmesi (**Ctrl+2**), kartın cihazlarını, klasörlerini ve dosyalarını `devs` ve `ls` komutlarını elle yazmadan gezmenizi sağlar. Karta sağ tıklayıp **Dosya Gezgininde aç** ile de açılır.

1. Üstten **kartı seçin**. Listede yalnız **bağlı** kartlar görünür; bir karta bağlandığınızda listeye kendiliğinden eklenir. Seçili kartın bağlantısı koparsa (ör. reboot) kart listede kalır, **Bağlan** ile devam edebilirsiniz. Kart bağlıysa `devs` çalışır ve cihazlar **hemen** listelenir. Yalnız `devs` çıktısındaki **name** sütunu kullanılır (`drv refs name` ve `drv name` biçimleri desteklenir).
   - `devs`in listelediği cihazlar **beklemeden** görünür. Ardından erişilemeyenler **arka planda** ayıklanır: `/null`, `/tyCo/0`, `/pty…`, `/vio`, `/tgtsvr` gibi dosya sistemi olmadığı adından belli cihazlar hemen; diğerleri karta açılan ikinci (görünmeyen) bağlantıdan tek tek `ll "cihaz"` ile denenir ve dönüş değeri 0 olmayanlar listeden birer birer kalkar. Bu sırada beklemeniz gerekmez; gezinmeye, cihaza girmeye devam edebilirsiniz. Kartın kendi terminaline bu denetim için komut gitmez.
   - Alttaki durum satırında denetim sürerken *erişim denetleniyor…*, bitince *N erişilemeyen cihaz gizlendi* yazar; üzerine gelince gizlenen cihazların adları ve her cihaz için kartın döndürdüğü değer görünür (aynı özet kartın olay günlüğüne de yazılır). Karar, cihaza çift tıklayınca verilen kararın aynısıdır. Kaldırılan cihazlar o kart için hatırlanır. Cihazlar'dayken **Yenile** (F5) hepsini yeniden gösterip yeniden denetler.
   - 8 saniyede cevap vermeyen cihaz (ör. takılan bir ağ cihazı) listede kalır, denetim yeni bir arka bağlantıyla sonraki cihazdan sürer; durum satırında *N cihaz cevap vermedi* yazar. Üç cihaz cevap vermezse denetim durur. İkinci bağlantı açılamazsa durum satırında *erişim denetimi yapılamadı* ve nedeni yazar; liste olduğu gibi kalır.
   - **Disk boyutları:** `/ata…` ve `/bd…` ile başlayan cihazların **Boyut** sütununda boş ve toplam alan görünür (ör. *226 MB boş / 250 MB*), altında ince bir doluluk çubuğu (%90 üstü sarı, %97 üstü kırmızı). Liste beklemeden gelir; boyutlar arka planda `dosFsShow` ile birer birer öğrenilip geldikçe yazılır. Bu sırada bir cihaza girerseniz sorgu bitene kadar kısa bir bekleme olabilir. Bir diskin içindeyken alttaki durum satırında o diskin toplam / kullanılan / boş alanı yazar (ör. *250 MB toplam · 23.6 MB kullanılan (%9) · 226.4 MB boş*). Kullanılan alan Windows'taki gibi toplam − boş'tur (dosya sistemi tabloları dahil). Boyutlar Cihazlar'dayken **Yenile** (F5) ile yeniden sorgulanır.
   - Denetimden önce ya da listede kalmış bir cihaza girmek istediğinizde de denenir: `ll "cihaz"` dönüş değeri **0** ise içerik açılır. 0 dışındaysa (ör. `/null`, `/tyCo/0`) sarı uyarı şeridinde *"/tyCo/0" cihazının içine girilemiyor (dönüş değeri -1)* yazar, liste değişmez ve cihaz soluk görünür; türü **Cihaz · girilemiyor (-1)** olur.
   - İşaret, Cihazlar'dayken **Yenile** (F5) ya da kart değişince sıfırlanır; cihaz sonradan açılırsa işaret kendiliğinden kalkar.
2. Bir cihaza ya da klasöre **çift tıklayın** (veya Enter): `ll "/yol"` çalışır ve içerik **tür, boyut ve tarihle** listelenir. Kartın imajında `ll` yoksa otomatik olarak `ls` kullanılır (bu durumda boyut / tarih görünmez).
3. Üstteki **yol çubuğundan** (breadcrumb) üst klasörlere doğrudan dönebilirsiniz.
4. **Geri** (sol ok simgesi, Backspace) önceki klasöre, **Yenile** (dönen ok simgesi, F5) mevcut klasörü yeniden yükler.

**Dönüş değeri:** Listeleme komutunun dönüş değeri (`value = 0 = 0x0` satırı) metin çıktısından ayrı okunur. **0** başarılıdır ve içerik gösterilir. **0 dışındaki** değerlerde kırmızı hata şeridi çıkar ve görüntülenen liste **değişmez**. Erişilebilir ama boş klasör "Bu klasör boş" olarak gösterilir.

**İkonlar:** cihaz, klasör (sarı), dosya, `?` (türü düz `ls` çıktısından anlaşılamayan öğe; açılmaya çalışılınca klasör ya da dosya olarak kesinleşir).

**Ham cevap ▸** (sağ alt) kartın son komuta verdiği cevabı olduğu gibi gösterir; ayrıştırma sorunlarını incelemek için kullanın.

Kart Dosya Gezgini'nde gezilen kart, soldaki Kart Gezgini'nde mavi şerit ve **gezginde** etiketiyle vurgulanır (grubu kapalıysa açılır). Kart değiştirildiğinde vurgu da değişir; başka sekmeye geçince kalkar. Vurgu kartın seçimini, işaretlerini ya da bağlantısını değiştirmez.

### Sıralama ve klasörde arama

- **Sıralama:** **Ad**, **Tür**, **Boyut** ya da **Değiştirilme** başlığına tıklayın: liste o sütuna göre artan sıralanır, aynı başlığa yeniden tıklayınca azalan. Sıralanan sütunun başlığında ▲ / ▼ görünür. Klasörler her zaman dosyaların üstünde kalır; boyutu ya da tarihi bilinmeyenler sonda durur. Ad sıralaması sayıları sayı olarak dizer (`log2`, `log10`'dan önce). Cihaz listesinde Boyut boş alana göre sıralar. Tarih kartın yazdığı biçimden okunur; kart yıl yazmıyorsa içinde bulunulan yıl varsayılır. Seçilen sıralama klasör değiştirince de sürer; **Vision her açıldığında** kartın verdiği sırayla başlar. Seçili dosyalar sıralama değişince seçili kalır.
- **Klasörde arama (Ctrl+F):** listedeyken **Ctrl+F** listenin sağ üstünde arama kutusunu açar. Yazdıkça adında o metin geçen dosya ve klasörler (büyük / küçük harf fark etmez, adın herhangi bir yerinde; ör. `20261201`) vurgulanır, ilk eşleşme seçilip gösterilir. **Enter** ya da **F3** sonraki, **Shift+Enter** ya da **Shift+F3** önceki eşleşmeye gider (sonda başa döner); yanda kaçıncı eşleşmede olduğunuz görünür (ör. `3 / 12`), yoksa **Bulunamadı**. **Esc** aramayı kapatır; seçili dosya seçili kalır (açabilir, bilgisayara kaydedebilir, silebilirsiniz). Yalnız içinde bulunulan klasörde arar, karta komut göndermez; başka klasöre geçince arama kapanır.

### Dosya ve klasör işlemleri

Bir klasörün içindeyken araç çubuğu, sağ tık menüsü ve klavye kısayollarıyla:

| İşlem | Nasıl | Kartta çalışan komut |
|---|---|---|
| Dosyayı görüntüle | Dosyaya çift tık / Enter / sağ tık → Görüntüle | `copy "dosya"` (içeriği ekrana basar) |
| Varsayılan uygulamayla aç (salt okunur) | Sağ tık / Ctrl+Enter | aşağıya bakın |
| Birlikte aç… (salt okunur) | Sağ tık / Ctrl+Shift+Enter | aşağıya bakın |
| Yeni klasör | Artılı klasör simgesi / Ctrl+Shift+N | `mkdir "yol"` |
| Yeniden adlandır | Sağ tık → Yeniden adlandır / F2 | `mv "eski", "yeni"` |
| Taşı | Öğeyi bir klasörün üzerine sürükleyip bırakın · sağ tık → Taşı… | `mv "kaynak", "hedef"` |
| Kopyala | Sürüklerken **Ctrl** basılı tutun · sağ tık → Kopyala… | dosya: `copy`, klasör: `xcopy` |
| Sil | Sağ tık → Sil / Delete | dosya: `rm` · boş klasör: `rmdir` · içindekilerle: `xdelete` |

- Öğeleri yol çubuğundaki (breadcrumb) bir bölümün üzerine bırakarak üst klasörlere de taşıyabilirsiniz.
- **`EFI` korumalıdır:** Adı `EFI` olan dosya ya da klasör (büyük / küçük harf fark etmez) kartın çalışması (açılışı) için gereklidir; **silinemez, taşınamaz, yeniden adlandırılamaz**. İçindeki öğeler de korunur. Diğer klasörler silinirken ya da taşınırken içleri taranmaz; işlem hemen başlar. Menüde bu işlemler pasif görünür; Delete ya da F2'ye basılırsa karta hiçbir komut gönderilmez, uyarı şeritte gösterilir. Kopyalamak serbesttir.
- Silme her zaman onay ister. Klasörlerde **Yalnız boşsa sil** (`rmdir`, klasör doluysa hiçbir şey silmez) ve **İçindekilerle birlikte sil** (`xdelete`) seçenekleri vardır.
- Her işlemden sonra dönüş değeri kontrol edilir: **0** başarılıdır ve liste yenilenir; **0 dışı** değerde kırmızı hata şeridi çıkar; kart bir açıklama bastıysa o da yazılır.
- Türü **"Bilgisi okunamıyor"** olan öğe: kart o öğenin türünü, boyutunu ve tarihini okuyamadı (`ll` çıktısında `?---------`). Silme sürerken görünebilir; F5 ile listeyi yenileyin.
- Görüntüleyicide satır kaydırma ve **Bilgisayara kaydet…** vardır. 1 MB'tan büyük dosyalar ve metin olmayan (ikili) dosyalar için önce onay istenir. Telnet bağlantısı ASCII karakterleri taşıdığı için Türkçe karakterler `?` olarak görünebilir.

> **Eksik komut uyarısı:** Kartın imajında (sembol tablosunda) olmayan bir komut gerektiren işlemde kart `undefined symbol: …` cevabı verir ve komutu çalıştırmaz. Uygulama bunu turuncu bir uyarı olarak gösterir: *Bu işlem için gereken "xdelete" komutu kartın imajında (sembol tablosunda) yok. Kartta hiçbir değişiklik yapılmadı.*

### Çoklu seçim

Listede birden çok öğe seçilebilir:

- **Ctrl+A** tümünü seçer, **Ctrl + tık** öğe ekler / çıkarır, **Shift + tık** aralık seçer.
- Seçimle yapılabilenler: **Sil** (Delete; tek onay, kaç öğe olduğu ve adları yazar; klasör varsa "yalnız boşsa" ya da "içindekilerle birlikte"), **Bilgisayara kaydet…** (tek klasör seçilir, hepsi tek ilerleme penceresiyle iner), **Taşı… / Kopyala…** (tek hedef klasör), **sürükle-bırak** (Windows Gezgini'ne ya da masaüstüne, liste içinde bir klasöre ya da adres çubuğundaki bir klasöre; Ctrl ile kopyalama).
- **Yeniden adlandır, Görüntüle, Birlikte aç** tek öğe içindir; birden çok öğe seçiliyken menüde görünmez.
- Korumalı öğeler (**EFI**) silme ve taşımada atlanır; sonuç şeritte "N öğe silindi; M silinemedi: …" diye özetlenir. Bağlantı koparsa kalan öğeler denenmez.
- Durum satırında seçimin özeti görünür (ör. "4 öğe seçili · dosyalar 12 MB · 1 klasör").

### Birlikte aç (salt okunur)

Kart dosyasını bilgisayarınızdaki bir uygulamayla (Notepad++, XML düzenleyici, onaltılık düzenleyici vb.) açar. Dosyaya sağ tıklayın:

- **Varsayılan uygulamayla aç (salt okunur)** — Ctrl+Enter: dosya uzantısının Windows'taki varsayılan uygulaması. Uzantının ilişkili uygulaması yoksa Windows'un uygulama seçme penceresi açılır.
- **Birlikte aç… (salt okunur)** — Ctrl+Shift+Enter: Windows'un "Birlikte aç" penceresinden uygulamayı siz seçersiniz.

> **Açılan dosya SALT OKUNURDUR.** Uygulama karttaki dosyanın bilgisayarınızdaki bir **kopyasını** açar. Kopyada yaptığınız değişiklikler **karta yansımaz**. Bu size üç yerde belirtilir: ilk açılışta bir açıklama penceresi (**Bir daha gösterme** seçilebilir), her açılışta Dosya Gezgini'ndeki mavi bilgi şeridi (**SALT OKUNUR KOPYA açıldı …** ve kopyanın yolu) ve kopyanın kendisi: dosya Windows'ta **Salt okunur** olarak işaretlidir ve `…\SaltOkunur\…` klasöründedir; çoğu düzenleyici başlıkta "salt okunur" yazar ve kaydetmenize izin vermez.
>
> Kartta bir dosyayı değiştirmek için: düzenlediğiniz içeriği bilgisayarınıza **farklı kaydedin**, sonra **Yükle** ile karta gönderin.

**Dosya nasıl alınır?**

| FTP ayarları | Yöntem | Hangi dosyalar |
|---|---|---|
| Girilmiş | Kartta `copy "dosya", "<kartın FTP yolu>/Vision/_tkt_<rastgele>_dosya"` ile FTP'deki Vision klasörüne geçici bir kopya alınır, FTP'den bilgisayara indirilir, geçici kopya **her zaman** silinir. | Her tür dosya, bayt bayt aynı (ikili dosyalar dahil). |
| Girilmemiş | Sorulur: **FTP ayarları…** ya da **Metin olarak aç** (içerik `copy "dosya"` ile telnet üzerinden okunur). | Yalnız metin dosyaları (.txt, .xml, .cfg…). İkili dosyalar bu yolla bozulur. |

- Kopyalar `%TEMP%\TelnetCards\SaltOkunur\<oturum>\<kart IP>\<n>\<özgün dosya adı>` içinde tutulur; dosya adı değişmez (uygulama uzantıya göre seçilir). Aynı dosyayı tekrar açmak yeni bir kopya oluşturur, öncekini değiştirmez.
- Kopyalar uygulama kapanırken silinir; o sırada bir düzenleyicide açık olanlar bir sonraki açılışta temizlenir.
- 50 MB'tan büyük dosyalar (metin olarak açmada 1 MB) için önce onay istenir.
- Karttaki dosya ve klasör listesi bu işlemde **değişmez**.

### Bilgisayardan karta yükleme

Yükleme, kartlara dosya atarken elle izlediğiniz yolun aynısını otomatik yapar:

1. Dosya (ya da klasör) **kartın erişebildiği FTP sunucusuna**, FTP klasörünün içindeki **`Vision`** çalışma klasörüne gönderilir — sunucu, kullanıcı ve parola **o kartın kendisinden** alınır (aşağıya bakın). `Vision` klasörü yoksa ilk aktarımda otomatik oluşturulur. FTP'de bu yüklemeye özel geçici bir ad kullanılır (`_tkt_<rastgele>_dosya`); böylece **aynı dosya ya da klasör aynı anda birden çok karta** yüklenebilir, kopyalar birbirine karışmaz. Kartta dosyanın kendi adı kullanılır.
2. Kartta `copy "FTP-konumu/Vision/_tkt_<rastgele>_dosya", "hedef/dosya"` çalıştırılır. Klasörlerde `xcopy` **kullanılmaz** (FTP üzerinden `xcopy` kartın telnet bağlantısını düşürebiliyordu): kartta önce klasör ve alt klasörler `mkdir` ile açılır, sonra her dosya ayrı `copy` ile kopyalanır. İlerleme "dosya 3/12" gibi gösterilir. Klasörün içindeki öğelerden birinin adında Türkçe / özel karakter varsa yükleme başlamadan bildirilir.
3. Dönüş değeri kontrol edilir.

**Klasör yüklerken bir dosya gitmezse:** yükleme durmaz, o dosya atlanır ve kalanlar yüklenir.
- Dosya **FTP'ye gönderilemezse** (ör. dosya başka bir programda açık, FTP hatası) atlanır; kalanlar FTP'ye gönderilir ve karta kopyalanır. Bir alt klasör FTP'de oluşturulamazsa içindeki dosyalar da atlanır. Art arda 5 dosya gönderilemezse sorun dosyalarda değil FTP'dedir: yükleme durur ve neden yazılır.
- Dosya **kartta kopyalanamazsa** (`copy` hata döndürürse) atlanır, diğerleri devam eder.
- **Boyut doğrulaması:** kopyalama bitince her alt klasör tek bir `ll` ile listelenir ve her dosyanın karttaki boyutu bilgisayardakiyle karşılaştırılır. Boyutu tutmayan ("doğrulama: kartta X, bilgisayarda Y") ya da kartta bulunamayan dosya da yüklenemeyenlere eklenir. Kartta boyut gösteren `ll` yoksa bu denetim yapılmaz.
- Sonunda **"7/10 dosya karta yüklenemedi: …"** gibi toplam sayı yazar. Dosya Gezgini şeridinde ilk 5 dosya adıyla, kalanı **"… (+2)"** olarak görünür; kartın **Olay günlüğü**'nde (Dosya türü) **hepsi nedenleriyle** tam liste olarak durur.
- Bağlantı koparsa, komut kartın imajında yoksa ya da iptal edilirse kalan dosyalar denenmez; o ana kadar yüklenemeyenler ve durma nedeni yazılır.

**Büyük dosyalar:**
- Hedef `/ata…` ya da `/bd…` diskiyse yüklemeden önce diskin boş alanı (`dosFsShow`) okunur. Yüklenecek toplam boyut sığmıyorsa hiçbir şey gönderilmeden bildirilir. Aynı adla üzerine yazılacak dosyaların boyutu hesaba katılır. Boş alan okunamazsa yükleme engellenmez.
- **64 MB'tan büyük dosyalar parça parça aktarılır (iki yönde de):** tek `copy` ile 2,5 GB'lık dosya kartın FTP sürücüsünü zorlayıp telnet bağlantısını düşürüyordu. Dosya 64 MB'lık parçalar halinde FTP üzerinden taşınır (kartın RAM'i hangi dosya olursa olsun en fazla bir parça + 8 MB ara bellek kadar kullanılır); kartta parça ile hedef dosya arasındaki aktarım 8 MB'lık bloklarla yapılır (`read` / `write`; kartta 8 MB'lık ara bellek ayrılır, iş bitince bırakılır).
  - **Karta:** hedef dosya kartta bir kez açılır; her parça FTP'ye bu yüklemeye özel adla (`_parca_<rastgele>_dosya.partN`) gönderilir, kartta açılıp hedefin sonuna eklenir ve FTP'den silinir.
  - **Klasör yüklerken** içindeki 64 MB üstü dosyalar da klasörle birlikte FTP'ye gönderilmez, kartta sırası gelince aynı yolla parça parça aktarılır.
  - **Bilgisayara:** kaynak dosya kartta açılır; her parça kartta FTP'deki geçici bir dosyaya yazılır, bilgisayara indirilip yerel dosyanın sonuna eklenir ve FTP'den silinir.
  - Bir parça aktarılamazsa ya da iptal edilirse yarım kalan dosya (kartta ya da bilgisayarda) silinir ve kaç parçanın aktarıldığı yazılır.
- **Bilgisayarda yer denetimi:** karttan almadan önce (Bilgisayara kaydet, sürükle-bırak, Birlikte aç / Varsayılan uygulamayla aç) bilgisayarın diskinde yer olup olmadığına bakılır; yetmiyorsa hiçbir şey indirilmeden şeritte yazar. Açmak için alınan 50 MB üstü dosyalarda da ilerleme penceresi açılır.
- **Aktarım sürerken o karta komut gönderilmez:** komut satırına yazılan komut gönderilmez, satırda bekler ("Kartta dosya aktarımı sürüyor"); genel komut çubuğu, hızlı komut, reboot ve Sentinel düğmesi de o kartı atlar. Araya giren bir komutun çıktısı aktarımın cevaplarına karışıp dosyayı bozabilirdi. Diğer kartlar etkilenmez.
- **Doğrulama:** her parçanın sonunda kartta kaynak ve hedef dosyanın konumu (`lseek`), bilgisayarda gelen dosyanın boyutu denetlenir; tek `copy` ile yüklenen dosyaların karttaki boyutu bilgisayardakiyle karşılaştırılır. Tutmazsa "doğrulama başarısız" yazar, dosya silinir.
- **Bağlantı aktarım sırasında koparsa:** Vision yeniden bağlanınca aktarımın kartta açık bıraktığı dosyaları kapatır, ayrılan belleği bırakır ve yarım kalan dosyayı siler; kartın terminalinde bir satırla bildirilir. Kart bu arada yeniden başladıysa yalnız yarım dosya silinir (açık dosyalar ve bellek zaten bırakılmıştır).
- **Aktarım sürerken Vision kapatılırsa** sorulur: "İptal et ve kapat" aktarımı temiz biçimde durdurur (kartta dosyalar kapatılır, bellek bırakılır, yarım dosya silinir), ardından Vision kapanır.
- **FTP'de kalan geçici dosyalar:** önceki oturumlarda yarım kalan aktarımların FTP klasöründe bıraktığı geçici dosyalar (`_tkt_…`, `_parca_…`, `….partN`) kartın FTP bilgisi alınınca bulunur ve **FTP kopyalarını sil** listesine eklenir.
- **Boş alan güncel kalır:** yükleme, silme, kart içi kopyalama ve diskler arası taşımadan sonra ilgili diskin boş alanı (`dosFsShow`) yeniden okunur; doluluk çubuğu ve adres çubuğundaki boş alan hemen güncellenir.
- **Kart içinde kopyalama / taşıma** (listede sürükle-bırak, Ctrl ile kopyalama): kopyalamada ve iki disk arasında taşımada (ör. `/ata0a` → `/bd0`) bekleme süresi verinin boyutuna göre ayarlanır (klasörde önce içerik taranır). 64 MB üstü tek dosya 8 MB'lık bloklarla kopyalanır; taşımada kaynak ancak hedef eksiksiz yazılınca silinir, hata / iptalde yarım hedef silinir ve kaynak yerinde kalır. Aynı disk içinde taşıma bir yeniden adlandırmadır, anında biter.
- **İlerleme penceresi:** 50 MB'tan büyük ya da 20'den çok dosyalı yüklemelerde **Karta yükleme**, kart içinde 50 MB üstü kopyalama / taşımada **Kart içinde kopyalama / taşıma**, karttan alırken her zaman **Karttan bilgisayara** penceresi açılır. Pencerenin başlığında ve ilk satırının başında **hangi kart** olduğu yazar (ör. *Karta yükleme — 10.0.0.5 (Kart1)*); birden çok karta aynı anda yüklerken pencereler böyle ayırt edilir:
  - Üstteki çubuk toplam ilerleme: yüzde, tamamlanan / toplam boyut ve ara aşamada aktarılan. Her bayt iki aşamadan geçer (bilgisayar ↔ FTP, FTP ↔ kart); yüzde ikisinin ortalamasıdır.
  - **Anlık hız** ve **kalan süre:** FTP hızı son birkaç saniyede, kart hızı son bloklarda ölçülür; kalan süre bu anlık hızlarla hesaplanır. Hızlar saklanmaz, her aktarımda yeniden ölçülür (koşullar değişebilir).
  - Alttaki ince çubuk o anki adım ("Parça 12/40: kartta açılıp hedefe ekleniyor · 32 MB / 64 MB"). Kart parçayı FTP'den açarken ara bilgi vermez; o sırada hareketli çubuk görünür.
  - **İptal** FTP aktarımını hemen keser; kartta en geç bir blok (8 MB) sonra durulur. Yüklemede **Arka planda sürdür** pencereyi kapatır, aktarım durum şeridinde sürer.
  - Aktarım bitince pencere kendiliğinden kapanır; sonuç Dosya Gezgini şeridinde yazar.
- Bu disklerde (FAT) bir dosya en fazla 4 GB'tan biraz küçük olabilir. 4 GB ve üstü dosyalar yüklenmez, nedeni yazılır.
- 64 MB'tan küçük dosyalar tek `copy` ile aktarılır. Kart `copy` bitene kadar hiçbir şey yazmaz; Vision bu yüzden kartı dosyanın boyutuna göre bekler: 5 dakikaya ek olarak her MB için 1 saniye (2,5 GB'lık dosyada yaklaşık 48 dakikaya kadar). Kopyalama daha önce biterse hemen devam edilir. Durum şeridinde dosyanın boyutu ve "kartta kopyalama dakikalar sürebilir" notu görünür. Aynı bekleme karttan bilgisayara alırken de geçerlidir.

Yüklemek için: Windows Gezgini'nden dosyaları listeye **sürükleyip bırakın** (bir klasörün üzerine bırakırsanız o klasöre; boş bir klasöre de bırakılabilir) ya da **Yükle** (yukarı ok simgesi) düğmesini kullanın. Hedefte aynı adlı öğe varsa üzerine yazmadan önce sorulur.

### Karttan bilgisayara (sürükle-bırak ya da "Bilgisayara kaydet…")

Yüklemenin tersi de çalışır: listedeki bir **dosyayı ya da klasörü** Windows Gezgini'ne, masaüstüne ya da herhangi bir klasöre **sürükleyip bırakın**. Öğe karttan alınıp bırakılan yere kopyalanır.

- Sürükleme başlarken hiçbir şey indirilmez. Vision dışına **bırakıldığı anda** küçük bir ilerleme penceresi açılır ("… karttan alınıyor"). Dosyalar yüklemedeki yolun tersiyle alınır: kartta `copy` ile FTP konumuna geçici kopya, FTP'den indirme, geçici kopyanın silinmesi. İkili dosyalar (.bin, .out …) bozulmadan gelir. İndirme bitince Windows Gezgini dosyaları bırakılan yere kopyalar; aynı adlı dosya varsa Gezgin kendisi sorar.
- **Klasör** sürüklenirse alt klasörleriyle birlikte alınır (klasörler tek tek listelenir, dosyalar sırayla indirilir; ilerleme penceresinde *3 / 12 · alt\dosya.txt* gibi görünür). En fazla 300 klasör / 3000 dosya; daha büyükse alt klasörleri ayrı ayrı alın.
- İndirme, bırakma Windows Gezgini'ne iletilmeden önce Vision'da yapılır; Gezgin beklemez, bitince dosyayı alır. Büyük dosyalarda biraz sürebilir; **İptal** o anki dosya bitince durdurur ve hiçbir şey kopyalanmaz.
- Bırakılan yer dosya kabul etmiyorsa (ör. bir uygulamanın düğmesi) hiçbir şey indirilmez.
- Listenin içine bırakmak eskisi gibi kart içinde **taşır** (Ctrl ile **kopyalar**); bilgisayara indirme yapılmaz.
- Sürüklemek yerine sağ tık → **Bilgisayara kaydet…** ile klasör seçerek de alabilirsiniz; bitince kayıt yeri Windows Gezgini'nde açılır. Aynı adlı öğe varsa üzerine yazmadan önce sorulur.
- FTP bilgisi kart bağlıyken otomatik alınır (yüklemedeki gibi). Alınamazsa neden şeritte yazar.

- Hata olursa hangi aşamada olduğu, nedeni, **FTP sunucusunun cevabı** ve adresi birlikte yazılır. Örnek: *imaj.bin: FTP'ye gönderilemedi (FTP klasörüne yazılamadı: kullanıcının bu klasörde yazma izni yok ya da klasör yok — sunucu: 550 Permission denied · ftp://192.168.1.100:21/upload/imaj.bin)*.
- Adında Türkçe ya da özel karakter (ç, ş, ğ, ü, ö, ı, İ, çift tırnak) olan dosyalar FTP'ye hiç gönderilmeden açıklamayla reddedilir: kartın kabuğu bu adları doğru yazamaz. Dosyayı İngilizce karakterlerle yeniden adlandırın. Boşluk, `#` ve `%` sorun değildir.
- Pasif kipte FTP veri bağlantısı kurulamazsa gönderim bir kez etkin kiple denenir ve bu bilgi sonuçta yazar.

### FTP kopyalarını sil

Yüklenen her dosya önce FTP sunucusundaki **`Vision`** klasörüne kopyalanır. Kopyalama başarılı olunca FTP kopyası silinir ("kopyalama sonrası hemen sil" açıksa — varsayılan); aktarım **başarısız olursa** kopya FTP'de kalır. Bu kopyalar her zaman `Vision` klasöründe durduğu için FTP sunucusunda zaten bulunan dosya ve klasörlerle **karışmaz**; isterseniz FTP'de `Vision` klasörünü tümüyle silebilirsiniz (bir sonraki aktarımda yeniden oluşturulur).

- Bir karta yükleme **başlar başlamaz** Dosya Gezgini'ndeki **FTP kopyalarını sil** düğmesi (çöp kutusu) etkinleşir; yükleme başarılı da olsa başarısız da olsa (yarım dosya kalmış olabilir) etkin kalır.
- Tıklayınca onay istenir ve **yalnız bu kartın** FTP'de bıraktığı kopyalar silinir; karttaki dosyalara dokunulmaz. Silinince düğme pasifleşir. Zaten silinmiş kopyalar sorun çıkarmaz.
- Düğmenin ipucu silinecek kopyaları listeler. Her kartın listesi ayrıdır.

### FTP ayarları (kart başına otomatik)

FTP sunucusu, kullanıcı ve parola **elle girilmez**. Her kart için, o kartın kendisinden `version` komutuyla alınır. Komutun cevabındaki `Boot line:` (`BootLine:`) satırının altında kartın boot satırı bulunur:

```
Boot line:
fei(0,0)host:/vxWorks e=192.168.1.10:ffffff00 h=192.168.1.100 u=ftpuser pw=parola f=0x8
```

| Boot satırındaki değer | Kullanım |
|---|---|
| `h=` | FTP sunucusu (IP) |
| `u=` | FTP kullanıcı adı |
| `pw=` | FTP parolası |
| `gei(0,0)host:` (satır başı) | Kartın aygıt adı: parantez kapandıktan sonra `:` işaretine kadar olan kelime (`:` hariç). Kartın FTP yolu `/host.` + bu ad olur: `gei(0,0)host:` → `/host.host`, `gei(1,0)ali:` → `/host.ali`. |

- Bilgi, kart bağlıyken ilk FTP işleminde (yükleme, "Birlikte aç", bağlantı sınaması) otomatik alınır ve **yalnız o kart için, yalnız bellekte** tutulur. Başka kartın bilgisi asla kullanılmaz. Bağlantı kopunca / kesilince silinir; yeniden bağlanınca tekrar alınır.
- Parola ekranda, ayar dosyasında ve log'larda gösterilmez; Dosya Gezgini'nin **Ham cevap** panelinde `••••••` olarak görünür. Eski sürümlerde elle girilmiş parola ayar dosyasından silinir. (Boot ayarı kayıtları bunun dışındadır: kaydettiğiniz boot ayarları parola dahil saklanır.)
- Yalnız `Boot line:` işaretinden sonraki boot satırı okunur; `version` çıktısının diğer satırları (sürüm, `value = …`) karışmaz. Değer `=` işaretinden sonraki boşluğa kadar olan kısımdır (değerin içindeki `:` / `=` bölünmez). `version` etkileşimli değildir; karta tek komut gider ve hiçbir boot parametresi değiştirilmez.
- Bilgi alınamazsa nedeni yazılır: komut kartın imajında yoksa turuncu uyarı; `h` / `u` / `pw` eksikse hangisinin eksik olduğu (parola boşsa kart dosyalara FTP yerine RSH ile erişiyor olabilir); adres geçersizse adres.

**FTP** (dişli simgesi) penceresi:

| Bölüm | Açıklama |
|---|---|
| Bu kartın FTP bilgisi | Karttan alınan sunucu, kullanıcı, kartın FTP yolu (`/host.…`) ve aygıtı (parola gösterilmez). **Karttan yeniden al** ile tazelenir. |
| FTP klasörü | Dosyaların gönderileceği klasör, FTP oturumunun açıldığı klasöre göre (ör. `upload`; boş = kök). Tüm kartlar için ortak. |
| Kartın aynı klasörü gördüğü yol | **Karttan otomatik dolar ve kaydedilmez:** `/host.` + kartın aygıt adı + FTP klasörü. Aygıt adı kartın `version` çıktısındaki boot satırından alınır (parantezden sonra `:` işaretine kadar): `motetsec(0,0)mkozdem:vxWorks` → `/host.mkozdem`; FTP klasörü `upload` ise `/host.mkozdem/upload`. Her kart kendi yolunu kullanır. Gerekirse elle değiştirebilirsiniz; değişiklik **yalnız o kart ve o bağlantı** için geçerlidir (`host:` gibi `:` ile biten bir aygıt yazılırsa eski biçim `host:upload` kullanılır). **Karttan yeniden al**, bağlantının kopması ya da uygulamanın yeniden açılması yolu karttan gelen değere döndürür. Eşleme satırı (FTP'deki `…/Vision` ↔ kartın gördüğü `…/Vision`) sonucu gösterir. |
| Port, Pasif kip | Tüm kartlar için ortak. |
| Kopyalama sonrası hemen sil | Açıksa kartta kopyalama başarılı olunca FTP kopyası hemen silinir (varsayılan: **açık**; önceki sürümden gelen ayarlarda da ilk açılışta bir kez açılır, sonra seçiminiz korunur). |

**Bağlantıyı sına** yalnız bağlanmayı değil, yüklemenin gerçekten çalışacağını **aşama aşama** sınar:

1. FTP oturumu, `Vision` çalışma klasörünün oluşturulması (varsa dokunulmaz) ve listelenmesi
2. `Vision` klasörüne yazma (küçük bir deneme dosyası)
3. **Kartın** aynı dosyayı görmesi (kart, `…/Vision` klasörünü listeler)
4. Deneme dosyasının silinmesi

Bağlantı başarılı olsa da yazma izni yoksa ya da kartın gördüğü yol FTP klasörüyle aynı yer değilse hangi aşamada ve neden başarısız olduğu yazılır.

> Dosya Gezgini ayrı bağlantı açmaz; kartın mevcut bağlantısını kullanır. Kart bağlı değilse bu belirtilir ve **Bağlantı Kur** düğmesi gösterilir. Gezginin komutları ve cevapları terminale yazılmaz; terminal komutlarıyla sırayla çalışır, cevaplar birbirine karışmaz.

## Seri Kanal

**Seri Kanal** sekmesi (**Ctrl+3**), kartlara Telnet'in yanında **COM portundan** (USB-seri çevirici ile) bağlanmanızı sağlar; TeraTerm açmanıza gerek kalmaz. Telnet'ten tamamen bağımsızdır: kartın ağı yokken, açılış sırasında ya da bootrom'dayken de çalışır.

- **Solda** (sol menü) bilgisayarda görünen seri portlar Windows'taki adlarıyla listelenir (ör. *COM7 · USB Serial Port · 115200 8N1 · kapalı*). Nokta: yeşil açık, kırmızı hata, gri kapalı. Ad verdiğiniz bir port şu an takılı değilse "takılı değil" olarak listede kalır. Liste USB çevirici takılıp çıkarıldıkça kendiliğinden güncellenir.
- **Porta çift tıklayın** ya da seçip **Aç**'a basın: sağda port penceresi açılır ve port açılır. Sağ tık: Aç ve bağlan / Kapat / Ayarlar….
- **En fazla 12 port** aynı anda açılabilir. Pencereler Telnet'teki gibi ızgarada durur; her pencere **büyütülebilir** (büyüt düğmesi ya da başlığa çift tık) ve tekrar ızgaraya döner.
- Port aynı anda yalnız bir programda açılabilir: TeraTerm'de açıksa Vision açamaz ve bunu söyler ("port başka bir programda açık").

### Seri port ayarları

**Ayarlar…** (ya da pencere başlığındaki dişli) TeraTerm'deki *Serial port setup* gibidir. Üstte hangi portun ayarlanacağı seçilir; her portun ayarı ayrı saklanır.

| Alan | Açıklama |
|---|---|
| Ad | Porta takılı kartın adı (ör. "Kart 3"). Port numarası takılan USB girişine göre değişebildiği için ad vermeniz önerilir; listede ve pencere başlığında görünür. |
| Baud rate | Hız (1200 – 921600). Kartın hızıyla aynı olmalı; yanlışsa ekrana anlamsız karakterler gelir. Varsayılan 115200. |
| Data / Parity / Stop | Karakter biçimi; kartlarda genelde **8 / none / 1** (8N1). |
| Flow control | Akış denetimi: none (kartlarda genelde böyle), Xon/Xoff ya da hardware (RTS/CTS). |
| Transmit delay | Gönderirken karakter başına / satır başına bekleme (msec). Kart hızlı gelen yazıyı kaçırıyorsa (ör. bootrom'a uzun komut yapıştırınca harf eksik gidiyorsa) 1–5 msec/char verin; sorun yoksa 0. |

**Varsayılanlar** 115200 · 8 · none · 1 · none · 0 / 0 değerlerine döndürür. Açık bir portun ayarı değiştirilemez (adı değiştirilebilir); önce portu kapatın. Ayarlar `config.xml`'de saklanır.

### Seri pencere

Seri pencereye **iki yoldan** yazılır:

- **Alttaki komut satırı (Telnet'teki gibi):** komutu yazın, gerekirse düzeltin, **Enter** (ya da Gönder) satırı karta gönderir (sonunda Enter). Kart yazılanı geri yansıttığı için komut ekranda da görünür. Komut satırı boşken Enter yalnız Enter gönderir (ör. "Press [Enter] to directly boot"). **↑ / ↓** ya da komut satırının üzerinde **fare tekerleği** geçmişte gezinir; yazarken geçmişten öneri çıkar (Tab / → ile kabul); **Ctrl+R** ya da komut satırının sağındaki saat düğmesi seri komut geçmişini açar: seçilen komut komut satırına yazılır, çift tık hemen gönderir. Seçim yokken **Ctrl+C** karta kesme gönderir, **Ctrl+X** de karta gider (kart bununla yeniden başlar); komut satırında metin seçiliyse Ctrl+C / Ctrl+X her zamanki gibi kopyalar / keser.
- **Doğrudan yazma (TeraTerm gibi):** terminale tıklayıp yazın; her tuş anında karta gider ve ekrana kartın yankısı gelir. Enter (CR), **Backspace** (BS), **Delete** (DEL), Tab, Esc, oklar, **F1–F12**, Home / End / PgUp / PgDn / Insert ve **Ctrl+harf** karta gönderilir; kodlar TeraTerm'in varsayılan ayarlarıyla aynıdır. Bir tuşun kodu ("Transmit delay" açık olsa da) tek seferde gider. Böylece kart açılırken çıkan "Press [F2/Del] to enter setup", "Press [F10] to show boot menu" menülerine girilebilir. Terminal odaktayken F1 yardımı değil karta gider (yardım Yardım menüsünden açılır). Ekranı klavyeyle kaydırmak için **Shift + PgUp / PgDn / Home / End**.
- Seri Kanal sekmesinde Ctrl+harf uygulama kısayolları (Ctrl+N, Ctrl+G, Ctrl+B …) çalışmaz; yalnız sekme geçişi (Ctrl+1…5) çalışır. Sol menüyü bu sekmede ◀ düğmesiyle gizleyin.
- **Kopyalama:** fareyle seçtiğiniz metin kendiliğinden panoya kopyalanır; **Ctrl+C** de seçili metni kopyalar (seçim varken karta kesme gitmez; seçim yoksa Ctrl+C karta kesme gönderir). Sağ tık → Kopyala.
- **Yapıştırma:** **Ctrl+V**, **Shift+Insert** ya da sağ tık → Yapıştır; satır sonları CR olarak gönderilir.
- **Arama (Ctrl+F):** alttaki **komut satırındayken** **Ctrl+F** çıktıda arama kutusunu açar (Telnet'teki gibi: tüm eşleşmeler çerçeveli, Enter / F3 sonraki, Shift+Enter / Shift+F3 önceki, Esc kapatır). Terminale doğrudan yazarken Ctrl+F karta gider; önce komut satırına tıklayın. Ekran görünümünde arama yoktur.
- **Seri komut geçmişi:** iki yoldan Enter ile gönderdiğiniz satırlar Telnet geçmişinden **ayrı** bir dosyada saklanır. Telnet'teki gibi her **portun** kendi geçmişi de tutulur: otomatik tamamlama, Tab ile eşleşmeler arasında gezinme, ↑ / ↓ ve geçmiş penceresi önce o portta yazılanları, sonra diğer portlarınkileri kullanır.
- **Dosyaya kaydet:** ekrandaki çıktıyı sormadan `logs\SeriKanalLoglari` klasörüne kaydeder (klasör yoksa oluşur; ad: `Port[_Ad]_anlik_yyyyMMdd_HHmmss_fff.log`, ör. `COM7_Kart_3_anlik_…`). Kayıttan sonra çıkan bildirime tıklayınca dosya Windows Gezgini'nde seçili açılır. **Temizle** ekranı temizler; seri çıktı sürekli kaydedilmediğinden silinen ekran geri gelmez, bu yüzden önce sorar.
- **Ekran görünümü (BIOS / boot menüsü):** Kartın BIOS'u, kurulum ekranı ya da boot manager'ı gibi **tam ekran** çizen gösterimler, TeraTerm'deki gibi terminal olarak gösterilir (seçili satır, renkler, çerçeveler, imleç). Ekran görünümü günlükle **tek sayfa** gibidir: aynı yazı tipi ve boyutu, sol üstten başlar, pencerenin tamamını kaplar (BIOS kendi 80×25 alanına çizer); yazı yalnız pencere 80×25'e yetmeyecek kadar küçükse küçülür. Renkler **temaya** çevrilir: kartın siyah zemini temanın terminal zemini, gri / beyaz yazı temanın yazısı, seçili satır temanın seçim rengi; mavi, kırmızı, sarı gibi renkler temanın vurgu, hata ve uyarı tonlarıyla görünür. Kart ekranı temizleyip tam ekran çizmeye başlayınca pencere **kendiliğinden** Ekran görünümüne geçer; günlüğe yalnız bir bilgi satırı düşer ("Kart tam ekran çizmeye başladı"). Kart yeniden akan yazıya dönünce (ör. işletim sistemi açılırken, 25 satır gelince) kendiliğinden günlüğe döner: **ekranın son hâli** (menüden çıkarken BIOS ekranı temizlediyse temizlenmeden önceki ekran da) metin olarak günlüğe eklenir, altına akan satırlar gelir; böylece sayfa değişmiş gibi olmaz ve yukarı kaydırınca BIOS'ta ne seçildiği görünür. Başlıktaki **ekran / kitap** düğmesiyle iki görünüm arasında elle de geçilir. Ekran görünümünde de tuşlar (oklar, Enter, Esc, F tuşları, Del) karta gider; **Dosyaya kaydet** o anki ekranı kaydeder; sağ tık → Ekranı kopyala.
- Günlükte, kartın satır başına dönüp (CR) aynı satırı yeniden yazdığı çıktılar (ilerleme göstergeleri, kabuğun satırı yeniden çizmesi) TeraTerm'deki gibi aynı satırı günceller.
- **Karakter kodlaması:** gelen ve giden yazı UTF-8'dir (TeraTerm'deki "Kanji In / Out: UTF-8" gibi); Türkçe karakterler doğru görünür ve gider.
- **Çok satırlı yapıştırma:** birden çok satır içeren metin yapıştırılırken önce sorulur (kaç satır gideceği ve metnin başı gösterilir; varsayılan **Vazgeç**), çünkü her satır Enter'la gidip komut olarak çalışır. Tek satır sorulmadan gider.
- Ekranda en fazla 20.000 satır tutulur. En alttayken yeni çıktı izlenir; **yukarı kaydırıp okurken gelen çıktı ekranı kaydırmaz**, ortada **"↓ Yeni Satırlar (N)"** göstergesi çıkar (tıklayınca en alta iner). En alta kaydırınca ya da yazınca izleme yeniden başlar.
- Alttaki şerit portun durumunu yazar. USB çevirici çıkarılırsa port kapanır ve şeritte nedeni görünür; pencereyi kapatmak portu da kapatır.

## Sentinel

**Sentinel** sekmesi (**Ctrl+4**), kartın içindeki Sentinel web sunucusunun sayfasını (`http://kartIP:8080`) **uygulamanın içinde** gösterir; ayrı bir tarayıcı açılmaz.

- **Solda** bağlı kartlar listelenir; Sentinel'i çalışanlar üstte ve yeşil nabız simgesiyle görünür. Bağlantısı kopmuş ama sayfası son hâliyle duran kartlar da listede kalır (sarı, "koptu · son görüntü"). Bir karta tıklayın.
- **Sağda** seçilen kartın sayfası görünür. Sayfa kendini kendisi yeniler; elle yenilemek için **Yenile** (F5).
- Sunucu çalışmıyorsa sayfanın yerine açıklama çıkar; sağ üstteki **Başlat** ile buradan da başlatabilirsiniz (çalışırken **Durdur**).
- **Kart bağlantısı koparsa sayfa kapanmaz, son hâliyle kalır** (beklenmeyen kopma, reboot, kartın kilitlenmesi). Tarayıcıda açık bıraktığınız sayfa gibi: oturum sürmez, ama sayfanın içinde gezip soketlere, task durumlarına ve en son kalan bilgiye bakabilirsiniz. Sayfanın üstünde sarı **"Kart bağlantısı koptu — saat'teki son görüntü"** şeridi çıkar; donmuş veri canlı sanılmasın diye.
  - Kart geri gelince sayfa **kendiliğinden yenilenmez** (hatanın izi kaybolmasın); şerit "Kart yeniden bağlandı — bu, … son görüntü" olur. Canlı sayfaya dönmek için **Başlat** ile Sentinel'i başlatın ya da **Yenile** (F5). Kart bağlı değilken Yenile kapalıdır (son görüntüyü silerdi).
  - Kartın bağlantısını siz keserseniz (**Kes**) ya da kart listeden silinirse son görüntü kapanır.
  - Son görüntüler de 8 sayfa sınırına sayılır; yer gerekince en eski son görüntü (seçili olan değil) kapanır.
- Sunucuyu siz durdurursanız (**Durdur**) ya da kart bağlıyken sunucu kapanırsa sayfa kapanır ve açıklama görünür; yeniden açılınca sayfa kendiliğinden gelir.
- **Sayfa yalnız bu Vision'da Sentinel düğmesiyle ya da Başlat ile başlatılınca açılır.** Komut satırından `SentinelWebServerBaslat` yazmak ya da Sentinel'i başka bir bilgisayardan başlatmak sayfayı açmaz; Vision da o karta 8080'den bağlanmaz (Sentinel tek / çoklu istemci yapısını bozmamak için). Böyle bir kart "çalışmıyor" görünür; göstermek için **Başlat**'a basın (karta başlatma komutu yeniden gider, sayfa açılır). Durdurunca, kart bağlantısı kopunca ya da kart yeniden başlayınca yeniden göstermek için tekrar **Başlat** gerekir.
- Sentinel'i bu Vision'da başlatılan **her kartın sayfası arka planda açık tutulur**, Sentinel sekmesi hiç açılmamış olsa da. Kart böylece Sentinel'e bağlı bir tarayıcı görür ve terminale *"Browser bağlandı / Browser bağlantısı kapandı; yeni client bekleniyor"* loglarını basmaz. Sekmeye geçince seçilen kartın sayfası kaldığı yerden görünür; bağlantı kopmaz, sayfadaki sayaçlar sıfırlanmaz. Sentinel durdurulunca o kartın sayfası kapatılır; kart bağlantısı kopunca son hâliyle kalır (yukarıda).
- Aynı anda en fazla **8 kartın** sayfası açık tutulur (her sayfa bir tarayıcıdır ve bellek kullanır). Dokuzuncu kartta Sentinel yine çalışır, ancak sayfası açılmaz ve kart bu logları basmaya devam edebilir; o kart seçilince açıklama çıkar.
- Başlatırken sunucu açılana kadar birkaç saniye geçer; bu arada terminale bir iki log satırı düşebilir.
- Sayfa **Microsoft Edge (WebView2)** motoruyla gösterilir; sayfadaki düğmeler, veri çekme ve kendi yenilemesi tarayıcıdaki gibi çalışır. Edge WebView2 Runtime Windows 11'de ve güncel Windows 10'da hazır gelir.
- Edge görüntüleyicisi açılamazsa sayfa Windows'un eski görüntüleyicisiyle açılır; üst çubukta sarı **"Eski görüntüleyici — …"** uyarısı nedeni yazar ve sayfa her 2 sn'de yeniden yüklenir. Bu durumda sayfadaki betikler (düğmeler) çalışmayabilir. Uyarının üzerine gelince ne yapılacağı görünür:
  - **lib klasörü eksik:** yalnız `Vision.exe` kopyalanmış. Vision'ı kapatıp paketteki klasörü `lib` ile birlikte, bütün olarak kopyalayın.
  - **lib dosyaları yüklenemedi:** paketi yeniden indirip bilgisayarın kendi diskine kopyalayın.
  - **WebView2 Runtime yok:** Microsoft'un **WebView2 Runtime** kurulumunu yapın.
  - **Edge başlatılamadı:** Vision'ı kapatıp yeniden açın; sürerse `logs\hatalar.log` dosyasına bakın.

## Komut Kütüphanesi

**Komut Kütüphanesi** sekmesi (**Ctrl+5**), VxWorks 6.4 kart komutlarının açıklamalarını, yazılışlarını ve örnek çıktılarını tek yerde toplar. Kütüphane **Vision'a gömülüdür ve salt okunurdur**: uygulamadan komut ya da modül eklenemez, düzenlenemez, silinemez, taşınamaz; exe'nin yanında ayrı bir komut dosyası da yoktur. Yeni komutlar ve düzeltmeler Vision'ın sonraki sürümleriyle gelir.

### Komutlar

Vision, VxWorks 6.4 kabuğunun (C yorumlayıcısı, `->` istemi) sık kullanılan **113 komutuyla** birlikte gelir. Her komutta ne işe yaradığı, yazılışı / örnek kullanımı ve varsa kartın verdiği örnek çıktı vardır. Komutlar 12 modülde toplanmıştır:

| Modül | Komutlar |
|---|---|
| Kabuk kullanımı | `help`, `h`, `printf`, değişken tanımlama, `lkup`, `lkAddr`, `cmd`, `logout`, `dbgHelp`, `ioHelp`, `netHelp`, `spyHelp`, `rtpHelp`, `timexHelp`, `<`, `>` |
| Sistem bilgisi | `version`, `sysModel`, `sysClkRateGet`, `sysClkRateSet`, `tickGet`, `spy`, `spyStop` |
| Görevler (task) | `i`, `ti`, `sp`, `taskSpawn`, `td`, `ts`, `tr`, `tt`, `taskPrioritySet`, `checkStack`, `period`, `repeat`, `taskShow`, `w` |
| Bellek | `memShow`, `d`, `m`, `l`, `memPartShow`, `adrSpaceShow`, `vmContextShow` |
| Modüller ve semboller | `moduleShow`, `ld`, `unld`, `printErrno`, `unldByModuleId` |
| Boot / BSP ayarları | `bspBootChange`, `bootChange`, `reboot`, `reboot 2`, `bootParamsShow`, `FPGAGiveBoardReset` |
| Dosya sistemi | `devs`, `ls`, `ll`, `cd`, `pwd`, `copy`, `xcopy`, `mv`, `rm`, `mkdir`, `rmdir`, `xdelete`, `iosFdShow`, `llr`, `rename`, `cp`, `dosFsShow` |
| Ağ | `ifShow`, `inetstatShow`, `ping`, `routeShow`, `routeAdd`, `arpShow`, `hostShow`, `hostAdd`, `tcpstatShow`, `netStackSysPoolShow`, `ifconfig`, `netstat`, `netstat "-a"`, `sockShow`, `ipcom_socketclose`, `sysvar list`, `syslog list` |
| Senkronizasyon nesneleri | `semShow`, `msgQShow`, `show` |
| Hata ayıklama | `b`, `bd`, `c`, `s`, `edrShow`, `debugAgentStart` |
| Süreçler (RTP) | `rtpShow`, `rtpi`, `rtpSp`, `rtpSpawn` |
| Zamanlayıcılar ve watchdog | `timer_create`, `timer_connect`, `timer_settime`, `timer_gettime`, `timer_cancel`, `timer_delete`, `wdCreate`, `wdStart`, `wdCancel`, `wdDelete`, `wdShow` |

- Örnek çıktılar temsilîdir: adresler, görev kimlikleri ve satırlar kartın BSP'sine ve imajına göre değişir. Bir komut kartın imajında yoksa kart `undefined symbol` der; `lkup "ad"` ile kartta olup olmadığına bakabilirsiniz.
- `FPGAGiveBoardReset` ve `debugAgentStart` standart VxWorks komutu değildir (karta / BSP'ye özel); açıklamaları sonraki sürümlerde netleştirilecektir. `sysvar list` ve `syslog list` IPCOM komutlarıdır ve `cmd` ile geçilen komut yorumlayıcısında yazılır.

### Karta aktar

Bir komutu kütüphaneden alıp doğrudan bir kartta denemek için:

1. Komutu seçin; **YAZILIŞ / ÖRNEK KULLANIM** başlığının sağındaki **Karta aktar**'a tıklayın (ya da soldaki listede komuta sağ tık → **Karta aktar**).
2. Açılan listeden kartı seçin. Kartlar gruplarıyla ve bağlantı durumlarını gösteren renkli noktayla listelenir; en altta **Ekrandaki tüm kartlar** seçeneği komutu genel komut çubuğuna yazar.
3. Vision Telnet sekmesine geçer, kartı açar (açıksa öne getirir) ve komutu kartın komut satırına **yazar — göndermez**. Argümanları (ör. dosya yolu, görev adı) düzenleyip **Enter** ile gönderin.

- Yazılış birden çok satırsa (birden çok örnek), aktarmadan önce yazılış kutusunda istediğiniz satırı **seçin**; seçmezseniz ilk satır aktarılır. Satır sonundaki ` // açıklama` kısmı aktarılmaz.
- Kart bağlı değilse önce bağlanılır; bağlantı kurulunca komut yazılır. Bağlanılamazsa kartta uyarı çıkar ve komut yazılmaz.

### Ekran

| Bölüm | Ne gösterir |
|---|---|
| Üst çubuk | Toplam komut ve modül sayısı. |
| Sol liste | Arama kutusu ve modül ağacı; ana pencerenin **sol menüsünde** durur (diğer sekmelerle aynı genişlikte). Sol menü kenar çubuğu düğmesiyle ya da Ctrl+B ile gizlenince komut sayfası tüm genişliği kullanır (uzun örnek çıktıları okumak için); Ctrl+F menü kapalıysa açıp aramaya gider. Her modül başlığında komut sayısı yazar; başlığın solundaki ok ile modül daraltılır / genişletilir. Alttaki iki simge tüm modülleri genişletir / daraltır. |
| Komut sayfası | Komutun adı, bulunduğu modül (tıklayınca modülün sayfasına gider), açıklama, yazılış (**Karta aktar** ile bir kartın komut satırına, **Kopyala** ile panoya) ve örnek çıktı. |
| Modül sayfası | Bir modül başlığı seçilince açılır: modülün açıklaması, komut sayısı ve komutlarının listesi (ad, yazılış, özet). Listeden bir komuta tıklamak o komutu açar. |

### Arama ve gezinme

- **Arama:** Sol üstteki kutu (Ctrl+F) ad, açıklama, yazılış, örnek çıktı **ve modül adında** arar; Türkçe büyük / küçük harf duyarsızdır. Sonuçlar modüllerine göre gruplanır; adı aramayla başlayan komutlar önce gelir. Modül adını yazmak (ör. `ağ`) o modülün tüm komutlarını getirir. Esc aramayı temizler.
- **Klavye:** ↑ / ↓ listede gezinir; modül başlığında ← / → daraltır / genişletir, Enter açıp kapatır; komut üzerinde ← modül başlığına çıkar.
- **Sağ tık:** komutta **Yazılışı kopyala** ve **Karta aktar**; modül başlığında **Tümünü genişlet / daralt**.

### Kütüphaneyi güncelleme (geliştirici için)

Komutlar projedeki `Komutlar\Komutlar.xml` dosyasındadır ve derlemede exe'ye gömülür. Komut eklemek ya da düzeltmek için bu dosya düzenlenip yeni sürüm derlenir. Biçim:

```
<KomutKutuphanesi Surum="2">
  <Modul Ad="Görevler (task)">
    <Aciklama>Görevleri listeleme, durdurma ve başlatma.</Aciklama>
    <Komut Ad="i">
      <Aciklama>Sistemdeki görevleri özetler.</Aciklama>
      <Yazilis>i
i "tShell0"</Yazilis>
      <OrnekCikti>  NAME   ENTRY   TID ...</OrnekCikti>
    </Komut>
  </Modul>
</KomutKutuphanesi>
```

Yazılışta her satır ayrı bir örnektir; satır sonundaki ` // açıklama` kısmı karta aktarılmaz.

## Bağlantı izleme ve otomatik yeniden bağlanma

Uygulama, bağlı kartların ulaşılabilirliğini komut beklemeden sürekli denetler. Denetim **TCP keepalive** ile mevcut bağlantı üzerinden yapılır: işletim sistemi boştaki bağlantıya küçük yoklama paketleri gönderir; bunları kartın kabuğu değil TCP yığını cevaplar. Terminale hiçbir şey yazılmaz, komutlarla çakışmaz, ek bağlantı açılmaz.

- **Algılama:** Varsayılan ayarlarla kart kapandığında ya da kablosu çekildiğinde kopma yaklaşık **6–9 saniyede** algılanır. Tek bir kayıp yoklama kopma sayılmaz; 3 ardışık cevapsız yoklama gerekir. Birkaç saniyelik geçici kesintiler uyarı üretmez.
- **Yeniden bağlanma:** Kopan kart, ulaşılabilir olunca aynı oturum üzerinden kendiliğinden yeniden bağlanır; kart gelene kadar süre sınırı olmadan denenir. Başarısız denemeler ve bağlanıp hemen kopan bağlantılar sessizdir.
  - **Karta reboot'u bu Vision gönderdiyse:** kart açılana kadar **2 saniyede bir** denenir.
  - **Bağlantı habersiz koptuysa** (kartı başka biri yeniden başlattı, kart çöktü, ağ gitti): ilk deneme **30 saniye sonra**, sonra **15 saniyede bir**.
  - Neden: kartlara birden çok kişi bağlanabilir ama kartın logları kart açıldıktan sonra **ilk bağlanan** oturuma gider. Reboot'u atanın Vision'ı önce bağlanır, loglar ona gelir; o kartta bağlı olan diğer kişilerin Vision'ı biraz sonra bağlanır (komut gönderebilirler, loglar onlara gelmez).
  - Bu süreler ayar dosyasında değildir. Kesinti ekrana ve olay günlüğüne yalnız bir kez (kopma) ve kalıcı bağlantıda bir kez (toplam süre) yazılır.
- **Durdurma:** Kopmuş kartta **Bağlantıyı Kes** derseniz otomatik yeniden bağlanma durur.
- **Kapsam:** Hiç bağlanmadığınız kartlara izleme amacıyla bağlantı açılmaz.

### İzleme ayarları (isteğe bağlı)

Arayüzde ayar yoktur; değerler `%APPDATA%\TelnetCards\config.xml` dosyasındaki `<Monitor>` bölümünden değiştirilebilir (uygulama kapalıyken düzenleyin):

| Ayar | Varsayılan | Anlamı |
|---|---|---|
| `KeepAliveIdleMs` | 3000 | Son trafikten sonra ilk yoklamaya kadar geçen süre (ms). |
| `KeepAliveIntervalMs` | 2000 | Yoklamalar arası süre = yoklama başına zaman aşımı (ms). |
| `KeepAliveProbeCount` | 3 | Kopma için ardışık cevapsız yoklama sayısı. |
| `RetransmitTimeoutSec` | 10 | Gönderilen veri onaylanmazsa bağlantının düşürüleceği süre (sn). |
| `AutoReconnect` | true | Kopan kart otomatik yeniden bağlansın. |
| `ReconnectTimeoutMs` | 3000 | Her yeniden bağlanma denemesinin zaman aşımı. |
| `StableAfterMs` | 5000 | Yeniden kurulan bağlantı bu kadar tutunca kalıcı sayılır ve kesinti süresi yazılır; daha önce koparsa aynı kesintinin devamıdır. |
| `RebootDropWindowMs` | 60000 | Reboot gönderildikten sonra bu süre içindeki kopma beklenen kopmadır (kırmızı uyarı yok). |
| `RebootReturnMs` | 180000 | Reboot'tan sonra kart bu süre içinde açılmazsa kırmızı uyarı verilir. |

> Ardışık yoklama sayısının ayarlanması Windows 10 sürüm 1703 ve sonrasında çalışır. Daha eski Windows'ta sistem bu sayıyı 10'da sabit tutar; algılama yaklaşık 20 saniyeye çıkar.

## Klavye kısayolları

| Kısayol | İşlev |
|---|---|
| Ctrl+N | Kart ekle |
| Ctrl+G | Genel komut çubuğuna odaklan (Telnet sekmesine geçer) |
| Ctrl+1 / 2 / 3 / 4 / 5 | Telnet / Kart Dosya Gezgini / Seri Kanal / Sentinel / Komut Kütüphanesi sekmesi |
| F5 | Sentinel sekmesinde sayfayı yenile |
| Ctrl+B | O sekmenin sol menüsünü (Kart Gezgini, Sentinel kart listesi, Komut Kütüphanesi listesi) gizle / göster; Seri Kanal sekmesinde Ctrl+B karta gider, menü ◀ düğmesiyle gizlenir |
| Seri terminalde: tuşlar, F1–F12, Ctrl+harf | Doğrudan karta gönderilir (Backspace = BS, Delete = DEL — TeraTerm gibi; seçim yokken Ctrl+C = kesme, Ctrl+X = kartı yeniden başlatma; ikisi seri komut satırından da gider) |
| Seri terminalde: Ctrl+C (seçim varken) | Seçili metni kopyala (karta gitmez) |
| Seri terminalde: Ctrl+V · Shift+Insert | Panodaki metni karta yapıştır |
| Seri terminalde: Shift + PgUp / PgDn / Home / End | Ekranı kaydır |
| Seri komut satırında: Enter · ↑ / ↓ · tekerlek · Ctrl+R | Satırı gönder · geçmiş · geçmişte ara |
| Tab / ↓ / → | Komut satırında otomatik tamamlama önerisini kabul et (çalıştırmaz) |
| Tab (yeniden) · Shift+Tab | Komut satırında sıradaki / önceki eşleşme (önce bu kartta / portta yazılanlar) |
| Esc | Komut satırında öneriyi gizle |
| F2 | Kart Gezgini'nde kartın ya da grubun adını değiştir |
| Ctrl+W | Seçili kart penceresini kapat |
| F1 | Kullanım Kılavuzu (ayrıca sekme şeridinin sağındaki **Yardım** düğmesi) |
| Enter / F2 / Ctrl+D / Esc | Boot ayarları penceresinde: gönder (boşsa değiştirmeden geç) / kartın değerini düzenle / çık / kapat |
| Ctrl+S / Esc | Komut Kütüphanesi'nde kaydet / iptal |
| Ctrl+F | Komut Kütüphanesi'nde ara · kart penceresinde (komut satırı ya da çıktı) ve seri komut satırında: terminalde ara · Kart Dosya Gezgini'nde: klasörde ada göre ara |
| Enter / F3 · Shift+Enter / Shift+F3 | Terminal aramasında sonraki / önceki eşleşme (Esc kapatır) |
| Enter | Komut gönder · Kart Gezgini'nde seçili kartı göster · Dosya Gezgini'nde aç |
| ↑ / ↓ · fare tekerleği (komut satırının üzerinde) | Komut geçmişi |
| Ctrl+R | Komut satırında: komut geçmişi penceresi ve geriye doğru arama · pencerede: sonraki eşleşme |
| Ctrl+C | Karta kesme (ETX) gönder (metin seçili değilken) |
| Ctrl+Backspace / Ctrl+Delete | Yazı alanlarında (komut satırları, arama kutuları) imlecin solundaki / sağındaki kelimeyi sil |
| Delete | Kart Gezgini'nde seçili kartı / grubu sil |
| Backspace / F5 | Dosya Gezgini'nde Geri / Yenile |
| Ctrl+F · Enter / F3 · Shift+F3 | Dosya Gezgini'nde içinde bulunulan klasörde ada göre ara · sonraki / önceki eşleşme |
| F2 / Delete | Dosya Gezgini'nde yeniden adlandır / sil |
| Ctrl+Shift+N | Dosya Gezgini'nde yeni klasör |
| Ctrl + sürükle | Dosya Gezgini'nde taşımak yerine kopyala |
| Sürükle → Windows Gezgini / masaüstü | Kart dosyasını / klasörünü bilgisayara kopyala |
| Ctrl+Enter / Ctrl+Shift+Enter | Dosya Gezgini'nde varsayılan uygulamayla / "Birlikte aç" ile aç (salt okunur kopya) |
| Ctrl + + / Ctrl + − / Ctrl + 0 | Tüm kart terminallerinde yazıyı büyüt / küçült / %100 (Telnet sekmesi) |
| Ctrl + fare tekerleği | Terminal üzerinde: tüm kartların yazısını birlikte büyüt / küçült |
| Esc | Açık pencereyi (Kart Ekle, Yardım) kapat |

## Otomatik güncelleme

Vision açıldıktan sonra arka planda paylaşılan güncelleme klasörüne (`\\18.210.6.81\HSEIR\Vision\`) bakar. (1.12'den önce klasör `\\18.210.6.81\Vision\` idi; ayarlarda eski klasör yazıyorsa Vision onu kendiliğinden yenisiyle değiştirir. Paylaşım adının büyük ya da küçük harfle görünmesi, ör. `HSEIR` / `hseir`, fark etmez.) Orada kullandığınızdan yeni bir sürüm varsa önde bir pencere sorar: **"Vision 1.14 hazır (kullandığınız sürüm 1.13). Şimdi güncellensin mi?"**

- **Güncelle**: ilerleme çubuğuyla yeni sürüm yüklenir; bitince Vision ayarlarını kaydedip kapanır ve yeni sürümle kendiliğinden yeniden açılır. Kartlarınız, ayarlarınız, komut geçmişiniz (AppData'da) ve `logs` klasörü değişmez. Sürüm klasöründe sürüm notları varsa **Neler yeni** bağlantısı görünür.
- **Şimdi değil**: kullandığınız sürümle devam edersiniz; Vision bir sonraki açılışta yine sorar.

Güncellemeden sonraki **ilk açılışta** **"Bu sürümde neler yeni"** penceresi bir kez açılır: yalnız bu sürümde gelenler **Eklenenler**, **Değişenler** ve **Düzeltilenler** başlıkları altında kısa maddelerle listelenir; **Kapat** ile devam edersiniz. Aynı notlara istediğiniz zaman **Yardım → Sürüm notları** ile ulaşabilirsiniz.

**Vision açık kaldıkça** güncelleme klasörüne **günde bir kez** yeniden bakılır. Yeni sürüm bulunursa pencere açılmaz, işinizi bölmez: sağ üstteki **Yardım** düğmesinde sarı bir **bildirim noktası** yanar ve Yardım menüsünün en üstünde **"Yeni sürüm var: Vision 1.x — Güncelle…"** satırı çıkar; tıklayınca yukarıdaki Güncelle / Şimdi değil penceresi açılır. Beklemek istemezseniz **Yardım → Güncellemeleri denetle** ile hemen baktırabilirsiniz; Vision güncelse ya da klasöre ulaşılamıyorsa bunu söyler.

Sunucuya ulaşılamazsa (ağ yok, VPN kapalı) hiçbir şey sorulmaz; durum `logs\hatalar.log`'a yazılır. Güncelleme yarıda kalırsa her şey eski haline döner ve Vision kullandığınız sürümle devam eder. Vision'ın bulunduğu klasöre yazma izni yoksa (ör. Program Files) güncelleme yapılamaz; Vision'ı kendi klasörünüze (ör. Masaüstü ya da `C:\Araclar\Vision`) kopyalayın. Vision'ı paylaşılan klasörün içinden doğrudan çalıştırmayın; o durumda güncelleme yapılmaz. (1.11, 1.12'ye geçerken sormadan güncellenir; sormak 1.12 ile geldi.)

**Güncelleme klasörü** ayarlar penceresinde yoktur; `%APPDATA%\TelnetCards\config.xml` içindeki `<GuncellemeKlasoru>` satırındadır (yoksa ilk açılışta eklenir). Satırı boş bırakmak (`<GuncellemeKlasoru />`) güncellemeyi kapatır.

### Yeni sürümü yayınlama (yönetici için)

1. Paylaşılan klasörde sürüm numarasıyla yeni bir klasör açın, ama önce **geçici bir adla**: `v1.12_hazirlaniyor`.
2. Sürümün zip'ini açıp içindekileri (`Vision.exe`, `lib\` ve varsa diğer dosyalar; zip değil, açılmış hali) bu klasöre kopyalayın. İsterseniz `SurumNotlari.md` de ekleyin.
3. Kopyalama bitince klasörün adını `v1.12` yapın. Vision yalnız `v` ile başlayıp numarayla devam eden klasörlere bakar; `_hazirlaniyor` ekli klasör, yarım kopya alınmasın diye atlanır.
4. Sürüm, klasör adından değil içindeki `Vision.exe`'nin sürümünden okunur. Vision hiçbir zaman eski bir sürüme dönmez; eski sürüm klasörleri silinmek zorunda değildir.

## Dosyalar ve klasörler

**Yardım** menüsündeki **Log klasörünü aç** (`logs`) ve **Olay günlükleri klasörünü aç** (`logs\olaylar`) bu klasörleri Windows Gezgini'nde açar; sorun bildirirken dosyaları buradan alabilirsiniz. Ayar klasörü (`%APPDATA%\TelnetCards`) bilerek menüde yoktur: bütün ayarlar uygulamanın içinden değiştirilir, `config.xml`'in elle düzenlenmesi dosyayı bozup kart listesinin boş açılmasına yol açabilir.

| Konum | İçerik |
|---|---|
| `%APPDATA%\TelnetCards\*.onceki` | Üç ayar dosyasının yedeği: her dosya için tek yedek, dosyanın bir önceki hali; dosya her yazıldığında yedek eskisiyle güncellenir. Bir dosya okunamazsa ya da kaybolursa Vision onu yedeğinden kendiliğinden geri yükler ve durum çubuğunda bildirir; elle geri dönmek için Vision kapalıyken `.onceki` dosyasının adını asıl dosyanın adı yapın. `config.xml.tasinmadan-once`: üç dosyaya geçişte bir kez saklanan eski tek dosya. |
| `%APPDATA%\TelnetCards\kartlar.xml`, `boot-kayitlari.xml` | Gruplar ve kartlar (adları, hızlı komutları, reboot seçimleri); kartların kaydedilmiş boot ayarları. |
| `%APPDATA%\TelnetCards\config.xml` | Seri port ayarları ve adları, sol menülerin açık / kapalı durumu, terminal, yakınlaştırma, izleme ve ortak FTP ayarları (otomatik kaydedilir; Dosya Gezgini'nin FTP parolası dosyada tutulmaz — yalnız kullanıcının kaydettiği boot ayarı kayıtlarında kartın `pw` alanı da bulunur). |
| `%APPDATA%\TelnetCards\KartKomutGecmisi.txt` | Her kartın kendi komut geçmişi (kartın IP'sine göre; satır başına `IP<sekme>komut`; kart başına en fazla 500, en fazla 64 kart). Otomatik tamamlama ve ↑ / ↓ önce bunu kullanır. |
| `%APPDATA%\TelnetCards\SeriPortKomutGecmisi.txt` | Her seri portun kendi komut geçmişi (aynı biçim, anahtar port adı). |
| `%APPDATA%\TelnetCards\SeriKomutGecmisi.txt` | Seri Kanal sekmesinin komut geçmişi: Telnet geçmişinden ayrı, aynı biçimde (satır başına bir komut, en fazla 5.000). |
| `%APPDATA%\TelnetCards\KomutGecmisi.txt` | Komut geçmişi: yazılan tüm komutlar, satır başına bir komut, eskiden yeniye (en fazla 5.000; tüm kartlar ve genel çubuk ortak; otomatik kaydedilir). Silinirse geçmiş boş başlar. |
| `logs\TelnetLoglari\GrupAdı_IP_anlik_tarih_saat.log` | Telnet kart pencerelerinin "Dosyaya kaydet" ile alınan anlık görüntüleri (her tıklama ayrı dosya). 1.10'dan önceki kayıtlar doğrudan `logs` içinde kalır. |
| `logs\SeriKanalLoglari\Port_anlik_tarih_saat.log` | Seri pencerelerin "Dosyaya kaydet" kayıtları. |
| `logs\olaylar\IP.log` | Kartın olay günlüğü (port 23 değilse `IP_port.log`): satır başına zaman, tür ve olay. Kart başına en fazla 5 MB; dolunca en eski olaylar silinir. |
| `<Vision klasörü>\*.eski`, `_guncelleme` | Otomatik güncellemeden kalan eski sürüm dosyaları ve geçici klasör; bir sonraki açılışta kendiliğinden silinir. |
| `logs\hatalar.log` | Bağlantı ve işlem hatalarının teknik ayrıntıları (hata kodu, özgün İngilizce mesaj) ve beklenmeyen hataların yığın izi. Her zaman açıktır. 5 MB'ı geçince `hatalar.log.1` olarak saklanıp yenisine başlanır (en fazla iki dosya). |
| `%TEMP%\TelnetCards\SaltOkunur\` | "Birlikte aç" ile açılan salt okunur kopyalar (kapanışta silinir). |
| `%TEMP%\TelnetCards\Surukle\` | Karttan Windows Gezgini'ne sürüklenen öğelerin geçici kopyaları (kapanışta silinir). |

**Beklenmeyen hata olursa:** Vision Türkçe kısa bir pencereyle bildirir ("Vision'da beklenmeyen bir hata oluştu; Vision çalışmaya devam ediyor") ve ayrıntıyı `logs\hatalar.log`'a yazar. Art arda gelen hatalarda 10 saniyede en fazla bir pencere çıkar, diğerleri yalnız log'a yazılır. Vision'ın kapanmasını gerektiren bir hatada kapanmadan önce bildirilir. Sorun bildirirken `hatalar.log` dosyasını eklemeniz yeterlidir.

`config.xml` ve `%TEMP%` dışındaki klasörler exe'nin yanındadır (Visual Studio'dan çalıştırırken `bin\Debug\`).

## Sorun giderme

| Belirti | Olası neden ve çözüm |
|---|---|
| Her Enter'da iki istem (`->`) geliyor | Kart CR ve LF'yi ayrı Enter sayıyor. Satır sonunu **CR** yapın. |
| Komut gidiyor ama çalışmıyor | Satır sonunu **LF** ya da **CR** deneyin. |
| "Bağlantı reddedildi" | Kart bu portta dinlemiyor; grubun portunu kontrol edin. |
| "Karta ulaşılamıyor" / "zaman aşımı" | IP adresini, kabloyu ve kartın açık olduğunu kontrol edin. |
| Dosya Gezgini'nde cihaz listesi boş ya da yanlış | **Ham cevap ▸** panelinde kartın `devs` çıktısını inceleyin. |
| Listeleme sıfır olmayan değer döndürüyor | Yol yanlış, erişim yok ya da öğe bir klasör değil (ör. `/tyCo/0` gibi seri port cihazları). |
| Turuncu "komut kartın imajında yok" uyarısı | Kartın imajı bu komutu içermiyor; işlem o kartta yapılamaz. Kartta değişiklik olmaz. |
| Yükleme: "FTP'ye gönderilemedi … 550" | FTP kullanıcısının o klasöre **yazma** izni yok ya da klasör yok. FTP sunucusunda (ör. FileZilla Server) kullanıcının klasör izinlerine **Write** ekleyin. **Bağlantıyı sına** bunu 2. aşamada gösterir. |
| Yükleme: "FTP'ye gönderildi ama kartta kopyalanamadı" | Kart dosyayı aynı yerde göremiyor. **Bağlantıyı sına**'nın 3. aşamasına bakın. "Kartın aynı klasörü gördüğü yol" elle değiştirildiyse **Karttan yeniden al** ile karttan gelen yola döndürün; kartta `devs` ile FTP aygıtının adını kontrol edin. |
| "Kartın FTP bilgisi alınamadı" | Ayrıntı uyarı şeridinde. Kartta `version` yazıp `Boot line:` altındaki satırda `h=`, `u=`, `pw=` değerlerinin olduğunu kontrol edin. |
| Seri: "port başka bir programda açık" | Port TeraTerm gibi başka bir programda açık. O programda portu kapatıp yeniden **Aç**'a basın. |
| Seri: ekrana anlamsız karakterler geliyor | Baud rate (ya da data / parity / stop) kartınkiyle aynı değil. Portu kapatıp **Ayarlar…**'dan düzeltin. |
| Seri: uzun yapıştırmada harfler eksik gidiyor | Kart hızlı gelen yazıyı kaçırıyor. **Transmit delay**'e 1–5 msec/char verin. |
| Seri: port listede yok | USB-seri çeviriciyi takın; Windows Aygıt Yöneticisi'nde "Bağlantı noktaları (COM ve LPT)" altında görünmelidir. Sürücüsü yüklü değilse görünmez. |
| Sürükle-bırak hiç kabul edilmiyor | Vision yönetici olarak, Windows Gezgini normal çalışıyorsa Windows iki program arasında sürüklemeye izin vermez. İkisini de aynı yetkiyle çalıştırın ya da **Yükle** düğmesini kullanın. |

## Belgeleri güncelleme

Bu kılavuz ve gereksinimler belgesi Markdown biçimindedir. Proje içinde `Yardim\` klasöründedir ve derlemede exe'nin içine gömülür; dağıtılan pakette ayrı bir Yardim klasörü yoktur. Yeni özellik eklendikçe ilgili bölüm güncellenmeli ve yeni sürüm derlenmelidir.
