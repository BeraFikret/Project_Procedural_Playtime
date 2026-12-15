# Tasarım Kararları — ProjectProceduralPlaytime

## 0. İki dünya hattı
- Oyun artık "her yer labirent" değildir. Dünya varsayılan olarak **boştur / kayadır**; içinde yalnızca yapılar (oyulmuş boşluklar) vardır: şaftlar, büyük mağaralarda asılı laboratuvarlar, grid'li test kompleksleri, organik maden.
- Hangi hattın çalışacağını `generatorMode` belirler:

| Mod | Dünya | Nerede anlatılıyor |
|---|---|---|
| `Structures` (varsayılan) | Boşlukta, serbest yükseklikte, çokgen tabanlı odalar | 9 "Yapı hattı" ve 11 |
| `LegacyGrid` | Hücre ızgarası, katlar, rampalar, hacimler | 1-5 ve 10 |

- Hash, havuz, bütçeli akış ve gri görünüm ikisinde de ortaktır. Legacy kodda kalır ve testleri yeşil tutulur. **1-5 ve 10. bölümlerdeki ızgara, kat ve duvar kuralları yalnızca `LegacyGrid` için geçerlidir.**

## 1. Dünya
- Yatayda sonsuz, aşağı doğru **çok katlı** (bkz. 10), sadece 90° duvarlar, **hücre ızgarası** üzerine kurulu.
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
  `duvarVar = hash(worldSeed, hücreX, hücreZ, eksen) < olasılık` (eksen: Kuzey veya Doğu, başlangıç olasılığı **~0.35**). İstisnalar: spawn alanı (bkz. 5), hacimler ve rampalar (bkz. 10).
- Sonuçları:
  - Aynı kenara iki duvar konamaz (her kenarın tek sahibi var). Duvarlar yalnızca köşelerde, boşluk kalmasın diye bilerek kalınlık kadar iç içe geçer.
  - Karar sadece hücrenin kendi koordinatına bağlı; **chunk sınırlarında komşu chunk'a bakmak gerekmez.**

## 3. Veri / görsel ayrımı
- **ChunkData** saf veridir (GameObject yok), `(worldSeed, kat, chunkKoordinatı)`'ndan üretilir.
- Sahne ChunkData'dan kurulur: chunk başına birleşik mesh'ler (bkz. 9). Görünümler (`ChunkView`) havuzdan alınır.
- Chunk uzaklaşınca **sadece görünümü** havuza döner; havuz kapasitesi aşılırsa fazlası yok edilir.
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
- Şimdilik görünüm **düz nötr gridir**: doku, renk ve lamba yok (ayrıntı için bkz. 9).
- Yeraltını ortam ışığı (ambient) aydınlatır. Gerçek ışık sistemi (ör. havuzlanan tavan ışıkları) v1.0 sonrasına bırakıldı.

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
- Oda modülleri ve dokular (hacim altyapısı bunlara hazırlıktır, bkz. 10)

