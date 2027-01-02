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

