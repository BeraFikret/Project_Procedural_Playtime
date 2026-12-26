# 09 — Lab katları

> **M8 notu:** lab katları kaldırıldı. Kapıların arkası artık kapı açılınca büyüyor (bkz. `11-kapi-acilinca.md`). Bu not, fikirleri (tembel üretim, kabuk/kat) anlamak için duruyor; kod `pre-growth` etiketinde.

Şaftların arası şimdiye kadar düz kayaydı. Artık orada **lab blokları** var: koridorlar, odalar, merdivenler, kat kat aşağı. Bu notta üç fikir var: neden hepsini baştan üretmiyoruz, kat planı nasıl çiziliyor ve oyuncu bloğa nasıl giriyor.

## 1. Kabuk ve kat: tembel üretim

Bir blok 3-12 kat, her kat ~150-300 hücre. Bir sitede onlarca blok olabilir. Hepsini site üretilirken kurmak binlerce hücre demek, çoğuna hiç gidilmeyecek bile.

O yüzden iki seviye var:

- **Kabuk** (site üretilirken, ucuz): bloğun yeri, boyu, kaç katlı olduğu, koridor iskeleti, merdivenlerin yeri. Çarpışma kararı burada verilir.
- **Kat** (gerekince): oyuncu ya da görünürlük o kata ilk değdiğinde hücreleri üretilir ve önbelleğe konur.

Kat yalnızca `(kabuk, kat numarası)`'na bağlı olduğu için hangi sırayla üretilirse üretilsin aynı çıkar. Testte 0'dan yukarı ve yukarıdan 0'a üretip karşılaştırıyoruz.

## 2. Kat planı: tam metre ızgara

Normal odalarda duvar 30 cm. İki oda yan yana gelince aralarında 60 cm olur. Bu da bizim 1/16 m'lik tamsayı birimimize oturmaz (9.6 birim). Lab duvarını **50 cm** yaptık: iki duvar = 1 m. Artık her şey tam metre.

```
  rrrr rrr rrrrrr     r = oda   . = koridor   J = kavşak   S = merdiven
                                   
JJJ .... ... ...... JJJ
JJJ .... ... ...... JJJ
                                   
... rrrr rrr rrrrrr ...
...                 ...
... rrrr rrr rrrrrr ...
```

- Koridorlar bir **ızgara** gibi: yatay hatlar ve dikey hatlar. En az ikişer hat olduğu için her katta bir **döngü** var; koridorda çıkmaz yol yok.
- Bir duvar kenarında yalnızca bir açıklık olabilir (kapı ortada). Bu yüzden koridor, odaların sınırlarında parçalara bölünür: her parçanın kuzeyinde bir oda kapısı, güneyinde bir oda kapısı.
- Parçalar birbirine **Open** kenarla bağlanır: aralarında duvar yok, koridor kesintisiz görünür.

Üç iskelet tipi var: **Halka**, **Omurga + kaburga** ve **Izgara**.

## 3. Derinlik puanı

Derine indikçe tesis değişir. Puan = derinlik + (sitenin köke uzaklığı × 25 m, en çok 250 m).

- 0-150: yatakhane, okul, idare (yasal yüz)
- 300-500: gözlem, kayıt, personel
- 650+: hücre bloğu, deney salonları, altyapı
- Aradaki bantlarda iki kademe karışır.

## 4. Bloğa giriş: L koridoru

Şaftın kapısından düz çıkan bir koridor, 90° dönüş holü, ikinci koridor, küçük bir giriş holü ve bloğun köşe kavşağı. Parçaların hepsi önce tamsayı kutularla çarpışma kontrolünden geçer (kayan noktalı sayı kullanılmaz: aynı seed her bilgisayarda aynı kararı verir). Sonra şaft rampasının bu yeni kapıya uğrayıp uğrayamayacağına bakılır. Biri tutmazsa o deneme düşer.

## 5. Kendin dene

- Kök şaftın rampasından in. Duvarda yeni kapılar göreceksin; arkasında L koridoru var.
- Bloğun içinde koridor döngüsünü dolaş, başladığın yere dönersin.
- Merdiven çekirdeğinin kapısını E ile aç, zikzak merdivenden kat kat in.

## 6. Aşama B: iki katlı odalar ve mobilya

**İki katlı salon.** Bazı kat çiftlerinde (üst kat çift numaralı, altı onun bir altı) alt kattaki odaların yarısı iki kat yüksekliğinde olur (6.25 m). Üst kattaki aynı yerde oda yoktur; koridorun o kapısı duvara döner. Odaların yaklaşık %15'i böyle.

**İzleme galerisi.** Salon bir "ada" odasıysa (iki koridor arasındaki sırt sırta odalardan biri), arkasındaki odanın üst kattaki karşılığı bir galeridir: galerinin penceresinden salona aşağı bakarsın. Dış şeritteki salonların arkası bloğun dış duvarıdır, onların galerisi yok.

Neden alt kat üst katın yuva çizimini kullanıyor? Galeri ile salonun aynı genişlikte olması gerekir; yoksa pencereler hizalanmaz. Kod bunu `LabBlock.SlotFloor` ile yapar: "bu katın odaları hangi katın zarıyla bölünsün?"

**Mobilya yuvaları.** Her odaya tipine göre adlandırılmış kutular konur: yatakhanede `Bed_Small` ve `Locker`, ofiste `Desk_Office` ve `Shelf_Archive` gibi. Kurallar:
- Arka duvar boyunca bir sıra, kapısız yan duvarlarda bir sıra, büyük odada ortada bir parça.
- Kapının önünde 1.3 m'lik şerit hep boş kalır (kapıdan girebilmen için). Yan duvarda komşu odaya kapı varsa onun önü de boş.
- Ölçüler tamsayı santimetre: aynı seed her bilgisayarda aynı yerleşimi verir.

Bugün bunlar gri kutu. İş 7'de her ada bir Blender modeli bağlayabileceksin; model yoksa gri kutu kalır, çarpışma kutusu her durumda aynıdır.

## 7. Aşama C: arka planda kat üretimi ve HUD

Bir katı üretmek ~0.3 ms sürer; oyun karesinin içinde yapılırsa takılma olur. Bu yüzden oyun, yakındaki blokların katlarını **arka planda** (başka bir iş parçacığında) önceden üretir. Kat saf bir fonksiyon olduğu için hangi iş parçacığında üretildiği sonucu değiştirmez; test bunu birebir karşılaştırır.

F3 HUD'unda lab satırları:
- `Lab: 8 blok, üretilen kat 12 (arka plan 12, bekleyen 0)`: arka plan sayısı üretilenle aynıysa ana iş parçacığında hiç kat üretilmemiş demektir.
- Lab hücresindeyken: blok, iskelet, kat, bölüm, oda tipi ve derinlik puanı.

