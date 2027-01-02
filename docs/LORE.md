# LORE: bağlam ve kurallar

Bu dosya üreticinin karar verirken bildiği hikâyeyi ve kuralların lore gerekçelerini toplar. Somut içerik (oda türü, prefab, mobilya, eşya, model, doku, ışık, tabela) burada **yoktur**; odaları kullanıcı kendisi yapar. Burada yazmayan hikâye ayrıntısı uydurulmaz; bilinmeyenler aşağıda "Açık sorular"dadır.

Teknik karşılığı: `DESIGN.md`, bölüm 18 (tesis yerleşimi). Bölüm 17'deki derinliğe bağlı katman/grup/departman haritası kaldırıldı.

## Bağlam

- Yüzeyde, herkesin gezebildiği **yasal bir fabrika** var: oyun, önceden ayarlanmış bir rotası olan halka açık fabrika turunun başladığı yerde başlar. Vitrin budur.
- Fabrikanın arkasında personel bölümleri (ofisler, dinlenme alanları, personelin geçtiği yeraltı kanalları) ve malın taşındığı **lojistik kanalları** vardır.
- Üst düzey personelin bölümleri karanlık kısımların başladığı yerdir.
- Daha derinde **gizli bölüm** çalışır: yasa dışı süreçler burada işler. Laboratuvarlar ve **yetimhane** bu bölümün içindedir.
- En dipte **önceki tesis** duruyor: eskiden kalma, mühürlenmiş ve terk edilmiş. Üst düzey personel bile bilmez; yalnızca şirketin sahipleri bilir. Orada bir trajedi yaşanmış ve üstü örtülmüş; yenisi onun üzerine kurulmuş.

Oyuncunun hissedeceği şey:
- Halka açık kısımlar yasal, parlak ve düzenli.
- Erişim arttıkça (personel → üst düzey → gizli) yerler kararır; her artan geçişte kontrol noktası vardır.
- Bölümler aynı seviyede yan yana dizilmez: farklı kat ve yüksekliklerde, merdiven, şaft ve koridorlarla iç içe geçer. Lojistik kanalları uzun ve geniştir, araya girer.
- Eski Tesis'e yalnızca gizli bölümden, aşağı doğru inilir.
- Odalar alanın işini anlatır: Personel'de ofis ve soyunma odası, Üst Düzey'de ofis ve arşiv, Lojistik'te depo, Gizli'de ve Eski Tesis'te ameliyathane, koğuş ve işkence odası. Aşağı indikçe bina çöker: kopuklar ve koridoru kapatan yıkıntılar artar (DESIGN.md, bölüm 23).

Düzen fikri: gerçek bir tesis (büyük bir fabrika, hastane). **Sektörler** küçük ve çoğunlukla tek katlıdır; içi bir ağaçtır: ana koridor → yan koridor → oda → (bazen) iç oda. Sektörler arasında yatay koridorlar, merdivenler ve kare şaftlar vardır. Yeni sektör, çevresinde o ana kadar oluşmuş şeylere bakılarak seçilir: yalnız kalan bölüm büyür, kalabalık bölüm başka bölüme geçer, yasak komşular yan yana gelmez.

## Alanlar

Alan derinlikten **gelmez**: sektör bağlantısı açılınca çevreye bakılarak komşuluk tablosundan seçilir. Her alan bir klasördür: `Assets/_Project/Prefabs/Alanlar/<Alan>/`. O klasöre konup bake edilen modül otomatik bu alanın olur. Gizli'nin alt bölümleri kendi alt klasöründedir.

| Alan | Kimlik | Erişim | Renk (bilgi) | Klasör |
|---|---|---|---|---|
| Halka Açık (fabrika turu) | `halka_acik` | 0 | turuncu | `Alanlar/HalkaAcik` |
| Personel | `personel` | 1 | koyu kırmızı | `Alanlar/Personel` |
| Lojistik | `lojistik` | 1 | kırmızı | `Alanlar/Lojistik` |
| Üst Düzey | `ust_duzey` | 2 | mavi | `Alanlar/UstDuzey` |
| Gizli | `gizli` | 3 | yeşil | `Alanlar/Gizli` |
| Eski Tesis (mühürlü) | `eski_tesis` | 4 | mor | `Alanlar/EskiTesis` |

Gizli'nin alt bölümleri: **Laboratuvar** (`laboratuvar`, `Alanlar/Gizli/Laboratuvar`) ve **Yetimhane** (`yetimhane`, `Alanlar/Gizli/Yetimhane`). Gizli sektörü açılınca alt bölümü seçilir; yakında aynı alt bölüm varsa ağırlığı x3 (benzer yerler kümelenir). Alt bölüm klasöründeki modül yalnızca o alt bölümün sektörlerinde büyür; `Alanlar/Gizli`'nin kendisindeki modül ikisinde de.

