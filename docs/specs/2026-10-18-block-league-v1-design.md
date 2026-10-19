# Block League — v1 Tasarım Dokümanı

- **Tarih:** 2026-10-18
- **Şirket:** Dream Ninja
- **Mağaza başlığı:** Block League: Sports Puzzle
- **Durum:** Kullanıcı onayı bekliyor

## 1. Amaç ve başarı ölçütleri

Block League, Dream Ninja'nın ilk oyunu ve şirketin mağazalardaki ilk ürünüdür. Block Blast benzeri, spor temalı, ücretsiz bir blok bulmaca oyunu olarak App Store ve Google Play'de yayınlanacaktır.

v1 şu koşullar sağlanınca başarılı sayılır:
- Oyun iki mağazada da yayınlanmış ve inceleme sürecinden geçmiştir.
- Yeni bir oyuncu, uygulamayı açtıktan sonraki 10 saniye içinde oynamaya başlar. İlk oyunu kazanma hissiyle biter.
- Reklam, IAP ve coin ekonomisi uçtan uca çalışır, analitik olayları toplanır.
- Düşük donanımlı Android cihazlarda 60 FPS hedeflenir. Crash oranı %1'in altındadır.
- Yeni bir spor veya mod, yeni kod yazmadan, sadece veri dosyası ekleyerek oluşturulabilir.

## 2. Platform ve araçlar

| Konu | Karar |
|---|---|
| Motor | Unity 6 LTS (6000.3.x, en güncel LTS yaması) |
| Platformlar | iOS (App Store), Android (Google Play). Yalnızca dikey (portrait) ekran. |
| Geliştirme ortamı | Windows. iOS build'leri bulutta alınır: GitHub Actions macOS runner + GameCI + fastlane → TestFlight. |
| Lisans | Unity Personal. Unity splash ekranı kapalı, açılışta yalnızca Dream Ninja animasyonu oynar. |
| Dil | Arayüz İngilizce. Metinler yerelleştirmeye hazır bir tabloda tutulur. |
| Paket adı | `com.dreamninja.blockleague` |
| Yaş beyanı | 13+ (çocuk kategorisinde değil) |
| Kaynak kontrol | Git (özel GitHub reposu) + Git LFS |

Kullanıcının yapması gerekenler: Apple Developer hesabı (yıllık 99$, şirket adına açılacaksa D-U-N-S numarası gerekir) ve Google Play Console hesabı (tek seferlik 25$).

## 3. Oyun kuralları: All-Star modu

### 3.1 Izgara ve parçalar
- Izgara 8x8'dir. Altta her seferinde 3 parçalık bir tepsi bulunur. Üç parçanın üçü de yerleştirilince yeni üçlü gelir.
- Parçalar sürükle-bırak ile yerleştirilir, döndürülemez. Sürüklenen parça parmağın biraz üstünde gösterilir. Parçanın düşeceği yer gölge olarak, tamamlanacak çizgiler parlayarak önizlenir. Geçersiz bir yere bırakılan parça tepsiye geri döner.
- Şekil seti: 1x1; 1x2, 1x3, 1x4 ve 1x5 çubuklar (yatay ve dikey); 2x2 ve 3x3 kareler; 2x3 ve 3x2 dikdörtgenler; L, J ve T şekilleri (bütün yönleriyle, ayrı şekiller olarak); S ve Z; 2x2 köşe (3 hücre); 3x3 köşe (5 hücre).
- Her parça tek bir spordan oluşur. Sporlar ve kutlama metinleri:

| Spor | Kutlama |
|---|---|
| Football | GOAL! |
| Basketball | SWISH! |
| Tennis | ACE! |
| Volleyball | SPIKE! |
| Baseball | HOME RUN! |

