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

