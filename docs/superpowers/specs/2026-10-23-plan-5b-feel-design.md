# Block League — Plan 5B His: Tasarım Dokümanı

- **Tarih:** 2026-10-23
- **Durum:** Kullanıcı onayı bekliyor
- **Üst kaynak:** `docs/specs/2026-10-18-block-league-v1-design.md` (§5 Game: parçacıklar, hafif ekran sarsıntısı, "COMBO xN", spor kutlamaları, haptik; §6.3 sesler)
- **Önceki adım:** Plan 5A Görünüm (`2026-10-20-plan-5a-look-design.md`). 5B, `plan-5a-look` dalının üzerine açılan `plan-5b-feel` dalında geliştirilir. Kullanıcı Plan 5'in tamamını 5B bittikten sonra toplu değerlendirecek; iki dal ondan sonra main'e alınır.

## 1. Amaç ve başarı ölçütleri

Her hamle tatmin edici hissettirmeli. Temizleme, combo ve spor bonusu ödül gibi gelmeli, spor teması kutlamalarda kendini göstermeli. Bugün ses yok, tahta anında güncelleniyor, kutlamalar 1 saniyelik düz yazı.

5B şu koşullar sağlanınca biter:
- §3'teki her an kendi görseli, sesi ve haptiğiyle oynar; kullanıcı ekran görüntülerini/kare dizilerini ve sesleri onaylamıştır.
- Beş spor bonusunun her birinin kendine özgü kutlama hareketi vardır.
- Hiçbir efekt oyunu bekletmez: animasyon sürerken oyuncu yeni parça sürükleyebilir, tahta her an doğru durumu gösterir.
- Settings'teki Sound ve Music düğmeleri gerçekten çalışır; Haptics düğmesi korunur.
- Düşük donanımlı Android'de 60 FPS hedefi korunur; oyun sırasında bellek ayrılmaz (havuzlar).
- 5A'dan devreden iki iş kapanmıştır (§8).

## 2. Kullanıcı kararları (2026-10-23)

| Konu | Karar |
|---|---|
| Efekt yoğunluğu | **Block Blast gibi bol**: patlayan bloklar, parçacıklar, büyük zıplayan yazılar, combo ile artan efekt, hafif ekran sarsıntısı |
| Spor kutlamaları | **Her spora özel hareket**: ortak kutlama çerçevesi + sporun topuna özel kısa hareket (~1 sn), mevcut top görselleriyle |
| Ses kaynağı | **Karışık**: arayüz ve oyun sesleri ile müzik CC0 paketlerden (ör. Kenney.nl); spora özel sesler CC0, bulunamazsa koddan sentez. Her indirme öncesi kullanıcıdan izin |
| Övgü sözleri | **Spor diliyle**: NICE PLAY!, GREAT SHOT!, UNSTOPPABLE!, CLEAN SHEET! |
| Mimari | **Olay tabanlı his katmanı**: Core'da test edilen `FeedbackPlanner` + Unity'de küçük oynatıcılar; kendi tween yardımcımız; dış animasyon kütüphanesi yok |

## 3. His kataloğu

