# Tasarım Kararları — ProjectProceduralPlaytime

## 1. Dünya
- Sonsuz, **tek kat**, sadece 90° duvarlar, **hücre ızgarası** üzerine kurulu.
- Varsayılan ölçüler (hepsi ayarlanabilir):

| Parametre       | Değer           |
|-----------------|-----------------|
| Hücre boyutu    | 4 m             |
| Chunk boyutu    | 16 × 16 hücre (64 m × 64 m) |
| Duvar yüksekliği| 3 m             |

## 2. Duvarlar
- Her hücre **sadece kendi kuzey ve doğu kenarına** sahiptir. Güney kenarı güneydeki komşunun kuzeyi, batı kenarı batıdaki komşunun doğusudur.
- Bir kenarda duvar olup olmadığı şöyle belirlenir:
  `duvarVar = hash(worldSeed, hücreX, hücreZ, eksen) < olasılık` (eksen: Kuzey veya Doğu, başlangıç olasılığı **~0.35**).
- Sonuçları:
  - Aynı kenara iki duvar konamaz (her kenarın tek sahibi var), duvarlar üst üste binmez.
  - Karar sadece hücrenin kendi koordinatına bağlı; **chunk sınırlarında komşu chunk'a bakmak gerekmez.**

## 3. Veri / görsel ayrımı
- **ChunkData** saf veridir (GameObject yok), `(worldSeed, chunkKoordinatı)`'ndan üretilir.
- GameObject'ler ChunkData'dan kurulur (duvar/zemin/tavan parçaları havuzdan alınır).
- Chunk uzaklaşınca **sadece GameObject'ler** havuza döner/yok edilir.
- Son **N** chunk'ın ChunkData'sı önbellekte tutulur (geri dönünce yeniden üretmeye gerek kalmaz).
- **Aynı chunk her zaman birebir aynı çıkmalı** (üretim sırasından bağımsız).

## 4. Yükleme / boşaltma
- Oyuncunun **chunk koordinatı değiştiğinde** tetiklenir (her karede değil).
- Yükleme yarıçapı ayarlanabilir, başlangıç **3** chunk.
- Yükleme **karelere yayılır** (kare başına bütçe), takılma olmaz.
- **Sis** uzaktaki chunk'ların belirmesini (pop-in) gizler.

## 5. Spawn
- Oyuncunun başladığı hücre kapalı bir cepte kalmamalı: spawn çevresi **garanti açık** tutulur (ör. spawn çevresindeki kenarlarda duvar üretilmez veya erişilebilirlik kontrol edilir). Bu kural da deterministik olmalı.

## 6. Işık
- **Emissive tavan karoları** (asıl ortam hissi).
- Oyuncuya yakın, **sınırlı sayıda gerçek ışık** (havuzlanır, oyuncuyla birlikte yer değiştirir).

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
