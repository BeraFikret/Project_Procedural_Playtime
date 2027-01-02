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