| An | Görsel | Ses | Haptik |
|---|---|---|---|
| Parçayı tutma | Parça hafifçe büyür ("pop"), altına gölge | Kısa "tık" | Çok hafif |
| Yerleştirme | Bloklar hafif ezilip toparlanarak oturur | Tok "yerleşme" | Hafif |
| Geçersiz bırakma | Parça tepsiye yumuşakça geri kayar | Alçak "geri" | Yok |
| Çizgi temizleme | Hücreler dalga halinde parlayıp küçülerek patlar, spor renginde parçacıklar | Patlama; çizgi sayısıyla yükselen ton | Orta |
| Çoklu çizgi | Daha çok parçacık, çizgi sayısıyla artan sarsıntı, övgü sözü (§4) | Övgü sesi | 2–3 çizgi orta, 4+ güçlü |
| Combo x2+ | "COMBO xN" büyüyüp zıplar; renk combo ile ısınır: x2–x3 beyaz, x4–x5 altın, x6+ kırmızı | Combo başına bir nota yükselen ses (en fazla 8 basamak) | Combo ile hafifçe artar |
| Spor bonusu (6/8) | Büyük kutlama yazısı (GOAL! …) + sporun top hareketi (§5) + konfeti | Sporun sesi (§6.2) | Başarı |
| PERFECT (8/8) | "PERFECT GOAL!" daha büyük, altın konfeti, kısa ekran parlaması, güçlü sarsıntı | Sporun sesi + kalabalık coşkusu | Güçlü başarı |
| Clean Sheet | Tahta bir an parlar, CLEAN SHEET! yazısı, "+300" skora uçar | Fanfar | Başarı |
| Skor artışı | Skor sayarak artar (mevcut); bir hamlede ≥ 100 puan gelirse "+N" tahtadan skora uçar | Yok | Yok |
| Yer kalmadı | "No space left!" titreyerek gelir | Düşük "kayıp" | Orta |
| Revive | Açılan 3 çizgi patlar, yeni tepsi parlayarak gelir | Canlanma | Başarı |
| Yeni rekor | Results'ta NEW BEST! konfetiyle | Fanfar | Başarı |
| Coin kazanma | Coin'ler uçarak sayaca gider (Results, Daily Reward, Shop reklam ödülü) | Şıngırtı | Hafif |
| Butonlar | Basınca hafifçe çöker, bırakınca toparlanır | Hafif "tık" | Yok |

**Müzik:** Home ve oyunda hafif, enerjik tek bir döngü. Popup açıkken (Pause, Revive, Results, Shop) sesi %40'a iner; uygulama arka plana gidince susar.

**Öncelik kuralı:** Ekranda aynı anda en fazla bir büyük yazı olur. Sıra: spor kutlaması > Clean Sheet > övgü. Daha düşük öncelikli yazı, büyük yazının altında küçük gösterilir. COMBO yazısı skorun altında, ayrı yerinde kalır. Yeni bir büyük yazı gelirse eskisi hızla kaybolur.

## 4. Övgü sözleri (İngilizce, `PraiseTable`)

| Durum | Söz |
|---|---|
| Aynı hamlede 2 çizgi | NICE PLAY! |
| 3 çizgi | GREAT SHOT! |
| 4 ve üzeri çizgi | UNSTOPPABLE! |
| Clean Sheet | CLEAN SHEET! |

Tek çizgide övgü yoktur. Clean Sheet varsa çizgi övgüsünün yerini alır. Spor kutlaması varsa övgü onun altında küçük gösterilir.

## 5. Spor kutlama hareketleri (~1 sn, oyunu durdurmaz)

| Spor | Hareket | Ses |
|---|---|---|
| Football — GOAL! | Top tahtanın yanından şut gibi içeri uçar, ağ silüeti sallanır | Düdük + kalabalık |
| Basketball — SWISH! | Top yay çizip çember silüetinden geçer, file dalgalanır | File "swish" |
| Tennis — ACE! | Top hız izi bırakarak ekranı çapraz keser | Raket vuruşu |
| Volleyball — SPIKE! | Top yukarıdan sertçe inip zıplar, toz parçacıkları | Sert vuruş |
| Baseball — HOME RUN! | Top büyük bir yay çizip ekrandan uçar | Sopa "krak" + kalabalık |

Toplar 5A'nın top görsellerinden gelir (takılı skin'den bağımsız olarak Classic top). Ağ, çember, hız izi ve toz görselleri 5A boru hattıyla koddan üretilir. PERFECT'te hareket aynı, ek olarak altın konfeti ve ekran parlaması.

## 6. Ses

### 6.1 Kaynaklar ve lisans
- Önce CC0 kaynaklar (öncelikle Kenney.nl; gerekirse başka CC0 kaynaklar). İndirmeden önce kullanıcıya liste sunulur: dosya/paket adı, kaynak URL, lisans, boyut. İndirme yalnızca onaydan sonra yapılır; yalnızca kullanılan dosyalar projeye girer.
- CC0'da uygun karşılığı bulunmayan sesler koddan sentezlenir: motor bağımsız küçük bir sentezleyici (`BlockLeague.Art` gibi saf C#; dalga biçimleri, zarf, gürültü, filtre) `.wav` üretir; Editor aracı dosyaları yazar ve repoya commit'lenir. Aynı girdi her zaman aynı baytları üretir.
- Dosyalar `Assets/_Project/Audio/` altına, lisansları `CREDITS.md`'ye yazılır.