### 3.2 Puanlama
Bütün sayılar `GameConfig` dosyasında tutulur ve oynanarak ayarlanır.
- **Yerleştirme:** Yerleştirilen her hücre için 1 puan.
- **Temizleme:** Dolan satır ve sütunlar aynı anda temizlenir. Bir satır ile bir sütunun kesiştiği hücre bir kez sayılır. Puan = temizlenen hücre sayısı × 10 × aynı anda temizlenen çizgi sayısı × combo çarpanı.
- **Combo:** Temizleme yapan her hamle combo sayacını 1 artırır. Çarpan 1 + 0,5 × (combo − 1) formülüyle hesaplanır. Arka arkaya 3 hamle boyunca temizleme yapılmazsa combo sıfırlanır.
- **Spor bonusu:** Temizlenen bir çizgide 8 hücreden en az 6'sı aynı spordansa o çizginin puan katkısı x1.5 olur ve sporun kutlaması oynar. 8 hücrenin tamamı aynı spordansa "PERFECT" sayılır ve çarpan x2 olur. Bonus her çizgi için ayrı hesaplanır. v1'de puan etkisi bütün sporlar için aynıdır, sporlar yalnızca görsel ve işitsel olarak farklılaşır.
- **Clean Sheet:** Temizleme sonrasında ızgara tamamen boşsa +300 puan.

### 3.3 Oyun sonu ve Revive
- Tepside kalan parçalardan hiçbiri ızgaraya sığmıyorsa oyun biter.
- **Revive:** Oyun başına 1 kez ödüllü reklamla, ayrıca en fazla 3 kez coin ile kullanılır (100, 200, 400 coin; her seferinde fiyat iki katına çıkar). Yani bir oyunda en fazla 4 kez devam edilebilir. Her devamda önce tahtanın en dolu 3 satırı veya sütunu puan verilmeden temizlenir (yer açılır). Ardından tepsi, üçü birlikte oynanabilen 12 aday tepsinin en faydalısıyla değiştirilir (satır temizleme, combo ve spor bonusu ihtimaline göre seçilir; oyuncu ikinci şansın işe yaradığını hemen hissetmeli). Böyle bir üçlü bulunamazsa 1x1 parçalar verilir. (Kullanıcı testinden sonra eklendi: yalnızca parça değiştirmek oyuncuyu kurtarmaya yetmiyordu.)

### 3.4 Parça üretimi
- **Temel kural:** Şekiller ağırlıklı rastgele seçilir; küçük parçalar daha sık, büyük parçalar daha seyrek gelir. Sporlar eşit olasılıkla dağıtılır.
- **Adalet kuralı:** Mümkün olduğu sürece yeni üçlüde en az bir parça ızgaraya sığar.
- **Deterministik üretim:** Bütün rastgelelik bir seed'e bağlı `IRandom` üzerinden üretilir. Aynı seed her zaman aynı oyunu üretir.

### 3.5 Yeni oyuncu deneyimi ve yardımlı üretim
- **Rehberli ilk oyun:** İlk 2–3 hamlede bir el animasyonu parçanın nereye konacağını gösterir. Bu parçalar önceden seçilmiştir: ilk hamle bir çizgi temizler, ikincisi combo yapar ve aynı spordan bir çizgi tamamlanarak bir kutlama oynar.
- **Yardım seviyesi (0–1):** Her yeni üçlü için `AssistEvaluator` N aday üçlü üretir ve her birini ızgarada simüle eder. Adaylar şu ölçütlerle puanlanır: sığabilme, temizlenebilecek çizgi sayısı, combo'nun devam etmesi ve spor bonusu ihtimali. Yardım seviyesi yüksekken en iyi aday seçilir, düşükken seçim düz rastgeleye yaklaşır.
- **Yardım eğrisi:** 1. oyunda yardım seviyesi en yüksektir. 2. ile 5. oyunlar arasında kademeli olarak azalır. Sonrasında taban seviyede kalır. Eğri `GameConfig` içinde tanımlanır.
- **Merhamet kuralı:** Doluluk eşiği (varsayılan %70) aşıldığında kurtarıcı parça olasılığı biraz artar. Bu kural her zaman açıktır ama oyunu garanti kurtarmaz.
- **Görünmezlik ilkesi:** Oyuncu yardım aldığını fark etmemelidir.