## 8. Bilinen sınırlar
- Gölge mesafesi 50 m'dir (URP asset'leri), sis ise 144 m'de biter. 50 m'den uzaktaki zemin ve duvarlar güneş alır, biraz daha aydınlık görünür. Bilerek böyle bırakıldı.
- Kat 0'da duvarların tavana değdiği yerde ince, açık renkli bir güneş sızıntısı görülebilir. Gölge bias'ını değiştirmek bunu gidermedi.
- Yapı hattında da 50 m gölge sınırı geçerlidir; ayrıca yüksek odaların duvar köşelerinde küçük güneş lekeleri görülebilir. Geometride delik yoktur (40.000 ışınla denendi), ışığı uzak gölge haritası kaçırır.
- Yapı hattında dikey yükleme ±1 chunk'tır (32-64 m). Sis bunu tamamen gizlemez: uzaktaki odalar yukarıda ya da aşağıda birden belirebilir. 32 m'den yüksek odaların tavanı, zeminden bakınca yüklü alanın dışında kalabilir (taranan 2048 zeminli odanın 21'i).
- Hacimlerin üst kat kenarları açık kalabilir: oyuncu balkondan düşebilir ve rampalar kapalıyken **geri çıkamaz**.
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
- Her kat-chunk 3 GameObject ve 2 mesh'tir: duvarlar (Default layer), plakalar (Ground layer) ve rampa collider'ı. Duvar başına obje **yoktur**.
- Duvar mesh'i, bütün duvarların birleşiminin **dış hattıdır**; köşelerde üst üste binen yüz olmadığı için z-fighting de olmaz. Duvar kalınlığı 0.2 m, kenar çizgisinin ortasında.
- Plaka mesh'i üç bölümdür (submesh): zemin, alt katların tavanı (`Ceiling`, hafif ışır), en üst tavan (`CeilingTop`, ışımaz). Ayrı materyal seçildi, çünkü `MaterialPropertyBlock` URP'nin SRP Batcher'ını devre dışı bırakır; submesh ise yeni GameObject gerektirmez.
- Her kat kendi tavanının alt yüzünü kendisi çizer (komşu katta daha küçük alan yüklendiği için).
- **Collider'lar:** duvarlar chunk başına tek `MeshCollider` (`Physics.BakeMesh` ile kendi adımında hazırlanır), plakalar ve hacim tavanları birkaç `BoxCollider`. Ölçüm (58 chunk): 6972 duvar kutusu havuzdan 12-14 ms'de, sıfırdan ~350 ms'de açılıyordu; 58 mesh 7-9 ms'de pişiyor. Işın sonuçları aynı çıktı.
- Dikkat: havuzdan dönen görünümde `sharedMesh` önce null yapılmaz; aynı mesh'i null'dan sonra geri atamak Unity 6.6'da her ikinci seferde boşa gidiyor ve duvarlar geçirgen kalıyor.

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
- Materyaller doygunluğu 0 olan gridir: Wall 0.75, Floor 0.65, Ceiling ve CeilingTop 0.80. Metallic 0, Smoothness 0.
- `Ceiling` (kat ≥ 1) 0.25 gri emission ile hafifçe ışır; `CeilingTop` ışımaz. Kat 0'a uzanan bir hacmin tavanı da `CeilingTop`'tur.
- Sis ve kamera arka plan rengi: 0.5 gri; kamera Clear Flags = Solid Color.
- Ortam ışığı: Trilight, gri (sky 0.78, equator 0.58, ground 0.36).
- Directional Light açıktır: hafif soğuk beyaz (0.92, 0.96, 1), şiddet 0.8, Soft gölge. Plakalar iki yüzlü gölge düşürür; yeraltı böylece yalnızca ortam ışığı alır (sınırı için bkz. 8).
- Oyuncu ışığı (`PlayerLight`) sahnede durur ama **kapalıdır**.
- Hepsini `Tools > ProjectProceduralPlaytime > Apply Neutral Look` menüsü uygular; tekrar çalıştırılabilir.

**Yerleşim formülleri** (cs = hücre boyutu, h = duvar yüksekliği, t = duvar kalınlığı; hücre (x, y), y dünyada Z'dir)

| Parça | Merkez (X, Y, Z) | Boyut (X, Y, Z) |
|---|---|---|
| Kuzey duvarı | ((x+0.5)·cs, h/2, (y+1)·cs) | (cs+t, h, t) |
| Doğu duvarı | ((x+1)·cs, h/2, (y+0.5)·cs) | (t, h, cs+t) |
| Zemin | chunk'ın ortası, üst yüzü y = 0 | chunk boyutu × 0.5 m kalınlık |
| Tavan | üst katın zemin plakası, alt yüzü y = h | chunk boyutu × 0.5 m kalınlık |

- Y değerleri katın zeminine göredir; dünya yüksekliği için katın zemin yüksekliği eklenir (bkz. 10). Kat 0'ın üstünde kat olmadığı için tavan plakası ayrı bir collider'dır.
- Hesap Core'da `double` ile yapılır; `float`'a dönüşüm yalnızca GameObject yerleştirilirken (World) olur.
- Zemin "Ground" layer'ındadır (zıplama/yer kontrolü bunu kullanır); duvar ve tavan Default layer'dadır.

**Chunk akışı**
- Yükleme: Chebyshev mesafesi ≤ yükleme yarıçapı (3). Boşaltma: mesafe > yarıçap + `unloadMargin` (**1**). Aradaki pay (histerezis), sınırda ileri geri yürürken aynı chunk'ın sürekli yıkılıp kurulmasını önler.
- Anahtar `(kat, chunk)`'tır. Oyuncunun katında yarıçap 3, **ikişer** üst ve alt katta yarıçap 1 yüklenir; 3 katlı bir hacmin dibinden de tepesinden de bütün katları böyle görünür. Daha uzak katlar hemen boşaltılır.
- Kurulum 6 adıma bölünür: veri + geometri, duvar mesh'i, plaka mesh'i, kutu collider'ları, duvar fiziği (bake), duvar collider'ı. Bir chunk'ı sökmek tek adımdır.
- Kare başına bütçe **2 ms** (Inspector'da ayarlanır); bütçe dolsa da her karede en az bir adım atılır. Kurma sökmeden önce gelir, yakın chunk uzaktan önce gelir.
- İstisna: başlangıçta oyuncunun chunk'ı ve 8 komşusu (3×3) `Awake`'te **tek seferde** kurulur; oyuncu ilk fizik adımında boşluğa düşmez.
- Kurulurken alan dışında kalan chunk iptal edilir, görünümü havuza döner.
- Havuz, aynı anda yüklü kalabilecek en fazla görünüm sayısı kadarını saklar; fazlası yok edilir.

**Sahne kurulumu**
- Sahne, Editor menüsüyle kurulur: `Tools > ProjectProceduralPlaytime > Setup Streaming Scene` (`ProjectSetupMenu.cs`). Tekrar çalıştırılabilir; var olan obje ve materyalleri ezmez.
- Eski tek parça `Ground` objesi silinmedi, **devre dışı** bırakıldı; zemini artık chunk'lar getirir.
- `ChunkGizmoPreview` sahnede kapalıdır; hata ayıklamak için açılabilir.

**Yapı hattı (`Structures`)**

*Ölçekler ve dünya*
- Mimari 3 ölçektir: **Site** (makro) → **Yapı** (oda, bağlayıcı) → **Detay** (modül). Bugün yalnızca "Yapı" katmanının geometrisi ve geçici bir oda kaynağı vardır.
- Yatayda sonsuz, Y serbesttir: yüzey y = +3.5, aşağısı negatif. Global 3.5 m kat ızgarası bu hatta **yoktur**.
- 90° duvar kuralı yalnızca ileride grid modüllerinde geçerli olacak; odalar serbest açılı ve çokgen olabilir. Yuvarlak oda düzgün N-gendir (N 12-32, varsayılan 24).
- **Chunk 3 boyutludur:** `Chunk3Coord(x, y, z)`, yatay 64 m, dikey 32 m (`ChunkHeightMeters`), floor bölmeyle. Yapıyla kesişmeyen chunk "boş"tur: yüklü sayılır ama hiçbir GameObject ve mesh üretmez.

*Determinizm*
- Yapısal kararlar (tür, sayı, kenar durumu, N, boyutlar) yalnızca `WorldHash`'ten ve 1/16 m'lik tamsayılardan gelir. **Hiçbir karar float trigonometriye bağlı değildir**; N-genin kenar uzunluğu tamsayı sinüs tablosundan okunur.
- Köşeler `double`'dır ve 1/65536 m'lik ızgaraya oturtulur. Böylece chunk düzlemiyle karşılaştırma kesindir. Testler köşeleri toleransla karşılaştırır.
- `IStructureSource.Query(worldSeed, bounds, output)` saf fonksiyondur; sonuç sırası da deterministiktir.

*Oda (`PrismRoom`)*

| Özellik | Değer |
|---|---|
| Ayak izi | Dışbükey çokgen, yukarıdan bakınca saat yönünün tersine |
| Net yükseklik | 2.5-40 m, 0.25 m adımlı |
| Duvar kalınlığı | 0.3 m, iç çizgiden dışa doğru |
| Döşeme / tavan plakası | 0.5 / 0.2 m; ikisi de isteğe bağlı (`HasFloor`, `HasCeiling`) |
| Kenar durumu | Solid, Door, Window, Open |
| Door | 1.8 × 2.4 m, zeminde |
| Window | 2.0 × 1.2 m, denizlik 1.1 m |

- Açıklık kenarın ortasındadır ve köşelerden en az 0.5 m uzaktadır. Kenar buna yetmiyorsa (kapı için 2.8 m, pencere için 3 m) **Solid** olur.
- Her oda iki kapalı kabuktur: iç yüzler ve dış yüzler. Kapı ve pencere ikisini yan yüzlerle birleştirir. Aynı düzlemde iki yüz yoktur.
- Zemin ve tavan yelpaze (fan) üçgenlenir. Dışbükey olmayan ya da delikli döşeme henüz **yoktur** (M4b'nin şaft deliği ayrı iştir).

*Kırpma*
- Her chunk bütün yüzleri kendi yarı açık kutusuna (`[min, max)`) kırpar (Sutherland-Hodgman, 6 düzlem). Chunk düzlemine tam oturan yüz yalnızca **pozitif taraftaki** chunk'a aittir; çift yüz ve çatlak olmaz.

*Mesh, collider ve bütçe*
- Dolu chunk 2 GameObject, 2 mesh ve 2 `MeshCollider`'dır: duvar (Default layer) ve döşeme/tavan ("Ground" layer). Görüntü ve çarpışma aynı mesh'i kullanır. Kutu collider'lar yalnızca Legacy'dedir.
- Collider `Physics.BakeMesh` ile **arka plan iş parçacığında** (`BakeMeshJob`) hazırlanır; ana iş parçacığına yalnızca ucuz atama kalır ve bake hiçbir kareyi bekletmez. Serbest açılı duvarları tarif etmek için kutu yetmezdi.
- Fazlar: (1) sorgu + geometri, (2) mesh yükleme, (3) bake, (4) collider'ı açma. Ana iş parçacığındaki fazlar toplam **2 ms/kare** ile sınırlıdır. Başlangıçta ve ışınlanmada oyuncunun çevresindeki 3×3×3 chunk tek seferde kurulur.
- Yatay yarıçap 3, dikey yarıçap **1** (`verticalRadius`), `unloadMargin` 1 (iki eksende de).
- Görünümler havuzdan gelir. LRU önbellek bu hatta **kullanılmaz**: oda sorgusu o kadar ucuz ki saklamaya değecek veri yok (147 chunk'ın bütün ana iş parçacığı işi ~1.2 ms).
- Duvarlar da gölge düşürür (odaların çevresi boş olduğu için güneş yandan da gelir).

*Düşme güvenliği (geçici)*
- Oyuncu y < -400 m'ye (`WorldSettings.FallResetY`) düşerse spawn odasına döner. Bu bir yer tutucudur.

*Sahne*
- `WorldMode` objesindeki `WorldModeSelector`, Play'de iki kök objeden birini açar: `StructureWorld` ya da `WorldStreamer` (Legacy). İkisi de sahnede **kapalı** kaydedilir. Seçicinin başlangıç değeri `WorldSettings.GeneratorMode`'dan gelir, Inspector'dan değiştirilir.

**Kamera**
- Birinci şahıs; kamera oyuncu kapsülünün child'ı, göz yüksekliği ~1.6 m (duvar 3 m).

## 10. Katlar ve hacimler

**Katlar**
- Kat 0 ilk yeraltı katıdır; numara aşağı doğru büyür. Kat aralığı 3.5 m (3 m duvar + 0.5 m plaka). Zemin üst yüzü `y = -kat × 3.5`.
- Her katın kendi seed'i vardır (`WorldHash.LevelSeed`); kat 0'ınki `worldSeed`'in kendisidir.

**Rampalar (yer tutucu, kapalı)**
- `WorldSettings.EnableRamps` varsayılan olarak **false**'tur. Kod ve testler korunur; testler rampaları açarak çalışır.
- Açıldığında: rampanın şeridi, girişi ya da inişi bir hacme değiyorsa **hacim kazanır**, o chunk'ın rampası iptal edilir.

**Hacim nedir?**
- Duvarsız, kendi tavan yüksekliği olan bir oda boşluğu (`VolumeSpec`): zemin katı, kat sayısı (1..3), ayak izi (hücre dikdörtgeni) ve iç yükseklik.
- Zemininden **yukarı** uzar: `zeminKatı - katSayısı + 1 .. zeminKatı` arasını kaplar. Üst sınır kat 0'dır, bu yüzden kat 0'daki hacimler hep tek katlıdır. (İleride yüzey katı gelirse bu kural gevşetilebilir.)
- İç yükseklik 0.5 m adımlıdır, en çok `katSayısı × 3.5 - 0.5`. En az: tek katlıda 2.5 m, çok katlıda `(katSayısı - 1) × 3.5` (daha alçağı en üst katı boşuna kaplardı).
- Tavan plakasının üst yüzü: `y = zeminY + içYükseklik + 0.5`. Yükseklik en büyükse bu, üstteki katın zeminiyle aynı hizadadır.

**Yerleştirme (yer tutucu: `VolumePlacement`)**
- Her (kat, chunk) için 2 yer vardır; her biri 0.5 olasılıkla doludur. Boyut 2-5 hücre. Her seçim ayrı bir `HashChannel` kullanır.
- Ayak izi chunk'ın kenar hücrelerine taşmaz (1 hücre pay). Komşu chunk'ların hacimleri bu yüzden hiç değmez ve chunk sınırında komşuya bakmak gerekmez.
- Spawn bloğuna (3×3, kat 0) ve çevresindeki 1 hücreye hacim konmaz; aşağıdan kat 0'a uzananlar da buna dahildir.
- **Çakışma:** kat aralıkları kesişen iki öneri arasında en az 1 hücre boşluk yoksa önceliği düşük olan elenir. Öncelik: çok katlı olan, sonra zemini üstte olan, sonra yer sırası. Elenmiş bir rakip de sayılır; böylece karar zincirleme sorgu istemez (bedeli: bazen gereğinden fazla eleme).

**Sahiplik ve duvar kuralı**

| Kenar | Kural |
|---|---|
| Hacmin içi (iki yanı da aynı hacim), kapladığı her katta | Açık |
| Sınır kenarı, zemin katında | Normal rastgele duvar (hacme buradan girilir) |
| Sınır kenarı, kaplanan üst katlarda | Normal rastgele duvar; açık kalan kenar **balkondur** |
| Sınır kenarı, en üst katta açıklık 2.5 m'den alçaksa | **Dolu duvar** (geçilemeyecek yarık oluşmasın) |

- Kaplanan üst katlarda o hücrelerin zemin plakası yoktur; plaka sınırdan 0.1 m (yarım duvar) içeride biter.
- Hacmin tavanı zemin katının chunk'ına aittir ve onunla birlikte yüklenir. Alçak tavanın üstünde kalan boşluk kapalıdır, görünmez.
- `VolumeRules` saf fonksiyondur: üst kat chunk'ı, aşağıdan uzanan hacmi alttaki chunk yüklü olmadan kendisi hesaplar (`CollectVolumes`, `TryGetVolumeAt`).

**Kapsam sınırı**
- Modül, doku, lamba, merdiven yoktur. Modüller geldiğinde yalnızca `VolumePlacement` değişmelidir; eleme, sorgu ve geometri aynı kalır. Tek uygulaması olan bir arayüz (`IVolumeProvider`) şimdilik eklenmedi, bu ayrım yeterlidir.

## 11. Geçici oda kaynağı ve açık maddeler (yapı hattı)

**`PlaceholderStructureSource` (GEÇİCİ, M4b'de site sistemiyle değişecek)**
- Dünya 128 m'lik makro hücrelere bölünür. Hücreler orijine ortalıdır: (0, 0) hücresi -64..+64 m arasıdır ve içinde **yalnızca spawn odası** vardır.
- Diğer hücrelerde hash ile 0-3 oda bulunur. Her oda ayrı bir 64 m'lik çeyreğe konur ve çeyrek kenarından en az 1 m içeride kalır. Bu yüzden iki oda arasında en az 2 m boşluk kesindir ve chunk yalnızca değdiği makro hücrelere bakar. En büyük yapı 62 m'dir (`MaxStructureExtentMeters`).
- Türler: dikdörtgen (%40), sekizgen (%20), yuvarlak (%20), boru/kule (%20; 20-40 m, zeminsiz ya da tavansız olabilir). Açı 0-359 tam derece, zemin -200..+3.5 m.
- Kenarlar: %70 Solid, %14 Door, %11 Window, %5 Open. Sığmayan kapı ve pencere Solid'e döner.
- **Spawn odası:** orijinde, yarıçap 10 m, yükseklik 4 m, zemin y = 0, 3 kapı. **16 kenarlıdır**, çünkü 24 kenarda bir kenar 2.6 m olur ve kapıya (2.8 m) yetmez.
- Chunk'ların yaklaşık %6'sı doludur (seed 12345, 41×41 yatay × 9 dikey chunk).

**Açık maddeler**
- **Erişilebilirlik garantisi yok:** odalar birbirine bağlı değildir; kapı boşluğa açılır ve F5 ile ışınlanılır. Garanti M5'te ağaç biçimli bağlantı grafıyla gelecek.
- Site sistemi ve şaft deliği (M4b), merdiven/köprü (M5), grid modülleri ve maden (M6-7), yüzey binası sonraki aşamalardadır.
- `verticalRadius` 2 olmalı mı? Yüksek odaların tavanı için gerekebilir (bkz. 8); M4b'nin yapılarıyla yeniden ölçülecek.
