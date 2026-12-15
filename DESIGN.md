# Tasarım Kararları — ProjectProceduralPlaytime

## 1. Dünya
- Sonsuz, **tek kat**, sadece 90° duvarlar, **hücre ızgarası** üzerine kurulu.
- Varsayılan ölçüler (hepsi ayarlanabilir):

| Parametre       | Değer           |
|-----------------|-----------------|
| Hücre boyutu    | 4 m             |
| Chunk boyutu    | 16 × 16 hücre (64 m × 64 m) |
| Duvar yüksekliği| 3 m             |
| Duvar kalınlığı | 0.2 m           |

## 2. Duvarlar
- Her hücre **sadece kendi kuzey ve doğu kenarına** sahiptir. Güney kenarı güneydeki komşunun kuzeyi, batı kenarı batıdaki komşunun doğusudur.
- Bir kenarda duvar olup olmadığı şöyle belirlenir:
  `duvarVar = hash(worldSeed, hücreX, hücreZ, eksen) < olasılık` (eksen: Kuzey veya Doğu, başlangıç olasılığı **~0.35**). Tek istisna spawn alanıdır (bkz. 5).
- Sonuçları:
  - Aynı kenara iki duvar konamaz (her kenarın tek sahibi var). Duvarlar yalnızca köşelerde, boşluk kalmasın diye bilerek kalınlık kadar iç içe geçer.
  - Karar sadece hücrenin kendi koordinatına bağlı; **chunk sınırlarında komşu chunk'a bakmak gerekmez.**

## 3. Veri / görsel ayrımı
- **ChunkData** saf veridir (GameObject yok), `(worldSeed, chunkKoordinatı)`'ndan üretilir.
- GameObject'ler ChunkData'dan kurulur (duvar/zemin/tavan objeleri havuzdan alınır).
- Chunk uzaklaşınca **sadece GameObject'ler** havuza döner; havuz kapasitesi aşılırsa fazlası yok edilir.
- Son kullanılan chunk'ların ChunkData'sı **LRU önbellekte** tutulur (geri dönünce yeniden üretmeye gerek kalmaz; kapasite için bkz. 9).
- **Aynı chunk her zaman birebir aynı çıkmalı** (üretim sırasından bağımsız).

## 4. Yükleme / boşaltma
- Oyuncunun **chunk koordinatı değiştiğinde** tetiklenir (her karede değil).
- Yükleme yarıçapı ayarlanabilir, başlangıç **3** chunk.
- Yükleme **karelere yayılır** (kare başına bütçe), takılma olmaz.
- **Sis** uzaktaki chunk'ların belirmesini (pop-in) gizler.

## 5. Spawn
- Oyuncunun başladığı hücre kapalı bir cepte kalmamalı: spawn çevresindeki 3×3 hücrenin kenarlarında **duvar üretilmez**. Bu kural da deterministiktir (ayrıntı için bkz. 9).

## 6. Işık
- **Emissive tavan karoları** (asıl ortam hissi).
- v1.0'da bunlara ek olarak yalnızca **oyuncuya bağlı tek loş ışık** vardır. Gerçek ışık sistemi (ör. havuzlanan tavan ışıkları) v1.0 sonrasına bırakıldı.

## 7. v1.0 kapsamı
**Kapsamda:**
- Sonsuz yürünebilir dünya
- Determinizm
- Sis
- Performans için yükleme/boşaltma

**Kapsam dışı:**
- Yaratıklar
- Kayıt sistemi
- Dünyayı değiştirme
- Multiplayer
- Tema/atmosfer cilası

## 8. Bilinen sınırlar
- Başlangıç noktasından çok uzaklaşınca **float hassasiyeti** nedeniyle titreme olur. Çözüm (**origin shifting**) v1.0 sonrasına bırakıldı.

## 9. Kesinleşen kararlar

**Hash**
- Kendi kodumuzda 64-bit tamsayı karıştırma fonksiyonu (SplitMix64 tarzı finalizer, `unchecked` aritmetik).
- Girdi: `worldSeed`, `x`, `y`, `kanal` (eksen/amaç). `x`, `y` ızgara koordinatıdır; ızgaradaki `y`, dünyadaki Z eksenine karşılık gelir.
- Sonuç [0,1) aralığına çevrilir.
- **YASAK:** `string.GetHashCode`, `object.GetHashCode`, `System.HashCode`, `System.Random`, `UnityEngine.Random` (sürüm/süreç arası değişir veya global durum tutar).

**Seed**
- Inspector'da `int worldSeed`; hash içinde `ulong`'a genişletilir.

**Koordinatlar (floor bölme)**
- Dünya konumu → hücre: `floor(pos / cellSize)`. Hücre → chunk: 16'ya floor bölme.
- Negatif koordinatlarda tamsayı `/` ve `%` **YASAK** (sıfıra yuvarlar); `FloorDiv` / `FloorMod` yardımcıları kullanılır.
- Testlerde `-1, -16, -17, 0, 15, 16` mutlaka bulunur.

**Zemin, tavan ve duvar objeleri**
- Chunk başına 1 zemin + 1 tavan objesi (64 × 64 m).
- Duvarlar havuzdan alınan ayrı objelerdir. Mesh birleştirme v1.0 sonrası.
- Duvar kalınlığı 0.2 m, kenar çizgisinin ortasında. Duvar uzunluğu = `cellSize + kalınlık` (köşelerde boşluk kalmasın).
- Not: Komşu duvarların 0.2 m bindiği yüzeylerde Z-fighting olabilir; ilk duvar testinde kontrol edilecek. Görünürse dünya-uzayı (triplanar) doku eşlemesi kullanılacak.

**ChunkData önbelleği**
- LRU; kapasite Inspector'da, varsayılan **128**.

**Spawn**
- Spawn hücresi (0,0); oyuncu bu hücrenin merkezinde doğar.
- Orijin çevresindeki 3×3 hücrenin (-1..1) **tüm kenarları** deterministik override ile duvarsızdır. Dış güney ve batı kenarlarının sahibi -2 koordinatlı komşu hücrelerdir; override onları da kapsar.
- Not: kenarın açık olma olasılığı 0.65, kare ızgarada kenar perkolasyon eşiği 0.5'in üstünde. Sonsuz bağlı alan beklenir ama garanti değildir; v1.0'da kabul edildi.

**Sis**
- Linear. `end = 0.75 × yükleme yarıçapı × chunk dünya boyutu` (koddan hesaplanır), `start = end × 0.3`.
- Varsayılan değerlerle: end = 0.75 × 3 × 64 = 144 m, start = 43.2 m.

**Işık (v1.0)**
- Yalnızca emissive tavan karoları + oyuncuya bağlı tek loş ışık. Gerçek ışık sistemi v1.0 sonrası.

**Kamera**
- Birinci şahıs; kamera oyuncu kapsülünün child'ı, göz yüksekliği ~1.6 m (duvar 3 m).
