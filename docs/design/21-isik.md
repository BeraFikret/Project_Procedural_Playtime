## 21. Işık

Kitin lambaları gerçek ışık verir (Core: `KitLampState`, `KitLampStates`, `KitLighting`; World: `LampLightSet`, `LampLight`,
`LampSource`, `LampFlicker`, `LampPalette`, `WorldAtmosphere`). Yerleşimi, kaydı ve kitin parça kararlarını değiştirmez.

**Lamba durumu:** Yanıyor, Titriyor, Sönük, Kırık (kitin bozuk lambası). Seed'in ve kayıttaki önceki parçaların saf
fonksiyonudur (kendi hash kanalı); sönükler hasar gibi kümelenir. Alan sayıları veridir (`Koridor_Kiti.asset`, alan satırları):

| Alan | renk (K) | şiddet | ortam | sönük | titreyen |
|---|---|---|---|---|---|
| Halka Açık | 4000 | 1.0 | 0.16 | %0 | %0 |
| Üst Düzey | 3000 | 1.0 | 0.14 | %0 | %0 |
| Personel | 4000 | 0.9 | 0.10 | %5 | %3 |
| Lojistik | 3500 | 0.9 | 0.07 | %15 | %6 |
| Gizli | 6000 | 0.8 | 0.04 | %30 | %8 |
| Eski Tesis | 3200 | 0.7 | 0.015 | %70 | %10 |

**Güvence:** koridor ve merdivende her 24 m'de en az bir lamba Yanıyor; yoksa aralığın kırık olmayan, hash'i en küçük lambası
yakılır, hepsi kırıksa komşu aralığın en yakını. Eski Tesis'te yollardaki sönük oranı bu yüzden %70 değil yaklaşık %50'dir
(kısa hücrelerin tek lambası hep yanar).

**Işıklar:** görünen hücrelerin yanan ve titreyen lambaları. Lamba başına bir spot (dış 150°, iç 105°, menzil = yükseklik + 4 m,
tüpün 0.1 m altında, güç 9 × şiddet × (yükseklik / 3)^1.4) ve tavanı aydınlatan gölgesiz point (güç 0.45, menzil 2.5 m, lambadan
0.45 m uzakta). Duvar lambasında spot duvardan 0.25 m açıkta, dışarı ve aşağı bakar (1 : 0.6). İki sıralı koridorda karşılıklı
çift tek ışıktır, ortada (lamba başına 0.75 pay; point 1.1 m aşağıda, 4 m menzil).

- **Kademeler** (`LampLightSet`; yalnızca görünen hücreler, uzaklıkta dikey fark 1.6 ile çarpılır):

  | Kademe | Uzaklık | Işık | En çok |
  |---|---|---|---|
  | Yakın | en yakın 8 | lamba (çift) başına, 1024 gölge haritası | 8 |
  | Orta | 45 m'ye kadar | lamba başına, 512 gölge haritası | 24 |
  | Gölgesiz | 45-70 m | lamba başına | 88 (uzakla ortak) |
  | Uzak | 70-220 m | ~8 m'lik dilim başına TEK ışık (`LampSlice`), gücü yanan lambaların toplamı | 88 (gölgesizle ortak) |
  | Tavan parlaması | 220 m'ye kadar | lamba başına küçük point | 40 |

  Geçiş süreyle değil **uzaklıkla** karışır (8 m; gölgesizden uzağa 62-70 m): payların toplamı hep 1, iki yandaki ışık aynı biçimdedir.
  Bir kademeye sınırından çok lamba düşerse sığmayan ilk lambanın uzaklığında biter. Titreyen lamba her kademede titrer; sönük
  dilimin ışığı yoktur. Süreyle (0.1 sn) yalnızca yeni görünen lamba belirir; kare başına en çok 16 ışık açılır, uzun koridorun
  ışıkları 0.15 sn'de tamamdır. Havuz (160 ışık) baştan kurulur, arama sözlükledir; ayakla birlikte 200'ü geçmez (URP sınırı 256).
- **Koridor önceliği** (`LampLightSet.IsCorridorFirst`): oyuncunun içinde olduğu ya da ekseninde durduğu uzun hücrenin dilimleri sınırları
  önce doldurur ve sonuna kadar kesilmez. Nedeni ölçüldü: sınırı (88 gölgesiz, 40 parlama) yan kapıların ardındaki başka hücrelerin
  lambaları dolduruyordu. 98 m'lik, 10 m genişlikte galeride, bütün hücreler görünürken en uzak yanan ışık 83 m'den 93 m'ye (son lamba)
  çıktı; kapıların ardı azken iki yol aynıdır (`LongCorridorTests`).
