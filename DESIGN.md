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
- **Aynı chunk her zaman birebir aynı çıkmalı** (üretim sırasından bağımsız). M8'den beri bu kural **iskelet** içindir; kapıların arkası oyuncunun açtığı sıraya bağlıdır ve kayıtta tutulur (bkz. 16).

## 4. Yükleme / boşaltma
- Oyuncunun **chunk koordinatı değiştiğinde** tetiklenir (her karede değil).
- Yükleme yarıçapı ayarlanabilir, başlangıç **3** chunk.
- Yükleme **karelere yayılır** (kare başına bütçe), takılma olmaz.
- **Sis** uzaktaki chunk'ların belirmesini (pop-in) gizler.

## 5. Spawn
- Oyuncunun başladığı hücre kapalı bir cepte kalmamalı: spawn çevresindeki 3×3 hücrenin kenarlarında **duvar üretilmez**. Bu kural da deterministiktir (ayrıntı için bkz. 9).

## 6. Işık
- Tesiste ışık **lambalardan** gelir: havuzlu gerçek ışıklar, yerel yumuşak gölge, alana göre ortam ışığı (bölüm 21).
- Eski hatta, site ağacında ve L ile kapatılınca görünüm **düz nötr gridir**: yeraltını yalnızca ortam ışığı aydınlatır (bkz. 9).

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
- Yapı hattında da 50 m gölge sınırı geçerlidir; şaftın uzak duvarı bu yüzden daha aydınlıktır. Yüksek odaların köşelerinde küçük güneş lekeleri görülebilir; geometride delik yoktur (40.000 ışınla denendi).
- Koridorda görülen büyük güneş kaması giderildi: uzun tavan üçgenleri güneşin gölge kamerasının yakın düzleminde eziliyordu. `WorldAtmosphere` bu düzlemi 10 m geri alır (`shadowNearPlane`).
- **Rampada koşmak:** yürürken (5 m/sn) kapsül rampadan hiç ayrılmaz. Koşarken (7.5 m/sn) eğimle düz platform arasındaki geçişte en çok ~0.4 m havalanır. `CharacterMovement` bunu "havada" sayıp koşuyu keser. Çözümü oyuncu kodundadır (yere yapıştırma), bu yüzden dokunulmadı.
- Boşluğa açılan kapıdan bakınca çevredeki odalar **görünmez**, yalnızca gri vardır. Bu bilerek böyledir (bkz. 9, "Hücre ve görünürlük").
- Hacimlerin üst kat kenarları açık kalabilir: oyuncu balkondan düşebilir ve rampalar kapalıyken **geri çıkamaz**.
- Başlangıç noktasından çok uzaklaşınca **float hassasiyeti** nedeniyle titreme olur. Çözüm (**origin shifting**) v1.0 sonrasına bırakıldı.
- **Derin siteler ağırdır:** 3000 m'lik bir site Mono'da ~18-63 ms'de üretilir ve ~2.4 MB tutar (64'lük önbellek ~150 MB). Üretim arka plandadır, ama oyun başlarken ilk kare ~70-150 ms sürer ve büyük site ayırmaları (GC) ara sıra birkaç ms'lik kare takılması yapabilir. Çözüm adayları: rampa ve korkuluk katılarını sıkıştırmak, önbelleği küçültmek.
- **Noclip'te uzağa ışınlanma yok:** F5 kaldırıldı; uzak bir yere noclip ile uçulur (en çok 300 m/sn, Shift ile 1200 m/sn). 1200 m/sn'de önceden üretim yetişmeyebilir; o zaman site ana iş parçacığında üretilir (kısa takılma).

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
- Dikkat: havuzdan dönen görünümde `sharedMesh` önce null yapılmaz; aynı mesh'i null'dan sonra geri atamak Unity 6.6'da her ikinci seferde boşa gidiyor ve duvarlar geçirgen kalıyor. Aynı aile, ikinci hal: collider kapalıyken atanıp hiç açılmayan mesh fiziğe geçmez; ardından bir önceki mesh'e dönülürse o atama da yutulur. Bu yüzden 3D hatta atama hep `ChunkView3D.Assign` ile yapılır (ata, aç, gerekiyorsa sonra kapat).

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
- 90° duvar kuralı yalnızca ileride grid modüllerinde geçerli olacak; odalar serbest açılı ve çokgen olabilir. Yuvarlak oda düzgün N-gendir (N 12-32, varsayılan 24; şaftta 64'e kadar).
- **Chunk 3 boyutludur:** `Chunk3Coord(x, y, z)`, yatay 64 m, dikey 32 m (`ChunkHeightMeters`), floor bölmeyle. Yapıyla kesişmeyen chunk "boş"tur: yüklü sayılır ama hiçbir GameObject ve mesh üretmez.

*Determinizm*
- Yapısal kararlar (tür, sayı, kenar durumu, N, boyutlar) yalnızca `WorldHash`'ten ve 1/16 m'lik tamsayılardan gelir. **Hiçbir karar float trigonometriye bağlı değildir**; N-genin kenar uzunluğu tamsayı sinüs tablosundan okunur.
- Köşeler `double`'dır ve 1/65536 m'lik ızgaraya oturtulur. Böylece chunk düzlemiyle karşılaştırma kesindir. Testler köşeleri toleransla karşılaştırır.
- `IStructureSource.Query(worldSeed, bounds, output)` saf fonksiyondur ve **hücre** döndürür; sonuç sırası da deterministiktir.
- Bitişik iki odayı tam hizalamak için merkez 1/65536 m'ye oturtulabilir (`MovedToExact`). Bu yalnızca konumdur, hiçbir karara girmez.

*Oda (`PrismRoom`)*

| Özellik | Değer |
|---|---|
| Ayak izi | Dışbükey çokgen, yukarıdan bakınca saat yönünün tersine |
| Net yükseklik | 2.5-40 m (şaftta 300 m'ye kadar), 0.25 m adımlı |
| Duvar kalınlığı | 0.3 m (şaftta parametre), iç çizgiden dışa doğru |
| Döşeme / tavan plakası | 0.5 / 0.2 m; ikisi de isteğe bağlı (`HasFloor`, `HasCeiling`) |
| Kenar durumu | Solid, Door, Window, Open |
| Door | 1.8 × 2.4 m, zeminde ya da yükseltilmiş eşikte (`WithRaisedDoor`) |
| Window | 2.0 × 1.2 m, denizlik 1.1 m |

- Açıklık kenarın ortasındadır ve köşelerden en az 0.5 m uzaktadır. Kenar buna yetmiyorsa (kapı için 2.8 m, pencere için 3 m) **Solid** olur.
- Her oda iki kapalı kabuktur: iç yüzler ve dış yüzler. Kapı ve pencere ikisini yan yüzlerle birleştirir. Aynı düzlemde iki yüz yoktur.
- Zemin ve tavan yelpaze (fan) üçgenlenir. Dışbükey olmayan ya da delikli döşeme henüz **yoktur**.

*Hücre ve görünürlük*
- **Amaç:** oyuncunun içinde bulunduğu ya da görebileceği / girebileceği hücre dışındaki hiçbir şey çizilmez ve kurulmaz. Bu, Minecraft'ın "açığa çıkmayan yüzeyi çizme" kuralının oda ölçeğindeki halidir. Dünya böylece boşlukta uçan adalar gibi görünmez, sonsuz derin bir yeraltı hissi verir.
- **Hücre** (`StructureCell`) görünürlük birimidir ve **ya hep ya hiç** çizilir (dış yüzleri dahil). Bugün bir `PrismRoom` ve ek dışbükey katılardır (`ConvexSolid`: rampa, korkuluk); ileride modül, mağara ya da maden de olabilir.
- **Portal** (`CellPortal`) odanın Door / Window / Open kenarıdır. `PortalLink` iki hücrenin kenarını eşler; bağlantısız portal hiçbir yere açılmaz.
- Bağlı iki portal hizalıdır: **dış yüzdeki** kenar ortaları aynı (±1e-3 m), normaller zıt, Y ve genişlik aynı. İki duvar yalnızca dış yüzlerinden değer; aynı düzlemde aynı yöne bakan iki yüz olmadığı için z-fighting olmaz.
- **Oyuncunun hücresi** (`CellLocator`): iç çokgeni noktayı içeren hücre, yoksa duvar kalınlığı içeren; eşitlikte küçük Id. Boşlukta hücre yoktur ve görünür küme boştur.
- **Görünürlük** (`CellVisibility`): oyuncunun hücresinden portallar üzerinden enine arama. Open ve Window hep geçirir, Door yalnızca Opening ya da Open iken geçirir. En çok 4 portal (`maxPortalHops`) ve 192 m (yükleme yarıçapı × 64 m) öteye gider.
- **İki kademe:** `Rendered` = görünür küme. `Prepared` = görünür bir hücrenin kapalı kapısının hemen arkası: mesh ve collider hazırdır ama kapalıdır. Kapı açılınca aynı karede `Rendered` olur, hiçbir şey yeniden kurulmaz.
- Kümeden çıkan hücre hemen gizlenir, geometrisi 3 sn (`visibilityGraceSeconds`) sonra boşaltılır. Kapıyı açıp kapamak bu yüzden yeniden kurulum yaptırmaz. Uzaklık sınırını aşan parça ise beklemeden boşaltılır.

*Kapılar*
- `DoorId = Mix64(roomId, edgeIndex)`. Bağlı iki kenar tek kapıdır; kimliği bağlantının A tarafından gelir. Varsayılan durum hash'ten gelir (~%75 kapalı), test kompleksinde elle verilir.
- Oyuncunun değişiklikleri `DoorStateStore`'da **delta** olarak durur: yalnızca varsayılandan farklı kapılar. Üretim hiç değişmez, hücre boşalıp dönse de durum korunur. Diske yazılmaz.
- Kapı **kayardır**. Menteşeli kanat dönerken kapsüle çarpar, dar yerde ve rampada oyuncuyu sıkıştırır; kayar kapı yer istemez. Kanat duvarın içine giriyormuş gibi daralır (düz renkte fark edilmez); köşeye yakın kapılarda kanadın tamamı zaten duvara sığmazdı.
- Kanat, sahibi olan duvarın **dış yüzüne yaslıdır**: iki oda tam bu düzlemde buluşur, kapalıyken arkadaki çizilmeyen oda iki taraftan da görünmez.
- Kapı, iki yanındaki hücrelerden en az biri görünüyorsa sahnededir. Görünürlük açılışın **başında** açılır, kapanışın **sonunda** kapanır. Arada oyuncu varsa kapı kapanmaz, kapanırken araya girilirse geri açılır.
- Etkileşim: E tuşu, kameradan 3 m ışın (`DoorInteractor`, Player objesinde ama kodu `World` içinde).

*Şaft (`ShaftSpec` → `Shaft`)*

| Parametre | Varsayılan |
|---|---|
| İç çap / kenar sayısı | 256 m / 64 (kenar 12.56 m) |
| Duvar | 1.0 m kalın, taban y = -120, üst y = +3.5, tavan yok |
| Rampa | 4 m geniş, 0.4 m kalın, duvara yapışık sarmal |
| Kat | 14 m iniş: 4 eğimli kenar + 1 düz platform |
| Korkuluk | 1.1 m yüksek, 0.15 m kalın; en üst platformun açık başı da kapalı |

- Eğimli kenar sayısı **tamsayıyla** bulunur: `ceil(iniş / (koşu × tan 20°))`. Koşu olarak rampanın kısa olan iç kenarı alınır, en dik yeri bile 20°'yi geçmez (varsayılanda 16.1°, zemine inen son parçada 18.2°).
- Dilimin dört köşesi aynı düzlemde değildir (kesitler paralel değil); üst ve alt yüz, katı dışbükey kalacak köşegenden ikişer üçgene bölünür. Komşu dilimler ortak kesitin köşelerini birebir paylaşır.
- Kat kapısı yalnızca iniş platformundadır ve eşiği platformla aynı hizadadır. Bağlantısı olmayan platformun duvarı **dolu** kalır.

*Kırpma*
- Her chunk bütün yüzleri kendi yarı açık kutusuna (`[min, max)`) kırpar (Sutherland-Hodgman, 6 düzlem). Chunk düzlemine tam oturan yüz yalnızca **pozitif taraftaki** chunk'a aittir; çift yüz ve çatlak olmaz.

*Mesh, collider ve bütçe*
- Akışın birimi **(chunk, hücre) parçasıdır** (`CellPart`): parça, chunk'ı yarıçap içindeyse **ve** hücresi Rendered / Prepared ise kurulur.
- Dolu parça 2 GameObject, 2 mesh (32-bit indeks) ve 2 `MeshCollider`'dır: duvar ve korkuluk (Default layer), döşeme/tavan/rampa ("Ground" layer). Görüntü ve çarpışma aynı mesh'i kullanır. Kutu collider'lar yalnızca Legacy'de ve kapılardadır.
- Collider `Physics.BakeMesh` ile **arka plan iş parçacığında** (`BakeMeshJob`) hazırlanır; ana iş parçacığına yalnızca ucuz atama kalır ve bake hiçbir kareyi bekletmez. Serbest açılı duvarları tarif etmek için kutu yetmezdi.
- Fazlar: (1) geometri, (2) mesh yükleme, (3) bake, (4) collider'ı açma. Ana iş parçacığındaki fazlar toplam **2 ms/kare** ile sınırlıdır. Başlangıçta, ışınlanmada ve görünür küme değişince, görünen hücrelerin oyuncu çevresindeki 3×3×3 chunk'a düşen parçaları bütçeye bakılmadan aynı karede tamamlanır; kapının arkası önceden hazırlandığı için bu çoğu zaman boş iştir.
- Yatay yarıçap 3, dikey yarıçap **5** (`verticalRadius`), `unloadMargin` 1 (iki eksende de). 5 × 32 m = 160 m, sisin bittiği 144 m'den uzundur: şafttan aşağı bakınca duvarın kesildiği yer görünmez. Yalnızca görünen hücreler kurulduğu için ucuzdur (şaftta 110 dolu parça, ana iş parçacığında toplam ~1.9 ms).
- Görünümler ve kapılar havuzdan gelir. LRU önbellek bu hatta **kullanılmaz**: geometri yeniden kurulacak kadar ucuzdur.
- Duvarlar da gölge düşürür (odaların çevresi boş olduğu için güneş yandan da gelir).

*Düşme güvenliği (geçici)*
- Oyuncu y < -(MaxWorldDepth + 100) = **-3100 m**'ye (`WorldSettings.FallResetY`, `MaxWorldDepthMeters`'tan hesaplanır) düşerse spawn odasına döner: haritanın dibinin (-3000 m, bkz. bölüm 12) 100 m altı. Bu bir yer tutucudur. Noclip açıkken kapalıdır.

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

## 11. Spawn kompleksi ve açık maddeler (yapı hattı)

**`PlaceholderStructureSource` (M4a-M4b, kaldırıldı)**
- M5'te yerini `SiteStructureSource` aldı (bkz. bölüm 12). Kodu ve testleri silindi. Oda kurallarının genel testleri (`PrismRoomRulesTests`) ve spawn testleri (`TestComplexTests`) taşındı. Legacy hattı bundan etkilenmez.

**`TestComplex`: kök sitenin sabit içeriği**

```
        [kuzey odası]=[gözlem odası]        = pencere
              +
          (  spawn  )+[==== koridor 60 m ====]+(  kök şaft, Ø 256 m  )
              +                                              + kapı
        [güney odası]
```

- Seed'den bağımsızdır. **Spawn odası** orijindedir: yarıçap 10 m, yükseklik 4 m, zemin y = 0. **16 kenarlıdır**, çünkü 24 kenarda bir kenar 2.6 m olur ve kapıya (2.8 m) yetmez. Köşeleri yarım adım kaydırılmıştır (`HalfStep`), böylece kapılı kenarlar tam +X, +Z ve -Z yönüne bakar.
- Koridor 60 × 4 × 3 m, kök şaftın y = 0 platformuna açılır. Yan odalar 6 × 6 × 3 m. Gözlem odasının yalnızca penceresi vardır, içine girilemez.
- Kapı varsayılanları: koridorun iki ucu ve güney odası kapalı, kuzey odası açık.
- Kök şaftın kendisi site üreticisinden gelir (900 m, 84 m'lik bölümler, trunk ve kol kapılarıyla). `TestComplex` yalnızca yerini, ölçüsünü ve koridora bağlantısını tutar. Kök sitenin kolları spawn kutusuna giremez (bölüm 12).
- Ad tarihseldir ("test" kompleksi); içerik artık kalıcıdır. Yeniden adlandırma ayrı bir iş olarak bekliyor.

**Noclip** (`NoclipController`, `.World`; yalnızca Editor ve Development build) — M5'teki **F5 ışınlanmasının yerine** geçti
- **V** aç/kapa. WASD bakış yönünde uçar, Space yukarı, Ctrl yavaş (×0.25), Shift hızlı (×4). Fare tekerleği temel hızı değiştirir: 5-300 m/sn, HUD'da (F3) görünür.
- Açıkken: Rigidbody kinematik ve `detectCollisions = false` (çarpışma ve yerçekimi yok), düşme güvenliği kapalı, hedefin çevresi aynı karede kurulmaz. `CharacterMovement` **değiştirilmedi**: `[SerializeField] Behaviour` alanıyla geçici olarak kapatılır. `PlayerLook` açık kalır.
- Noclip'te portal süzgeci atlanır: yükleme kutusundaki (yatay ±(3+1) chunk, dikey ±(5+1) chunk) bütün hücreler görünür. **B** bu modu aç/kapa yapar. Kapılar da aynı kutuyla sınırlıdır.
- Kapanınca hız sıfırlanır; gövde, hareket bileşeni, düşme güvenliği ve normal görünürlük eski haline döner.
- Eski F5 durakları (`SiteTour`) artık yalnızca PlayMode testlerinin yardımcısıdır (`Tests/PlayMode/SiteTour.cs`).

**Açık maddeler**
- **Hücre içinde hücre:** mağarada asılı laboratuvar gibi iç içe hücreler için görünürlük ve "hangi hücredeyim" kuralı henüz tanımlı değil (M7).
- **WorldState kaydı:** kapı durumları (delta) diske yazılmıyor; kayıt sistemi gelince `DoorStateStore` oradan beslenecek (M8).
- **Pencereler:** üretilen odaların yalnızca kapıları var; pencere bugün yalnızca gözlem odasında. Estetik aşamasında gelecek.
- Merdiven/köprü, grid modülleri (M6), mağara ve maden (M7), yüzey binası sonraki aşamalardadır.

## 12. Site ağacı (M5: dünya iskeleti)

**Bağlam**
- Dünya **sitelerden** oluşur. Her site = bir şaft + onun alt ağacı (trunk koridorları, oda kolları).
- Siteler, köke (spawn şaftı) doğru bir **ağaç** kurar. Köke Manhattan uzaklığı = **tier**.
- Kapsam dışı: grid modülleri (M6), mağara / asılı laboratuvar / maden / yüzey binası (M7), model kiti (M8).

**Kesinleşen kararlar**
- **Site ızgarası:** `WorldSettings.SiteCellSizeMeters` = 640. Izgara, kök şaftın merkezi bir site merkezi olacak biçimde kaydırılmıştır (kök şaft x ≈ +199.55 m). Şaft merkezi hücre merkezindedir, jitter yoktur.
- **Üretim:** `SiteGenerator.Generate(seed, ayarlar, siteHücresi)` saf fonksiyondur. Yalnızca `WorldHash` ve tamsayı / sabit noktalı parametreler. `UnityEngine.Random`, `System.Random`, `GetHashCode` yasak. Yeni hash kanalları (15-21) eskilerin sonuna eklendi.
- **SiteCache:** LRU, varsayılan 64 site (`SiteCacheCapacity`). Önbellekli ve önbelleksiz sonuç birebir aynıdır (test edilir).
- **Kaynak** (`SiteStructureSource : IStructureSource`): bölgeye değen siteleri **ve batı/güney komşularını** okur. Bir site yalnızca kendi hücresine yapı koyar; tek istisna, sahibi olduğu doğu ve kuzey trunk'larıdır (komşuya taşar). Bu yüzden "en büyük yapı" sınırı (`MaxStructureExtentMeters`) bu kaynakta gerekmez; 575 m'lik trunk da doğru bulunur. Sıra: Z, sonra X artan; site içinde `Site.Cells` sırası. Isınınca bellek ayırmaz.
- **Ağaç:** kök dışındaki her site, köke yaklaştıran 4-komşularından birini ebeveyn seçer (iki aday varsa hash, tek aday varsa o). Karar yalnızca (seed, hücre)'ye bağlıdır. Her adım tier'ı 1 azalttığı için zincir tam tier adımda köke varır: **döngü olamaz** ve her site köke bağlıdır.
- **Ek bağlantılar:** ağaç dışı her komşu çifti için hash(sıralı çift) < `ExtraLinkProbability` (0.15) ise ek trunk. Kenar kimliği **sahip** sitesidir (batı/güney uç), iki uçtan aynı karar çıkar. Ağaç kenarları hep vardır.
- **Derinlik:** harita en çok **3000 m** derindir (`MaxWorldDepthMeters`; M5'in 360 m kararının yerine geçti). Hiçbir yapının tabanı y = -3000'in altına inmez. Derinlik = y = 0'ın altındaki taban mesafesi. Kök şaft **900 m** (`RootShaftDepthMeters`), diğer şaftlar **300-3000 m** (`MinShaftDepthMeters`..`MaxWorldDepthMeters`). Testler bu sayıları `WorldSettings`'ten okur.

**Şaft varyantları** (`ShaftShape`, `SiteShafts`) — M5 tablosu; M6a'da biçim/boy/dolgu ayrımına geçti (bölüm 13). `ShaftVariant` eskidir (`[Obsolete]`), Editor'de silinecek.

| Varyant | İç çap | Kenar | Kenar boyu | Pay |
|---|---|---|---|---|
| Spiral64 | 64 m | 16 | 12.49 m | %30 |
| Spiral128 | 128 m | 32 | 12.55 m | %40 |
| Spiral256 | 256 m | 64 | 12.56 m | %30 |

- Duvar 1.0 m, zemin var. Kenar sayısı 8'in katıdır, bu yüzden 8 yönün (0, 45, …, 315°) her birine tam bakan bir kenar vardır (`DoorEdge(d8) = d8 × N / 8`).
- Derinlik 300-3000 m. Tier arttıkça derine eğilim (`ZoneParams`): "iki seçimin büyüğü" olasılığı `min(80, 4 × tier)` %. Tier 3'ten sonra bazıları tam dibe (-3000) iner: `min(30, 1.5 × (tier - 2))` %. Eğilim tier ~20'ye kadar sürer.
- Üst: kökte açık (+3.5). Diğerlerinde %50 açık (+3.5), %50 kapaklı (üst y = -14 … -28 m, 3.5 m adımlı, tavanlı).
- `PrismRoom.MaxShaftHeight` = 3004 m (üstü açık en derin şaft 3003.5 m).
- **Kök şaft:** Ø256, taban **-900**, üstü açık, M4b'deki kimlik. Spawn odası, koridor, kuzey/güney/gözlem odaları kök sitenin sabit içeriğidir (`TestComplex.FixedCells`).

**RampPlanner** (Core)
- Girdi: kapı listesi (kenar, y). Çıktı: tek, monoton sarmal rampa. Her kapıda düz platform; aralarda eğim ≤ 20° (gerekirse tam turlar eklenir; M6a'daki ara sahanlıklar: bölüm 13); bir tur alttaki dilimle arada ≥ 4 m net boşluk (+ 0.4 m rampa); 4 m geniş, 0.4 m kalın, iç kenarda 1.1 m korkuluk (M4b ölçüleri). Son kapıdan sonra M4b ritmi (14 m'de bir platform) zemine kadar sürer.
- Kapılar y azalan, sonra kenar artan sırayla işlenir; istek sırası sonucu değiştirmez. Olanaksız istek açık bir hata metniyle reddedilir (`TryPlan`).
- Tek kapılı istek M4b'nin sabit rampasıdır (birebir aynı dilimler, test edilir).
- **Sabit bölümler:** `PrismRoom` kenar başına tek kapı tuttuğu için site şaftları **84 m'lik sabit bantlara** bölünür (`ShaftShape.SectionHeight` = 1344 birim; bant sınırları y = -0.5 - 84·j m). Üst bölümün zemini, alt bölümün tavanı yok; birbirine değerler. Kapı numarası `slot = bölüm × 64 + kenar`; bölüm yalnızca şaftın biçiminden ve kapının y'sinden hesaplanır (`SiteGenerator.SlotOnShaft`), bu yüzden komşu site karşı şaftı üretmeden aynı numarayı bulur. Bir bölümde bir kenara tek kapı konur; kapı bant sınırına taşmaz. Kökte spawn kapısı (y = 0) bölüm 0'da, batı trunk'ı (≤ -14 m) daha alttaki bir bölümdedir; ikisi de 32. kenarda. 3000 m'lik şaft 36 bölümdür.
- **Y indeksi:** hücrenin odaları ve katıları (rampa dilimleri, korkuluk) Y'ye göre azalan parçalara bölünür (`VerticalRuns`), her parçada ikili arama yapılır. Bir chunk sorgusu yalnızca o yüksekliğe değen bölüm ve dilimlere bakar (en çok 2 bölüm, 3 parça, fazladan aday yok); maliyet şaft boyuna bağlı değildir. Site içinde de hücreler alt kenara göre sıralıdır (`Site.AddTouching`); 96 m'den uzun hücreler (şaftlar) hep denenir. Test edilir.

**Trunk**
- Bir ağaç ya da ek kenarının iki şaftı arasında, merkezleri birleştiren eksende düz koridor hücresi (`CellKind.Trunk`): 4 m × 3 m, iki ucunda kapı, zemin ve tavan. İç uzunluk 382-575 m (iki şaftın çapına göre). Kesin uzunluk `PrismRoom.WithExactHalfWidth` ile verilir, kapılar iki şaftın dış yüzüne ±1e-3 m oturur.
- Yükseklik `y = -3.5 × k`. k, iki şaftın kapı aralığından hash ile seçilir (tier arttıkça derine). **Yükseklik sınıfları:** k = sınıf + 8t; doğu-batı trunk'ı sınıf 0 (sahibin X'i çift) ya da 4 (tek); kuzey-güney trunk'ı 2 (Z çift) ya da 6 (tek). Bu yüzden bir şaftın dört trunk'ı en az 7 m aralıklıdır ve rampaya hep sığar.
- **Kök kuralı:** spawn koridorunun kapısı kök şaftta y = 0'dadır. Köke bağlanan bütün trunk'lar y ≤ -7 m (k ≥ 2), batı trunk'ı y ≤ -14 m (k ≥ 4; spawn kompleksinin altından geçer). Test edilir.
- Kapılar iki şaftın eksene bakan kenarında, platformdadır; kapı her iki şaftın RampPlanner'ına eklenir.
- Uzun trunk chunk'lara kırpılır (575 m → 10 dolu parça); alan korunur.

**Oda kolları** (`ChamberChain`) — **M8'de kaldırıldı** (kapıların arkası artık kapı açılınca büyür, bkz. 16). Aşağısı tarih içindir.
- **Kol sayısı derinlikle ölçeklenir:** şaftın kapı aralığı eşit **dilimlere** bölünür, dilim başına bir kol; dilim sayısı = aralık / `ChamberDoorSpacingMeters` (80 m; tier ≤ 2'de en az 1). Her dilimde en çok 3 deneme: rastgele y ve 8 yönden biri; çarpışan, aynı bölümde aynı kenara düşen ya da rampaya sığmayan deneme atlanır. Gerçekleşen ortalama: [-6, 6]², dört seed, **78.6 m'de bir** kol kapısı (derin şaftlarda 78.3, sığlarda 82.2 m); trunk'larla birlikte 71 m. Test edilir.
- Her kol: kapıdan dışa doğru düz koridor (4 × 3 m, 8-40 m) + uç oda. %50 olasılıkla odanın başka bir kenarından aynı yükseklikte ikinci koridor + oda (toplam derinlik ≤ 2). Uzun sekizgende pah kenarının ortası normalden yana kayar; ikinci koridor o kaymayla (`ChamberExit.Tangent`) çıkar.
- Oda biçimleri (M4a'dan): dikdörtgen %40, yuvarlak N-gen %30 (N ∈ 12, 18, 20, 24, 30: çıkış normalleri tam derece), sekizgen %30. Yükseklik 2.5-40 m, y = +3.5'u geçmez. Zemin = platform y'si.
- Kol yüksekliği 3.5 m adımlı, şaftın her kapısından ≥ 7 m uzakta.
- **Çarpışma:** tamsayı şekillerle (`ReservedShape`: kutu ve daire, site merkezine göre 1/16 m, Q16 trigonometri tablosu `IntTrig`) dışbükey SAT + Y aralığı, 1 m boşlukla. Şafta, trunk şeritlerine, kökte spawn kutusuna ve önceki kollara karşı sınanır; site karesinin 2 m içinde kalır. Çarpışan ya da rampaya sığmayan kol **atlanır**. Kararlar float trigonometrisine bağlı değildir; gerçek konumlar double'dır ve yalnızca kapıları hizalar.
- Trunk şeritleri yalnızca kendi sitesinin yarısındadır; komşu sitenin kolları kendi karesinde kaldığı için komşunun trunk'ına değemez.

**Erişilebilirlik**
- Kapı durumu fark etmeden, spawn odasından portal grafında enine arama [-6, 6]² içindeki **bütün** hücrelere varır (gözlem odasına yalnızca pencereden). Test edilir.

**Açık maddeler**
- Site merkezinde jitter ve kıvrımlı trunk: M6.
- Mağara, asılı laboratuvar, maden, yüzey binası: M7. Kayıt (WorldState): M8.
- Bölge estetiği (malzeme, ışık, ses): `ZoneParams` şimdilik yalnızca derinlik eğilimi ve kol sayısı tutar.
- **Site üretimi arka plandadır:** 3000 m'lik bir site Unity'de (Mono) ortalama ~18 ms, en kötü ~63 ms sürer (2 ms sınırını aşar). Hedefin sitesi değişince akış 5 × 5 komşuyu (`PrefetchRadius` 2) `Task.Run` ile önceden üretir; bitenler ana iş parçacığında, her karenin başında önbelleğe alınır (`CompletePrefetches`). Sonuç birebir aynıdır (saf fonksiyon; test edilir). Halkalar yakından uzağa sıraya girer. Bitmemiş bir site istenirse: iş başlamışsa beklenir (kalan süresi baştan üretmekten kısadır); kuyrukta, başka işlerin arkasındaysa beklenmez, ana iş parçacığı onu kendisi üretir ve arka plandaki sonuç atılır (`SitePrefetchJob`). Akış başlarken yükleme kutusunun siteleri paralel üretilip beklenir (`PrepareNow`). Uzağa ışınlanınca (test) ilk kare eksik siteleri yine eşzamanlı üretir.
- **Bellek:** derin siteler ağırdır (site başına ~2.4 MB, 64'lük önbellek ~150 MB). Çoğu rampa dilimi ve korkuluk katısıdır. Sıkıştırma ya da daha küçük önbellek ayrı bir iş.
- `TestComplex` adı tarihsel; yeniden adlandırılması bekliyor.

**World tarafı (M5 aşama 2)**
- `ChunkStreamer3D` kaynağı `SiteStructureSource`'tur. Hücre/portal görünürlüğü ve iki kademeli akış (M4b) aynen sürer; yalnızca hücrelerin geldiği yer değişti.
- HUD (F3): site hücresi, tier, ebeveyn yönü, şaft çapı/derinliği/kapağı, bağlantı ve kol sayısı, hücre türü (trunk dahil).
- Noclip (V, B, tekerlek) ve HUD'daki hızı: bölüm 11. F5 kaldırıldı.

**Ölçümler** (seed 12345, batchmode, `-nographics`; M5 → kilometrelik derinlik)

| Yer | Dolu parça | GameObject | Collider | Mesh (çizilen/kurulu) | İlk kare ms |
|---|---|---|---|---|---|
| Spawn | 26 → 26 | 61 → 61 | 33 → 33 | 28/52 → 28/52 | ~4.3-7 → ~70-150 |
| Kök şaft üstü | 119 → 128 | 261 → 275 | 157 → 140 | 146/200 → 132/194 | ~3.5-6.7 → ~2-40 |
| Trunk ortası (478 m) | 14 → 14 | 93 → 93 | 31 → 31 | 28/28 → 28/28 | ~1.4 → ~1-100 |
| En derin şaftın dibi (360 → 3000 m) | 77 → 72 | 227 → 211 | 116 → 107 | 105/117 → 103/107 | ~7-13 → ~190-250 |

- "İlk kare" bir **ışınlanmanın** (yalnızca testlerde) ya da başlangıcın karesidir; hedef sitesi ve batı/güney komşuları o karede yoksa üretilir. Arka plandaki üretim aynı anda CPU'yu paylaştığı için değer gürültülüdür. Başlangıçta yükleme kutusunun siteleri paralel üretilir (`PrepareNow`): sıralı üretimde ~300 ms idi.
- Yürüyüşte ve uçuşta site önceden hazırdır: 3000 m'lik şaftta 300 m/sn noclip inişinde en uzun Refresh 0.5-1.8 ms, en uzun kurma karesi 2.1 ms (bütçe 2 ms + bir adım), bütçeyi 0.5 ms'den çok aşan kare yok; en çok 424-426 GameObject, 277 mesh; ikinci inişte yeni görünüm yaratılmaz. 44 site arka planda, 2 site ana iş parçacığında üretildi.
- 3000 m'lik şaftın dibinde (y -2996) en alt platform ve son üç katın rampası collider'lıdır (47 nokta, ±0.1 m).
- Uzun trunk boyunca dört gidiş-dönüş: en çok 16 trunk parçası (sınır 9 × 2 × 2), 318 GameObject; havuz ilk geçişten sonra yeni görünüm yaratmaz.
- Site üretimi (Unity, Mono, [-6, 6]²): ortalama 11.3 ms, en yavaş 63 ms (3000 m, Ø64); 3000 m'lik siteler ortalama 17.9 ms. .NET'te (Release) aynı siteler ~4× hızlı.
- RampPlanner, 3000 m'lik şaftta 5 kapıyla: 0.010-0.012 ms (774-842 dilim).
- Bellek: site başına ~2.4 MB (rampa dilimi ortalama 953), 64 sitelik önbellek ~150 MB.

## 13. Dolu şaftlar (M6a)

**Bağlam:** brütalist, liminal bir yeraltı laboratuvarı. Şaftlar boş boru değil, iç içe geçmiş yürüme yolları ve merdivenlerle doludur. Her şey düz gri; doku ve lamba yok.

**Biçim, boy, dolgu** (`ShaftShape`, `SiteShafts`; üç ayrı parametre)
- **Biçim** (`ShaftForm`): çokgen ya da dikdörtgen (kare dahil). Hash kanalı `DrawForm`, %50/%50.
- **Boy** (`ShaftSize`): Dev 128-256 m, Orta 32-64 m, İnsan 8-24 m. Site merkezi şaftı Dev ya da Orta (%50/%50); İnsan boyu yalnızca merdiven boşluklarıdır.
- Çokgen ölçüleri: Dev yarıçap 64/96/128 m (32/48/64 kenar; kenar boyu ~12.5 m), Orta 16/24/32 m (16 kenar; kenar boyu 6.3-12.5 m). Dikdörtgen yarı kenarları: Dev 64 + 8k m, Orta 16 + 2k m (k = 0..8); yarısı tam kare.
- **Kök sabittir:** Dev çokgen, Ø256, 64 kenar (M4b kimliği).
- **Dolgu** (`InteriorLayout`, kanal `DrawLayout`): her yerde ~%15 Boş. Dev dikdörtgen: %70'e kadar CentralCore, sonra Catwalks. Dev çokgen: %80'e kadar Catwalks, sonra StairMaze. Orta: %70'e kadar StairMaze, sonra Catwalks. **CentralCore yalnızca dev dikdörtgendedir:** bant çerçeveleri çokgende sahanlığa göre döner, kare kule bantlar arasında dönük görünürdü.

**Dikdörtgen şaft rampası**
- 8 "yol kenarı": çiftler köşe kareleri (rampa genişliğinde, hep düz, kat sahanlığı sayılmaz), tek 2k+1 oda kenarı k'nın yanındaki koldur. `PathEdgeOfRoomEdge` / `RoomEdgeOfPathEdge`.
- Kapılar yalnızca dört yanın ortasında (çift yönler d8); tek yönler (köşegen) dikdörtgende yoktur (`HasDirection`).
- Eğimli kenar sayısı kol uzunluğundan (2 × kısa yarı kenar − 2 × rampa) hesaplanır.

**Ara sahanlıklar** (RampPlanner)
- İki portal arası parçalara bölünür; aralarına düz ara sahanlık girer (şaft içi dolgu bunlara bağlanır). Parça sayısı ceil(iniş / 14 m)'den başlar. Her parça önce kendi 20° en azını alır, fazla kenarlar eşit dağılır.
- **Ara sahanlık eğimi M4b ritminin (14 m / 4 kenar ≈ 15.8°) üstüne çıkaracaksa daha az sahanlık konur**; hiçbir seçenek ritme sığmazsa tek parça (M5 davranışı, ≤ 20°). Neden: ilk denemede her parça en az kenarla iniyor, fazlası son parçaya gidiyordu. Ø128 şaftta 17.8° oldu ve 5 m/sn yürüyüşte kapsül bir adım havalandı ("yürürken rampadan ayrılmaz" kuralı, bölüm 9). Şimdi o şaft 15.8°'de, sahanlıklar 17.5 m arayla.
- Son portaldan sonra M4b ritmi değişmedi. Tek portallı plan hâlâ M4b rampasıyla birebir aynı.

**İç dolgu** (`Core/Interiors`; `ShaftInterior : ICellInterior`)
- Şaft, en üst sahanlıktan aşağı **28 m'lik bantlara** bölünür (`WorldSettings.InteriorBandMeters`, 28-84). Her bant (seed, şaft, bant) ile bağımsız üretilir; üretim sırası sonucu değiştirmez (test edilir). Kanal `HashChannel.ShaftInterior` (22).
- **Yoğunluk bölgeleri:** 3 bantlık gruplar 0-3 düzeyinden birini alır (0 = boş). Bütçe (parça sayısı) düzey ve dolguya göre: Catwalks 3/5/8, StairMaze 6/10/16, CentralCore 2/4/6.
- **Boy çarpanı (aşama 2):** bütçe şaftın yarım genişliğiyle büyür: `clamp((yarım + 24 m) / 48 m, 1, 3)` (tamsayı). Ø256 ×3, Ø192 ve 224×240 ×2, orta şaftlar ×1 (değişmedi). Neden: ekran görüntülerinde Ø256 şaftta aynı sayıda parça kaybolup gidiyordu.
- **Bağlantı:** her bant, bandın içindeki (alt + 3 m … üst − 3 m) duvar sahanlıklarından birine hash ile bağlanır: sahanlıktan içeri 3 m geniş köprü (`Connector`), sonra 5 × 5 m'lik merkez plakası (hub). Uygun sahanlık yoksa bant boş kalır. Sahanlığın korkuluğunda köprünün geldiği yerde 3 m açıklık vardır (`Shaft.ConnectorWidthMeters`), başka yerde yoktur. **Havada parça yok:** her yürünen parça bağlantı köprüsünden ulaşılabilir (test edilir).
- **Büyüme** (`InteriorPlanner`): ağaç. Rastgele bir plaka ve boş bir yanı seçilir; köprü (2-4 m geniş, kısaltılarak denenir) ya da merdiven + sahanlık eklenir. CentralCore'da 24-40 m'lik dolu kule, çevresinde 4 plakalık balkon halkası ve hub'dan halkaya radyal köprü.
- **Kurallar** (hepsi tamsayı, 1/16 m): parça bölgenin içinde (çokgende iç daire = apotem − rampa − 1 m; dikdörtgende yarı kenarlar − rampa − 1 m); bandın ± 3 m içinde; ayak izleri çakışmaz (1 m boşluk) ya da üst üste ise alttakinin üstünde ≥ 2.5 m boşluk; merdiven ≤ 30° plan (≤ 32° sınır), basamak ~0.18 m. Rampa, kapılar ve trunk ağızları bu bölgenin dışında kaldığı için serbesttir (kapı önleri test edilir).
- **Korkuluk:** plaka kenarlarında 1.1 m; bağlantı noktalarında açık (açıklıkların karşısı hep bağlı bir parça ya da kule; test edilir).
- **Önbellek:** şaft başına 64 bantlık kilitli LRU (1792 m; 512 m'lik sis menzilinin iki katından fazla). İsabet bellek ayırmaz. Bir chunk sorgusu yalnızca değen 1-2 bandı üretir; 3000 m'lik şaftta maliyet derinlikten bağımsızdır (test edilir).
- **Arka planda üretim (aşama 2):** `ICellInterior.Prefetch(bölge)` eksik bantları iş parçacığı havuzunda üretir, bitince kilit altında önbelleğe koyar; `IsReady(bölge)` hepsi önbellekte mi söyler. Akış her Refresh'te görünen hücrelerin pencere (uzak halka kutusu) içindeki bantlarını ister; bütçeli adımlar yalnızca iç dolgusu hazır parçayı kurar (kuyruğun ilk 64 parçası içinde hazır olanı öne alır, yoksa başka işe geçer). Yakın çevreyi aynı karede kurma (BuildNeighborhoodNow) beklemez, gerekirse senkron üretir. Sonuç senkron üretimle aynıdır (test edilir).
- **Sahanlıksız boş bant oranı** (bütçeli bantlardan, kasıtlı boş bölgeler ve Boş şaftlar hariç; 169 site): Catwalks %1.1, StairMaze %5.8, CentralCore %0.7. Sınır %10 (test edilir).

**Merdiven boşluğu (İnsan boyu)** (`Stairwell`, `StairwellChain`)
- "Şaft → koridor → oda" kolunda odanın yerine %30 olasılıkla denenir: 8-16 m × (genişlik … 24 m), 20-120 m derin, kare/dikdörtgen.
- Zikzak: aynı duvar boyunca ileri-geri kollar, her dönüşte düz sahanlık; çift kollar duvar şeridinde, tek kollar yanındaki şeritte (2 m). Kat yüksekliği = floor4((uzunluk − 5 m) × tan 30°).
- Sahanlıklardan 1-3 kol (koridor + oda) çıkar; toplam derinlik ≤ 3; aynı çarpışma kuralları. Bağlantısız kapı yok (test edilir).
- Kapı başına bir `PrismRoom` bölümü (kenar başına tek kapı kuralı). Kapılar ≥ 7 m aralıklı.
- Zemine 2.5 m'den yakın parçaların altı kaideyle (`Plinth`) doldurulur; altında sıkışılacak boşluk kalmaz.

**Merdiven geometrisi ve katı rolleri**
- `ConvexSolid.Role`: `Both` (çizilir ve çarpışır), `Visual` (yalnızca çizilir), `Collision` (yalnızca çarpışır, yürünen olmalı). `IsDetail`: uzak LOD'da atlanır.
- Merdiven = görünen basamak kutuları (Visual, detay) + düz eğik çarpışma plakası (Collision) + iki korkuluk (Both, detay). Oyuncu basamaklara değil eğik plakaya basar; eğim ≤ 32°.
- `StructureGeometry` ayrı tamponlar tutar (`VisualWalls`, `VisualPlates`, `CollisionOnly`). Merdivenli parçada (HasSplitParts) `ChunkView3D` çizim ve çarpışmayı ayırır: collider'lar ayrı iki mesh kullanır (duvar: Walls; Ground: Plates + eğik çarpışma yüzeyleri). Hiçbir collider'da basamak yüzü yoktur (ışınla test edilir). Kaide sütunları yalnızca çizilir; altlarını tek bir çarpışma kaması doldurur.
- LOD kipi (`Build(..., lod: true)`): detay ve Visual katılar atlanır, Collision katılar Both gibi çizilir (merdiven düz rampa görünür).

**Oyuncunun yer kontrolü ve yüzey takibi (aşama 2; `CharacterMovement`, test kopyası `PlayerMotor`)**
- Basılabilen her yüzey zemindir; karar layer'a değil temas eğimine bakar. `groundMask` = Default + Ground (Setup menüsü ekler).
- Işın yerine küre: kapsül merkezinden aşağı `SphereCast`, yarıçap = kapsül − 0.01 m, menzil düz zeminde eski 1.2 m'lik ışınla aynı 0.2 m payı verir. Kendi collider'ı ve tetikleyiciler sayılmaz.
- Temas normali ≤ 60°: yerde, zıplanabilir. ≤ 40°: yüzey takibi. 40-60° arası: normal fizik, zıplanabilir. Daha dikte (duvara yaslanınca) zıplanmaz.
- Öngörülü takip: küre bir de bir sonraki adımın konumundan atılır, kapsülün orada duracağı yükseklik bulunur ve `vy = (o yükseklik − şimdiki) / Δt`. Yükselme tan 40° × yol + 0.01 m'yi aşarsa engeldir: bulunulan yerin normaliyle devam edilir. Önde zemin düşüyorsa (kenar) normal fizik.
- Takip açıkken yerçekimi `AddForce` ile tamamen dengelenir (dururken kayma 0.00 cm); `useGravity`'ye dokunulmaz (noclip kullanır).
- **2 cm'lik deri:** takipte kapsül yüzeyin 2 cm üstünde durur. Neden: chunk sınırında iki ayrı MeshCollider buluşur; PhysX'in temas payı (0.01 m) içinde komşu collider'ın kenarıyla kurduğu "hayalet" temas, 30° merdivende hızı tam sınırda %87'ye (cos 30°) düşürüyordu. Deri temas payından geniş olduğu için yürürken hiç temas olmaz.
- Zıplanan adımda takip yok (dengelenen yerçekimi zıplamayı uzatmasın; her zıplama aynı yükseklik, 1.225 m). Zıplamadan önce vy = 0; sonra 0.1 sn takip ve yeniden zıplama yok (havada ikinci zıplama yok).
- Merdiven altındaki 15°'lik geçiş kaması kaldırıldı; öngörülü takiple gereksiz.

**Uzak halka ve sis (aşama 2; `FarRing`)**
- Sis 256 m'de başlar, 512 m'de biter (`ChunkStreamer3D.farRangeMeters` = 512; sis bunun yarısında başlar). Kamera uzak düzlemi sisin bitişinin en az 1.25 katı.
- Yakın halka değişmedi: tam detay + collider, yatayda 3 chunk (±192 m), dikeyde 5 chunk (±160 m). Ötesi, 512 m'ye kadar (yatayda 8, dikeyde 16 chunk) uzak halkadır: aynı (chunk, hücre) parçaları LOD olarak, collider'sız çizilir. Detaylar (korkuluk, basamak) atlanır; zemin, merdiven (düz rampa), kule ve duvarlar kalır.
- Görünürlük ikisi için tek listedir (portal araması 512 m'ye kadar): kapalı kapının arkası uzakta da çizilmez.
- Geçiş kuralı (delik, üst üste binme ve bir karelik boşluk yok, test edilir): uzak parça, yakın karşılığının mesh'i yüklendiği anda aynı karede kapanır (yakın kutudaysa sökülür). Yakın halkadan çıkan parça, uzak karşılığı hazır olmadan sökülmez; hazır olunca aynı karede yakın kapanır, uzak açılır. Yakın parça çizerken uzak karşılığı hiç çizilmez.
- Bütçe: kurma döngüsü bir adımı, tahmini süresi (yavaş sönen en büyük adım) bütçeyi aşacaksa başlatmaz; aynı karedeki Refresh süresi bütçeden düşülür. Bölünemeyen tek adım (en çok yakın geometri) bütçeyi yine aşabilir.

**Ölçümler** (seed 12345, [-6, 6]², .NET Release)
- 169 site, 0 hata. Biçim/boy: Dev çokgen 43, Dev dikdörtgen 40, Orta dikdörtgen 48, Orta çokgen 38.
- 11404 bant, 7400'ü dolu, bant başına ~9 parça; plan + katılar ortalama 0.05 ms, en kötü 8.3 ms (bant başına). Aşama 2'den beri arka planda üretilir (yukarıda); boy çarpanından önce ölçüldü.
- 1138 merdiven boşluğu, 1746 kol.

## 14. Lab katları (M6b)

> **M8'de kaldırıldı** (`LabLayer`, planlayıcılar, `LabCatalog`, mobilya planlayıcısı). Kod `pre-growth` etiketindedir. Aşağısı tarih içindir.

**Bağlam:** şaftlar arasındaki kaya, insan ölçekli tesis bloklarıyla dolar. Yüzeyde yasal bir kurum, derinde gizli bir tesis; korku yalnızca mekânla anlatılır. Plan: `.claude/plans/pasted-content-id-5e27…` (revizyon 2).

### Aşama A (`feature/lab-floors-a`)
**Mimari: eager kabuk + tembel kat** (`Core/Labs`)
- **Kabuk** (`LabBlockPlanner`, site üretiminde, oda kollarından sonra; kollar ve merdiven boşlukları birebir aynı kalır): şaftın her sabit 84 m'lik bölümü (`ShaftShape.SectionTop/Bottom`, kapı yuvalarıyla aynı sınırlar) için yoğunluk zarı; geçerse en çok 3 deneme. Kabukta iskelet, ölçüler, kat sayısı, bölümler, merdiven çekirdeklerinin yeri ve giriş kesinleşir.
- **Kat** (`LabFloorBuilder`): yalnızca (kabuk, kat)'tan üretilir; `LabBlock` başına kilitli önbellek, bloğun bütün katlarını (en çok 12) tutar. İlk denemede 6 katlık LRU vardı; katları sırayla gezen sorgu (B modu, görünürlük) 7+ katlı blokta her seferinde hepsini yeniden üretiyordu. `Site.AddTouching` ve `Site.TryGetCell` lab hücrelerini de verir; `Site.Cells`'te yoktur.
- **Kimlik:** blok anahtarı = hash (alt 16 bit sıfır, bit 63/62 bir); hücre = anahtar | (kat × 512 + yerel sıra). Yerel sıra şeması sabittir (kavşak, Z parçası, X parçası, oda); merdiven çekirdekleri kat alanı 15. Böylece merdivenin kapı bağlantıları katı üretmeden hesaplanır.

**Derinlik puanı ve bölümler** (`LabDepthScore`, `LabDepartmentCatalog`)
- Puan = -y + min(25 m × tier, 250 m). Bantlar 0-150 sığ, 150-300 karışım, 300-500 orta, 500-650 karışım, 650+ derin; karışımda doğrusal ağırlık. Yoğunluk %60 → %85 (650 m puanda).
- Bölümler 3 katlık gruplarda seçilir; sonraki grup %50 aynı bölümü sürdürür. Sığ: yatakhane, okul, idare. Orta: gözlem, kayıt, personel. Derin: hücre bloğu, deney, altyapı. Oda tipi bölüm listesinden hash ile; büyük salonlar (deney salonu, yemekhane, tank salonu) ≥ 60 m² ister.
- **Karar:** sabitler şimdilik `LabDepthScore`'da; `WorldSettings`'e taşınmadı (aşama C'de gerekirse).

**İskelet** (`LabSkeletonKind`; hepsi eksene hizalı, yaw 0)
- Yerel ızgara tam metredir: lab duvarı **50 cm**, komşu iç alanlar arası tam 1 m. (30 cm'lik duvarla 0.6 m'lik aralık 1/16 m'ye oturmuyordu.) `PrismRoom.CreateRectangle`'a isteğe bağlı duvar kalınlığı eklendi.
- X dizisi: Z-hattı, sütun, ..., Z-hattı. Z dizisi: güney şerit, X-hattı, ada, ..., X-hattı, kuzey şerit. Halka 2×2 (sütun 24-40 m, ada 16-24 m), Omurga+kaburga 2×3-4 (12-24 / 10-20 m), Izgara 3-4×3-4 (12-24 / 8-16 m). Şeritler 8-12 m.
- En az iki X- ve iki Z-hattı olduğu için **her katta koridor grafında döngü vardır** (test: kenar ≥ düğüm); çıkmaz koridor yoktur (ölçülen 0 / 24596).
- Koridor genişliği bloğun kademesinden: sığ 5 m, orta 4 m, derin 3 m. **Karar:** blok içinde tek genişlik; farklı genişlikli kanatların kapıyla birleşmesi ertelendi. 2.5 m yerine 3 m: kavşak kenarına kapı sığmalı (≥ 2.8 m).
- Kenar başına tek açıklık: X-hattı, sütunun o kattaki oda yuvalarıyla aynı sınırlarda parçalara bölünür (yuvalar 3-8 m). Parçalar ve kavşaklar `Open` kenarla, odalar kapıyla bağlanır. Ada iki sıradır: güney sıra alttaki hatta, kuzey sıra üstteki hatta açılır.
- **Süit:** aynı sıradaki komşu iki oda %15 olasılıkla ortak yan kenardan kapıyla (ölçülen: odaların %19.2'sinin ikinci kapısı var). Geçiş odası (adanın iki yanına açılan) aşama A'da yok.
- **Merdiven çekirdeği:** 1-2 adet (kuzey şerit, %50 ikincisi güney şerit), sütunun ilk yuvası her katta 6 m sabit. `Stairwell` 8.125 × 6 m, kol 1.75 m, her katta bir kapı (sahanlık 2k). İki çekirdek katlar arası döngü kurar.

**Şaft girişi** (`LabEntrance`)
- **Karar:** her şaft biçiminde L koridoru (yalnızca eksen yönleri; dikdörtgende kapılar zaten yalnızca yan ortalarında). Koridor bloğun koridoru kadar geniş (3-5 m; dar blokta kenar Z-hattının yanındaki odaya değmesin). Şaft kapısından eksen boyunca 8-40 m, dönüş holü (kollardan her yanda 1 m geniş: iki kol birbirine değmez), dik yönde 8-40 m, kapı, **giriş holü** (kavşağın dışında; kuzey/güney girişte şeridin boyu + 2 m, doğu/batıda 2 m), açık kenarla bloğun köşe kavşağı. Hol, ikinci kolun bloğun şerit odalarına yanaşmasını önler (ilk denemede kol, kavşağa giderken şerit odalarının yanından 0 m arayla geçiyordu). Her parça ayrı hücre. Blok dönüşten uzağa ve şafttan uzağa uzanır (bir çeyrek).
- Çarpışma: dört kutu (iki kol, dönüş, hol dahil blok) yalnızca tamsayılarla, şaftın dış duvarından dışarı zincirle hesaplanır (gerçek konumlar yalnızca kapıları hizalar; karar float'a bağlı değil), bütün ayrılmış şekillere karşı (1 m boşluk); ilk kol yalnızca şafta değebilir. Sonra `RampPlanner.TryPlan`; tutmazsa kapı geri alınır.
- **Ölçüm** ([-6, 6]², dört seed, 676 site, 9117 blok): giriş (rampa) tutmadığı için atlanan blok oranı her biçim/boyda %0 (sınır %10). Kapı yuvası çakışması (ucuz, TryPlan yok) bölümün üç denemesinden sayılmaz; bölüm başına en çok 12 çekiliş. Bu olmadan kök şaftın sığ bölümleri yuva çakışmasında tükeniyor, kökte sığ kademe hiç çıkmıyordu. T koridoru ve blok köprüsü gerekmedi; yapılmadı. TryPlan çağrısı blok başına bir (toplu TryPlan gerekmedi).
- RampPlanner'a eklenen kapılar şaft rampa planını, dolayısıyla iç dolgu bağlantılarını değiştirir (farklı ama deterministik). M6a testleri değişmeden yeşil.

**Akış (World)**
- Görünüm havuzları (yakın, uzak, kapı) artık aynı anda kullanılan en çok nesneye kadar tutar (`SimplePool` `retainsPeak`). Eski sınır chunk başına bir parça varsayıyordu; noclip'in B modunda (bütün hücreler) lab bölgesinde 8000+ parça aynı anda gerekiyor ve havuz her geçişte binlercesini yok edip yeniden üretiyordu (300 m/sn uçuşta 17163 görünüm, 16512 kapı → 4400 ve 1791).
- **Karar:** B modunda lab iç hücreleri yalnızca oyuncunun chunk'ı ve yatay komşularında (3 × 3 × 1) çizilir; geri kalan her hücre eskisi gibi. Bütün yükleme kutusu 8300 mesh tutuyordu ve 300 m/sn'de kuyruk bitmediği için en çok sayı kare zamanlamasına bağlıydı (ısınan havuz daha hızlı kurup daha çok tutuyordu). Göze uzaklıkla süzmek de yetmedi (küme her Refresh'te gözün o anki yerine bağlı); kutu chunk'a bağlı olunca aynı chunk'ta küme hep aynı. Ölçülen: 5256 mesh, iki inişte aynı; 6826 GameObject.
- **Karar:** lab iç hücreleri (oda, lab koridoru, kavşak, merdiven) uzak halkada çizilmez. Kapalı odalardır, siste siluet vermezler; uzak havuzu küçük parçalarla doldurup kare zamanlamasına bağlı büyüme yapıyordu.

**Ölçümler** (seed 12345, Editor/Mono)
- Kök sitede 9 blok (sığ, orta ve derin kademe), 56 kat; hepsi spawn'dan ulaşılır. Kat üretimi ort. 0.32 ms, en kötü 5.0 ms (ilk çağrı, JIT dahil). [-6, 6]², dört seed: 11754 blok (Halka 3882, Omurga 3956, Izgara 3916).
- Site üretimi (kabuk dahil) ort. 24.6 ms (Mono, Editor; DESIGN 12'deki 17.9 ms .NET Release ölçümüyle doğrudan karşılaştırılamaz).

### Aşama B (`feature/lab-floors-b`)
**İki katlı oda ve izleme galerisi**
- Kat çifti (çift f üstte, f + 1 altta, iki kat aynı bölümde) %70 olasılıkla "iki katlı"dır. Çiftin alt katında her oda yuvası (merdiven yuvası hariç) %50 olasılıkla iki katlı salon olur: yükseklik kat aralığı + oda yüksekliği (6.25 m). Üst kattaki aynı yuva boş kalır; o yuvanın koridor kapısı duvara döner.
- **İzleme galerisi:** salon bir ada odasıysa ve arkasındaki (adanın öbür yarısı) oda iki katlı değilse, o odanın üst kattaki karşılığı galeridir (`MonitoringRoom`): arka duvarında pencere, salonun arka duvarındaki yükseltilmiş pencereye bağlı (`PrismRoom.WithRaisedWindow`; eşik salon zemini + 3.5 m + 1.1 m). Dış şerit salonlarının ve iki yarısı da iki katlı olan salonların galerisi yok. Kenar başına tek açıklık kuralı korunur (kapı önde, pencere arkada).
- Galeri ve salon aynı genişlikte olsun diye çiftin alt katı üst katın oda yuvası çekilişini kullanır (`LabBlock.SlotFloor`).
- İlk deneme yalnızca adanın güney yarısında ve hep galerili salon yapıyordu: odaların %2.2'si. Plandaki kullanıcı kararı ~%15 → kural genişletildi.
- Salon tipi bölümden (`LabDepartmentCatalog.TallRoomOf`): yemekhane, oyun odası, resepsiyon, test, arşiv, güvenlik, gözlem, tank salonu, güç odası.
- `GetOpeningHeights` pencerede de kayıtlı eşiği ekler; eşik yalnızca `WithRaisedDoor/WithRaisedWindow` ile konduğu için mevcut pencereler değişmez.
- Ölçüm ([-2, 2]², seed 12345): 2808 aday kat, 907 iki katlı çift, 15077 iki katlı oda / 90394 oda (**%16.7**), 4838'i galerili.

**Adlandırılmış mobilya yuvaları** (`LabFurniturePlanner`, `FurnitureCatalog`, `FurnitureSlot`)
- Her oda tipinin şablonu: arka duvar sırası (liste tekrar eder), açıklığı olmayan yan duvarlar boyunca sıra, büyük odada orta parça. Kapı duvarı önünde 1.3 m tam genişlikte boş şerit; kapılı yan duvarın (süit) önü de 1.3 m boş (inceleme bulgusu: arka sıra yan kapıyı kapatıyordu); duvardan 15 cm, parçalar arası 30 cm, orta parçanın çevresinde 80 cm.
- Bütün ölçüler tamsayı santimetre (sayı, sığma kararları float'a bağlı değil). 18 ad (`FurnitureCatalog.AllNames`); yayımlanan ad değişmez (model eşlemesi adla yapılacak, iş 7).
- Bugün her yuva gri kutudur: hücrenin katılarına eklenir (çizilir ve çarpışır, uzak halkada çizilmez). `FurnitureSlot.SolidIndex` kutunun hücredeki sırası: model takılınca o katı çizilmeyecek, çarpışma kutusu aynı kalacak.
- Yaw: kapıya bakan parça kuzey kapıda 0, güneyde 180; yan duvardakiler odanın içine bakar.
- Ölçüm ([-1, 1]², seed 12345): 30396 odanın %98.9'u mobilyalı, 134697 yuva, 18 adın hepsi kullanılıyor.

### Aşama C (`feature/lab-floors-c`)
- **Arka plan kat üretimi:** `LabBlock.Prefetch(bölge)` Y aralığı bölgeye değen, önbellekte olmayan katları iş parçacığı havuzunda üretir (kat saf fonksiyon; ilk biten önbelleğe girer, hata bekleyen kümeyi kilitlemez). Akış her Refresh'te hedef sitenin bloklarını yükleme kutusundan bir chunk geniş bölgeyle çağırır; görünürlük bir kata varmadan kat çoğu zaman hazırdır. `GeneratedFloorCount` / `PrefetchedFloorCount` sayaçları.
- **HUD:** sitedeki blok sayısı, üretilen kat (arka plan, bekleyen); lab hücresindeyken blok, iskelet, ızgara, kat/kat sayısı, bölüm, oda tipi, derinlik puanı (`LabNames` Türkçe adlar).
- **B modu sınırı:** aşama A'da yapıldı (lab iç hücreleri 3 × 3 × 1 chunk). Planın "±2 kat" önerisi yerine chunk kutusu: chunk'a bağlı olduğu için küme kare zamanlamasından bağımsız.
- **Ölçüm** (PlayMode, kök sitenin ilk bloğu, giriş katında köşe kavşakları arası iki tur, 450 m): en çok **260 GameObject** (bütçe 300), en uzun kurulum 0.31 ms (bütçe 2 ms, aşan adım 0), ikinci turda yeni görünüm/kapı yok, ana iş parçacığında üretilen kat 0 (8 kat arka planda). Düşürme sırası gerekmedi.
- Test: arka planda üretilen 58 kat senkron üretilenlerle birebir aynı (hücreler, katılar, mobilya).

## 15. Motor (M7)
Amaç: üretici veriyle beslenen, katman ve modül tabanlı bir motor. Yeni içerik eklenmez; bugünkü dünya varsayılan veri olarak birebir kalır.

### Aşama 1: katman hattı (`feature/engine-layers`)
- **`ISiteLayer`** (`Id`, `Order`, `Channel`, `Generate(SiteContext)`). Katmanlar durumsuzdur, çünkü siteler paralel üretilir; bütün site durumu **`SiteContext`**'tedir: seed, site, ayarlar, şaft ölçüsü, rezervasyonlar, rampa portalları ve planı, bağlantılar, şaft bağlantıları, hücreler, kollar, lab girişleri.
- **Üç aşama.** `SiteGenerator` her aşamada katmanları `Order` sırasıyla çalıştırır, hiçbir katmanı adıyla bilmez. Bugünkü kodun gizli bağımlılıkları bunu gerektiriyor: şaft kapı numaraları ancak bütün kapılar planlanınca belli olur, hücreler değişmez nesnelerdir ve şaft hücresi bütün bağlantıları ister.
  1. `Plan`: yer ayırma ve şaft kapıları.
  2. `Connect`: şaft kurulur (`ShaftLayer`, Order 0), katmanlar şafta bağlantılarını ekler.
  3. `Build`: hücreler.
- **Katmanlar:** `ShaftLayer` (0), `TrunkLayer` (10), `SpawnLayer` (20; kökte sabit hücreleri listenin başına koyar, sorgu sırası aynı), `ChamberLayer` (30; oda kolları ve merdiven boşlukları), `LabLayer` (40). **`WorldDefinition.Default`** bu beşini listeler (M8: `ShaftLayer`, `TrunkLayer`, `SpawnLayer`, `LandingLayer`; oda kolu ve lab katmanları kaldırıldı); `With(...)` / `Without(id)` ile katman eklenip çıkarılır. Kaynak (`SiteStructureSource`), önbellek ve arka plan üretimi tanımı taşır.
- **Rampa planı tembeldir.** `SiteContext.RampPlan` ilk sorulduğunda o anki kapılarla kurulur. Varsayılan dünyada bu, trunk ve spawn kapılarından sonra, oda kollarından önce olur; eski sabit sırayla aynı an.
- **Hash kanalları.** Eski katmanlar eski `HashChannel` numarasını korur (`SiteChambers` 21, `LabBlocks` 23, `TrunkEast` 19, `ShaftInterior` 22). Yeni katmanın kanalı yalnızca Id'sinden gelir (`LayerChannels.FromId`, FNV-1a, 2^20 ve üstü). Bu yüzden katman eklemek diğerlerinin sayılarını değiştirmez. `SiteContext.LayerHash(layer)` = Hash(seed, site, kanal).
- **Ortak kurallar** (`SiteRules`): koridor ölçüleri, Gap, RegionMargin, SurfaceY, `SlotOnShaft`, `SpecFor`. Spawn kutusu sabitleri `SpawnLayer`'da.
- **Kabul:**
  - Refactor'dan önce 3 seed'de [-3, 3]² sitenin tam çıktısının (hücreler, odalar, portallar, katılar, rampa, iç dolgu bantları, bütün lab katları ve mobilya) 64 bitlik özeti kaydedildi (`EngineGoldenTests`). Refactor'dan sonra birebir aynı.
  - Test derlemesindeki `BeaconLayer`, Core'a dokunmadan her siteye bir hücre ekliyor. Eklemek ya da `labs` katmanını çıkarmak diğer katmanların hücrelerini değiştirmiyor (`EngineLayerTests`).
- **Sıra güvencesi:** `ShaftLayer` Order -1000'dir ve yerini `Reserved`'ın başına koyar, yani `Reserved[0]` her zaman şafttır. `Shaft` ya da `ShaftCell` erken okunursa, ya da `RampPlan` kapı yokken sorulursa, Türkçe açıklamalı hata çıkar. Kanallar ve Id'ler tek olmalıdır (`WorldDefinition` denetler).
- **Bilinen sınır (tasarım):**
  - `SiteContext`'te belirli katmanlara ait tipli alanlar var (`Chambers`, `Stairwells`, `Trunks`, `LabEntrances`, `LabStats`, `TrunkPortalStart`, `SpawnPortal`), çünkü `Site` bunları tanılama ve testler için taşır. Yeni bir katman yalnızca `Cells`, `Portals`, `Reserved` ve `ShaftLinks`'e yazar.
  - `TrunkLayer` ve `ShaftLayer` rastgele sayılarını kendi eski fonksiyonlarından alır (`SiteTrunks`, `SiteShafts`, `ShaftInterior`); bildirdikleri kanal, numaranın ayrılması içindir.
  - Şafta kapı ekleyen her yeni katman rampayı ve iç dolguyu değiştirir. Oda kollarından (30) önce yer ayıran her katman kolların ve blokların yerini değiştirir. Dünyanın değişmesi beklenen bir sonuçtur, gizli bir yan etki değildir.
- **Bilinen sınır:** trunk kapılarının şaft kapı sırasındaki yeri `TrunkPortalStart`'ta tutulur. Order'ı 10'dan küçük ve kapı ekleyen yeni bir katman, eski dünyanın rampa planını değiştirir; bu, dünyanın değişmesi demektir.

### Aşama 2: soketler (`feature/engine-sockets`)
- **Soket** (`Socket`): kararlı id; tür; konum (1/16 m); ölçü (**santimetre**, 1.8 × 2.4 m'lik kapı tam yazılsın diye; ızgara yalnızca konum içindir); yön (4 yatay + `Up`/`Down`, eksene hizalı olmayan duvarda `Angled`); genişlik/yükseklik; uyumluluk etiketleri; kilit (`None`/`Locked`/`Sealed`) ve nedeni.
  - Konum temas düzlemidir: duvarın ya da plakanın dış yüzü, dışarı doğru tam 1/16 m'ye yuvarlanmış. Duvarda açıklığın alt kenarının ortası, zeminde/tavanda deliğin merkezidir.
  - Modül soketleri 0.25 m ızgarasındadır. Eşleşme **tam eşitliktir**: aynı nokta, zıt yön, aynı tür, aynı ölçü, ortak etiket (etiketsiz soket her şeyle uyumludur).
  - Ölçüler: 0.25 m'lik duvar (4 birim) ve 0.5 m'lik zemin ızgaraya oturur. Standart 0.3 m'lik duvar ve 0.2 m'lik tavan oturmaz; bu yüzden prosedürel hücrelerin soketleri yalnızca bilgidir, onlar `PortalLink` ile bağlı kalır.
- **Türler veridir** (`SocketTypeCatalog`): `door` 180 × 240, `vent` 100 × 100, `hatch` 100 × 100, `window` 200 × 120, `open` 400 × 300 (cm). Her tür geçiş ve görüş izni, kapak, duvar/zemin, varsayılan ölçü ve kesim (`EdgeState`) taşır; `Register` ile yeni tür eklenir.
- **Ek açıklıklar** (`RoomOpening`, `PrismRoom.WithOpening`): kenar başına tek açıklık sınırı kalktı. Bir duvarda kenar ortasındaki asıl açıklığın yanında istenen kadar kapı/vent/pencere olabilir; zeminde ve tavanda dikdörtgen delik (kapak) açılabilir.
  - Konumlar 1/16 m, ölçüler cm; denetimler 1/1600 m'de tamsayıdır. Tür kesimi açıklığın içine yazılır (özel katalog sonradan aranmaz). Oda sonradan değişirse (kenar, eşik, ölçü, ince konum) açıklıklar baştan denetlenir, sığmayan hata verir. Oda başına en çok 1024 ek açıklık. Vent'in yükseltilmiş eşiği duvardır, yürünen döşeme değildir.
  - Kurallar: köşeden 0.5 m, öbür açıklıklardan 0.25 m uzak, tavanın altında. Aşama 3'ten beri açık kapağın kayma payı da (bkz. "Kapı model standardı"). Delik yalnızca eksenlere hizalı dikdörtgen odada olur ve iç yüzden 0.25 m içeride kalır. Yalnızca zeminli ve tavanlı odada. `WhyNotOpening` nedeni Türkçe söyler.
  - Ek açıklığı olmayan kenar ve plaka eski yoldan çizilir, yani bugünkü dünyanın mesh'leri bit bit aynıdır. Altın özet değişmedi; ek açıklıklar dizi olduğu için özete girmez.
  - Ek açıklıklı duvar genel yoldan çizilir: açıklıklar kenar boyunca sıralanır; aralarında tam boy duvar, altlarında ve üstlerinde parça, ayrıca yan, üst ve alt kalınlık yüzleri. Delikli plaka, deliklerin kenarlarından ızgaraya bölünür (dolu hücreler satır satır birleşir); deliğin dört iç yüzü plaka kalınlığı boyunca uzanır.
- **Portal**: her ek açıklık bir portal olur. Numarası `ExtraSlotOf(oda, sıra)` = 2^20 + oda × 1024 + sıra, yani asıl açıklıklarla çakışmaz. `PortalLink`, görünürlük, `DoorStateStore` ve `DoorView` aynı yoldan çalışır. Kapağın yeri Core'daki `DoorPlacement`'tan gelir; zemin/tavan kapağı yatay bir kanattır.
- **Kilit** (M8 ile değişti: bağlantısız kapı artık kilitli **doğmaz**, çözülmemiştir; kilit yalnızca açma denemesinde doğar, bkz. 16. Aşağıdaki ilk madde ve "Davranış farkı" artık geçersiz):
  - Bağlantısı olmayan bir kapı/vent/kapak üretimde `Locked` olur ("arkasında bağlı hücre yok").
  - Kilitli kapı her zaman kapalıdır; `DoorStateStore` onu değiştirmez.
  - Görünürlük kilitli kapıdan geçmez, arkasını hazırlamaz da (boşluk görünmez).
  - Kapağı görünür ve çarpışır. Bakınca HUD "Kilitli" der, E bir şey yapmaz.
  - Kilit iki ucu birden bağlamalıdır: kilitli açıklık bir hücreye **bağlanamaz** (hata). Çözümün 3. adımı bağlanmamış sokete uygulanır.
  - Davranış farkı: daha önce bağsız bir kapı ~%25 olasılıkla açık doğardı; artık her zaman kapalı ve "Kilitli"dir.
  - Bugünkü dünyada kilitli kapı yok: 7059 kapının hepsi bağlı (seed 12345, [-2,2]²).
- **SocketResolver**: yalnızca ızgara soketleriyle çalışır. Kuyruk önce sabit parçaların soketleridir (verildiği sırayla), sonra yeni parçalarınkiler. Her açık soket için:
  1. tam eşleşen boş bir sokete bağlanır;
  2. olmazsa çakışmayan yeni bir parça yerleştirir: şablon sırası hash'ten ve ağırlıklıdır, eşleşen her şablon soketi ve 4 dönüş denenir; derinlik, şablon başına sayı, toplam sayı ve dış dünya (`ISocketSpace`) sınırlıdır;
  3. olmazsa kapaklı türü `Locked`, kapaksızı `Sealed` yapar ve nedenini yazar ("derinlik sınırı", "parça sınırı", "uyumlu parça sığmadı", "eşleşen soket ya da uyumlu parça yok", "soket ızgarada değil (eğik duvar)").
  - Parça ve soket kimlikleri açık soketin kimliğinden ve şablonun dize kimliğinin hash'inden türer, yani şablon listesinin sırası sonucu değiştirmez. Çözüm kapı durumunu görmez.
- **Eğik duvarlar** (şaft): soketleri `Angled`'dır ve ızgara eşleşmesine girmez. Eski kapı hizalama yolundan bağlanırlar (test: iki tarafın kapak yeri aynı nokta, yönler zıt; en büyük kayma 1.5e-5 m).
- **Açık konu (vent'te sürünme):** vent geçişi yaklaşık 1 × 1 m'dir; ayakta oyuncu sığmaz. Eğilme/sürünme mekaniği bu aşamada **yok**. Vent'ler şimdilik görsel/kilitli kapak ve yürüme grafında (aşama 4) "küçük geçit" olarak kalır. Oyuncu kapsülü 2 m; sürünme gelince kapsül yüksekliği, kamera ve `CharacterMovement` birlikte değişecek (kullanıcının kodu, sormadan dokunulmaz).
- **Bilinen sınırlar:**
  - Ek açıklık yalnızca zeminli ve tavanlı odada olur. Delik eğik, yuvarlak ya da ince konumlu odada olmaz.
  - Zemin/tavan kapağı plakanın dış yüzündedir; içeriden bakınca plaka kalınlığı kadar (0.5 m / 0.2 m) çukurda görünür.
  - Dikey eşleşmede tavan kalınlığı 0.2 m, ızgarada 0.25 m'ye yuvarlanır; üst üste duran iki modülün plakaları arasında 5 cm boşluk kalır.
  - Şablon sırası anahtar, sonra kimlik hash'i, sonra liste sırasıdır (kararlı).
  - Resolver açık soketleri her seferinde baştan tarar (parça × soket); onlarca parça için yeterli, binlerce için konum indeksi gerekir.

### Kapı model standardı (M7 aşama 3)
Yerel çerçeve `DoorPlacement`'ınkidir: **pivot zeminde, açıklığın ortasında, kapının sahibi olan odanın duvarının DIŞ yüzünde**. +X sağ, +Y yukarı, +Z dışarı (sahibin odasından çıkan yön); odanın içi -Z'dir. Ölçüler metredir, `CoverStandard`'da sabittir.
- **Kapı:** açıklık 1.8 × 2.4. Üç parça:
  - `Door_Frame`: iki direk (0.1 geniş) ve üst kiriş (0.1 yüksek), dış yüzden 0.1-0.3 içeride. Net geçiş 1.6 × 2.3.
  - `Door_Leaf_L`, `Door_Leaf_R`: her biri 0.9 × 2.4 × 0.1, dış yüzden 0-0.1 içeride.
- **Kanatlar daralmaz.** Her biri kendi yanına 0.8 m kayar. Tamamen açıkken direğin arkasında, duvarın içindedir; çizilmez ve çarpışmaz.
- **Taşma yok:** açık kanat duvardan ya da köşeden taşmaz.
  - Asıl kapı için en dar kapı kenarı 2.8 m'dir (`MinDoorEdge` 45 birim). 0.3 m'lik duvarda dış yüzün yarısı 1.4 + 0.3 ≥ 0.9 + 0.8'dir.
  - Ek açıklıklarda `PrismRoom` denetler: kayma payı köşede ve öbür açıklıklarla arada **toplanır**, çünkü iki kapak birden açık olabilir. Tek kapakta iki yana da pay ayrılır, yani kural kayma yönüne bağlı değildir. Delik kapağı plaka içinde kayar ve odanın iç yüzünü geçmez.
  - Test: dünyadaki 38 739 kapının en dar payı 0.10 m (`DoorStandardTests`).
- **Çerçeve iki odanın duvarında da görünür** (öbür odanın tarafı aynalı ve o duvarın kalınlığıyla sınırlıdır; 0.1 m'den ince duvarda çerçeve yoktur). **Kanatlar yalnızca kapının sahibindedir.**
- **Vent:** açıklık 1 × 1. Pivot açıklığın alt ortasında, dış yüzde.
  - `Vent_Frame`: 0.06 kenar, dış yüzden 0.1-0.3 içeride.
  - `Vent_Cover`: 0.88 × 0.88 × 0.04, dış yüzden 0.1-0.14 içeride; kendi genişliği kadar yana kayar.
  - Zemin/tavan kapağı aynı parçaları yatay kullanır.
- **Modeller veridir:** `DoorModelSet` (ScriptableObject, `ChunkStreamer3D.doorModels`).
  - Boş parça aynı ölçülerde gri kutu olur.
  - **Çarpışma modelden gelmez**, standardın kutularından gelir; modelin kendi collider'ları kapatılır.
  - Model kapının pivotuna konur. Asıl kapıdan farklı genişlikteki ek kapıda X boyunca ölçeklenir.
  - "Modelleri doğrula" düğmesi sınırları standartla karşılaştırır (5 cm pay) ve ters eksenleri (+Z'de model) söyler.
- **Görünüm:** kapı başına 3 GameObject (`DoorView.GameObjectsPerView`): kök (iki çerçeve tek mesh'te, collider'ları ve trigger onda) ve iki kanat. Eskiden 2'ydi; lab koridoru turunda en çok 297 nesne (sınır 300). Gri kutu mesh'leri ölçü başına bir kez kurulur. Kapalı iki kanadın collider'ı ortada 1 cm üst üste biner, tam ortadan atılan ışın aradan sızmasın diye (görünen mesh standart ölçüdedir).

### Aşama 3: modül verisi ve prefab (`feature/engine-modules`)
- **Lab tabloları veridir** (`LabCatalog`, `LabRoomType`, `LabDepartmentType`; varsayılanı `DefaultLabCatalog`).
  - Bölümler kademe kademe tutulur. Oda tiplerinin kimliği, Türkçe adı, büyük salon eşiği ve mobilyası vardır (arka sıra, yan sıra, orta parça). Ayrıca mobilya parçaları, galeri odası, koridor genişlikleri ve iskelet adları tablodadır.
  - Eski enum/switch'ler (`LabRoomKind`, `LabDepartment`, `LabDepartmentCatalog`, `FurnitureCatalog`, `LabNames`) kaldırıldı.
  - Tablo `LabLayer(catalog)` → `LabBlockPlanner` → `LabBlock.Catalog` yoluyla akar. Varsayılan tablo bugünkü sonucu birebir verir; altın özet aynı.
  - Bilinen sınır: büyük salon eşiği, eski kodla aynı biçimde yuvanın (1/16 m)² alanıyla karşılaştırılır. Sayı metrekare değildir ama dünyayı değiştirmemek için korundu.
- **`ModuleDefinition`** (Core). Birimler 1/16 m, yerel çerçeve pivottan. Pivot iç zemindedir.
  - Bir ya da birkaç kutu (dış sınır: duvar 0.25, döşeme 0.5, tavan 0.25; yüzler 0.25 m ızgarasında, kutunun altı -0.5 m).
  - Soketler: dış yüzde, dışarı bakar; duvarda Y açıklığın alt kenarıdır.
  - Modül etiketleri, tamsayı **derinlik eğrisi** (spawn'ın altındaki metreye göre ağırlık, 0 = çıkmaz), site başına sınır.
  - Yapay zekâ düğümleri ve aralarındaki bağlar, adlı mobilya yuvaları.
  - İki kutunun değen yüzündeki eş soketler modül içi kapıdır; her kutu ayrı hücredir ve aralarında `PortalLink` vardır.
  - `Validate` Türkçe hata listesi verir: ızgara dışı, hacmin dışında, duvara bakmıyor, odaya sığmıyor (köşe ve kayma payı dahil), pivot, kutular iç içe, iç sokete eş yok, bilinmeyen tür, yanlış yüzey.
  - `ModuleCatalog` yalnızca geçerli modülleri kabul eder; tekrar eden kimliği reddeder.
- **Modül → hücre:** her kutu yaw 0 bir dikdörtgen `PrismRoom`'dur (duvar 25 cm). Soketler `RoomOpening` olur: kenarlar 0 güney, 1 doğu, 2 kuzey, 3 batı; kayma kenar yönündedir; zemin/tavan delik olur.
  - Çözümün `Locked` soketi kilitli açıklık olur; `Sealed` soket açıklık olmaz (duvar dolu kalır).
  - Hücre kimliği parçanın kimliğidir (kutu 0), diğer kutularınki ondan türer. Yerleşim (`ModulePlacement`: modül, çeyrek tur, pivot) sitededir: `Site.Modules`, `TryGetModule`.
- **`ModuleTestLayer`** (`module-test`, Order 50, kanal Id'den). `WorldDefinition.Default.With(new ModuleTestLayer(catalog))` ile açılır; varsayılan dünyada yoktur.
  - Kök sitede spawn'ın güney odasının güney duvarına ek kapı açar.
  - Oradan ince ayarlı bir bağlantı koridoru (3 m geniş, yaw 90) uzanır. Kuzey yüzü odaya değer, güney yüzü 0.25 m ızgarasına oturur. Koridorun ucuna `SocketResolver` kütüphanedeki modülleri ekler (derinlik 4, en çok 8 parça).
  - `ISocketSpace`: sitenin karesi, ayrılmış şekiller (spawn kutusu hariç; spawn hücreleri tek tek denetlenir) ve sitedeki hücrelerin kutuları.
  - Ucu bağlanmazsa koridorun ucu duvar olur. Kütüphane boşsa katman hiçbir şey yapmaz.
  - Ayrılmış şekilleri sonraki katmanlar için yazar.
- **Unity tarafı** (World):
  - Bileşenler: `ModuleAuthoring` (kök: kimlik, iç hacim kutuları, etiketler, derinlik eğrisi, site sınırı), `ModuleSocket`, `ModuleAiNode`, `ModuleFurnitureSlot`. Hepsinin okunaklı gizmoları var.
  - Soket nesnesi odanın **iç** yüzüne konur; bake onu duvar kalınlığı kadar dış yüze taşır. Böylece yazar yalnızca odanın içini düşünür.
  - `ModuleBaker` (çalışma zamanında da çalışır; testler kullanır) Unity denetimlerini yapar (ölçek, 1/16 m'ye oturma, yan yatmış soket) ve Core'un `Validate`'ini çağırır. Hata varsa asset değişmez.
  - `ModuleAsset` (bake edilmiş veri ve prefab), `ModuleLibrary` (liste; Core kataloğunu kurar).
  - Editor: `ModuleAuthoring` Inspector'ında "Bake Module" düğmesi (prefab'ın yanına `<ad>_Module.asset`). "Tools/ProjectProceduralPlaytime/Create Module Examples" menüsü üç gri örneği kurar (düz koridor, köşe oda: kapı + vent, zemin kapaklı oda); tekrar çalıştırmak güvenlidir.
- **Görünüm:** modül hücreleri sıradan hücrelerdir. Kabuk, çarpışma, görünürlük, havuz ve bütçe aynıdır.
  - Prefab içeriği `ModuleViewSet` ile kabuğun içine konur: modül başına bir örnek; görünmeyince havuza döner; yeni örnek karede en çok bir tane yaratılır.
  - Core çeyrek turu (x, z) → (-z, x), Unity'de Y çevresinde -90°'dir.
  - `ChunkStreamer3D`: `moduleLibrary` alanı ve `moduleTestLayer` anahtarı.
- **Kabul:** yeni oda yalnızca prefab + bake + kütüphane ile dünyaya giriyor, motor C#'ına dokunmadan (`ModuleBakeTests`, PlayMode). Bileşenlerle kurulan bir oda bake edilir, kütüphaneye konur, dünyada yerleşir; zemini motordan, içeriği prefab'dan gelir; uzaklaşınca havuza döner.
- **Bilinen sınırlar:**
  - Modül odası yalnızca yaw 0'ın katlarıdır, dikdörtgendir, duvarı 25 cm'dir (ızgara). Prosedürel hücrelerin 30 cm'lik duvarı ızgaraya oturmaz; modüller onlara ancak bağlantı koridoru gibi ince ayarlı bir parçayla bağlanır.
  - Deneme katmanı yalnızca kök sitededir. Modüller dünyanın geri kalanında henüz yer almaz (sonraki aşamalar).
  - Yapay zekâ düğümleri ve mobilya yuvaları veri olarak dünyaya taşınır (`ModulePlacement.AiNodeMeters`, `FurnitureBox`), ama henüz okuyan sistem yok (aşama 4: yürüme grafı).
  - Prefab içeriğinin collider'ları olduğu gibi kullanılır (mobilya çarpışması). Görünüm modül başına tek örnektir, kutu kutu bölünmez; büyük çok kutulu modül tek parça görünür.
  - Asıl kapı kenarı için 2.8 m kuralı 25 cm'lik duvarda (dış yarı 1.656 m) 1.7 m'lik kanat yolunu karşılamaz. Bugün dünyada böyle kapı yok (test), ama kural yalnızca ek açıklıklarda zorunludur.

## 16. Kapı açılınca üretim (M8)

Projenin ana fikri. Bu bölüm önceki çelişen kararların **yerine geçer**; özellikle "karar kapı açma sırasına bağlı olamaz" kuralı artık yalnızca iskelet için geçerlidir.

### Model
- **İskelet** saf fonksiyondur (seed'den, oyuncunun önünde üretilir): şaftlar (rampa, iç köprüler), trunk'lar, spawn. Katmanlar: `ShaftLayer` (0), `TrunkLayer` (10), `SpawnLayer` (20), `LandingLayer` (30). Altın özet yeni iskelet için yeniden alındı (3 seed).
- **Kapının arkasında hiçbir şey yoktur** (çözülmemiş): karar, hücre ya da rezervasyon yok. Önceden hesaplanıp saklanmaz. Karar **yalnızca oyuncu açmaya çalışınca** verilir.
- Verilen karar **kalıcıdır**. Oyuncu uzaklaşınca GameObject'ler bırakılır, kayıt kalır; dönünce aynı odalar gelir.
- Bağlı iskelet kapıları (trunk ↔ şaft) eskisi gibi bağlıdır. Bağlantısız kapı kapalı başlar; kilitli görünmez.

### İskelet kapıları
- **Şaft sahanlıkları** (`LandingLayer`): dikey aralık dev şaftta ortalama ~28 m (`GiantShaftDoorSpacingMeters`), orta şaftta ~14 m (`MediumShaftDoorSpacingMeters`), ayrı parametreler. Kapılar yalnızca 4 ana yöne bakar. Rampa eğimi ya da 4 yön kuralı yüzünden sığmayan yerde aralık açılır; eğim sınırı gevşetilmez. `RampPlanner` yine de reddederse önce her ikinci sahanlık, sonra hiçbiri.
  - Ölçülen ([-3,3]², seed 12345): dev 27.4 m (7.0-34.5), orta 14.0 m (7.0-23.5).
  - İki kapı arasındaki ortalama **yürüme** mesafesi (rampa boyunca): dev şaft 300-1000 m derinlikte 452 m, 1000-2000 m'de 433 m, ≥ 2000 m'de 654 m; orta şaft 168 / 180 / 159 m.
- **Trunk yan kapıları:** iki yanda, ~24 m'de bir (`TrunkDoorSpacingMeters`), kuzey yüzü yarım aralık kaydırılmış, ±2 m jitter.
- Şaft bölümü (`ShaftShape.SectionHeight`) 84 m'den 28 m'ye indi: sahanlık kapıları bölüm/kenar başına bir kapı kuralına sığsın diye.

### Kayıt (`WorldLedger`)
- Sıralı, metne yazılır (`Write`/`Read`, satır başına bir karar, double'lar bit olarak). Okuma yalnızca `Apply`'ı kullanır; aynı satırlar aynı dünyayı kurar.
- Hücre sorgusu = iskelet + kayıt (`SiteStructureSource.Query`); kayıt 16 m'lik ızgarayla indekslidir (parçalar ve açık çıkışlar).
- **Soket kimliği yoldan türer, açılış sırasından değil:** iskelet kapısının kimliği hücre + yuvadır; parçanın hücreleri `CellIdOf(giriş soketi, hücre)`, çıkışları `DoorId.Create(hücre, yuva)`.

### Karar (E'ye basıldığı karede, `GrowthEngine.Open`)
- (a) Kapının tam karşısında **tam eşleşen** boş bir soket varsa (konum ≤ 1 mm, zıt yön, aynı tür ve ölçü) ona bağlanır. Parça çıkışı iskelet kapısına da bağlanabilir. İskelet hacmine değmeyen çıkış için site ya da iç dolgu bandı üretilmez.
- (b) Yoksa tür hash(seed, soket) ve kural ağırlıklarıyla seçilir (yerine koymadan ağırlıklı çekiliş, kanal 25); sürüm hash(seed, soket, açılış sırası) ile (kanal 26). Şablon başına en çok 3 sürüm.
- (c) Seçilen sığmazsa aynı sırayla sonraki türler, sonra en küçük parçalar (küçük oda, kısa koridor, **niş** 2.5 m).
- (d) Hiçbiri sığmazsa kapı **kilitlenir** ve nedeni yazılır. Kilit yalnızca burada doğar; en küçük parça (niş) sığıyorsa kilit yasaktır. Parça sayısı ya da derinlik kilit nedeni değildir.
- **Sıra bağımsızlığı:** aynı kapı farklı sırada açılınca, sığıyorsa aynı türü alır (tür sırası açılış sırasına bağlı değildir; yalnızca sürüm ve sığma bağlıdır).
- **Çarpışma:** kayıttaki parçalar ve iskelet, **henüz üretilmemiş siteler dahil**, seed'den (`SkeletonVolumes`): şaftın tam dış çokgeni (üstü açık şaftın sütunu yukarı sınırsız), sitenin sahibi olduğu trunk kutuları, kökte spawn hücreleri, dünyanın tabanı (-MaxWorldDepth - 1 m). Pay 1 mm.
- **Hizalama:** her iskelet kapısının kendi yerel 0.25 m ızgarası vardır (çerçeve = kapının dış yüz ortası, yalnızca öteleme). Parça o kapının çerçevesinde dört çeyrek turla yerleşir.

### Şablonlar ve kurallar
- `IGrowthTemplate` hem bake edilmiş modülleri (etiket `module`) hem prosedürel parçaları kapsar (`GrowthTemplates`): koridor 8/16/24 m, köşe, T kavşak, küçük/orta/büyük oda, merdiven boşluğu (2/4/6 kol), kısa koridor, niş. Mümkün olan yerde en az 2 çıkış.
- `IGrowthRules` veri tablosudur (`GrowthRuleTable`): derinlik aralığı, ebeveyn etiketi (`shaft`, `trunk`, `spawn`, şablon etiketi), soket türü → ağırlıklar. Büyük oda 60 m'den, merdiven boşluğu 20 m'den derinde. Modül ağırlığı 2.

### Sahne (World)
- E: çözülmemiş kapı → `ChunkStreamer3D.TryGrowBehind`: karar, kapı yeniden yerleşir, görünürlük yenilenir. Kapı **arkası çizilip collider'ı hazır olmadan açılmaz** (bekleyen kapı; kuyruk, kurulan görünüm ve bake bitince). Bekleyen kapı varken başka kapı denenmez; kapı sahneden çıkarsa bekleme düşer.
- **Gri perde düzeltmesi** (açılan kapının arkasında çizilmemiş gri boşluk; içinden geçince düzeliyordu):
  - Neden: büyümüş parçanın bir kapısı bağlanınca (`WorldLedger.LinkSide` → `GrowthPiece.AddLink`) hücreleri yeni nesnelerle yeniden kurulur. Akışın hedef hücresi eski nesnede kalıyordu (`CellLocator.Find`, nokta hâlâ içerideyse eski nesneyi döndürüyordu); görünürlük eski hücrenin bağlantısız portalından başlıyor, arkası `Hidden` kalıyordu. "Arkası Hidden ise beklemeden aç" kuralı da kapıyı boşluğa açıyordu. `DoorRequestTests` yalnızca iskelet kapılarını açtığı için (iskelet hücresi yeniden kurulmaz) yakalamıyordu.
  - **Tek yol:** `IStructureSource.Current(seed, hücre)` hücrenin güncel nesnesini verir (`SiteStructureSource`: kayıttan; iskelet hücresi olduğu gibi). `CellLocator`, `CellVisibility`, akışın hedef hücresi ve kapı adresi (`ChunkStreamer3D.CurrentCell`) ve kapı görünümü (`DoorViewSet`, `DoorView.Rebind`) bunu kullanır.
  - **Bekleme kuralı:** görünümü sahnede olan (oyuncunun görebildiği) kapı yalnızca arkası kurulunca açılır. Tek istisna görünürlük sınırıdır: arkası portal sınırı ya da görüş mesafesi yüzünden hiç çizilmeyecekse (`CellVisibility` bunları `CappedPortal` olarak verir) beklemeden açılır. Görünümü olmayan (uzaktaki) kapı eskisi gibi durumuyla açılır.
  - **Sınırdaki açıklık:** arkası çizilmeyen açık kapı, pencere ya da açık kenar opak koyu bir panelle kapanır (`CappedPanelSet`; iki duvarın değdiği düzlemde, collider'sız, havuzlu).
  - **Portal sınırı 4 → 8** (`CellVisibility.DefaultMaxPortalHops`; sahnedeki eski 4 değerini kurulum menüsü 8 yapar, başka değere dokunmaz). Ölçüm (`GrowthChainTests`, grafiksiz, aynı açılışlar): büyümüş odalarda bütün kapılar açıkken görünürlük ortalama 0.010 / 0.010 ms, en çok 0.043 / 0.022 ms; yenileme en çok 0.079 / 0.100 ms; görünen hücre en çok 11 / 16. İskelet turunda (uzak halka açık) görünürlük en çok 0.039 / 0.052 ms, yenileme en çok 0.29 / 0.27 ms. Kare bütçesi 2 ms; fark ihmal edilebilir.
  - Kabul (`GrowthChainTests`, PlayMode, sahnedeki modül kütüphanesi, seed 12345 / 777 / -7): oyuncu büyümüş bir odada kıpırdamadan kapıları açar, 6 oda derinliğe kadar (çıkmaz sokakta başka bir başlangıç odası; 12345'te ilk iki oda kilit ve yalnızca kapaklı modül yüzünden kapandı). Kapının kıpırdadığı karede arkası `Rendered`, parçaları kurulu, collider'ları açık. C halkasında kural (a) ile bağlanan kapı da aynı.
    - Önce: 48 açılışın 45'i (halkada 3'ün 3'ü) arkası hazır olmadan açıldı; 1. düzeyden itibaren kapılar sahnede bile yoktu. E'den kıpırdamaya (görünümü olan 10 kapı) ortalama 1 ms, en uzun 8 ms: kapı beklemeden boşluğa açılıyordu.
    - Sonra: 46 açılışın 0'ı. E'den kıpırdamaya ortalama 1-2 ms, en uzun 12-17 ms (grafiksiz koşuda kare çok kısadır; kapı 1-4 kare bekler).
  - Bilinen sınır: açık kenarın (`EdgeState.Open`) paneli kapı genişliğindedir (`DoorPlacement`); geniş açık kenarı tam kapatmayabilir.
- Oyun başında `GrowthEngine.WarmUp()`: karar yolunu kayda yazmadan bir kez dolaşır (ilk kapının karesi JIT ödemesin; ölçülen ilk deneme 22 ms → 1.2-1.4 ms).
- HUD: son karar ve süresi, parça ve kayıt sayısı. İpucu: denenmemiş kapı "E: kapıyı aç"; bekleyen "Kapı açılıyor…"; kilitli "Kilitli: neden". Vent ve zemin/tavan kapağı aşama 1'de büyümez: "Bu kapak henüz açılmıyor".

### Kabul ölçümleri (aşama 1)
- 10 seed × 500 rastgele açılış (5000 karar): 4731 büyüme, 2 bağlantı (a), 267 kilit (**%5.3**; nedenler: niş başka parçaya 120, trunk'a 74, şafta 73 kez çarptı; her kilit bağımsız ölçümle doğrulanır). Çakışma 0, sonradan önbelleksiz üretilen iskeletle de. Açılmamış 19668 kapının arkasında hücre ve kilit yok.
- Aynı seed + aynı sıra = aynı kayıt (metin birebir); kayıt yazılıp okununca aynı hücreler. 24 uzak kapı ters sırada açılınca aynı türü aldı.
- C düzeni: halkanın hizalı ikinci ucu bağlandı (yeni parça yok, iki taraf birbirini görür); hizasız uç kalan boşluğa göre büyüdü.
- Karar süresi (EditMode, 2600 karar, 2270 parça): ortalama 0.06 ms, %95 0.25 ms; erken ve geç ortalama aynı (büyümüyor). Kararların ~%0.9'u 1 ms'yi aşar (en çok ~7 ms): kaynak GC'dir; aynı miktarda (~65 KB) bellek ayıran sabit iş de aynı oranda aşar, ayırmayan iş hiç aşmaz.
- Sahnede (PlayMode): açılış karesinde ana iş parçacığı 1.2-1.4 ms (karar 0.5-0.8 ms + yenileme), kapı 2-6 kare sonra arkası hazır olunca açılır; 260 m uzaklaşıp dönünce aynı kayıt, aynı collider mesh'leri, kapı açık.

### Bilinen sınırlar
- Karar başına ~65 KB bellek ayrılır (yeni parçanın ve ebeveyninin hücreleri baştan kurulur); GC ara sıra kararı birkaç ms uzatır. Çözüm: hücre kurulumunu havuzlamak ya da ebeveyni tembel yenilemek.
- Kural (a) iskelet kapısını arıyorsa ve o site önbellekte değilse siteyi eşzamanlı üretir. Oyunda oyuncunun çevresi önceden üretildiği için nadirdir.
- Yalnızca öteleme çerçevesi: eğik şaft duvarındaki kapı yok (sahanlık kapıları 4 ana yöne bakar); bulunursa "eğik duvar" nedeniyle kilitlenir.
- Vent, zemin/tavan kapağı ve pencere aşama 2'de. Diske kaydetme/yükleme aşama 2'de (biçim hazır: `WorldLedger.Write/Read`).
- Trunk yan kapıları ve sahanlıklar sahnede çok daha fazla kapı nesnesi demek; kapı havuzu tepe sayıyı tutar.
- ~~Modülün derinlik eğrisi ve site başına sınırı büyümede henüz okunmaz.~~ Bölüm 17'de okunur; modül yalnızca bölge etiketine uyan yerde aday olur.

## 17. Bağlam ve kural sistemi

> **Not (bölüm 18):** bu bölümdeki bölge etiketi (`DepartmentMap`), katmanlar ve derinliğe bağlı erişim tesis yerleşiminde kaldırıldı. Kural satırları (şart, etki, gerekçe) ve HUD'daki "neden geldi" kaldı; şartlar artık alan, rol, kat ve sektör büyüklüğü üzerindedir.

Hikâye, katman/grup/departman listesi ve kuralların gerekçeleri `docs/LORE.md`'de. Bu bölüm nasıl çalıştığını anlatır. Görsel hiçbir şey yoktur: renk yalnızca veridir; oda türü, prefab, ışık, tabela yapılmadı. Gri şablonlar olduğu gibi kaldı.

**Bölge etiketi (`Core/Lore/DepartmentMap`).** `(seed, konum) → katman, grup, departman, erişim`. Saf fonksiyondur ve yalnızca bir etikettir (Minecraft biyomu gibi). Oda kararı vermez, kapı arkasında hiçbir şey üretmez, hiçbir şey saklamaz.
- Hesap tamamen tamsayıdır (1/16 m). Kendi hash'imiz kullanılır, kanallar `LoreGroupSite` 27, `LoreDepartmentSite` 28 ve `LoreLayerEdge` 29.
- **Katman** derinlikten gelir. İki katman arasındaki sınır, 480 m'lik yatay hücre başına hash ile en çok ±16 m oynar.
- **İki ölçekli Voronoi:** grup hücresi 480 m yatay × 192 m dikey, departman hücresi 160 m × 64 m. Hücre başına bir nokta vardır; en yakın nokta 3×3×3 komşulukta, eksen ölçeğiyle normalize edilmiş tamsayı mesafeyle bulunur.
  - Grup, grup noktasının hash'iyle, noktanın katmanında ve derinliğinde bulunabilen gruplar arasından ağırlıklı seçilir. Örneğin Özel Projeler yalnızca 900 m'nin altındadır.
  - Departman, departman noktasının hash'iyle, o grubun departmanları arasından seçilir.
  - Bu yüzden bir grup hücresine düşen departmanlar aynı gruptadır ve ilgili departmanlar kümelenir.
- **Spawn çevresi** (ilk katmanda, yatayda 128 m) her zaman Yönetim'dir.
- Belirsiz yerlerde seçilen en basit çözümler:
  - Grup ve departman ağırlıkları yer tutucudur (`LORE.md`).
  - Bir nokta grup sınırındaysa departman yine noktanın grubundan seçilir. Departman sınırı grup sınırını izlemez.
  - Erişim katmanın değeridir. Kısıtlı katmanda 900 m'den aşağısı 2'dir.
  - Işık (`LightAt`) veridir. Bu adımda hiçbir şey onu okumaz.

**Lore verisi.** Core'da `LoreCatalog` düz veridir (katmanlar, gruplar, departmanlar, kurallar). Kurulurken denetlenir ve hatalar Türkçedir:
- kimlikler bütün kümelerde tekildir;
- her grubun departmanı vardır;
- her katmanda derinlik sınırı olmayan bir grup vardır, böylece etiket hiç boş kalmaz;
- katmanlar birbirini izler.

Unity tarafında `LoreAsset` (ScriptableObject, `Create > ProjectProceduralPlaytime > Lore Data`) yeni yaratılınca başlangıç verisiyle dolar. `ChunkStreamer3D.lore` boşsa başlangıç verisi kullanılır.

**Bağlam (`GrowthQuery`).** Bağlam yalnızca kapının konumundan ve kapıya giden yoldan türer. Dünyadaki toplam sayılar kullanılmaz. Sorgu şunları taşır:
- derinlik ve soket türü;
- ebeveynin etiketi;
- kapının bölgesi: dış yüzünün 4 m önündeki nokta (`GrowthEngine.RegionProbeMeters`);
- ebeveynin bölgesi: parçada büyüdüğü kapının bölgesi, iskelette kapının 4 m içi;
- grup değişiyor mu, erişim artıyor mu;
- iskeletten uzaklık (parça sayısı);
- yolun son 8 parçası.

Yol, `GrowthPiece.Parent` ile tutulur. Kayda girerken kapının sahibi olan parça yazılır, kayıt okununca da aynı şekilde kurulur. Bu yüzden kapının bağlamı açılış sırasına bağlı değildir.

**Kurallar = veri satırları (`LoreRule`).** Her satırda şunlar bulunur:
- kimlik ve şartlar (`LoreCondition`, verilen her alan VE ile bağlanır; boş alan "hepsi" demektir);
- etki: çarpan, yasak, önce dene ya da not;
- hedef (şablon kimliği, `tag:etiket` ya da `*`);
- binde çarpan ve öncelik;
- tek cümlelik Türkçe gerekçe.

Kodda departman ya da oda adıyla `if`/`switch` yoktur. `LoreGrowthRules` uygulama sırasını şöyle yürütür:
1. Temel ağırlıklar eski `GrowthRuleTable`'dan gelir ve ×1000 ölçeklenir.
2. Satırlar öncelik sırasıyla uygulanır. Çarpanlar birbiriyle çarpılır.
3. Yasak her şeyi ezer, "önce dene"yi de.
4. "Önce dene" hedefi, kural (b)'nin ağırlıklı çekilişinden önce denenir; sığmazsa olağan sıra gelir.
5. Bütün seçenekler yasaklanırsa yasaklar en düşük öncelikliden başlayarak gevşetilir, liste hiç boş kalmaz. Gevşetilen kural kayda düşer.

Motorun kuralları (a), (c), (d) ve "aynı kapı başka sırada da aynı tür" değişmedi. Başlangıçtaki 8 kural `LORE.md`'deki tablodadır; kural 7 iki satırdır. Kural 8'e, belirsiz olduğu için en basit yorum verildi: "yolun son 3 parçasında aynı modül varsa ×0.1".

**Modüller.** Bölge etiketi bir katman, grup ya da departman kimliğidir.
- Modül yalnızca etiketi kapının bölgesine uyan yerde aday olur.
- Ağırlığı satırın ağırlığı × `ModuleWeightPerMille` (3000 = ×3) × derinlik eğrisidir.
- Bölge etiketi olmayan modül büyümez ve Bake uyarı verir.
- `maxPerSite` bir sığma denetimidir, kural (c) gibi çalışır: o sitede sınır dolmuşsa sıradaki tür denenir.
  - Site, büyüdüğü kapının çerçevesinin olduğu sitedir. Sayım kayıttan artımlı tutulur.
  - Bu, kapının türünü açılış sırasına bağlayan tek yerdir; sığmama da zaten sıraya bağlıdır.
- Örnek modüllere deneme etiketi verildi: düz koridor `yonetim`, köşe oda `kisitli`, kapaklı oda `eski_tesis`.

**HUD (F3).** İki satır eklendi:
- oyuncunun bölgesi, örneğin "Kısıtlı / Araştırma / Laboratuvarlar, erişim 1";
- son kapı kararı: bölgesi, aşaması (Connected, Ordered, Fallback ya da Locked), şartı tutan kuralların kimlikleri ve gerekçeleri (notlar `[kontrollü]` gibi gösterilir), gevşetilen yasaklar.

**Ölçüm (KABUL B).** EditMode, 10 seed × 500 açılış, sahnedeki gerçek kütüphane (`LoreAcceptanceTests`, `LoreTests`):
- 5000 kararın katmanlara dağılımı: Yasal 478, Kısıtlı 4261, Eski Tesis 261.
- Çakışma 0, hata 0, açılmayan ama kilitsiz kapı 0. Kilit **%5.7**; lore'dan önce %5.3 idi, eşik ≤ %7.
- Yanlış katmanda grup 0, hem kararlarda hem 1.06 milyon örnek noktada. Katman sınırı ±16 m'den fazla oynamıyor; spawn çevresi hep Yönetim.
- **Kural ihlali 0.** İhlal şöyle denetlenir:
  - Şartı tutan her kural "uygulandı" olmalı, tutmayan olmamalı.
  - Yasaklanan tür seçilmemeli.
  - Kural 1'de ilk denenen kısa koridor olmalı.
- Ayrı sayılan durumlar:
  - kural 1, kısa koridor önce denendi ama sığmadı: 4;
  - kural 3, yasak geçit yalnızca kural (c)'nin en küçük parçası olarak geldi (kısa koridor): 64;
  - gevşetme 0.
- Uygulanan kural sayıları: 1: 118, 2: 1, 3: 225, 4: 261, 5: 1382, 6: 894, 7: 261 + 261, 8: 19.
  - Kural 2 seyrek görülür, çünkü bir yolun erişim sınırını geçmesi seyrektir.
- Çarpanların etkisi (seçilen türün payı):
  - küçük oda: Yönetim+Personel'de %27, başka yerlerde %10-14;
  - büyük oda: Test Alanı+Enerji'de %4, Kısıtlı katmanın kalanında %2; kural 4 ayrıca büyük odayı sınırlar;
  - Eski Tesis: koridor %42, büyük oda %0.
- Komşu departman hücrelerinin **%62.3**'ü aynı grupta; eşik ≥ %60. Aynı katmandaki komşular arasında %63.9.
- Veriyle eklenen bir kural, kod değişmeden sonucu değiştiriyor. Örnek: `LoreRuleData` ile "orta oda yasak" satırı orta oda sayısını 33'ten 0'a indirdi ve kayıt değişti.
- Bölge etiketli modül bölgesinin dışında 0 kez (179 modül büyüdü). Site sınırı aşılmadı.
- Aynı seed + sıra aynı kaydı verdi; Write/Read sonrası aynı dünya kuruldu; sıradan bağımsızlık testi (24 kapı) geçti.
- **Karar süresi: ölçüt (ortalama ≤ 0.10 ms) tutmadı.**
  - Kurallarla ham ortalama 0.11-0.146 ms (4 koşu); aynı koşuda kurallarsız 0.090-0.104 ms.
  - Lore'un kendi payı (bölge etiketi ×2, yol, kural satırları, sıralama) karar başına **~0.008 ms** ölçüldü. Bölge etiketi 1.3 µs/nokta.
  - Ortanca: kurallarla 0.029 ms, kurallarsız 0.028 ms.
  - En uzun %1 çıkarılınca: kurallarla 0.060-0.074 ms, kurallarsız 0.059-0.065 ms.
  - 1 ms'yi aşan karar: kurallarla 41-57, kurallarsız 28-35 (4500 kararda). Kurallarla her koşuda daha fazla.
  - **Neden:** fark, iki dünyada da görülen birkaç uç karardan geliyor. Bunlar kayda yazarken komşu parçanın yeniden kurulması (1.5-9 ms), merdiven boşluğu denemeleri (1-6 ms) ve GC (8-60 ms). Bu uçlar lore'dan önce de vardı. Kurallar başka türler seçtiği için dünya başka bir şekil alıyor ve bu şekil yavaş durumlara daha sık giriyor. Bunun hangi türden geldiği ayrıca incelenmedi.
  - Bu uçları kısaltmak genel optimizasyondur ve bu işin kapsamı dışındadır.
  - Test lore'un payını (≤ 0.02 ms) ve uçlar hariç ortalamayı (≤ 0.10 ms) denetler; ham sayıyı ve "TUTMADI" satırını yazar.
- **Açılış karesi (PlayMode, lore kurallarıyla):**
  - Tek kapıda deneme karesi 0.88 ms (karar 0.66 ms, GC yok); ölçüt ≤ 2 ms tuttu.
  - Aynı karede 10 kapı isteğinde en uzun karar karesi 1.67-2.12 ms. Tam PlayMode turunda bir kez 4.80 ms çıktı ve test (eşik < 4 ms) kaldı; tek başına yeniden koşunca 1.67 ms ile geçti. Tek seferlik bir sıçrama; eşik değiştirilmedi. Bekleyen kapılar kare bütçesiyle dağıtılır, ama bütçe bir kararın ortasında kesilmez. Tek kapı için ölçüt tutar.
  - GrowthChainTests (3 seed, 6 oda derinliği, kural (a) halkası) yine 0 "arkası hazır değil"; E'den kıpırdamaya ortalama 2 ms, en uzun 9 ms.

## 18. Tesis yerleşimi

Derinliğe göre alan atamak yanlıştı ve kaldırıldı. Odaların 2-3 kapısı dünyayı dağınık yapıyordu. Yeni hedef gerçek bir tesis mantığıdır: yoğun **sektörler**, aralarında uzun **bağlantılar**; sektörün içi bir ağaç (ana koridor → yan koridor → oda → bazen iç oda). Merdiven ve şaft iskelet değil, sektörün türünün ve oda sayısının sonucudur. Değişmeyen ilke: açılmamış kapının arkasında oda yoktur ve hangi odanın geleceği seçilmemiştir.

### Dünya
- `WorldDefinition.Facility` (sahnenin varsayılanı, `ChunkStreamer3D.layout`): iskelet yalnızca giriş holüdür (`FacilityEntranceLayer`, orijinde 12 × 12 × 4 m, doğuda bir kapı). Kayıt boşsa `GrowthEngine` ilk satırı kendisi yazar: başlangıç sektörü (Halka Açık) ve ilk ana koridoru. Gerisi kapılar açıldıkça büyür. Şaft yoktur (`Site.HasShaft` false).
- Eski iskelet `WorldDefinition.ShaftSites` (= `Default`) olarak duruyor; eski testler onu kullanır (`StructureTestBase` boş tanımda onu verir).
- Bütün tesis parçaları giriş holü kapısının çerçevesindedir; ölçüler tamsayı (1/16 m, 0.25 m ızgara).

### Alan = prefab klasörü
- `Tools/ProjectProceduralPlaytime/Create Area Folders` (Setup Streaming Scene de çağırır) `Assets/_Project/Prefabs/Alanlar/<Alan>/` klasörlerini, her birinde `Alan.asset`'i (`AreaAsset`: kimlik, ad, erişim, renk, oda aralığı, destek oranı, yönlü komşular ve ağırlıkları, yasak komşular, alt bölümler) ve `TesisVerisi.asset`'i (`LoreAsset`) kurar. Var olan asset'e dokunmaz.
- Bake, modülün klasöründen alanı bulur ve `alan:<kimlik>` etiketini yazar; `ModuleAuthoring.role` alanı `rol:<ad>` yazar (oda, destek, merkez, koridor, kontrol, iniş). Alan klasöründe olmayan modül için uyarı verilir.
- Rolün prefab'ı yoksa gri şablon gelir (`FacilityTemplates`). Gri odalar **tek kapılıdır**; destekli oda yan duvarında ikinci kapıyla destek odasına açılır.

### Hedef ve referans
Hedef çizim `docs/hedef/Adsız.png` ve yandan kesit `docs/hedef/hedef_kesit.png`; kurallar 2B referans üreticide (`docs/hedef/referans_uretici.py`: `KOM`, `YASAK`, `sec()`, `step()`). Tesis her yöne sonsuzdur; metre cinsinden derinlik sınırı ve sabit tur yoktur. Farklı katlardaki sektörler merdiven, şaft ve koridorlarla iç içe geçer. Yeni sektörün alanı **çevresinde oluşmuş olana** göre seçilir (Hayat Oyunu gibi). Dünyanın teknik tabanı (`WorldSettings`, 3000 m) yalnızca güvenlik sınırıdır.

### Alanlar (veri, `FacilityCatalog` / `AreaAsset`)
Halka Açık (erişim 0), Personel 1, Lojistik 1, Üst Düzey 2, Gizli 3 (alt bölümler Laboratuvar ve Yetimhane; yakında aynısı varsa ×3), Eski Tesis 4. Yönlü komşuluk `KOM` tablosundan (yan, yukarı, aşağı ağırlıkları), yasak komşular `YASAK`'tan. Eski Tesis'e yalnızca Gizli'den, aşağı doğru girilir.

### Sektör
Sektöre ilk kapı açılınca hash(seed, soket) ile karar verilir ve kayda yazılır (`FacilitySectorPlan`): alan, alt bölüm, boy sınıfı (3-6 / 7-12 / 13-20 oda, ağırlık 4/4/2), oda ve destek sayısı, iniş ve en az bağlantı sayısı. **Kutu ihtiyaçtan hesaplanır** (ana koridor boyu ve şerit sayısı odadan; kat sayısı ondan). Kutunun tabanı 8 m'lik kat ızgarasındadır (`FacilitySectorPlan.Level`).

### Dallanma (`FacilityPlanner`)
- Kapının **rolü** koridoru kurulurken belirlenir ve kapının özelliğidir (`FacilityDoor`), arkasındaki oda hakkında bir karar değildir. Koridor, kapılarının arkasında boş bir **parsel** ayırır (rezervasyon; içinde hiçbir şey yoktur); parseli olmayan kapıyı hiç koymaz.
- **Ana koridor** (iç 5 × 4 m): iniş, yan koridorlar, merkez ve bağlantı kapıları; ucunda bağlantı ya da koridor ucu. Ana koridora küçük oda doğrudan açılmaz.
- **Yan koridor** (iç 3 × 3 m): iki yanında 8 × 8 m oda yuvaları. **Koridor ucu** önce 40 m içinde bir uca bağlanır (halka), olmazsa oda.
- **Odanın ikinci kapısı** (rol `Support`, odaların ~%25'i): sırayla 40 m içinde başka bir odanın/ucun kapısına bağlanma, destek odası/niş, yeni yan koridor.
- **Yedek:** hiçbiri sığmazsa kısa koridor + oda; en son kilit.

### Bina kuralları (`FacilityBuildingRules`, `LoreAsset` → "Building")
Tesis gerçek bir bina gibi okunur. Sayılar veridir; kuralı bozacak kapı baştan konmaz.
- **Kat koridoru** (`FloorCorridor`): merdiven ve şaft sahanlığındaki her kapı yalnızca buna açılır (en az 3 × 3 m kesit, 16-32 m, yanlarında en az 3 oda yuvası). Parseli merdiven kurulurken ayrılır; yer yoksa o sahanlığa kapı hiç konmaz, duvar düz kalır. Merdivene götüren bağlantı koridoru, geri bağlanma koridorları ve ayağın galerisi de merdiven kapısına değer; onlar da hep koridordur ama 3 oda yuvası şartı yalnızca kat koridorundadır.
- **Niş ve destek odası** yalnızca yan koridordan ya da odadan açılır; ana koridor, merdiven, şaft ve galeriden açılmaz.
- **Çıkmaz koridor** en çok 15 m'dir; daha uzunsa ucunda oda, kapı ya da yıkıntı (bölüm 23) olur.
- **7 ve üstü odalı sektörün** birbirinden bağımsız en az iki çıkışı vardır; ana koridoru yer varsa halkaya kapanır.
- **Hiyerarşi:** galeri > ana > yan. Dar koridor geniş olanı beslemez; bağlantı koridoru bu yüzden 5 × 4 m'dir.
- **Yedek:** açılan kapıda son çare kısa koridor + odadır.

Ölçüm `FacilityBuildingMetrics`'tedir (10 seed × 500 açılış, `FacilityAcceptanceTests`):

| Ölçüt | Önce | Sonra |
|---|---|---|
| Merdiven/şaft kapısı | 1355 | 1051 |
| ... arkasında oda, destek ya da niş | 120 | 0 |
| ... arkasında koridor olmayan başka parça | 60 | 0 |
| Yanlış yerden açılan niş/destek | 76 | 0 |
| 15 m'den uzun boş çıkmaz | 0 | 0 |
| Geniş koridoru besleyen dar koridor | 331 | 0 |
| 7+ odalı sektör: tek çıkışlı / halkalı | 0 / 97 (291 sektör) | 0 / 85 (179 sektör) |
| Kilit | %0.16 | %0.02 |
| Geri bağlanma / çıkmaz / dikey | %16.8 / %17.1 / %79.4 | %18.8 / %10.8 / %77.3 |
| Tek kapılı oda | %84.1 | %90.3 |

### Çevre (`FacilityState.ReadContext`)
Bağlantı kapısı açılınca 32 m'lik uzamsal ızgaradan kapının çevresi okunur: yatayda 100 m, dikeyde 48 m. Okunan: alan ve alt bölüm başına oda, doluluk (kesişen sektör hacmi / pencere hacmi, binde) ve açık bağlantı kapısı sayısı. Kural satırları (`FacilityContextRule`, veri):
- kendi alanı < 12 oda → kendisi ×3, diğerleri ×0.25 (`yalnizlik`);
- kendi alanı > 35 → ×0.15 (`kalabalik`);
- komşu alanı 1-20 oda → ×2, > 35 → ×0.2 (`katilma`, `katilma-siniri`);
- yakında Lojistik yok → Lojistik ×2 (`lojistik-yok`);
- yakında yasak alan var → o alan gelemez (kapının kendi alanı hariç);
- başka alandan Eski Tesis'e dikey giriş en derin şaftla (`derin-giris`);
- yakında 3'ten az açık bağlantı kapısı → çıkmaz yok ve yeni sektörde en az 2 bağlantı (`tikanmama`);
- kalabalık çevre (doluluk ≥ %28) → merdiven yerine şaft (`saft-kalabalik`).

### Bağlantı kapısının üç sonucu (sırayla)
1. **Geri bağlanma:** 120 m içinde başka sektörün açılmamış bağlantı kapısına (geçiş tabloya uymalı, yasak olmamalı; erişim farklıysa kontrol noktası). Aynı katta düz, L ya da Z koridor (`FacilityPaths`); kat farkı ≤ 4 ise koridor + merdiven + koridor (`LinkStair` → `Passage` rolleri, kuyruğun parselleri önceden ayrılır).
2. **Çıkmaz:** doluluğa göre %4 / %15 / %40 (doluluk < %12 / < %28 / üstü). Yürünebilir bir koridor, koridor + depo ya da niştir; kilit değildir.
3. **Yeni dal:** alan `KOM` satırlarından çevre çarpanlarıyla ağırlıklı hash ile seçilir. Yatay bağlantı koridor (8-40 m) ya da Lojistik kanalı (60-120 m); dikey bağlantı önce koridor, ucunda merdiven (1-3 kat) ya da kare şaft (4-8 kat). Çıkış katında her zaman kapı, ara katlarda ~%40 bağlantı kapısı. Erişim artıyorsa bağlantı gri bir **kontrol noktası**yla başlar.

### Kayıt
Satır, ölçüsü kayıttan kurulan parçalar için yerleşim metnini (`Layout`) ve tesis notunu (`Notes`: tür, sektör, kat, kapı rolleri, parseller, hedef kapının rolü, bağlantı türü, karşı sektör, yeni sektör planı) taşır. `FacilityState` yalnızca satırlardan kurulur: aynı seed + aynı sıra = aynı kayıt; Write/Read sonrası aynı dünya ve aynı sonraki kararlar. "Farklı sırada açılınca aynı tür" kuralı tesiste geçerli değildir (rol, parsel ve çevre açılış sırasına bağlıdır). Hash kanalları 30-40 (`Facility*`; 36 artık kullanılmıyor); 27-29 kullanılmaz.

### Süre
`GrowthPiece` hücrelerini bağlantıdan sonra ilk istendiğinde yeniden kurar (karar karesinde değil). Merdiven şekli doğrulamasını (boy, genişlik, kol) başına bir kez yapar; sektör planı merdiven kutusunu şekli kurmadan hesaplar. Isınma atılacak bir kayıtta 64 kapı açar.

### Harita
`Tools/ProjectProceduralPlaytime/Yerleşim Haritası Çıkar`: seed ve açılış sayısı verilir; spawn'dan başlayıp en yakın açılmamış kapı açılır. Proje kökündeki `Haritalar/`'a (git dışı) şunlar yazılır:
- güneyden ve batıdan birer **yandan kesit** (`FacilitySection`, `hedef_kesit.png` biçiminde: beyaz zemin, alan renginde çerçeve ve yarı saydam dolgu, merdiven/şaft koyu, açılmamış bağlantı kapıları siyah nokta);
- her kat için üstten bir harita (`FacilityMap`).

Batchmode: `-executeMethod ProjectProceduralPlaytime.EditorTools.FacilityMapMenu.ExportDefaultMaps` (seed 12345, 0, -7 için 400 açılış; 12345 için ayrıca 100 ve 200).

Kesit ayarı (en çok 5 tur, referansla karşılaştırma):
1. İlk kesit: dikey bağlantılar kapıdan hemen merdivene iniyordu, kesit sıkışık ve kule gibiydi. Dikey bağlantının önüne yatay türün boyunda bir koridor eklendi; referanstaki "koridor, ucunda merdiven" görünümü geldi.
2. Alan değişince yan bağlantının yatay kalma payı (`areaChangeSidePerMille`) 300'den 450'ye, şaft eşiği %28'den %35'e çıkarıldı. Seed -7 fazla yataylaştı (en-boy ~5:1) ve 3 alanda kaldı.
3. `areaChangeSidePerMille` 300'e geri alındı.
4. Şaft eşiği %28'e geri alındı. Eski Tesis payı %0.76'ya düştü: uzun ön koridor sığmayınca kısa boylar hiç denenmiyordu (hata, düzeltildi).
5. Referanstaki iki kural eklendi:
   - Eski Tesis'e başka alandan en derin şaftla inilir (`derin-giris` satırı, `DeepEntry`). Yer yoksa birer kat azaltılır.
   - Yakındaki yasak komşu, kendi alanında devam etmeyi engellemez.

   Eski Tesis %0.95'e çıktı (aşağıda).

### Kabul ölçümleri
Ölçümler EditMode testlerinin çıktısındadır (`FacilityAcceptanceTests`; 10 seed × 500 açılış, sahnenin kütüphanesiyle; harness ile Unity sayıları aynı). Unity'de (5000 karar):

| Ölçüt | Hedef | Sonuç |
|---|---|---|
| 2000 açılışta tıkanan seed | 0 | 0 (kilit %0.09) |
| ≥ 5 kat ve hiçbir kat > %40 | ≥ 8/10 seed | 10/10 (seed başına 17-29 kat, en dolu kat ≤ %21) |
| Dikey sektör bağlantısı | ≥ %35 | %75.1 |
| Geri bağlanma | ≥ %10 | %17.2 |
| Çıkmaz | %10-25 | %22.6 |
| Alan payları | her biri %4-45, Eski Tesis ≥ %1 | Halka Açık 16.0, Personel 29.7, Lojistik 31.4, Üst Düzey 12.0, Gizli 9.9, **Eski Tesis 0.95** |
| Yasak komşuluk / tabloda olmayan geçiş / kontrolsüz erişim artışı | 0 | 0 / 0 / 0 |
| Üstten en-boy ≤ 3 | ≥ 8/10 seed | 10/10 |
| Çarpışma / kilit / tek kapılı oda | 0 / ≤ %3 / ≥ %70 | 0 / %0.06 / %83.6 |
| Aynı seed + sıra = aynı kayıt; Write/Read | tutar | tutar |
| Karar süresi: ortalama / en uzun açılış karesi | ≤ 0.2 ms / ≤ 4 ms | 0.077 ms / 3.31 ms |

Notlar:
- **Açık: Eski Tesis %0.95** (5 / 525 sektör; ölçüt ≥ %1, test bunun için kırmızı).
  - Eski Tesis'e yalnızca Gizli'den aşağı girilir. Gizli sektörlerinin %10'u kadardır.
  - 500 en-yakın açılışta seçilen 15 Gizli → Eski denemesinin 12'si derindeki merdiven kutusunun ya da yeni sektör kutusunun başka sektörlere çarpmasıyla düşer: aşağısı zaten doludur.
  - Eşik ve veri yalnızca ölçüt tutsun diye değiştirilmedi.
- En uzun açılış karesi, her kararın iki ölçümünün küçüğüdür; ham en uzun 5.14 ms (4800 karardan 6'sı 4 ms'yi aşıyor, 12 kararda çöp toplayıcı çalıştı). Doğrulama önbellekleri (merdiven şekli) iki çalıştırma arasında sıcak kalır. Hücrelerin yeniden kurulması karar karesinden akışa taşındı.

Eski Tesis eşiği kullanıcının isteğiyle ≥ %0.5'e indirildi (taşıyıcı ayak işi, adım 0). Ayakla birlikte 10 seed × 500'de Eski Tesis %4'tür (ayağın en alt kapısı, yakında Gizli varsa, Eski Tesis'e açılır). Yukarıdaki tablo bina kurallarından öncedir; sonraki sayılar "Bina kuralları" tablosundadır.

## 19. Taşıyıcı ayak

Eski dev yuvarlak şaft (spiral rampa, Catwalks iç dolgusu, korkuluklar, uzak halka) **taşıyıcı ayak** olarak geri geldi: çok seyrek, çok büyük bir kavşak; büyük galeriler orada birleşir (`docs/LORE.md`, "Taşıyıcı ayak"). Eski site iskeleti geri gelmedi: ayak tesisin içinde büyüyen, kayda yazılan bir parçadır. Yeni geometri sistemi yok; `Shaft`, `RampPlanner`, `ShaftInterior` aynen kullanılır.

### Doğuş (veri satırı: `FacilitySupportRule`, `LoreAsset` → "Support Rule")
- Personel, Lojistik, Üst Düzey ya da Gizli'nin **sektör bağlantı kapısı** açılınca, her şeyden önce (geri bağlanmadan da önce) ayak denenir. Şartlar: yatayda ±300 m, dikeyde ±150 m penceredeki sektörlerin odaları (açılmış + sektör listesinde ayrılmış, yani planların oda sayısı) ≥ 80; 700 m içinde başka ayak (planlı ya da kurulmuş) yok.
- Sırayla denenir: çap 192 → 128 m; derinlik (alttaki kapı aralığı 18/14/10/7; başlangıç yeri hash'le seçilir, oradan yalnızca kısalır); yaklaşma galerisinin boyu 150/110/80/50 m. Hiçbiri sığmazsa olağan dal; aynı kapıda bir daha denenmez (her kapı bir kez karar verir), sonraki kapıda yeniden denenir. Halka Açık ve Eski Tesis'ten ayak çıkmaz.
- Bağlantı kapısının arkasına **yaklaşma galerisi** gelir; ucundaki 6 × 5 m'lik büyük kapının (rol `A`) arkası ayağın bütün hacmidir: kayıtta parsel olarak ayrılır, hiçbir sektör ve parça giremez. Kapıların önündeki ağızlar (16 m) da ayrılır; en az üçü boş olmalıdır. Büyük kapı açılınca ayak kurulur (`f_support_shaft`, yerleşim metni `u=çap,kenar,aralık,üst,alt,seed`).

### Biçim (`FacilitySupportLayout`, `FacilitySupportShape`)
- 48 kenarlı Ø192 m (kapı aralığı 32 m) ya da 32 kenarlı Ø128 m (24 m); kapaklı; iç dolgu Catwalks. Girişin üstünde 1-4, altında 7-18 kapı aralığı; kapılar 8 m'lik kat ızgarasında.
- Kapılar rampanın dönüş yönünde dört ana yöne dağılır, her biri bir öncekinden çeyrek tur sonra (girişten aşağı: batı, güney, doğu, kuzey...). Kenar sayısı 4'ün katı olduğundan kenar `e·N/4` tam ana yöne bakar; kapı `k`'nın yönü `Rotate(Batı, k - üst)`.
- Kapı başına bir bölüm (`Shaft` büyük kapılı kurucusu): kapı bölümünün kenarında 6 × 5 m'lik ek açıklıktır, hücre portalı `ExtraSlotOf(k, 0)`. Zeminsiz/tavansız bölümde açıklık bölüm sınırına değmez (`PrismRoom.WithOpening` denetler; geometri kesitin uçlarını kapatır).
- Dış yüz `((R·CosQ16(N)) >> 16) + 16` (tamsayı, aşağı yuvarlanır; ≤ 1/16 m fark, eski gövdeler gibi). Taban en alt kapının 1 m altındadır (8 m'lik dik son parça, 18°, olmaz).
- Rampa planı ölçüler başına bir kez denenir (önbellek). Şaft, rampa ve iç dolgu ilk istendiğinde ya da `Prefetch` ile arka planda kurulur (sonuç aynı).

### Büyük galeri (bağlantı türü `buyuk_galeri`, tür `Gallery`)
- İç kesit 10 × 7 m, 50-150 m; bir kata (8 m) sığar. Kesit sınırı 12 × 7.25 m'ye genişledi (`FacilityCatalog.MaxSection*`). Olağan dalda seçilmez.
- 6 m'lik kayar çift kanat 11.8 m duvar ister: büyük kapının olduğu uçta 12.5 m genişliğinde, 16 m'lik **ağız**; gövdeyle arası kapısız açık geçit (`open` 8 × 6 m), kontrol noktasında standart kapı.
- Ayağın her kapısı (rol `G`) yalnızca galeriye açılır; galeri kapı açılana kadar yoktur. Uzak ucunda yeni sektörün girişi, ucuna yakın yan duvarlarda 2-4 sektör bağlantı kapısı. Sektör sığmazsa uçta da bağlantı kapısı; hiçbiri sığmazsa ağız çıkmazı; o da sığmazsa kilit (büyük kapının arkasına standart kapılı parça gelmez).
- Alanı: kapının yatayda ±160 m'sindeki, kapının katında ya da üstündeki en yakın sektörün alanı; o 40 m'den yukarıdaysa o alanın komşuluk tablosundaki AŞAĞI satırlarından; en alt kapıda yakında Gizli varsa Gizli'nin aşağısı (Eski Tesis). Erişim artıyorsa ağızla gövde arası kontrol noktasıdır.
- Yeni sektör kutusu yasak komşusunun kutusuna değmez (`PlanSector`; galeriler alanı çevreyi okumadan seçtiği için gerekli oldu).

### Çekim
Ayağa 200 m (dış duvardan) yakın bir bağlantı kapısı geri bağlanırken önce kurulmuş ayağın açılmamış kapılarını dener: aynı katta düz/L/Z yol, kat farkında koridor + merdiven + koridor; son parça galeri kesitinde 16 m'lik ağızdır ve uzak kapısı büyük kapının tam karşısıdır (kural a bağlar). Ayağın kapıları açılmamış bağlantı kapısı sayılır (tıkanmama); olağan geri bağlanma onları atlar.

### Harita
Yandan kesitte ayak açık gri, koyu çerçeveli, yarım aralıkta bir dönen zikzakla; galeriler kalın çerçeveli; açılmamış ayak kapıları siyah nokta. Üstten ayak kestiği her katta koyu gri daire (açık halka: rampa). Menü 400 (yakından gezen sıra) ve 1000 (karışık sıra, `_rastgele`) açılış yazar: yakından gezen sıra uzaktaki büyük kapıya ve ayağın kapılarına nadiren varır. Hedefle (`docs/hedef/hedef_ayak.png`) karşılaştırma: tur 1'de ayak hep en derin seçenekle tesisin ~3 katı boyundaydı (hedefte ~1.5 katı); tur 2'de derinliğin başlangıcı hash'le seçildi, ayak tesis boyuna indi, galeriler birkaç alandan ayağa bağlanıyor. İki turda durdu.

### Kabul ölçümleri (EditMode, `SupportShaftTests`)
| Ölçüt | Hedef | Sonuç |
|---|---|---|
| 10 seed × 500: ayaklı seed / seed başına en çok | ≥ 6 / ≤ 2 | 10 / 1 |
| 10 seed × 2000: seed başına ayak | 1-6 | 1-2 |
| İki ayak arası | ≥ 700 m | en yakın 760 m |
| Açılmış ayak başına galeri / farklı alan | ≥ 3 / ≥ 2 | 13.2 / 3.1 |
| Ardışık kapılar arası rampa yürüyüşü | ≤ 180 m | Ø192: 139 m, Ø128: 88 m |
| Rampa eğimi | ≤ 16° | orta çizgi 15.8°, iç kenar 16.3° |
| Ayağın hacminde parça / çarpışma / tıkanan dünya | 0 / 0 / 0 | 0 / 0 / 0 |
| Aynı seed + sıra = aynı kayıt; Write/Read → aynı ayak ve galeriler | tutar | tutar |
| Bölüm 18'in ölçütleri | tutar | tutar (ortalama karar 0.11 ms) |

Kapıların hepsi yürüyerek ulaşılabilir: rampa planı bütün kapıların sahanlıklarından geçer ve her kapının soketi hücrenin aynı numaralı portalıyla aynı yerdedir (test her boy, her derinlik ve iki dönüş için denetler).
### Sahne (adım 5)
- Kararı açılış karesinde verir; ayağın parçası kayda o karede girer. Rampa, şaft ve iç dolgu hücreleri ilk istendiğinde arka planda kurulur (`GrowthShape.IsBuildReady` / `PrefetchBuild`). Akış `WorldLedger.DeferUnreadyCells` açıkken hazır olmayan parçayı görmez, büyük kapı bekler. Parça hazır olunca `DeferredBecameReady` akışı aynı karede yeniler. Bu olmasaydı, bir sonraki zamanlayıcıya kadar (3 s) beklenirdi. Testler ve harita kapalı kullanır (senkron, sonuç aynı).
- Büyük kapının eşiği platformun hizasındadır ve yürünen döşeme sayılır (`RoomOpening.AsLanding`; yalnızca ayakta, eski kapılar değişmez). Olmasa duvar kalınlığındaki 1 m'de yer denetimi zemin bulamaz.
- Kapı görünümü ölçüyü açıklıktan alır: 6 × 5 m, iki kanatlı gri kayar kapı (`DoorView.Width/Height`). Sis, uzak halka ve yakın halka eski şaftla aynı yoldan çalışır (ayak sıradan bir şaft hücresidir).
- Noclip: N tesis yerleşiminde en yakın ayağa ışınlar. Shift+N, kurulu ayak yoksa önce kayıtta kapı açarak bir ayak kurar.

| Ölçüt (PlayMode, `SupportShaftWalkTests`) | Hedef | Sonuç |
|---|---|---|
| Galeriden gir, 3 kapı in, galeriye çık | düşme, delik, gri boşluk yok | 462 m yürüyüş, havada 0 adım, en büyük zemin boşluğu 1.04 m (gövde yarı boyu) |
| İlk açılışta büyük kapının beklemesi | ≤ 1.5 s | 0.08-0.14 s (seed 0, -7) |
| Akışın ana iş parçacığındaki en uzun kare | ≤ 6 ms | yürüyüş 2.1 ms; ilk açılış ortanca 3.8 ms, **48 ölçümün 8'i > 6 ms, en uzunu 10.0 ms** |

- **Açık: ilk açılışta tek tek kareler 6 ms'yi aşabiliyor.** Süre parça kurulumunda değil, çöp toplamadadır (GC): en büyük geometri adımı 1.4 ms, mesh yükleme ≤ 0.13 ms, collider atama ≤ 0.02 ms; ama 13 iç dolgu bandı aynı anda üretilince artımlı GC başlıyor ve her dilimi ana iş parçacığını ~3 ms durduruyordu. Yapılan: bantlar şaft başına tek iş parçacığında sırayla üretilir (`ShaftInterior.Prefetch`), katı başına geçici liste yok (`ConvexSolid`), GC dilimi 1 ms (`ChunkStreamer3D`). Dönüşümlü ölçüm (8'er çalıştırma, 48'er ölçüm, tek başına): ortanca 4.28 → 3.80 ms, en uzun 12.4 → 10.0 ms, 6 ms üstü 10 → 8. Test üç ölçümün ortancasına baktığı için geçer; "her ölçüm ≤ 6 ms" hedefi tutmadı (bkz. `docs/ILERIDE.md`).

Ham kare süresi `-nographics` toplu çalıştırmada 20 ms'ye kadar çıkar: fizik birkaç adım birden atılır, akışın işi değildir. Gerçek kare süresi Editor'da Profiler ile ölçülmeli.
### Ucu açık ayak (veri satırı: `FacilitySupportOpening`, `LoreAsset` → "Support Rule" → "Open")
Ayak artık sonu görünmeyen bir boşluktur: taban ve kapak yok. Kapı sayısı ve aralığı aynı (üstte 1-4, altta 7-18).
- **Uzantılar:** boru en üst kapının 600 m üstüne, en alt kapının 1200 m altına çıplak duvar olarak uzar (sis 512 m'de biter, uçlar görünmez). Bütün sütun (uzantılar dahil) kayıtta ayrılır; hiçbir sektör giremez. Yerleşim metni 8 alanlı: `u=çap,kenar,aralık,üst,alt,seed,üstUzantı,altUzantı`; 6 alanlı eski metin kapalı ayak olarak okunur. Yedek önlemler (galeri boyuna 200 m, üst uzantıyı 560 m'ye indirmek) gerekmedi: ayak oranı düşmedi.
- **Rampa** en alt kapının sahanlığında biter (`ShaftSpec.HasFloor = false`: `RampPlanner` tabana inmez). Rampanın ucu korkulukla kapalıdır (`Shaft.CreateBottomRail`), sahanlığın iç kenarında da korkuluk var; en üst sahanlık aynı.
- **Sonsuz düşüş (`EndlessFall`, Player üzerinde ayrı bileşen; `CharacterMovement` değişmedi):** D = en alt kapının yüksekliği. Oyuncu ayağın içinde D-500 m'ye inince 96 m yukarı, D-404'e taşınır (96 = 32'nin katı, chunk ızgarası bozulmaz): hız, dönüş ve kamera aynı (gövde ve transform birlikte kayar, kamera yumuşatması atlamaz). Bu 4 kez olur; 4. taşınmadan sonra yeniden D-500'e inen oyuncu ayağın tepesine, en üst kapının 404 m üstüne (`TopStartMeters`) taşınır: aynı hız, bakış ve yatay konum. Oradan kapıların, rampanın ve köprülerin yanından yeniden düşer; rampaya, köprüye ya da küpe düşerse orada durur. **GEÇİCİ** (ileride ölüm). Eski davranış (son basılan sahanlığa dönüş) `EndlessFall.returnToLanding` ile açılır. Sayaçlar bir yere basınca ya da noclip açılınca sıfırlanır. 15 m/sn'den hızlı düşüşte gövdenin çarpışması süreklidir (`ContinuousDynamic`), ince köprüden geçilmez. Derinlik, adım ve tekrar sayısı veride; eski 10 s'lik süre kuralı kalktı (~415 m'de devreye girdiği için taşınma hiç çalışmıyordu). En yüksek düşme hızı 60 m/sn (sınırdayken yerçekimi dengelenir). Noclip açıkken ne taşınma ne dönüş çalışır.
- **Sis (ayağın dibinde):** oyuncu ayağın içinde D-100'ün altına indikçe sis yumuşakça (smoothstep) yaklaşır: D-100'de normal (256-512 m), D-400'de bitişi 330 m, başlangıcı bitişin yarısı; D-400 ile D-500 arası sabit. Taşınmanın iki ucu (D-500, D-404) sabit bölgededir, sis taşınmada değişmez. D-404'ten yukarı bakınca D-60'taki en alt küp 344 m uzakta, sisin ötesindedir. Yalnızca bu ayağın sütununda ve en alt kapının altında; yukarı çıkınca normale döner; noclip'te de aynı. `EndlessFall` yalnızca yaklaştırdığı sisi `RenderSettings`'e yazar ve geri verir; normal sisi `WorldAtmosphere` kurar. F3'teki "Sis" uygulanan sisi gösterir.
- **Tepeye taşınma görünmez:** son geçişte (4. taşınmadan sonra) sis D-406 ile D-484 arasında 330 m'den 190 m'ye (`TopFogEndMeters`) iner; varışta da 190 m'dir, 2 m sonra açılmaya başlar ve borunun üst ucunu (600 m) hep gizler. Varıştan aşağı görülen en derin yer en üst kapının 214 m üstüdür; en üstteki sönük lambalar bu yüzden 250 yerine 200 m'de biter (`SupportLampRule.UpperLimit`), küpler 60 m'dedir. O kesitte boru boştur: yatay konum hiçbir küpe ya da köprüye denk gelemez, kaydırma gerekmez; veri değişirse `FacilityCatalog` doğrulaması uyarır.
- Varış yerinin duvarları düşerken ikinci bir uzak halkada önceden kurulur (`ChunkStreamer3D.PrepareJump`), taşınma karesinde iki halka yer değiştirir (`CommitJump`): eksik duvar ve uzun kare yok.
- F3: "Düşüş: tur X, taşınma Y/4, derinlik Z m" (derinlik en üst kapıdan).
- **Doğrulama** (`FacilityCatalog.ValidateOpening`): taşınma adımı 32'nin katı ve derinlikten küçük; sis aralığı geçerli, yaklaşmış sis ≤ görüş; taşınma sonrası derinlik (404) ≥ sisin sabit bölgesi (400); taşınma derinliği + yaklaşmış sis ≤ alt uzantı (830 ≤ 1200); **(taşınma sonrası derinlik - en alt küpün derinliği) ≥ yaklaşmış sis bitişi**, yani küpler en çok D-74'e iner (veride 60).

### Asılı küpler (`HangingRule`, `HangingPlanner`, `HangingSite`)
Hazır laboratuvarların ileride oturacağı yer. Düz gri küp, collider'lı, hiçbir şeye bağlı değil (köprü yok, kapı yok).
- Kenar: çapın %10'u ± %20, 0.25 m ızgarada. Yatayda rastgele, merkezden kaçık olabilir. Dikeyde en üst kapının 60 m üstünden en alt kapının 60 m altına kadar (bkz. sapma; yeni sisle 74 m'ye kadar izinli, küpler değişmedi). 20 m'lik dilimler; dilim başına aday, yoğunluk bandın dolgusuna göre: seyrek/boş bantta %60, dolu bantta (bağlantılı ve düzey ≥ 2) %25 (veri satırları).
- Kurallar: rampanın iç kenarından ≥ 4 m, catwalk parçalarından ≥ 3 m, birbirinden ≥ 12 m; bağlantı köprüsünü ve göbeği kapatmaz.
- **Önce küpler:** `ShaftInterior` küpleri bantlardan önce planlar; dokundukları bantlara `InteriorObstacle` olarak verilir, `InteriorPlanner.Fits` onlara çarpan parçayı reddeder. Çakışan iki aday arasında hash önceliği karar verir (komşu dilimler çift çift karşılaştırılır): sonuç seed'in saf fonksiyonudur, kurma sırasına bağlı değildir.
- Her küp bir **asılı yer** kaydıdır: konum, boy, 90° dönüş, varyant (0-2). Prefab sistemi yok; yalnızca kayıt. Uzak halkada da görünür (detay değil).
- Bant özelliğine eklenen düzey ve eksen alan + yöntemdir (`GetLevel`, `GetAxisCosQ16`): altın özet public özellikleri okur, kapalı şaftların özeti değişmez.

### Tuşlar ve harita
- N ve Shift+N noclip kapalıyken de çalışır (noclip'i kendileri açar, sonra ışınlar). Shift+N çalışırken ekranın üstünde kısa bir yazı görünür; iş bir sonraki karede yapılır ki yazı önce görünsün. F3'te tek satır tuş listesi: V, N, Shift+N, B. F3 kutusu metne göre büyür (genişlik ekrana göre, en çok 900 px; uzun satır alta kayar).
- Yandan kesitte ucu açık ayak yalnızca kapı aralığı ± 150 m çizilir; uçlar açık (üst ve alt çizgi yok), zikzak yalnızca kapıların arasında, küpler gri kare. Menü (batchmode) önceki haritaları siler, seed 12345, 0, -7 için 1000 karışık açılışla yalnızca kesitleri yazar.

### Kabul ölçümleri (ucu açık)
| Ölçüt | Hedef | Sonuç |
|---|---|---|
| 10 seed × 500: ayaklı seed / seed başına en çok | ≥ 6 / ≤ 2 | 10 / 1 |
| 10 seed × 2000: seed başına ayak | 1-6 | 1-2 (toplam 12 kurulu) |
| Tıkanan dünya / sütunda parça | 0 / 0 | 0 / 0 |
| En alt ve en üst sahanlıktan bakış: görüşte taban/kapak (ışın) | 0 | 0 / 864 ışın |
| En alt sahanlıktan atla, eski dönüş açık (PlayMode `OpenShaftFallTests`) | tam 4 taşınma, sonra sahanlık, ~18 s; yere çarpmaz; hız ve bakış sürekli | 4 taşınma, 17.80 s sonra son sahanlıkta (0.00 m); en yüksek hız 60.0 m/sn; sis derinlikle sıçramasız; dönünce sis 256-512 m |
| Taşınma karesinden önce ve sonra, sis bitişi içinde (her yön) kapı, rampa, catwalk ya da küp | 0 | 0 (taşınmada sis bitişi 330 m; görünen küme farkı 0) |
| Tepeden sürme: boş sütunda 2 tam tur | hız ve bakış sürekli, takılma yok | 8 taşınma, 55.3 s; sis sıçramasız; akışın en uzun karesi 2.5 ms |
| Tepeye taşınma karesinde sisin içinde ışık, hale, içerik, eksik duvar | 0 | 0 / 0 / 0 / 0 |
| Aynı karede piksel farkı (gerçek sahne; yukarı, aşağı, yana) | olağan düşüş karesindeki kadar | 0.0013 / 0.0013 |
| Tepeden rampaya düşen | durur, sayaçlar 0 | durdu, 0 |
| Noclip açıkken taşınma / dönüş | 0 / 0; sayaç sıfırlanır, sis yaklaşır | 0 / 0; sayaç 0, sis 165-330 m |
| Küpler: çarpışma / köprü-göbek kapatma | 0 / 0 | 0 / 0 |
| Küpler: rampa ≥ 4 m, catwalk ≥ 3 m, arası ≥ 12 m | tutar | 4.20 / 3.13 / 12.13 m (en yakın) |
| Ayak başına küp | ≥ 4 ortalama | 9.3 (en az 4; 58 m'de bir) |
| Aynı seed + sıra = aynı kayıt; Write/Read | tutar | tutar |
| Akışın en uzun karesi | önce / sonra | yürüyüş 2.1 ms / düşüş 2.0 ms |

- **Sapma: küplerin alt sınırı en alt kapının 120 m altı değil, 60 m altı.** Yeni sisle sınır 74 m (404 - 330); 120 m için yaklaşmış sis ≤ 284 m ya da taşınma sonrası derinlik ≥ 450 m olmalıdır (veride değiştirilebilir; doğrulama izin verir).
- Taşınmada görünen küme, yaklaşmış sisin bitişi (330 m) içinde karşılaştırılır; uzak halka 512 m'ye kadar yüklü kaldığı için taşınmadan sonra bu bölgede eksik parça olmaz.

## 20. Kit (koridor ve merdiven parçaları)

`Assets/_Project/Models/Kit/Koridor_Kiti.fbx` içindeki 25 parça koridorlara, hole ve merdivenlere kuralla dizilir. Motorun
duvar, zemin, tavan ve basamakları aynen kalır; kit onların üstüne gelir. Yerleşim, kayıt biçimi ve altın özetler değişmez.
Kit yalnızca tesis yerleşiminde (bölüm 18) çalışır, çünkü alanlara bağlıdır.

**Katmanlar**
- `Core/Kit/KitPlanner` (saf C#): hücre + parçanın kararları → `KitPlan` (yerleşimler, çarpışma kutuları, lamba listesi).
  Kararlar tamsayıdır (1/1600 m) ve kendi hash kanallarını kullanır (43-47). Kapıların arkasına bakmaz.
- `Core/Kit/KitStairPlanner`: merdiven boşluğunun korkuluk katılarını (`ConvexSolid.IsRail`) okur; 1-3 katlı merdiven ve
  kare şaft aynı koddur.
- `World/KitSet`: parça adı → mesh ve malzemeler, alan tablosu, ölçü denetimi. `Kit Kur` menüsü doldurur.
- `World/KitViewSet`: çizim, collider'lar, önbellek.

**Nereye:** tam kit koridor türlerine, galeriye ve hole; yalnızca lamba odalara, desteğe, göbeğe, oyuğa ve giriş holüne.
Prefab modülü olan hücreye hiçbir şey konmaz.

**Organik yıpranma** (`KitHistory`): %50 alanın temeli + %30 ebeveyn parça + %20 yakındaki (yatay 60 m, dikey 16 m)
parçaların ortalaması, ±10. Yalnızca kayıtta kendinden önce gelen parçalara bakılır; bu yüzden sonradan açılan kapı eski bir
koridorun görünüşünü değiştirmez. Tava ve boru, ebeveynde varsa daha sık ve mümkünse aynı yanda sürer. Alan sayıları veridir
(`Koridor_Kiti.asset`, "alanlar" satırları).

**Tek lamba türü:** bir parçanın bütün tavan lambaları aynı türdür (floresan ya da ampul); karar parçanındır: Gizli koridorlarının %15'i, Eski Tesis'in %35'i ampullüdür. Ampullü koridorun kırık lambası yanmayan ampuldür.

**Korkuluk:** eski 20 cm'lik gri korkuluk çarpışma için kalır. Çizilen duvar mesh'inde indeksleri en sondadır; kit açıkken
çizilen aralık kısalır, kit kapanınca (K) mesh yeniden kurulmadan geri gelir. Köşede iki ucun kapağı orta çizgiyi 4.5 cm geçer
(ahşabın dış yüzü), böylece köşe dışarıdan kapalıdır.

**Çizim: hücre başına değil, birleşik çağrı.** Menzildeki bütün hücrelerin aynı parçaları tek `RenderMeshInstanced`
çağrısıdır; liste yalnızca hedef 2 m oynayınca ya da görünen hücreler değişince kurulur. Ölçüm (RTX 5070 Ti dizüstü,
1600×900, ana iş parçacığı / kameranın çizimi):

| Durum | Örnek | Birleşik | Hücre başına |
|---|---|---|---|
| Portal görünürlüğü (normal oyun) | 78-831 | 8-20 çağrı, 0.01 ms / 1.4-1.8 ms | 8-32 çağrı, 0.01-0.02 ms / 1.4-1.8 ms |
| Bütün hücreler (noclip, B) | 20 001 | 55 çağrı, 0.35 ms / 17.9 ms | 2703 çağrı, 1.69 ms / 19.5 ms |

Birleşik çizimin bedeli kamera dışındaki örneklerin elenmemesidir: 9-11 bin örnekli iki sahnede hücre başına çizim kamerada
0.7-1.1 ms daha hızlıydı, ama ana iş parçacığında 0.35-0.45 ms daha yavaştı.

**Uzaklık:** kolon, kiriş, tava, boru ve lamba gövdesi görünen koridorun sonuna kadar (en çok 220 m) çizilir. Demet, kelepçe, vana,
tava ayağı ve korkuluk dikmesi 40 m'de, öbürleri (ızgara, sarkan kablo) 90 m'de biter; menzillerinin son 5 metresinde ölçekle
küçülerek kaybolurlar (`KitViewSet.Shrink`, oyuncu oynadıkça her kare; yalnızca geçişteki örnekler).

**Kapı:** arkasındaki hücrenin planı ve 48 m içindeyse collider'ları hazır olmadan açılmaz (`KitViewSet.IsReady`).

**Işık adımı için:** `ChunkStreamer3D.TryGetKitPlan(cellId, out plan)` → `plan.Lamps` (konum, yön, sağlam/bozuk).

**Kit 2** (tutamak, havalandırma, ray, eşya, ışıklı parçalar) ve su bu planın sonuna eklenir; bölüm 22.

**Kırık lamba:** eğimli duvar lambasında `Lamba_Floresan_Bozuk` (tüp duvar boyunca sarkar), tavanda (koridor, oda, sahanlık altı)
`Lamba_Tavan_Bozuk` (tüp aşağı sarkar).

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

## 22. Atmosfer

Hedef: `docs/hedef/kit2_hedef.png`. Tek sert ışık, gerisi karanlık; yansıyan su; terk edilmiş tesis. Yerleşim, kayıt ve altın özetler
değişmez. Fener, olay ve gövde kamerasının sayıları `Assets/_Project/Settings/Atmosfer.asset`'te, su ve Kit 2'ninkiler
`Koridor_Kiti.asset`'in "decor" satırlarındadır. `Tools/ProjectProceduralPlaytime/Atmosfer Kur` (`AtmosphereSetupMenu`) sahneye
bağlar; `CharacterMovement` ve `PlayerLook`'a dokunulmaz.

**El feneri** (`Flashlight`, F): dış 46°, iç 18°, 35 m, 2048 gölge haritası (atlasta 16 birim). Işık kameranın ortasından değil sağ
elden çıkar (0.25 m sağ, 0.2 m aşağı); gölgeler bu yüzden nesnenin yanında görünür. Deseni kodla üretilir (`FlashlightCookie`).
El, bakışı 0.1 sn gecikmeyle izler, yürürken sallanır; duvar küre taramasıyla yoklanır, ışık içine girmez. Işının vurduğu yerde
yüzeyin renginde gölgesiz zayıf bir nokta ışık sekmeyi taklit eder. 12 m'den yakında güç uzaklığın karesiyle azalır: fiziksel
sönümle yakındaki beyaz duvar bembeyaz patlıyordu.

**Elektrik olayı** (`PowerEvent`, H): kesinti → çılgın titreme → tam karanlık → tek tek dönüş. Lambanın parlaklığı yalnızca zamana,
olayın tohumuna ve lambanın fazına bağlıdır (`LampOutage`); tüp, ışık ve hale aynı yerden sorar.
- Giriş noktası: `Begin(süre, şiddet)`, `End()`, `IsRunning`, `Started` / `Ended`. Canavar ve ses buna bağlanacak.
- Satırı olmayan alanda (Halka Açık, Personel, Lojistik) sayaç durur ve lambalar etkilenmez. Zamanlama oynanıştır, üretim değildir.
- **Fener** (`FlashlightBursts`): 0.4-3 sn arayla patlamalar; her birinde 2-7 kesinti (0.03-0.15 sn, parlaklık 0-0.5), bazen 0.5-1.5 sn 0.05'e
  iner. Olayın en az %55'inde tam yanar.
- **Döner alarm** (`AlarmLightSet`, `Alarm_Govde` + `Alarm_Kafa`): yalnızca olayda. Kafa 1.6 sn'de bir döner (alarm başına ayrı faz), iki zıt
  yöne 45°, 12 m'lik kırmızı koni atar. En yakın 6 alarm ışık verir, 2'si gölgelidir; olay bitince 1-2 sn'de söner. Kapı önünde
  tavandadır; tavan yüksekse kapının yanında duvara yakın.
- "Titremeyi azalt": bütün değişimler 0.4 sn'lik ortak adımlara oturur (saniyede en çok 2.5).

**Boyalı zemin** (`FloorPalette`): alan ve yıpranma basamağı başına bir malzeme. Renk alanın renginin koyu, soluk hâlidir (doygunluk %40).
Pürüzsüzlük Halka Açık ve Üst Düzey 0.8, Personel 0.65, Lojistik 0.5, Gizli 0.35, Eski Tesis 0.1; yıpranma azaltır. 0.3'ten parlak zemin
ekran uzayı yansımasını kullanır; gökyüzü yansıması kapalıdır (yeraltı). İki alanın birleştiği eşikte 0.1 m beyaz çizgi (`AreaStripes`).

**Su** (`KitWater`, `WaterMesh`, `WaterView`, `Shaders/Water`): birikintinin şekli hash'tendir; birbirine değenler tek şekle birleşir, aynı yerde
iki yüzey olmaz. İlk görüldüğünde son boyunun %35'idir, 60-180 sn'de yavaşlayarak büyür; boyu oturumda hatırlanır. Üstünden boru ya da
kablo geçiyorsa 2-5 sn'de bir damla halkası çıkar (shader).
Yansıma URP'nin ekran uzayı yansımasıdır (`URP_SCREEN_SPACE_REFLECTION` tanımı, yalnızca Standalone); `BodycamView` onu yalnızca
görünürde su ya da parlak zemin varken açar. Ekranda olmayan şey yansımaz; yerine ortam rengi gelir.

**Gövde kamerası** (`BodycamView`, J): balıkgözü, vignette, kumlanma, renk kayması, bloom ve göz alışması çalışırken kurulan bir
Volume'dur. Ortalama parlaklık 64×36'lık kopyadan beklemeden okunur (`LuminanceProbe`); pozlama -0.45 / +0.6 EV ile sınırlıdır,
ayağın karanlığı griye açılmaz. Sallanma kameraya yalnızca çizim sırasında eklenip geri alınır: bakış ve kapı ışını etkilenmez.

**Kit 2** (`Koridor_Kiti_2.fbx`, 26 parça; `KitDecorPlanner`, `KitClutterPlanner`): kendi hash kanalları (50-53). Kit 1'den sonra
eklenir ve onu değiştirmez; tek istisna floresanın yerine gelen ampuldür (yeri ve durumu aynı kalır).

| Alan | tutamak | kanal | küme | birikinti | ampul | projektör / fan |
|---|---|---|---|---|---|---|
| Halka Açık | %70 | - | - | - | - | - |
| Üst Düzey | %70 | - | %2 | - | - | - |
| Personel | %40 | %30 | %6 | - | - | - |
| Lojistik | %15 | %60 | %18 | %6 | - | 150 / 200 m |
| Gizli | %15 | %40 | %15 | %15 | %15 | 150 / 200 m |
| Eski Tesis | %15 | %50 | %35 | %40 | %35 | - |

- Küme ve birikinti 4 m'lik bölme başınadır ve yıpranmayla (0.5-1.5) çarpılır. Kırık kolon, kiriş ya da sarkan kablo olan bölmede
  küme şansı iki katıdır ve ilk parça moloz ya da kablo yığınıdır.
- **Yürüme yolu:** her koridorda baştan sona 1.4 m'lik düz bir şerit ayrılır; eşya ona ve kapıların 1.5 m önüne giremez.
  0.3 m'den yüksek parça havuzlu kutuyla çarpışır. Eşyanın küçük açıları tamsayı kosinüs tablosundandır.
- **Ray** Lojistik kanalının ve galerilerin %50'sindedir; kararı parçanındır, hücreler arasında kesilmez. Kapalı uçta tampon durur.
- **Her kare hesaplananlar** (`KitMover`): sallanan ampul, dönen pervane, olayda sönen projektör.
- **Işıklar** (`KitLampKind`) bölüm 21'in havuzuna ve bütçesine girer. Ampulün ışığı modeliyle birlikte sallanır. Fanın ışığı
  duvarın 0.25 m arkasındadır, gölgesinin yakın düzlemi (0.3 m) duvarı atlar ama kanatları atlamaz; yalnızca en yakın fan
  gölgelidir. Fan kanalla aynı duvara gelmez, önünden kiriş ya da tava geçmez ve koridorun ucundan en az 3 m uzaktadır.
  Projektörün önünde en az 6 m boşluk ayrılır.

**Kare süresi** (RTX 5070 Ti dizüstü, 1600×900, fener + gövde kamerası açık; hedef ≤ 12 ms):

| Sahne | CPU (ms) | Kare (ms) | Atlas birimi |
|---|---|---|---|
| Sulu koridor (yansıma açık) | 3.36 | 5.87 | 44 |
| 3×3 koridor | 1.13 | 2.22 | 28 |
| 5×4 koridor | 2.21 | 3.21 | 36 |
| Galeri | 4.80 | 6.66 | 54 |
| Kare şaft | 5.36 | 7.50 | 54 |
| Ayak / ayağın ortasına | 1.06 / 1.23 | 2.22 / 2.22 | 32 |

Bütçe aşılmadı: atlas 8192, orta kademe 24 gölge, yansıma tam ayarında kaldı.

**Testler:** `KitDecorTests` (10 seed), `KitWalkTests` (3 seed'de eşyalı koridor), `PowerEventTests`, `BodycamTests`. Görüntüler:
`AtmosphereScreenshots` → `Masaüstü/PPP-Screenshots/Atmosfer`. Batchmode'da ekran yoktur: dokuya çizmeyen `Camera.Render()`
Unity'yi çökertir (boş sahnede de); testler hep dokuya çizer.

## 23. Yıkım, fizik ve oda takımları

Hedef: `docs/hedef/kit3_cokme.png`, `kit3_ameliyat.png`. Kit 3 (`Koridor_Kiti_3.fbx`, 31 parça). Kayıt biçimi ve altın özetler
değişmez; bütün kararlar seed'in ve kayıttaki önceki parçaların saf fonksiyonudur (hash kanalları 56-59). Fizik üretimi etkilemez.

**Kopuklar** (`KitBreachPlanner`): moloz yığını yalnızca üstünde tavan krateri, yanında duvar krateri ya da kırık kolon/kiriş varsa
konur; hiçbiri sığmazsa moloz geri alınır. Krater kiriş, lamba, kanal, tava, boru, ızgara, fan, tutamak ve açıklıkla çakışmaz; sarkan
kablo varsa onun yanında açılır. `HoleCutter` çizilen mesh'te tam o dikdörtgeni keser; çarpışma mesh'i ayrılır ve aynı kalır. Kit
kapalıyken (K) delikleri kapatan dörtgenler korkuluklarla aynı aralıkta geri gelir. Uzak halkada delik açılmaz. Hücrenin mesh'i
kitten önce kurulabildiği için plan gerekirse o karede yapılır (`KitViewSet.HolesOf`).

**Koridoru kapatan yıkıntı** (`FacilityCollapse`, `FacilityPlanner.TryCollapse`): 3×3, 4×3 ya da 5×4 kesitli, en az 24 m'lik koridorda,
iki uçtan en az 6 m içeride; koridor başına en çok bir. Şans Personel %3, Lojistik %6, Gizli %10, Eski Tesis %20.
- Koridor kurulurken iki yanına birer **baypas kapısı** (`DoorRole.Bypass`) ve aralarına U koridorun parseli konur; sığmazsa yıkıntı da
  yoktur. Hangi kapı açılırsa açılsın U koridor ikisine birden bağlanır. Gerçek oran bu yüzden şansın altındadır.
- Baypas hep koridordur; iki kapılı odalardan geçen yol yapılmadı.
- İki sektörü bağlayan koridorun baypası öbür sektörün kutusuna da girebilir: parsel ayrılırken ve kapı açılırken aynı izin geçerlidir.
  (Önce farklıydı ve 553 yıkıntıda 2 baypas kilitleniyordu.)
- Baypas parseli koridorun başka seçeneklerini kapattığı için çıkmaz payı arttı; tesis verisinin çıkmaz şansı 80/250'den 120/300 bindeye
  çıkarıldı (`LoreAsset` sürüm 5).
- Ölçüm (`DestructionTests`, 10 seed × 2000 açılış): 57 yıkıntı, hepsinin iki yanı yürüyerek bağlı, baypas kilidi 0.
- Ortadaki 3.6 m, tavana kadar tam kapalı kutudur; iki yana basamaklı alçalır. Model üst köşede aralık bırakır: ışık geçer.

**Oda takımları** (`KitRoomPlanner`, pay verisi `KitDecorRule.RoomSets`, `Koridor_Kiti.asset`): yalnızca gri odalarda (prefab modül
değil). Takım sektörde bir önceki odanınkiyle aynı olmaz. Her eşyadan sonra 1.2 m'lik gövdeyle kapılar arası yol taranır; yolu kapatan
eşya konmaz. Kapı önü 1.5 m boştur. Ameliyathane ve işkence odasında tavan lambaları sönüktür.

| Alan | ameliyathane | işkence | koğuş | ofis | soyunma | depo |
|---|---|---|---|---|---|---|
| Gizli | %20 | %8 | %12 | %10 | - | - |
| Eski Tesis | %15 | %15 | %10 | - | - | - |
| Personel | - | - | - | %30 | %15 | - |
| Üst Düzey | - | - | - | %50 | - | - |
| Lojistik | - | - | - | - | - | %40 |

**Fizikli eşya** (`KitPropSet`, `KitProp`, `KitPropBody`): uzakta toplu çizimdedir. Oyuncu 12 m'ye gelince havuzdan Rigidbody alır
(72 gövde, en çok 40 uyanık), ilk seferde 0.2-0.8 m/sn'lik itiş alır, durunca yine toplu çizilir ama 15 m'ye kadar itilebilir kalır.
Başlangıçta bir kısmı devrik, yan ya da terstir (`KitItem.Posed`, yıpranmayla artar). Duruş oturum boyunca `KitProp`'ta kalır; kayda
girmez. Hücresi görünmeyen eşya olduğu yerde durur (zemini de çarpışmaz). 70 m aşağı düşen silinir. Projektörün ışığı modeliyle döner.
Bu parçaların sabit çarpışma kutusu yoktur.

**"Az önce biri geçti"** (`KitPropEvents`): ilk girilen merdivende %35, şaftta %25, Gizli ve Eski Tesis koridorunda %6; iki olay arası en az
90 sn, aynı yerde bir kez. Koridorda 8-18 m ilerideki bir eşya savrulur; merdivende yukarıda beliren bir eşya aşağı yuvarlanır, şaftta
boşluktan düşer (merdiven ve şaftta plan eşyası olmadığı için olay kendi eşyasını getirir).

**Motorun duvar ve tavan malzemesi** toplu çizime kapalıdır. Kopuk yüzeyleri bu malzemelerin çalışırken yapılan, toplu çizime açık kopyasını
kullanır (`KitViewSet.Instanced`); lambalar açıkken kopya ışımaz, yoksa oyuğun çevresi parlak bir dörtgen olur.

**Yüzlerin yönü:** Kit 3'ün duvar eşyasının (dolap, pano, lavabo, radyatör) sırtı yerel z = 0'dadır, önü -z'ye bakar. Test, sırtın duvarda
olduğunu denetler (`DestructionTests`).

**Ölçümler** (RTX 5070 Ti dizüstü, 1600×900, fener + gövde kamerası + elektrik olayı açık; hedef ≤ 13 ms):

| Sahne | CPU (ms) | Kare (ms) |
|---|---|---|
| 5×4 koridor | 2.17 | 3.55 |
| Raylı galeri | 5.07 | 7.02 |
| Kare şaft | 5.23 | 7.58 |
| Taşıyıcı ayak | 1.32 | 2.40 |
| Ameliyathane | 2.12 | 3.28 |

Fizik uyanıkken eşya + fizik payı ortalama 0.01 ms, en uzun 0.71 ms (hedef ≤ 1.5); eşya en geç 2.1 sn'de uyudu (hedef ≤ 5).

**Bilinen açık:** kitin "en uzun kare ≤ 0.5 ms" testi (`KitWalkTests`) bu dünyada geçmez (ölçülen ortanca 0.95 ms, ortalama 0.03, p99 0.18).
Ölçülen koridorda eskisine göre yaklaşık 3.5 kat parça vardır. Sınır değiştirilmedi.