- Başlangıç sektörü **Halka Açık**'tır (oyuncu fabrika turunda başlar).
- Erişim artan bir geçiş (ör. Halka Açık → Personel) kontrol noktasıyla başlar.
- Renk yalnızca bilgidir (harita, HUD); ışık ya da doku değildir.

## Komşuluk (yönlü)

Sektör bağlantısından hangi alana, hangi yönde gidilebileceği. Yön: **yan** (aynı kat), **aşağı**, **yukarı**. Ağırlık büyükse daha sık. Tabloda olmayan geçiş hiç olmaz.

| Buradan | Yan | Aşağı | Yukarı |
|---|---|---|---|
| Halka Açık | Halka Açık 3, Personel 2 | Personel 3 | |
| Personel | Personel 3, Halka Açık 1 | Personel 1, Lojistik 3 | Personel 1, Halka Açık 2 |
| Lojistik | Lojistik 2, Üst Düzey 3 | Lojistik 1, Gizli 2 | Personel 3 |
| Üst Düzey | Üst Düzey 3, Lojistik 1 | Üst Düzey 2, Gizli 3 | |
| Gizli | Gizli 3 | Gizli 3, Eski Tesis 1 | Gizli 1, Üst Düzey 1, Lojistik 1 |
| Eski Tesis | Eski Tesis 4 | Eski Tesis 1 | |

**Yasak komşular** (çevrede varsa o alan gelemez):

| Alan | Yakınında olamaz |
|---|---|
| Halka Açık | Gizli, Üst Düzey, Eski Tesis |
| Eski Tesis | Halka Açık, Personel |
| Gizli | Halka Açık |
| Üst Düzey | Halka Açık |

Eski Tesis'e yalnızca Gizli'den, aşağı doğru girilir (tabloda Eski Tesis'e giden tek satır budur).

## Çevreye bakma

Sektör bağlantısı açılınca çevre okunur: yatayda 100 m, dikeyde 48 m. Okunanlar: alan başına oda sayısı (açılmış ve sektörlerin listesinde ayrılmış), doluluk ve yakındaki açılmamış bağlantı kapısı sayısı. Kurallar veri satırıdır (`DESIGN.md`, bölüm 18):

| Kural | Şart | Etki | Gerekçe |
|---|---|---|---|
| Yalnızlık | Aynı alandan 12'den az oda | kendi alanı x3, başka alana geçiş x0.25 | Bölüm önce kendini kurar. |
| Kalabalık | Aynı alandan 35'ten çok oda | kendi alanı x0.15 | Büyüyen bölüm bir yerde biter. |
| Katılma | Komşu alandan 1-20 oda | o alan x2 | Yakındaki bölüme katılınır. |
| Katılma sınırı | Komşu alandan 35'ten çok oda | o alan x0.2 | Kalabalık bölüm daha da büyümez. |
| Lojistik yok | Çevrede hiç Lojistik yok | Lojistik x2 | Her yere mal taşınmalı. |
| Yasak | Yasak alan yakında | o alan gelemez | Halka açık yer gizli bölümün yanında olamaz. |
| Tıkanmama | Yakında 3'ten az açılmamış bağlantı kapısı | çıkmaz yasak; yeni sektör en az 2 bağlantı kapısı açar | Tesis hiç bitmez. |
| Eski Lojistik | 100 m yatay, 48 m dikey içinde Gizli ya da Eski Tesis; yoksa 4+ kat derinde %60 | sığınak kesiti (sekizgen ya da tonoz); aşağı bağlantıda Gizli x3 | Hatlar 2. Dünya Savaşı sığınağından kalma; gizli bölüme onlar iner. |

## Bağlantılar

- Bütün katlar 8 m'lik ızgaradadır. Bağlantı üç türlüdür: **yatay** koridor (8-40 m; Lojistik'e giden geniş kanal 60-120 m), **merdiven** (1-3 kat) ve **kare şaft** (4-8 kat).
- Alan değişimi çoğunlukla merdiven ya da şaftla olur; yönü komşuluk tablosu söyler. Çevre kalabalıksa merdiven yerine şaft gelir.
- Sahanlık kapısı her zaman bir **kat koridoruna** açılır (en az 3 × 3 m, 16-32 m, yanlarında oda yerleri); yer yoksa o sahanlıkta kapı da yoktur. Niş ve destek odası yalnızca yan koridordan ya da odadan açılır.
- Merdivenin ve şaftın uç katındaki sahanlık yeni sektöre açılır; ara katlardaki sahanlıkların bir kısmı (~%40) başka sektörlere açılan bağlantı kapısıdır.
- Bağlantı kapısı açılınca sırayla: (a) **geri bağlanma**: yakındaki açılmamış bir bağlantı kapısına koridorla (kat farkı varsa koridor + merdiven + koridor) ulaşılır; (b) **çıkmaz**: en çok 15 m'lik koridor ya da ucunda depo (kilitli kapı değildir, gezilir); çevre doldukça olasılığı artar; (c) **yeni dal**: yeni sektör.
- Odaların çoğu (%75) tek kapılıdır. İkinci kapı aynı üç sonucu küçük ölçekte dener: yakındaki açılmamış bir kapıya bağlanır, destek odasına ya da nişe açılır, ya da yeni bir yan koridor başlar.

