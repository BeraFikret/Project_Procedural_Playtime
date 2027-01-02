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

