# Block League — Plan 5A Görünüm: Tasarım Dokümanı

- **Tarih:** 2026-10-20
- **Durum:** Kullanıcı onayı bekliyor
- **Üst kaynak:** `docs/specs/2026-10-18-block-league-v1-design.md` (§5 ekranlar, §6.3 görseller)
- **Kapsam:** Plan 5 ikiye bölündü (kullanıcı kararı, 2026-10-20). **5A Görünüm** bu dokümandır: prosedürel sprite üretici, blok skinleri, sahalar, UI yeniden tasarımı, fontlar, splash cilası, uygulama ikonu. **5B His** sonra gelir: parçacıklar, ekran sarsıntısı, temizleme ve kutlama animasyonları, sesler, haptik ince ayarı.

## 1. Amaç ve başarı ölçütleri

Placeholder kareler ve gri kutular, mağaza ekran görüntüsüne konabilecek, Block Blast oyuncusunun hemen tanıdığı parlak bir görünümle değiştirilir. Dış asset kullanılmaz; her görsel koddan üretilir (fontlar hariç).

5A şu koşullar sağlanınca biter:
- Oyun, Home, Shop, Daily Reward, Results, Revive, Pause, Settings, Starter Pack ve Splash yeni stilde görünür. Kullanıcı ekran görüntülerini onaylamıştır.
- Satılan her skin ve saha oyunda gerçekten görünür. **Bugünkü açık:** takılı kozmetik oyunda hiç uygulanmıyor, yalnızca Shop'taki renk kareleri değişiyor.
- Her blokta sporu gösteren bir top ikonu vardır; spor yalnızca renkten değil şekilden de tanınır (renk körü oyuncular ve spor bonusu için).
- Düşük donanımlı Android'de 60 FPS hedefi korunur. Oyun sprite'ları tek atlas'tadır.
- Uygulama ikonu Android (adaptive) ve iOS için ayarlıdır.

## 2. Kullanıcı kararları (2026-10-20)

| Konu | Karar |
|---|---|
| Sanat yönü | **A · Parlak arcade**: koyu lacivert zemin, canlı ve kabarık (bevel) bloklar |
| Blokta spor | **Top ikonu**: her bloğun ortasında sporun topu |
| Kozmetikler | Aşağıdaki §4 önerileri olduğu gibi onaylandı |
| UI fontu | **Lilita One** (başlık, büyük buton, skor) + **Nunito** (metin) |
| Uygulama ikonu | **Dört spor bloğu**: lacivert zeminde 2x2 bevel blok, her birinde farklı top |
| Üretim yolu | **Editor'da PNG**: motor bağımsız çizim kütüphanesi + Editor aracı → PNG + Sprite Atlas |

## 3. Renkler

| Ad | Hex | Kullanım |
|---|---|---|
| Lacivert zemin | `#1B2350` | Ekran arka planı (varsayılan saha) |
| Koyu lacivert | `#141A3C` | Tahta çerçevesi, coin hapı, panel gölgesi |
| Boş hücre | `#232C5E`, %50 opak, ince açık kenar çizgisi (kullanıcı testi, 2026-10-20: sahalar görünür kalmalı) | Sahanın üstünde 8x8 hücre |
| Panel | `#2A3470` | Pencereler, kartlar |
| Altın | `#FFC531` / alt `#C99400` | Coin, "BLOCK" yazısı, combo |
| Yeşil buton | `#3BD16F` / alt `#22994C` | PLAY, Claim, onay |
| Mavi buton | `#2F8CFF` / alt `#1A5EC0` | Shop, ikincil eylemler |
| Kırmızı buton | `#F04A3E` / alt `#B02A21` | Daily, bildirim noktası |
| Metin | `#FFFFFF`, ikincil `#B9C0E6` | |