## Taşıyıcı ayak

Tesis kayanın içine asılı durur; ağırlığını birkaç dev **taşıyıcı ayak** taşır: kayaya oyulmuş, içinde spiral rampa ve iskele (catwalk) olan yuvarlak kuyular. Kurulurken malzeme ve insanlar bunlardan inip çıktı; büyük galeriler (10 × 7 m, araç geçer) ayaklarda birleşir.

- Ayak yalnızca kalabalık, çalışan bir bölgede gerekir (çevrede ≥ 80 oda) ve seyrektir (iki ayak arası ≥ 700 m): her ayak büyük bir yükü taşır.
- Halka Açık'tan ayağa çıkılmaz (ziyaretçi taşıyıcı yapıyı görmez); Eski Tesis'ten de çıkılmaz (mühürlüdür, ayaklar ondan sonra yapıldı).
- Ayağın kapıları dev 6 × 5 m'lik kapılardır; arkalarında hep büyük bir galeri vardır, dar koridor açılmaz.
- Galerinin alanı ayağın o yüksekliğinde çevresindekidir; üstte yakın bir bölüm yoksa aşağıya doğru komşuluk sürer. En alt kapı, yakında Gizli varsa, Eski Tesis'e iner: ayak eski yapının üstüne oturtulmuştur.
- Yakındaki bağlantılar ayağa çekilir: ayak bir kavşaktır, insanlar yolu oradan kısaltır.

Açık sorular: ayakların sayısı ve kimin yaptırdığı; ayakta bir asansör ya da vinç olup olmadığı (docs/ILERIDE.md).

## Kurallar ve gerekçeleri

| # | Şart | Etki | Gerekçe |
|---|---|---|---|
| 2 | Erişim artıyor | "kontrol noktası" işareti (bağlantının başında gri kısa koridor) | Yalnızca belli personel girer. |
| 3 | Yolda art arda 3 koridor/kavşak (eski dünya) | yenisi yasak | Ritim: bir yere varılmalı. |
| 4 | Son 4 parçada büyük oda (eski dünya) | büyük oda yasak | Büyük alan özel hissettirsin. |
| 5 | Halka Açık ve Personel, oda kapısı | gri oda x3 | Ofis düzeni. |
| 6 | Gizli, oda kapısı | hazır modül x2 | Deney odaları hazır düzende kurulur. |
| 7 | Eski Tesis | hazır modül x0.3 | Üstü örtülmüş; odaların çoğu boş ve gri. |
| 8 | Aynı modül yolun son 3 parçasında | o modül x0.1 | Tekrar hissini önlemek. |
| 9 | Gizli | "gizli" işareti | Kayıtlarda olmayan bölüm. |

Kural 1 (grup değişince kısa geçiş) kaldırıldı: geçişi artık sektör bağlantısı ve kontrol noktası yapar.

## Açık sorular

Hikâyede yazmayan, üreticinin şimdilik en basit varsayımla doldurduğu yerler (cevaplanınca veriden değişir, kod değişmez):
- Komşuluk ağırlıkları ve yasak komşular `docs/hedef/referans_uretici.py`'den alındı.
- Destek odası oranı verilmedi. Şimdilik bütün alanlarda yaklaşık %20 (tek kapılı oda en az %75 kalsın).
- Gizli'de laboratuvar ve yetimhane alt bölümlerinin ağırlığı verilmedi. Şimdilik eşit.
- Trajedinin ne olduğu, ne zaman olduğu ve yetimhanenin bunu bilip bilmediği.
- Erişim seviyeleri oyunda neye karşılık gelecek (kart, kilit, personel kılığı)? Kontrol noktası şimdilik yalnızca gri bir kısa koridor ve HUD işaretidir.