### 6.2 Ses listesi
Arayüz: tık, buton bas/bırak, popup aç/kapat, coin şıngırtısı, fanfar (rekor, Clean Sheet).
Oyun: parça tutma, yerleşme, geçersiz bırakma, patlama (çizgi sayısına göre 4 ton), combo notaları (8 basamak), övgü sesi, "kayıp", canlanma.
Sporlar: düdük, kalabalık coşkusu (kısa ve uzun), file swish, raket vuruşu, voleybol vuruşu, sopa "krak".
Müzik: bir döngü (Home ve oyun).

### 6.3 Oynatma
- `SoundLibrary` (ScriptableObject): ses kimliği → klip(ler) ve ses düzeyi; bir kimliğin birden fazla klibi varsa rastgele biri (tekrar hissini azaltır).
- Kısa sesler Vorbis sıkıştırılmış, belleğe açılmış; müzik akışla (streaming).
- Aynı ses aynı karede iki kez çalmaz; aynı anda çalan efekt sesi sayısı sınırlıdır (FeelConfig).

## 7. Mimari

### 7.1 Core: `Core/Feel/` (motor bağımsız)
- `FeedbackCue`: tür (`Sound`, `Particles`, `Shake`, `Flash`, `BigText`, `SmallText`, `SportCelebration`, `ScoreFly`, `CoinFly`, `Haptic`, `BoardWave`, `ComboText`), parametreler (ses kimliği, spor, şiddet 0–1, metin, satır/sütun listesi) ve gecikme (saniye).
- `FeedbackPlanner`: saf fonksiyonlar.
  - `ForMove(PlaceOutcome outcome, FeelConfig config)` → sıralı ipucu listesi (§3–§5 kuralları, öncelik kuralı).
  - `ForPickUp()`, `ForInvalidDrop()`, `ForNoSpace()`, `ForRevive(IReadOnlyList<Line> clearedLines)`, `ForNewBest()`, `ForCoins(int amount)`.
- `FeelConfig`: bütün eşikler, süreler, şiddetler, havuz sınırları; ScriptableObject `FeelConfigAsset` (`BlockLeague.Data`) Core yapısına dönüştürülür (GameConfig deseni).
- `PraiseTable`: §4 metinleri.
- Ses ve haptik ayarları planner'a girmez; ipuçları her zaman üretilir, kapalı olanları oynatıcı atlar (tek yerde karar).

### 7.2 Görsel ve ses üretimi
- `BlockLeague.Art`'a yeni çizimler: kıvılcım, yıldız, konfeti (birkaç şekil), toz, hız izi, ağ silüeti, çember silüeti, ekran parlaması. ArtManifest ve ArtGenerator genişler; GameAtlas'a girer.
- Splash için hilalsiz wordmark varyantı (§8).
- Ses sentezleyici ve Editor aracı (§6.1).

### 7.3 Unity: `Game/Feel/`
- `Tween`: havuzlanmış küçük animasyon çalıştırıcı (konum, ölçek, renk/alfa, easing: out-back, out-cubic, in-out-sine…); oyun sırasında bellek ayırmaz.
- `FeelPlayer`: planner'ın listesini gecikmelerine göre oynatır, ipuçlarını doğru oynatıcıya dağıtır; Pause/Home/yeni oyun gelince bekleyen ipuçlarını iptal eder ve canlı efektleri temizler.
- `BoardAnimator`: yerleşme zıplaması ve temizleme dalgası. Oyun mantığı çizgiyi anında siler; animasyon, hamleden önceki tahtanın kopyasından oluşturulan **hayalet hücrelerle** oynatılır. Gerçek hücreler her zaman oturumun durumunu gösterir.
- `EffectsController`: koddan kurulan, havuzlanmış ParticleSystem'ler (GameAtlas sprite'larıyla), kamera sarsıntısı, ekran parlaması.
- `CelebrationPlayer` (UI): büyük ve küçük yazılar (Lilita One), beş spor hareketi, uçan "+N" ve coin'ler, COMBO yazısı. HUD'daki mevcut düz yazı kutlaması bu sınıfa devredilir.
- `AudioController`: efekt ses havuzu + müzik kaynağı; `Settings.Sound` / `Settings.Music` anında uygulanır; popup'ta müzik kısılır; `OnApplicationPause` ile susar.
- **Haptik:** `AppRoot.OnMovePlayed` içindeki doğrudan çağrılar kaldırılır; haptik ipuçları `FeelPlayer` → `HapticsGate` üzerinden oynar (Settings kapatması korunur).
- `ButtonFeel`: `UiFactory.Button` / `IconButton` ile oluşturulan her butona bas/bırak ölçek animasyonu ve tık sesi (buton davranışı değişmez).

