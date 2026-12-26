# 10 — Kendi odamı nasıl eklerim

Bu not, Blender'da yaptığın bir odayı **hiç C# yazmadan** dünyaya koymanın adımlarını anlatır. Motor şunu yapar: odanın duvarını, zeminini, tavanını ve çarpışmasını kendisi kurar; senin prefab'ın o kabuğun **içine** konan içeriktir (mobilya, dekor, ışık). Odanın nereye bağlanacağını **soketler** söyler.

Kısaca akış: **prefab → ModuleAuthoring + soketler → Bake Module → Module Library → ChunkStreamer3D**.

## 1. Ölçüler ve ızgara

- Dünyanın birimi 1/16 m'dir, ama modüller **0.25 m ızgarasında** durur. Odanın iç ölçülerini 0.25 m'nin katı seç (örn. 5.5 × 3 × 5.5 m).
- Motor her odaya şunları ekler: duvar **0.25 m**, döşeme **0.5 m** (zeminin altında), tavan **0.25 m** (tavanın üstünde). Yani 5.5 m iç genişlik = 6 m dış genişlik.
- En küçük oda: iç 2 × 2 m, iç yükseklik 2.5 m. En yüksek: 40 m.
- Kapı 1.8 m geniş, 2.4 m yüksek. Açılınca kanatlar duvarın içine 0.8 m kayar. Bu yüzden kapı ortası köşeye çok yakın olamaz: köşeyle kapı kenarı arasında en az ~0.8 m duvar bırak. Aynı duvarda iki kapı varsa aralarında en az 1.6 m duvar kalsın. Bake sığmazsa söyler.

## 2. Pivot ve eksenler

- Prefab'ın **kökü = pivot = odanın iç zemininin ortası** (genelde). Zemin **y = 0**'dadır.
- Unity'de **+Y yukarı, +Z kuzey, +X doğu**. Motor odayı 90°'lik adımlarla döndürebilir; sen yine de "kuzey"i +Z kabul et.
- Kökün **Scale'i 1, 1, 1** olmalı. Rotation da 0, 0, 0 olsun (bake bakar).

## 3. Prefab'ı kur (Unity'de)