**Spor renkleri** (`SportDefinition` asset'leri güncellenir, eşleşme aynı kalır):

| Spor | Gövde | Üst kenar | Alt kenar |
|---|---|---|---|
| Football | `#3BC46A` | `#7FE39C` | `#239048` |
| Basketball | `#FF8A1F` | `#FFB46B` | `#C25E00` |
| Tennis | `#FFD23F` | `#FFE68A` | `#C9A000` |
| Volleyball | `#2F8CFF` | `#86BCFF` | `#1A5EC0` |
| Baseball | `#F04A3E` | `#FF8A80` | `#B02A21` |

Üst ve alt kenar tonları gövdeden hesaplanır (açma/koyultma), elle girilmez. Tennis, Football yeşilinden ayrışsın diye tenis topu sarısına kaydırıldı.

## 4. Görseller

### 4.1 Toplar (ikonlar)
Beş top, gerçek renklerinde ve beyaz bir dış halkayla çizilir; böylece her blok renginde okunur.
- **Football:** beyaz top, siyah merkez beşgen ve kenar yamaları.
- **Basketball:** turuncu top, koyu kahve dikişler (yatay, dikey, iki yay).
- **Tennis:** sarı-yeşil top, iki beyaz yay.
- **Volleyball:** beyaz top, mavi panel çizgileri.
- **Baseball:** beyaz top, iki kırmızı kesikli dikiş yayı.

### 4.2 Blok skinleri
Bir blok sprite'ı = gövde + top ikonu; her skin × spor için ayrı sprite (4 × 5 = 20), 128x128 px.

| Skin | Görünüm |
|---|---|
| Classic | Spor renginde yuvarlak köşeli gövde, açık üst kenar ve koyu alt kenar (bevel), ortada top ikonu (gövdenin ~%45'i) |
| Neon | Koyu `#0E1230` gövde, spor renginde kalın parlak kenar ve iç hale, top ikonu spor renginde çizgi çizim |
| Retro Pixel | Köşesiz gövde, iki tonlu piksel bevel, 8x8 piksel top (en yakın komşu ile büyütülmüş) |
| Gold Trophy | Altın bevel gövde, top ikonu spor renginde dolu çizilir; spor ikonun renginden tanınır |

### 4.3 Sahalar

Sahalar `#141A3C` yönünde yalnızca %15 koyulaştırılır (çizgiler dahil); saha net görünür kalır, taşlar öne çıkmayı kendi gölgesi ve koyu kontürüyle sağlar (kullanıcı testi, 2026-10-20: sahalar görünür kalmalı).
Her saha 1024x1024 px tahta zemini ve bir ekran arka plan tonu tanımlar. Zeminin üstünde boş hücreler (§3) durur.

| Saha | Zemin | Ekran tonu |
|---|---|---|
| Grass Pitch | `#3E8E3A`/`#47A043` dikey çim şeritleri, beyaz orta çizgi ve orta yuvarlak | `#1B2350` |
| Hardwood Court | `#C98A4B`/`#B97A3C` yatay parke, turuncu boya alanı, açık çizgiler | `#24203F` |
| Clay Court | `#C8643B` kiremit toprak, hafif doku, beyaz kort çizgileri | `#2A1F3A` |
| Night Stadium | `#245C34`/`#2E7342` koyu çim şeritleri, üst köşelerden iki belirgin ışık hüzmesi | `#0E1430` |

### 4.4 UI parçaları
- 9-slice kabarık buton (alt kenar koyu, köşe yarıçapı büyük), dört renk: yeşil, mavi, kırmızı, altın. Bir de pasif (gri) buton.
- 9-slice panel ve kart, hap (coin sayacı, etiketler), daire.
- İkonlar: coin, coin yığını, taç (en yüksek skor), dişli, durdur, oynat, ev, yenile, kalp/revive, kilit, onay, çarpı, reklam (film), hediye kutusu.

### 4.5 Uygulama ikonu
Lacivert `#1B2350` zemin, ortada 2x2 Classic blok (Football, Basketball, Volleyball, Tennis). 1024x1024 ana PNG (iOS: alfa yok). Android adaptive: ön katman (bloklar, güvenli bölge içinde) + düz lacivert arka katman. Diğer boyutlar Unity tarafından türetilir.

### 4.6 Logo
Home'da "BLOCK LEAGUE": iki satır Lilita One, BLOCK altın, LEAGUE beyaz, koyu alt gölge; yanında küçük 2x2 blok amblemi (ikonla aynı çizim).

## 5. Ekranlar

- **Game:** Tahta = saha zemini + koyu hücre ızgarası + yuvarlak köşeli koyu çerçeve. Bloklar takılı skin'in sprite'ları. Önizleme: düşeceği yer aynı skin'in sprite'ı %50 opak; tamamlanacak çizgilerin hücreleri parlak beyaz kontür alır. HUD: büyük skor (Lilita One), taç ikonlu en yüksek skor, yuvarlak durdur butonu, coin hapı. Ekran arka planı sahanın tonunu alır.
- **Home:** Üstte coin hapı (dokununca Shop Coins) ve dişli; logo; taç ikonlu en yüksek skor; büyük yeşil PLAY/CONTINUE; altında mavi Shop ve kırmızı Daily butonları. Kırmızı bildirim noktaları kalır.
- **Shop:** Sekmeler hap biçiminde. Blocks kartlarında o skin'in 5 spor bloğu, Fields kartlarında minyatür saha önizlemesi. Fiyat coin ikonuyla. Owned/Equip/Equipped durumları buton rengiyle (altın Buy, mavi Equip, gri Equipped).
- **Daily Reward:** Gün kartları panel stilinde, bugünün kartı altın kenarlı; coin miktarına göre coin/coin yığını ikonu; 7. gün hediye kutusu.
- **Results, Revive, Pause, Settings, Starter Pack, onay pencereleri:** Düzen aynı kalır, yeni panel, buton, hap ve ikonlar uygulanır. Revive'da kalp ikonu; Watch ad butonunda film ikonu, coin butonunda coin ikonu.
- **Splash** (şirket kararı): beyaz flaş (~0,1 sn) → gri sis bombası patlar → sis dağılırken wordmark netleşir (~0,6 sn) → hilal küçük bir ölçek "pop" ile vurgulanır → ~0,8 sn bekler → Home rengine yumuşak geçiş. Toplam ~2,5 sn, dokununca atlanır, geri tuşu atlamaz (bugünkü davranış).
- Genel: safe area, tablette ortalama ve bütün mevcut akış kuralları değişmez.

## 6. Mimari

### 6.1 `BlockLeague.Art` (yeni assembly)
Saf C#, `noEngineReferences: true`, Core'a bağımlı değil. CoreTests (dotnet) bu assembly'yi de derleyip test eder.
- `RgbaCanvas`: genişlik × yükseklik RGBA tamponu; kenar yumuşatmalı (alt örneklemeli kapsama) çizim: dolu ve kenarlı yuvarlak dikdörtgen, daire, halka, çokgen, kalın çizgi, kesikli çizgi, ikinci derece bezier eğrisi, doğrusal ton geçişi; alfa karıştırma ("over"); en yakın komşu ile büyütme.
- `PngEncoder`: RGBA tamponu → PNG baytları (zlib "stored" veya deflate, CRC). Geri okuma testi için minimal bir `PngDecoder` test projesinde durabilir.
- `ArtColor`: renk yapısı, hex ayrıştırma, açma/koyultma.
- `Palette`: §3'teki sabitler.
- Painter'lar, her biri tek iş: `BallPainter`, `BlockPainter`, `FieldPainter`, `UiPainter`, `IconPainter`, `LogoMarkPainter` (2x2 amblem). Hepsi deterministiktir (rastgelelik yalnızca sabit seed'li dokularda).
- `ArtManifest`: üretilecek her dosya için kayıt (göreli yol, boyut, 9-slice kenarları, hangi atlas, çizim fonksiyonu). Skin ve saha listeleri `CosmeticCatalog` id'leriyle aynıdır; spor renkleri manifest'e parametre olarak verilir (Editor aracı `SportDefinition`'lardan okur).

### 6.2 Editor aracı
- `Editor/ArtGenerator`: menü `Block League/Generate Art` ve batch için `-executeMethod BlockLeague.Editor.ArtGenerator.GenerateBatch`.
  - Manifest'teki her PNG'yi `Assets/_Project/Art/Generated/` altına yazar.
  - Import ayarları: Sprite, mipmap yok, 9-slice kenarları, Android ASTC.
  - İki Sprite Atlas kurar: `GameAtlas` (bloklar, sahalar, oyun ikonları) ve `UiAtlas`.
  - `ArtLibrary` asset'ini doldurur.
  - Uygulama ikonunu Player Settings'e atar (Android adaptive + legacy, iOS).
- `ArtImportRules` `Generated` klasörü için 9-slice ve sıkıştırma ayarlarını üretici ile uyumlu tutar.
- Üretilen PNG'ler repoya commit'lenir (LFS, `.gitattributes` zaten `*.png`'yi kapsıyor).

### 6.3 Çalışma anı
- `ArtLibrary` (ScriptableObject, `BlockLeague.Data`): `Sprite Block(string skinId, int sport)`, `Sprite Field(string fieldId)`, `Color Background(string fieldId)`, UI sprite'ları (`Button(ButtonColor)`, `Panel`, `Pill`, `Icon(IconId)`).
  - Bilinmeyen skin/saha id'si → varsayılan (Classic / Grass Pitch). Eksik sprite → placeholder kare ve tek bir uyarı. Hiçbir zaman exception yok.
- `CosmeticLook` (`BlockLeague.Game`): takılı skin ve sahayı `PlayerProfile`'dan okur, değişince olay yayar. `BoardView`, `PieceView`, `TrayView`, oyun arka planı ve HUD buna abone olur; equip edilince oyun anında güncellenir.
- `BoardView`: renk tonlamak yerine sprite seçer (`Block(skin, sport)`); boş hücre, saha zemini ve çerçeve ayrı katmanlar. Önizleme aynı sprite %50 opak; tamamlanacak çizgiler kontür sprite'ı ile.
- `UiTheme` ve `UiFactory` yeni stile geçer: renkler §3, 9-slice butonlar (`UiFactory.Button(parent, label, ButtonColor)`), panel, hap, ikonlu buton, TMP font asset'leri (`UiTheme.TitleFont` = Lilita One, `UiTheme.BodyFont` = Nunito ExtraBold/Bold). Ekranlar `UiFactory` üzerinden kurulduğu için çoğu ekran tek yerden değişir; düzen değişen ekranlar (Home, HUD, Shop kartları, Daily) ayrıca elden geçer.
- Shop önizlemesindeki geçici `SkinTint`/`FieldColor` kodu kaldırılır; önizleme `ArtLibrary`'den çizer.

### 6.4 Fontlar
- Lilita One (Regular) ve Nunito (statik ExtraBold ve Bold) SIL Open Font License ile, yalnızca Google'ın resmî kaynaklarından (`github.com/google/fonts`, Nunito statik dosyaları için `github.com/googlefonts/nunito`). İndirmeden önce kullanıcıdan dosya adı, kaynak ve boyutla izin istenir.
- TTF'ler `Assets/_Project/Art/Fonts/` altına, OFL metinleriyle birlikte konur. TMP font asset'leri dinamik (Latin), Editor aracıyla üretilir.
- Lisanslar yeni `CREDITS.md` dosyasına yazılır (5B'nin sesleri de buraya eklenecek).

## 7. Hata durumları
- Üretici hiç çalıştırılmamış veya bir sprite eksik: placeholder kare, tek uyarı, oyun çalışır.
- Kayıttaki skin/saha id'si bilinmiyor: varsayılan çizilir, kayıt değiştirilmez.
- Font asset'i yok: TMP varsayılan fontu.
- Üreticide bir painter hata verirse araç o dosyayı atlamaz, bütün üretimi hata koduyla durdurur (yarım atlas oluşmaz).

## 8. Performans
- Oyun sprite'ları `GameAtlas`'ta: tahta, tepsi ve sürüklenen parça aynı malzeme ve atlas, draw call sayısı tahta için tek haneli.
- Doku boyutları: blok 128 px, saha 1024 px, UI 9-slice parçaları 128 px, ikonlar 128 px, uygulama ikonu yalnızca Player Settings'te.
- Android ASTC 6x6, iOS ASTC; şeffaf alanlar sıkı paketlenir.
- Çalışma anında doku üretimi yok (splash'in sis dairesi dahil üreticiye taşınır).

## 9. Test stratejisi
- **dotnet (CoreTests, Art):** canvas temelleri (dolu alan, kenar yumuşatma ara değerleri, sınır dışına taşan çizimin kırpılması), alfa karıştırma, PNG kodlama ve geri okuma (başlık, boyut, piksel eşitliği); her painter'ın deterministik olması (aynı girdi → aynı piksel özeti); top ikonunun bloğun ortasında ve opak olması; Neon/Gold'da sporların ikon renginden ayrışması (ikon bölgesi ortalama renkleri farklı); manifest'in her skin × spor ve her sahayı içermesi, dosya adlarının benzersiz olması, 9-slice kenarlarının boyuttan küçük olması.
- **EditMode:** Generate Art PNG'leri, atlas'ları ve `ArtLibrary`'yi üretir; import ayarları (Sprite, 9-slice kenarları) doğru; `ArtLibrary` her skin × spor ve saha için sprite döner, bilinmeyen id'de varsayılana düşer, eksik sprite'ta placeholder döner.
- **PlayMode:** skin equip → tahtadaki dolu hücrelerin sprite'ı yeni skin'in; saha equip → tahta zemini ve arka plan değişir; Shop kartları `ArtLibrary` sprite'larını gösterir; splash dokununca atlanır ve süresi aşılmaz; mevcut akış testlerinin tamamı geçer.
- **Görsel kontrol:** her görev sonunda Editor'da 1080x1920 ekran görüntüleri `docs/screenshots/plan5a-*` altına; kullanıcı onaylar. Plan sonunda Android APK ve iOS Xcode export kontrolü.

## 10. Kapsam dışı (5B ve sonrası)
Parçacıklar, ekran sarsıntısı, temizleme/yerleştirme animasyonları, "COMBO xN" ve kutlama animasyonları, sesler ve müzik, haptik ince ayarı, mağaza ekran görüntüleri ve tanıtım görselleri (Plan 6).
