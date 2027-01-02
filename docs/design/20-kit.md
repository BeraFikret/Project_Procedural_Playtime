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
Prefab modülü olan hücreye hiçbir şey konmaz. Dönüş kutusunda yalnızca bir tavan lambası, sığınak kesitinde yalnızca tavan
lambaları ve alt eğimin dışındaki eşya vardır (bölüm 25).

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