1. Hierarchy'de boş bir nesne yarat (sağ tık → Create Empty), adını odanın adı yap (örn. `lab_corner_office`). Position 0, 0, 0.
2. Add Component → **Module Authoring**.
   - **Module Id**: tek ve kalıcı bir ad (örn. `lab_corner_office`). Sonradan değiştirirsen dünyadaki yerleşim de değişir.
   - **Boxes**: odanın **iç** hacmi. Center = (0, yükseklik/2, 0), Size = iç ölçü. Örn. Center (0, 1.5, 0), Size (5.5, 3, 5.5). Birden çok kutu verirsen her biri ayrı bir oda olur (aralarına iç kapı soketi koy, bkz. 4).
   - **Tags**: odanın etiketleri (şimdilik bilgi; M8'de büyüme bütün modülleri "module" etiketiyle alır).
   - **Depth Curve** ve **Max Per Site**: veri olarak saklanır, ama M8 aşama 1'de büyüme bunları henüz okumaz (modül her derinlikte aynı ağırlıkla çıkabilir).
   - Scene görünümünde beyaz tel kutu senin iç hacmindir; gri kutu motorun kuracağı dış sınır.
3. Blender modelini (mobilya, dekor) kökün **çocuğu** olarak sürükle. İç hacmin dışına taşmasın; duvarları modelleme, onları motor kurar.
4. Hierarchy'den Project penceresine sürükleyip **prefab** yap (örn. `Assets/_Project/Prefabs/Rooms/`).

## 4. Soketler (kapı, vent, kapak)

Her açıklık bir çocuk nesnedir: Create Empty → Add Component → **Module Socket**.

- **Konum**: odanın **iç** duvar yüzü.
  - Duvardaki kapı/vent: açıklığın **alt kenarının ortası**. Kapı için y = 0 (zeminde), vent için örn. y = 1.
  - Zemin kapağı: deliğin ortası, y = 0. Tavan kapağı: deliğin ortası, y = iç yükseklik.
  - Konum 0.25 m'nin katlarında olmalı (örn. x = 1.0, z = -2.75).
- **Yön**: nesnenin **mavi oku (ileri, +Z) odanın dışına** bakmalı. Güney duvarı için Rotation Y = 180, doğu için 90, batı için -90 (270), kuzey için 0. Zemin kapağı için Rotation X = 90 (aşağı), tavan için -90.
- **Socket Type**: `door`, `vent`, `hatch` (zemin/tavan), `window`, `open`.
- **Width / Height (cm)**: 0 bırakırsan standart ölçü (kapı 180 × 240, vent 100 × 100).
- **Tags**: boşsa her sokete uyar. Doluysa yalnızca ortak etiketi olan soketle eşleşir.
- Scene'de yeşil (kapı), mavi (vent/pencere) ya da turuncu (kapak) çerçeve ve dışarı bakan bir çubuk görürsün. Kırmızıysa tür adı yanlış.

Bağlanamayan soket **kilitli** olur (kapaklıysa "Kilitli" yazar, kapaksızsa duvar kalır). Yani fazladan soket zararsızdır.

İki kutulu modülde kutuların değdiği yüzde **iki soket** koy: aynı yerde, birinin oku öbürünün tersine, aynı tür ve ölçüde. Bu modülün iç kapısıdır.

## 5. Yapay zekâ düğümleri ve mobilya yuvaları

- **Module Ai Node**: odanın içinde, zeminde bir nokta (devriye, saklanma ...). **Kind**'a türünü yaz; **Links** listesine yürünebilen öbür düğümleri sürükle. Mor küre ve çizgiler görünür. (Şimdilik veri olarak taşınır; yapay zekâ sonraki aşamada okuyacak.)
- **Module Furniture Slot**: adlı mobilya yeri (sarı tel kutu). Pivot yuvanın tabanının ortası; **Slot Name** model eşleme adı (örn. `Desk_Office`).

## 6. Bake

1. Prefab'ı aç (Project'te çift tık).
2. Kökü seç; Inspector'da **Bake Module**'e bas.
3. Hata varsa kırmızı kutuda Türkçe yazar (örn. "'Door_S' soketi ızgarada değil", "duvara bakmıyor", "odaya sığmıyor: açık kapak duvarın köşesinden taşıyor"). Düzelt, tekrar bas.
4. Başarılıysa prefab'ın yanında `<ad>_Module.asset` oluşur. Prefab'ı her değiştirdiğinde yeniden bake et.

## 7. Kütüphane ve dünya

1. Project'te sağ tık → Create → ProjectProceduralPlaytime → **Module Library** (ya da hazır `Assets/_Project/Prefabs/ModuleTest/ModuleTestLibrary.asset`'i kullan).
2. Library'nin **Modules** listesine `_Module.asset`'ini sürükle.
3. Sahnedeki **ChunkStreamer3D** bileşeninde **Module Library**'ye kütüphaneyi ata. (Eski "Module Test Layer" kutusu M8'de kaldırıldı.)
4. Play: M8'den beri kapıların arkası **sen açınca** büyür. Odan, prosedürel parçalarla (koridor, köşe, oda, merdiven…) birlikte bir aday olur: bir kapıya E'ye basınca arkasında senin odan da çıkabilir. HUD'daki "Büyüme: son karar" satırı hangi parçanın büyüdüğünü yazar.