- **Sensörlü koridor** (`LampSensor`): raylı koridorların yarısı. Lambalar çok kısık bekler; oyuncunun 14 m önündeki 8 m'lik dilim
  0.45 sn'lik titremeyle yanar, geride kalan dilim 8 sn sonra söner. Yalnızca görünümdür.
- **Uzak tüpler:** 40-50 m'den sonra `LampHalo` ile çok zayıf, en az 1.5 piksellik parlama (titreşmesin); `HaloBatch` ayakla ortaktır.
- **Sızma:** gölgeli ışığı duvarın gölgesi keser. Gölgesiz ışık yalnızca kendi hücresinin rendering layer'ını aydınlatır. 7 katman
  `CellLayers` ile dağıtılır: 12 m'den yakın görünen (ya da kapı arkasında hazır) iki hücre aynı katmanı almaz; hücre görünür
  kaldıkça katmanı değişmez. Kapı kanadı, modül ve kit parçaları bütün katmanlardadır.
- **Gölge haritası:** atlas 8192 = 256 birim (512'lik kare); 1024'lük harita 4, 512'lik 1, fenerin 2048'liği 16 birim. Lambalar 8 × 4 + 24 = 56. Ayak görünürken
  gereken birimleri önce o ayırır, koridor kalanı kullanır. Gölge uzaklığı (`Işık Kur`) 50 yerine 80 m.
- **Gölge düşürenler:** motorun duvar, tavan ve basamakları, kapı kanatları; kitten 47 m içindeki kolon, kiriş, tava, demet, boru,
  sarkan kablo, korkuluk (ayrı çağrı grubu). Lamba gövdesi, kelepçe, tava ayağı, vana, ızgara düşürmez.
- **Titreme:** 1.7 sn'lik pencerelerin %40'ında 0.06 sn'lik kesintiler, lamba başına ayrı faz; ışık ve tüp birlikte değişir. Sönük ve
  kırık tüp parlamaz.

**Ortam** (`WorldAtmosphere`): güneş kapalı; üç yönlü ortam ışığı (tablodaki değerin 1 / 0.8 / 0.6'sı, LINEAR) ve sis rengi (0.45'i)
oyuncunun alanından gelir, 2 sn'de geçer; kameranın arka planı sisle aynıdır. Işık renginin %55'i renk sıcaklığından, gerisi
beyazdan gelir (göz alışması). Taşıyıcı ayak ayrıdır (aşağıda).
Sis mesafesi ve EndlessFall'un yaklaştırması değişmedi.

**Ayarlar** `Tools/ProjectProceduralPlaytime/Işık Kur` (`LightingSetupMenu`) ile yazılır: SSAO 0.55 / 0.5 m (1.0 köşelerde siyah ve
lekeli çizgi veriyordu), Neutral tonemapping, bloom 0.12 (eşik 1.1), vignette ve motion blur kapalı. Gövde kamerası (bölüm 22)
bunların üstüne kendi Volume'unu koyar; J kapatınca bu değerler kalır.

**Tuşlar:** L yeni ışık ile eski düz gri arasında geçer (Editor ve Development build). F3: gölgeli/gölgesiz ışık sayısı ve alanın
değerleri.

**Kare süresi** (RTX 5070 Ti dizüstü, 1600×900, portal görünürlüğü; kare = CPU çizimi + GPU'nun bitişi, GPU için üst sınır):

| Sahne | CPU önce → sonra (ms) | Kare önce → sonra (ms) |
|---|---|---|
| 3×3 koridor | 1.37 → 2.24 | 2.61 → 4.22 |
| 5×4 koridor | 1.49 → 2.76 | 2.64 → 4.94 |
| Galeri | 1.79 → 4.31 | 2.83 → 6.66 |
| Kare şaft | 2.15 → 4.49 | 3.63 → 7.13 |
| Ayak | 1.10 → 1.23 | 2.41 → 2.98 |

Işık kademelerinden sonra (aynı makine, aynı ölçüm; kare): 3×3 2.31, 5×4 2.57, galeri 5.09, kare şaft 6.77, ayak 1.97, ayağın
ortasına 2.02 ms. Hedef ≤ 11 ms; gölge sayısını (24) ya da dilimi (8 m) düşürmek gerekmedi.

**Uzun koridor ölçümleri** (`LampLodTests`, gerçek sahne, titreme kapalı):

| Ölçüt | Hedef | Galeri (134 m) | Lojistik kanalı (148 m) |
|---|---|---|---|
| Yanan dilimin zemini uzak uçtan / yakından | 0.75-1.35 | 0.92-0.99 | 0.94-1.09 |
| Yürürken kare arası fark, kamera sabitken (yalnızca ışık ve kit) | ≤ %2 | %0.04 | %0.48 |
| Aynı fark, kameranın ilerleyişi dahil | ≤ %5 | %1.67 | %3.09 |
| En çok ışık / atlas birimi | 200 / 64 | 79 / 47 | 79 / 47 |
| Aynı katmanda bitişik / 12 m'den yakın hücre | 0 / 0 | 0 / 0 (24 000 kare, 25 kapı) | |

Lojistik kanalındaki %3.09 kameranın ilerlemesiyle gelir (kamera sabitken %0.48), kademe geçişinden değil; büyük olasılıkla alçak
tavanda kirişin ve tüpün kadrajdan çıkması (ayrıca ayrıştırılmadı). Görevdeki ≤ %2 sınırı bu yüzden ışık ve kitin payına uygulandı.

**Bilinen sınırlar:** 12 m içinde 7'den çok görünen hücre olursa en uzaktakiyle aynı katman kullanılır (ölçümde hiç olmadı).
Noclip'te bütün hücreler çizilirken (B) kare bu bütçeyi aşar.

### Taşıyıcı ayak

Ayakta karanlık esastır: ışık almayan yer siyahtır, derinliği kapıların çift lambaları anlatır. Core: `SupportLampPlanner`,
`SupportLampRule` (yerler ve oranlar); World: `SupportLightSet`, `SupportLight`, `SupportMouths`, `Shaders/LampHalo`. Parlaklıklar
`Koridor_Kiti.asset`, "Support" satırındadır. Yerleşim, kayıt ve düşüşün mesafeleri değişmedi.

**Geçiş** konumdandır: galeride büyük kapıya 80 m kala başlar, smoothstep ile eşikte ortam 0.004, sis 0.001 (LINEAR) olur; geri
çıkarken aynı yoldan açılır. Sis mesafesi değişmez. Konum sıçrarsa (yan oda, uçuş) renk en çok 2 sn'de yetişir; ışınlanmada anında.

**Lambalar** ayağın seed'i ve hücre kimliğinin saf fonksiyonudur (`HashChannel.SupportLamps`):

| Lamba | Yer | Durum |
|---|---|---|
| Kapı | açıklığın iki yanında 1 m dışarıda, 3.5 m yukarıda, dik | hepsi yanar; %10'unda çiftten biri sönük |
| Rampa | dış duvarda, yüzeyden 3 m, yolda en çok 20 m'de bir | yanan %55, titreyen %5; yanmayandan sonraki hep yanar (40 m güvencesi) |
| Köprü | rampa ucunda, korkuluğun üstünde, 0.7 boy | %60 yanar |
| Küp | altında, aşağı bakar | küplerin yarısında |
| Yukarı | çıplak duvarda 60-100 m arayla, en üst kapıdan 200 m'ye kadar | çok sönük |

En alt kapının 60 m altına ne lamba ne de ışığının menzili iner: taşınma karesinde sisin içinde ışık ve hale yoktur (test edilir).

**Işıklar:** kapı başına tek geniş spot (168°, 28 m), korkuluğun 2 m ötesinden duvara bakar; bütün kapılarınki hep açıktır, en
yakın 6'sı gölgeli. Küçük lambaların en yakın 12'si gerçek ışık, 4'ü gölgeli. Uzaktaki (78 m+) kapıya gölge haritası
ayrılmaz. Atlas koridorla ortaktır: önce ayağın payı ayrılır. Işıklar
yalnızca ayağın katmanını aydınlatır; uzak halkanın duvarları da o katmandadır. Oyuncunun çevresinde 4 m'lik dolgu ışığı
(`fillPower`, 0 = kapalı).

**Hale ve toz** tek çağrıdır (`RenderMeshPrimitives` + StructuredBuffer): toplamalı, uzakta en az 3.5 piksel yarıçap, sisle söner;
lambanın görünürlüğü derinlik dokusundan 5 örnekle bulunur. Toz (150) ışığını CPU'da yakındaki ışıklardan alır, karanlıkta çizilmez.

Kare (aynı makine): ayak 4.67 ms, sahanlıktan ayağın ortasına 5.18 ms (CPU 3.11); yönetici 0.16 ms.