### 7.4 Bağlantılar
- `GameController`: hamleden önceki tahta kopyasını alır; `MovePlayed` olayı bu kopyayı da taşır (yeni bir `MoveFeedback` tipi ya da ek parametre). Revive (temizlenen çizgiler) ve "yer kalmadı" anları için olaylar eklenir.
- `DragController`: tutma ve geçersiz bırakma için olay yayar.
- Results (yeni rekor, kazanılan coin), Daily Reward ve Shop reklam ödülü `ForNewBest` / `ForCoins` ipuçlarını tetikler.

## 8. 5A'dan devreden işler
1. **Tamamlanacak çizgi parıltısı** fazla parlak, ikonları bastırıyor: opaklığı ve genişliği düşürülür, ikonlar okunur kalır.
2. **Splash hilali:** wordmark PNG'sinde hilal zaten olduğu için "pop" yeni bir şey belirmiş gibi görünmüyor. Brand SVG'sinden hilalsiz bir wordmark varyantı üretilir (yalnızca splash için); hilal 1,2 sn'de gerçekten belirir. Şirket logo dosyaları değişmez.

## 9. Performans
- Parçacıklar, hayalet hücreler, tween'ler ve ses kaynakları havuzlanır; oyun döngüsünde `new` yok.
- Aynı anda en fazla 300 parçacık (FeelConfig); sınır aşılırsa en eski efekt kısaltılır.
- Parçacıklar GameAtlas'tan, tek malzemeyle çizilir.
- Kısa sesler Vorbis + belleğe açık; müzik streaming.

## 10. Hata durumları
- Eksik ses, görsel ya da config: o ipucu atlanır, tek uyarı yazılır, oyun etkilenmez.
- Efektler oyun mantığını hiçbir zaman beklemez veya değiştirmez; animasyon yarıda kesilirse (yeni hamle, Pause, Home, revive) hayalet hücreler kaldırılır, tahta doğru durumu gösterir.
- Sound kapalıyken efekt sesi, Music kapalıyken müzik, Haptics kapalıyken titreşim çalışmaz.

## 11. Test stratejisi
- **dotnet (FeedbackPlanner, PraiseTable, ses sentezleyici):** 0/1/2/3/4+ çizgi; combo artışı, sıfırlanması ve renk basamakları; 6/8 ve 8/8 bonus; Clean Sheet; aynı hamlede spor bonusu + Clean Sheet + çoklu çizgi (öncelik kuralı: tek büyük yazı); revive, yer kalmadı, yeni rekor, coin; ipucu sıralaması ve gecikmeler; sentezleyici deterministik (aynı girdi → aynı bayt) ve geçerli WAV başlığı.
- **EditMode:** Art ve ses üreticileri yeni dosyaları üretir, ikinci çalıştırmada değişiklik yok; `SoundLibrary` her ses kimliği için klip döner.
- **PlayMode:** temizlemede hayalet hücreler oluşur ve tahta durumu hemen doğrudur; animasyon sürerken yeni parça sürüklenebilir; Pause/Home efektleri temizler; Sound/Music düğmeleri sesi açıp kapatır; havuz sınırları aşılmaz; haptik kapalıyken titreşim çağrısı yok; buton davranışları değişmez (mevcut akış testleri geçer).
- **Görsel ve işitsel kontrol:** her görev sonunda temizleme, combo, beş spor kutlaması, PERFECT, Clean Sheet anlarının kare dizileri; sesleri kullanıcı Editor'de dinleyip onaylar. Plan sonunda Android APK ve iOS export.

## 12. Kapsam dışı
Mağaza görselleri ve tanıtım videosu (Plan 6), ₺ ₹ ₽ işaretleri için ek font (Plan 6), yeni oyun modları, ayarlanabilir ses düzeyleri (yalnızca aç/kapa var), seslendirme (yorumcu sesi).