Kütüphane geçersizse (iki modül aynı Id'de, bozuk asset) Console'da Türkçe hata çıkar ve yalnızca prosedürel parçalar büyür.

## 8. Blender 5.3'ten FBX aktarma

Blender'da **+Z yukarı**, odanın içi **-Y** yönünde. Unity'de **+Y yukarı**, kapı standardında odanın içi **-Z**.

**Modelleme:**
- Birim: Scene Properties → Units → Unit Scale **1.0**, Length **Meters**.
- Nesnenin origin'i (pivot) standarttaki yerde olsun: oda için iç zeminin ortası; kapı parçaları için zeminde, açıklığın ortasında, **duvarın dış yüzünde** (Blender'da Y = 0 düzlemi, oda -Y tarafında).
- Ctrl+A → **All Transforms** (dönme ve ölçek uygulanmış olsun).

**File → Export → FBX:**
- Include: **Selected Objects**; Object Types: yalnızca **Mesh** (Empty de olabilir).
- Transform: Scale **1.00**, Apply Scalings **FBX All**, Forward **-Z Forward**, Up **Y Up**, **Apply Unit** ✔, **Use Space Transform** ✔, **Apply Transform** ✔.
- Geometry: Smoothing **Face**, **Apply Modifiers** ✔.
- Armature/Animation: kapalı (Bake Animation ✘).

**Unity'de FBX'i seç → Inspector → Model sekmesi:**
- Scale Factor **1**, **Convert Units** ✔, **Bake Axis Conversion** ✔.
- **Generate Colliders ✘**: kapı/vent çarpışması standarttan gelir. Mobilyaya collider istiyorsan prefab'da basit Box Collider ekle.
- Apply'a bas.

**Kontrol:** FBX'i sahneye sürükle. Rotation 0, 0, 0 iken model doğru duruyorsa tamam. Odanın içi Unity'de -Z tarafında değilse (kapı ters) Blender'da Forward'ı **Z Forward** yapıp tekrar aktar. Hızlı çözüm olarak modeli bir boş nesnenin çocuğu yapıp Y'de 180° da döndürebilirsin.

## 9. Kapı ve vent modelleri

Kapılar oda değildir; ölçüleri sabittir (DESIGN.md, "Kapı model standardı"):

| Parça | Ölçü (m) | Yer (dış yüzden içeri) |
|---|---|---|
| Door_Frame | direkler 0.1 geniş, üst kiriş 0.1 yüksek, açıklık 1.8 × 2.4 | 0.1-0.3 |
| Door_Leaf_L / Door_Leaf_R | 0.9 × 2.4 × 0.1 (her biri) | 0-0.1 |
| Vent_Frame | 1 × 1 açıklık, 0.06 kenar | 0.1-0.3 |
| Vent_Cover | 0.88 × 0.88 × 0.04 | 0.1-0.14 |

1. Project'te Create → ProjectProceduralPlaytime → **Door Model Set**.
2. FBX'leri ilgili alanlara sürükle (boş bırakılan parça gri kutu kalır).
3. **Modelleri doğrula**'ya bas: ölçü ya da eksen yanlışsa söyler ("model odanın dışında (+Z)").
4. ChunkStreamer3D → **Door Models** alanına ata.

Sol kanat açılınca sola, sağ kanat sağa 0.8 m kayar; daralmaz. Çerçeve iki odanın duvarında da görünür, kanatlar yalnızca kapının "sahibi" olan odanın tarafında.

## 10. Sık hatalar

- "ızgarada değil": konumu 0.25 m'nin katına yuvarla (Unity'de Ctrl basılı sürükleme ızgaraya oturtur; Edit → Grid and Snap'te 0.25 yap).
- "duvara bakmıyor": mavi ok odanın içine bakıyor; Y'de 180° çevir.
- "hacmin dışında": soket iç duvar yüzünde değil; Box'un yarı ölçüsüne bak (5.5 m odada duvar x = ±2.75).
- "pivot": kutunun zemini y = 0 değil; Center.y = Size.y / 2 yap.
- "odaya sığmıyor": kapı köşeye ya da başka bir açıklığa çok yakın; kanatların kayacağı yeri bırak.
