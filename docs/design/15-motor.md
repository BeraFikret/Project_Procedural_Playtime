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

