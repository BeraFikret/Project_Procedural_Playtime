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

**Oyuncuyu durdurmayan moloz**: `Moloz_Yigin` ve `Moloz_Serpinti`'nin çarpışması yoktur. `Beton_Parca` zemine ve eşyaya çarpar ama oyuncuya
çarpmaz (Ignore Raycast katmanı: oyuncunun yer yoklaması da onu görmez). Projektörün gövdesi kablosuz ölçülür (`KitSet.SolidBoundsOf`);
devrik projektörün kablosu zemine girebilir.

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
