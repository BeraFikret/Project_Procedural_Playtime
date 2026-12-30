# İleride (yalnızca not, uygulama yok)

Bu dosya, M8 Aşama 1 kullanıcı testinden çıkan ama şimdilik yapılmayacak fikirleri toplar. Her biri ayrı bir
görev olarak ele alınmalı; sırası ve ayrıntısı o zaman konuşulur.

## Kapı ve geçit

- **Kapı beklemesini gizleyen açma mekanikleri:** kol çevirme, kart okutma, zorlayarak açma. Kapının arkası
  kurulurken geçen kısa süre (bugün HUD'da "E'den kıpırdamaya" diye ölçülüyor) bir animasyonun içine saklanır.
  `RequestOpen`'daki `force` parametresi zorlayarak açma için ayrıldı; şimdilik normal açma gibi davranıyor.
- **Bitişik oda yüzünden kilitli kapı:** kapı "kilitli" kalmak yerine, duvar yıkma animasyonuyla yan odaya ya da
  koridora geçit açılır. Kilit nedeni (niş başka bir parçaya, trunk'a ya da şafta çarpıyor) kayıtta zaten var.
- **Canavarların kapı kırması:** canavarlar da aynı giriş noktasını (`RequestOpen`, isteyen kimliğiyle) kullanır;
  kırma, zorla açmanın bir türü olabilir.
- **Multiplayer:** birden çok oyuncu aynı dünyada. Kayıt sırası (istek karesi, eşitse kapı kimliği) bunun için
  seçildi; sunucu karar verip kaydı oyunculara dağıtabilir.

## Hareket ve dünya

- **Eğilme/sürünme ve ventler:** vent ve kapaklar bugün "henüz açılmıyor"; eğilme ve sürünme gelince büyüyebilirler.
- **Asansör.**
- **Eşyaları fiziksel olarak her yere atma.**
- **Dev şaftlarda kapılar arası yürüyüş:** bugün 450-650 m. Kapı yönlerini 4'ten fazlaya çıkararak (örneğin
  sekizgen şaftta 8 yön) iki kapı arasındaki rampa yürüyüşü kısaltılabilir.

## Performans

- **Prosedürel üretim ve akış için genel optimizasyon turu:** karar süresindeki çöp toplama (GC) sıçramaları,
  kapı açılış gecikmesini kısaltma, site ve bant üretimi, kurulum bütçesi.
- **KİTTEN SONRAKİ İLK İŞ — taşıyıcı ayağın ilk açılışı (bölüm 19), kurulumu küçük adımlara bölme:** ayak parçasının kurulumu (mesh + collider) tek adımdır, bölünmez. Yüklü
  makinede (tam PlayMode turu) bir kez 10.2 ms ölçüldü; tek başına 4.2-5.8 ms. Çözüm önerisi: ayak parçasını daha küçük
  alt parçalara bölmek ya da mesh verisini arka planda hazırlamak. O zamana kadar `SupportShaftWalkTests` ilk açılışı üç
  ayrı dünyada ölçer, üç ölçümün ortancasına bakar (eşik 6 ms) ve en uzununu yazdırır.
  Ölçümler (30-31 Aralık 2026, akışın en uzun karesi): tam PlayMode turunda seed 0: 2,23 / 6,27 / 14,03 ms (ortanca
  6,27, test kaldı); seed -7: 13,55 / 2,67 / 4,35 ms. Aynı test tek başına, üç çalıştırmada: ortancalar seed 0'da 3,07 /
  2,72 / 3,73 ms, seed -7'de 3,52 / 4,14 / 4,21 ms (hepsi geçti; en uzun tek kare 6,68 ms).

## Tesis yerleşimi (bölüm 18)

### Yeni sektör bağlantısı türleri

Bağlantı türü bir veri satırıdır (`LoreAsset` → "Link Types": kimlik, uzunluk aralığı, kesit, izinli alanlar). Şimdilik iki tür var: koridor (24-60 m) ve servis tüneli (60-160 m, 5 × 4 m, yalnızca Teknik/Laboratuvar/Gizli). Aşağıdakiler yeni satır olarak eklenebilir, ama **geometrileri yoktur**: satır eklenirse şimdilik düz bir tünel gibi kurulurlar.

- **Teleferik:** iki sektör arasında büyük bir boşluğun üstünden; iki ucunda istasyon holü.
- **Tren:** uzun mesafe (200 m+), raylı tünel, iki ucunda peron.
- **Yük asansörü:** dikey bağlantı (bir sektörün altına ya da üstüne); kabin ve iki kat holü.

Her biri için gereken: kendi `ILayoutTemplate`'i (geometri), bağlantı satırında bir "tür" alanı ve haritada kendi rengi.

### Rollerin prefab'ları

`ModuleAuthoring`'deki rol alanının "koridor", "kontrol noktası" ve "iniş" değerleri şimdilik bake edilir ama büyümez: bu roller gri şablonla kurulur. Prefab'la kurulmaları için ölçüsü kayıttan gelen parçaya modülün oturması gerekir (sonraki aşama).

### Dev yuvarlak şaftlar

Eski dünyanın dev şaftları tesis yerleşiminde yok. Kare şaft yeterli olmazsa iniş kuralına yeni bir iniş türü olarak eklenebilir.