## 4. Ekonomi ve gelir

### 4.1 Coin kazanma
| Kaynak | Miktar |
|---|---|
| Oyun sonu | Her 100 puan için 1 coin. Yeni rekor kutlanır (NEW BEST!) ama ek coin vermez; aksi halde rekoru her oyunda birkaç puanla geçerek coin kasılabilirdi. |
| 2x Coins | Oyun sonunda ödüllü reklamla, o oyunun coin'i ikiye katlanır. |
| Günlük giriş serisi | 20, 30, 40, 50, 60, 80, 150 coin. Bir gün kaçırılırsa seri baştan başlar. Seri 7. günden sonra yeniden 1. güne döner. |
| Shop'ta reklam | "Watch ad: +25 coins", günde en fazla 5 kez. |

### 4.2 IAP ürünleri
Fiyatlar USD cinsinden örnek değerlerdir. Mağazalarda yerel fiyat kademeleri kullanılır.

| ID | Ürün | İçerik | Fiyat | Tür |
|---|---|---|---|---|
| `coins_500` | Handful of Coins | 500 coin | 0,99$ | Consumable |
| `coins_1500` | Bag of Coins | 1.500 coin | 2,99$ | Consumable |
| `coins_5000` | Chest of Coins | 5.000 coin | 7,99$ | Consumable |
| `coins_12000` | Trophy Vault | 12.000 coin | 14,99$ | Consumable |
| `remove_ads` | Remove Ads | Geçiş reklamlarını kaldırır | 3,99$ | Non-consumable |
| `starter_pack` | Starter Pack | Remove Ads + 1.000 coin + Neon skin | 4,99$ | Non-consumable, tek seferlik |
| `champion_pack` | Champion Pack | Remove Ads + 4.000 coin + Neon + Gold Trophy skin | 14,99$ | Non-consumable |

- **Starter Pack:** Yalnızca yeni oyunculara gösterilir. İlk açılıştan itibaren 48 saatlik bir geri sayımı vardır. Üzerinde "BEST VALUE" ve "-80%" etiketleri bulunur. İlk oyunun Results ekranından sonra bir kez açılır pencere olarak gösterilir, ayrıca Coins sekmesinin en üstünde yer alır.
- **Champion Pack:** Her zaman satıştadır ve Starter Pack'in yanında durarak onu daha cazip gösterir (çapa fiyatı).
- **Çakışma kuralları:** Remove Ads veya bir skin zaten alınmışsa paket yine satın alınabilir. Sahip olunan kalemler pakette "Owned" olarak işaretlenir, oyuncu yalnızca eksik olanları ve coin'leri alır. Fiyat değişmez. Starter Pack alındığında ya da süresi dolduğunda bir daha gösterilmez.
- **Restore Purchases:** Non-consumable ürünler geri yüklenebilir. Bu buton iOS için zorunludur.

### 4.3 Kozmetikler
Kozmetikler yalnızca coin ile satın alınır. Coin ayrıca oyun içinde Revive için harcanabilir (§3.3).

| Kategori | Ürün | Fiyat |
|---|---|---|
| Blocks | Classic | Ücretsiz (varsayılan) |
| Blocks | Neon | 1.500 |
| Blocks | Retro Pixel | 2.500 |
| Blocks | Gold Trophy | 6.000 |
| Fields | Grass Pitch | Ücretsiz (varsayılan) |
| Fields | Hardwood Court | 1.500 |
| Fields | Clay Court | 2.500 |
| Fields | Night Stadium | 4.000 |

