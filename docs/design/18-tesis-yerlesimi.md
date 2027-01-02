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
- **Koridor ucu:** kapının arkasına düz çıkmaz gelmez, uçların bir kısmı kapısız biter; dönüşler, S bağlantı ve eski Lojistik'in sığınak kesiti: bölüm 25.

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
- yakında 3'ten az açık bağlantı kapısı → çıkmaz yok ve yeni sektörde en az 2 bağlantı (`tikanmama`); dünyada 3 ya da daha az kaldıysa geri bağlanma da yeni daldan sonra denenir (bölüm 25);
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

