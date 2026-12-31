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
- **Taşıyıcı ayağın ilk açılışı (bölüm 19), kalan kare sıçramaları:** neden parça kurulumu değil, çöp toplama (GC)
  dilimleri. Bantların sırayla üretilmesi, geçici listelerin kalkması ve 1 ms'lik GC dilimi yapıldı; ölçümlerin
  ortancası 3,80 ms ama 48 ölçümün 8'i hâlâ 6 ms'yi aşıyor (en uzun 9,97 ms; önceki kodda aynı koşullarda 10'u, en uzun
  12,38 ms). Sıradaki öneri: bant üretiminin ayırdığı belleği azaltmak (katı yüzleri nesne değil, bant başına tek
  dizi). `SupportShaftWalkTests` ilk açılışı üç ayrı dünyada ölçer, ortancaya bakar (eşik 6 ms), en uzununu yazdırır.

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