**Buton davranışları:**
- **Sahip değil → "Buy (fiyat)":**
  - Coin yetiyorsa önce "Buy X for N coins?" diye onay istenir (Yes/No). Yes'e basılırsa satın alınır ve otomatik olarak takılır.
  - Coin yetmiyorsa Coins sekmesine geçilir. "You need N more coins" mesajı gösterilir ve eksik coin'i karşılayan en küçük paket öne çıkarılır.
- **Sahip ama takılı değil → "Equip".**
- **Takılı → "Equipped"** (pasif buton).

### 4.4 Reklam kuralları
- **Geçiş reklamı:** Yalnızca oyun bittikten sonra, Results ekranından çıkarken gösterilir. En fazla 2 oyunda bir ve iki reklam arasında en az 90 saniye olmalıdır. İlk 3 oyunda hiç gösterilmez. Remove Ads alınmışsa gösterilmez.
- **Ödüllü reklamlar:** Revive, 2x Coins ve Shop'ta coin. Her zaman isteğe bağlıdır ve Remove Ads alınmış olsa da çalışmaya devam eder.
- **Hata durumu:** Reklam yüklenemezse ilgili buton pasif hale gelir ve "Ad not available" yazar. Oyun akışı hiçbir zaman reklam yüzünden takılmaz.

### 4.5 Yasal gereklilikler
- **GDPR ve KVKK:** İlk açılışta reklam onayı alınır (Google UMP, LevelPlay entegrasyonu ile). Kullanıcı bu tercihi Settings'teki "Manage privacy choices" bölümünden değiştirebilir.
- **iOS:** App Tracking Transparency (ATT) izni istenir.
- **Gizlilik politikası:** Herkese açık bir web sayfasında yayınlanır, bağlantısı Settings'te ve mağaza sayfalarında yer alır.
- **Mağaza beyanları:** App Store Privacy Nutrition Label ve Google Play Data Safety formları reklam ve analitik SDK'larına göre doldurulur.

## 5. Ekranlar ve akış

```
Boot/Splash (Dream Ninja sis bombası, ~2,5 sn, dokununca atlanır)
  → İlk açılış: GDPR/KVKK onayı → (iOS) ATT → doğrudan rehberli ilk oyun → Home
  → Sonraki açılışlar: Home (günlük ödül alınmamışsa Daily Reward otomatik açılır)
Home ─ PLAY → Game → No space left → Revive teklifi → Results → Home / Play Again
     ├ Shop (Blocks | Fields | Coins)
     ├ Daily Reward
     └ Settings
```

