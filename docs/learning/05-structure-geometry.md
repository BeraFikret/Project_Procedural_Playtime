# 05 — Yapı geometrisi: Boşlukta duran odalar

Eski dünyada her yer odaydı. Yeni dünya varsayılan olarak **boş**: içinde tek tek odalar duruyor. Bir oda yuvarlak olabilir, 37 derece dönük olabilir, zemini y = -142,25'te olabilir. Bu notta böyle bir odanın nasıl tarif edildiğini ve sahneye nasıl geldiğini anlatıyoruz.

Eski dünya silinmedi. Sahnedeki `WorldMode` objesinde `Generator Mode` değerini `LegacyGrid` yaparsan ona dönersin.

## 1. Üç ölçek

Büyük bir dünyayı tek seferde tasarlamak zordur, o yüzden işi üçe böldük:

| Ölçek | Soru | Durum |
|---|---|---|
| Site | Burada ne var? (şaft, laboratuvar, maden) | M4c'de gelecek |
| **Yapı** | Odalar nerede, hangi biçimde? | **Bu not** |
| Detay | Odanın içinde ne var? | Daha sonra |

## 2. Prizma oda

Yere bir çokgen çiz ve onu yukarı doğru uzat: buna **prizma** denir. `PrismRoom` tam olarak budur: ayak izi + zemin yüksekliği + oda yüksekliği.

Yuvarlak oda aslında tam yuvarlak değildir. Ekran kartı yalnızca üçgen çizer, o yüzden daireyi 12-32 kenarlı bir çokgenle taklit ederiz.

Başlangıç odasının bu notun yazıldığı günkü kuşbakışı planı (`#` duvar, `+` kapı, `.` zemin; kapıların bugünkü yeri için [06](06-cells-portals-doors.md)):

```
              ########.########
           ++#.................###
        ##+.......................###
      ##.............................##
     ##...............................##
   ###.................................###
  ##.....................................##
  ##.....................................##
 ##.......................................++
 ##.......................................##
 #.........................................#
 ##.......................................##
 ##.......................................##
  ##.....................................##
  ##.....................................##
   ###.................................###
     ##...............................##
      ##.............................##
        ##+.......................###
           ++#.................###
              ########.########
```

Her kenarın bir durumu vardır: dolu (`Solid`), kapı (`Door`), pencere (`Window`) ya da tamamen açık (`Open`). Kenar kapıya sığmayacak kadar kısaysa kendiliğinden dolu olur.

## 3. Kırpma neden gerekli?

Dünya 64 × 32 × 64 metrelik kutulara (chunk) bölünür. Ama odalar bu kutulara uymak zorunda değil; bir kule üç kutudan birden geçebilir. O zaman her chunk kuleyi **kendi sınırında keser** ve yalnızca kendi parçasını çizer.

Kesme işini `PolygonClipper` yapar. Yöntem basittir: kutunun 6 yüzü vardır. Çokgeni her yüzle sırayla kes, dışarıda kalan kısmı at. Altı kesimden sonra elinde yalnızca içeride kalan parça olur.

## 4. Yarı açık aralık

Bir zemin tam y = 0'daysa ve iki chunk'ın sınırı da y = 0'daysa, bu zemin kimin?

- İkisi de çizerse: aynı yerde iki yüz olur, ekran titrer (z-fighting).
- Hiçbiri çizmezse: zeminde delik olur.

Çözüm `[min, max)` yazılır ve şöyle okunur: "min bana ait, max bana ait değil." Alttaki chunk için y = 0 **max**'tır, üstteki için **min**'dir. Yani zemin üsttekinindir. Kural her yerde aynı olduğu için kimse komşusuna sormak zorunda kalmaz.

## 5. Tamsayı karar verir, float çizer

Bilgisayarda `float` sonuçları her işlemcide son basamağına kadar aynı olmayabilir, özellikle `sin` ve `cos`'ta. "Bu kenar 2,8 m'den uzun mu? Öyleyse kapı koy" kararını float'la verseydik, aynı seed bir bilgisayarda kapı, ötekinde duvar üretebilirdi.

Kuralımız:

- **Kararlar tamsayıyla verilir.** Uzunluklar 1/16 metre birimindedir: 10 m = 160. `StructureUnits` bu hesapları yapar.
- **Köşe koordinatları** ondalıklı olabilir. Bir köşe milimetrenin binde biri kaysa kimse fark etmez; kapının yok olması ise fark edilir.

## 6. Collider'ı arka planda pişirmek

Oyuncunun duvara çarpması için `MeshCollider` gerekir. Unity bunu kullanmadan önce mesh'i işler; buna **bake** (pişirme) denir ve zaman alır. Ana iş parçacığında yaparsak oyun o karede takılabilir.

Bunun yerine `BakeMeshJob` işi başka bir işlemci çekirdeğine verir. Bir dolu chunk'ın yolculuğu:

```
1. Sorgu + geometri     ana iş parçacığı
2. Mesh'i yükle         ana iş parçacığı
3. Bake                 ARKA PLAN (oyun beklemez)
4. Collider'ı aç        ana iş parçacığı, çok kısa
```

Tek istisna oyunun ilk karesi ve F5: orada işin bitmesini bekleriz, yoksa oyuncu henüz olmayan zeminden düşerdi.

Boş chunk'larda bunların hiçbiri olmaz. Chunk'ların yaklaşık %94'ü boş olduğu için dünya çok hafiftir.

## 7. Dosya haritası

| Dosya | Cevapladığı soru |
|---|---|
| `Core/Structures/PrismRoom.cs` | Bir oda nasıl tarif edilir? |
| `Core/Structures/PlaceholderStructureSource.cs` | Hangi oda nerede? (**geçici**, M4c'de değişecek) |
| `Core/Structures/RoomFootprint.cs` | Odanın köşeleri nerede? |
| `Core/Structures/StructureGeometryBuilder.cs` | Odanın yüzleri neler? |
| `Core/Geometry/PolygonClipper.cs` | Bu yüzün ne kadarı bu chunk'ta? |
| `Core/Streaming/ChunkStreamingPlanner3D.cs` | Hangi chunk'lar yüklenmeli? |
| `World/ChunkStreamer3D.cs` | Hangi iş bu karede yapılmalı? |
| `World/ChunkView3D.cs` | Chunk'ın sahnedeki objeleri |
| `World/WorldModeSelector.cs` | Yeni dünya mı, eski dünya mı? |

## 8. Kendin dene

1. F3'ü aç, F5'e birkaç kez bas. "Hücre" satırındaki yükseklik, yukarı baktığında gördüğünle uyuşuyor mu?
2. Şaftın üst platformunda HUD'daki "dolu / toplam" sayısına bak. Aradaki boş parçalar şaftın neresinde?
3. Oyuncu y = -400'ün altına düşerse ne olur? Bunu hangi satır yapıyor? (İpucu: `ChunkStreamer3D.cs` içinde `FallResetY` ara.)
4. 10 m yarıçaplı, 24 kenarlı bir odada bir kenar `2 × 10 × sin(180° / 24)` metredir. Hesapla. Neden başlangıç odası 16 kenarlı?
5. Bir odanın tavanı tam y = 32'de, chunk sınırı da y = 32'de. Tavanın alt yüzünü hangi chunk çizer: y = 0..32 olan mı, 32..64 olan mı?
6. Play modunda değilken `StructureWorld` objesindeki `Vertical Radius` değerini 5'ten 1'e indir, sonra şaftın üst platformundan aşağı bak. Duvar neden havada kesiliyor? (Sonra geri al.)