- **Home:** Coin sayacı (dokununca Shop'un Coins sekmesi açılır), Settings, logo, en yüksek skor, büyük PLAY butonu, Shop ve Daily Reward butonları. Alınmamış bir ödül veya teklif varsa butonun üzerinde kırmızı nokta çıkar.
- **Daily Reward:** 7 günlük ödül çizelgesi, bugünün kutusu parlar. Ödül alındıktan sonra:
  - **İlk kez:** Kilitli bir PLAY rehberi açılır. Ekran kararır, PLAY butonu delikten görünür, bir el animasyonu onu işaret eder ve "Let's play!" yazısı çıkar. Bu sırada yalnızca PLAY'e dokunulabilir.
  - **Sonraki günlerde:** PLAY butonu birkaç saniye nabız gibi atar, oyuncuyu engellemez.
- **Game:** Skor, en yüksek skor ve pause butonu; seçilen saha temasıyla 8x8 ızgara; 3 parçalık tepsi. Efektler: parçacıklar, hafif ekran sarsıntısı, "COMBO xN" yazısı, sporların kutlamaları ve haptik geri bildirim. Pause menüsünde Resume, Restart, Home ve ses ayarları bulunur.
- **Revive teklifi:** "No space left!" yazısından sonra gösterilir. Reklam hakkı duruyorsa "Watch ad", coin hakkı duruyorsa "CONTINUE  N coins" butonu birlikte görünür; kullanılan hak kaybolur. 5 saniyelik geri sayımı vardır, "No thanks" ile geçilebilir. Hiç hak kalmadıysa teklif çıkmaz, doğrudan Results gelir. Coin yetmiyorsa butona basınca oyun bekletilir ve Shop'un Coins sekmesi açılır ("You need N more coins", eksiği karşılayan en küçük paket öne çıkar); Shop'tan geri dönünce teklif geri sayımı baştan başlayarak yeniden açılır.
- **Results:** Skor, rekor kırıldıysa "NEW BEST!", kazanılan coin, 2x Coins butonu, Play Again ve Home. İlk oyundan sonra Starter Pack penceresi bir kez gösterilir.
- **Shop:** Blocks, Fields ve Coins sekmeleri. Kozmetiklerin önizlemesi yapılabilir. Coins sekmesinde IAP paketleri ve "Watch ad: +25" seçeneği yer alır. Restore Purchases butonu da buradadır.
- **Settings:** Ses, müzik ve haptik açma/kapama; gizlilik politikası; Manage privacy choices; Restore Purchases; sürüm numarası.
- **Genel kurallar:** Safe area desteklenir. Tablette ızgara ortalanır. Uygulama arka plana atılınca oyunun anlık durumu kaydedilir ve geri dönüldüğünde oyun kaldığı yerden devam eder.

## 6. Mimari

### 6.1 Katmanlar ve assembly'ler
- **`BlockLeague.Core`:** Saf C#, `noEngineReferences: true`. İçerdikleri:
  - `Board`, `PieceShape`, `Piece`, `CellPos`
  - `LineClearer`, `ScoreCalculator` (combo, spor bonusu, Clean Sheet)
  - `PieceGenerator`, `AssistEvaluator`, `IRandom` (seed tabanlı)
  - `GameSession`: durum makinesi (Playing → GameOver → Revived → Ended) ve olay akışı (`Placed`, `LinesCleared`, `SportBonus`, `ComboChanged`, `GameOver`)
  - `Economy`: `Wallet`, `Inventory`, `ShopService`, `DailyRewardService`, `OfferService`, `AdPolicy`, `IClock`
  - `SaveData` modelleri ve migration
- **`BlockLeague.Game`:** `BoardView`, `TrayView`, `PieceView`, `DragController`, `EffectsController`, `AudioController`, `HapticsController`
- **`BlockLeague.UI`:** `ScreenRouter`, ekranlar, popup'lar, `TutorialOverlay` (yalnızca hedef bölgeye dokunmaya izin veren delikli karartma)
- **`BlockLeague.Services`:** Her servis bir arayüz, gerçek bir uygulama ve Editor için sahte bir uygulamadan oluşur.
  - `IAdsService` → LevelPlay
  - `IIapService` → Unity IAP
  - `ISaveService` → şifreli JSON
  - `IAnalytics` → Firebase Analytics
  - `IConsentService` → UMP + ATT
  - `IHaptics`
- **`BlockLeague.Data`:** ScriptableObject'ler. Bunlar Core'daki saf veri yapılarına dönüştürülür.
  - `SportDefinition`: id, renk, ikon, kutlama metni ve sesi
  - `ModeDefinition`: sporlar, ızgara boyutu, kural seti
  - `GameConfig`: bütün sayılar ve yardım eğrisi
  - `CosmeticDefinition`, `ShopCatalog`, `IapCatalog`
- **Bootstrap:** Boot sahnesindeki bir composition root bütün servisleri kurar. DI framework kullanılmaz.

### 6.2 Sahneler
- **Tek sahne, `Main`:** Splash animasyonu bu sahnenin ilk ekranıdır; servisler, onay pencereleri ve bütün ekranlar da buradadır. Ekran geçişlerinde ve splash'ten Home'a geçerken sahne yüklenmez. (Plan 3'te ayrı bir `Boot` sahnesi yerine bu yapı seçildi.)

### 6.3 Görseller ve sesler
- Bir Editor aracı top ikonlarını, blokları, skin varyantlarını ve saha desenlerini koddan üretip sprite atlas'a kaydeder. Stil flat ve vektöreldir.
- Arayüz fontu açık lisanslı bir sans-serif fonttur. Splash ekranında brand klasöründeki Shippori Mincho kullanılır.
- Sesler ücretsiz lisanslı (CC0) paketlerden seçilir veya prosedürel olarak üretilir. Lisans bilgileri `CREDITS.md` dosyasına yazılır.
- Uygulama ikonu oyunla birlikte tasarlanır ve şirket logosundan ayrıdır.
- Plan 5 ikiye bölündü: 5A Görünüm, 5B His (efekt ve ses). 5A'nın ayrıntıları (sanat yönü "parlak arcade", bloklarda top ikonu, skin ve saha görünümleri, Lilita One + Nunito fontları, dört spor bloğundan oluşan uygulama ikonu, motor bağımsız `BlockLeague.Art` çizim kütüphanesi) `docs/superpowers/specs/2026-10-20-plan-5a-look-design.md` dosyasındadır.

### 6.4 Kayıt sistemi
- `persistentDataPath` altında sürüm numaralı bir JSON dosyası tutulur. Dosya AES ile şifrelenir ve HMAC ile doğrulanır.
- Dosya bozuksa önceki geçerli yedek kullanılır. Yazma işlemi atomiktir (önce geçici dosyaya yazılır, sonra yerine taşınır).
- Saklananlar: wallet, inventory, takılı kozmetikler, en yüksek skor, oynanan oyun sayısı, günlük seri, teklif zamanları, ayarlar, onay durumu ve devam eden oyunun anlık durumu.
- Coin'i değiştiren işlemler hemen kaydedilir. Devam eden oyun her hamlede ve `OnApplicationPause` çağrısında kaydedilir.

### 6.5 Analitik olayları
`first_open`, `tutorial_step`, `game_start`, `game_end` (skor, süre, hamle sayısı, yardım seviyesi), `revive` (kaynak `ad`/`coins`, coin ise fiyat), `ad_shown`/`ad_failed`, `cosmetic_purchase`, `iap_purchase`, `daily_reward_claim`, `offer_shown`.

## 7. Test stratejisi
- **EditMode testleri (TDD, Core'un tamamı):**
  - Yerleştirme ve ızgara sınırları
  - Çoklu temizleme ve kesişim hücreleri
  - Puan formülleri, combo artışı ve sıfırlanması
  - Spor bonusu (6/8 ve 8/8) ve Clean Sheet
  - Oyun sonu ve Revive'ın sığma garantisi
  - Parça üretimi: aynı seed ile aynı sonuç, adalet kuralı, ağırlıklar
  - Yardım eğrisi ve merhamet kuralı
  - Ekonomi: yetersiz coin, satın alma ve equip, paket çakışmaları
  - Günlük ödül (sahte saatle seri kırılması), AdPolicy, Starter Pack süresi
  - Kayıt sistemi: şifreleme, bozuk dosyadan kurtarma, migration
- **PlayMode smoke testleri:** Sürükle-bırak ile yerleştirme, ekran akışı, kilitli rehberin yalnızca hedefe dokunmaya izin vermesi.
- **Cihaz testleri:** Android'de doğrudan build ve düşük donanımlı cihazda profiler ölçümü. iOS'ta TestFlight.
- **CI:** Her push'ta EditMode ve PlayMode testleri çalışır. Etiketli sürümlerde Android AAB ve iOS TestFlight build'leri alınır.

## 8. Kapsam dışı (v1'den sonra)
Adventure/Level modu, online liderlik tabloları, Daily Challenge, tek spor ve kombinasyon modları, sporlara özel güçler, bulut kaydı, sunucu taraflı satın alma doğrulaması, diğer diller.
