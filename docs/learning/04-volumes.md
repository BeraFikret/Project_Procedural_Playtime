# 04 — Hacimler: Farklı tavan yükseklikleri

Şimdiye kadar her oda 3 metre yüksekliğindeydi. Artık bazı odaların tavanı daha alçak, bazıları ise iki ya da üç kat yüksekliğinde. Bu notta bunun nasıl çalıştığını anlatıyoruz.

## 1. Katlar

Dünya aşağı doğru iner. Kat 0 en üsttedir, sonra kat 1, kat 2 gelir. İki katın zemini arasında 3,5 m vardır: 3 m duvar + 0,5 m plaka.

```
zemin yüksekliği = -kat × 3.5

kat 0  →   0.0
kat 1  →  -3.5
kat 2  →  -7.0
```

## 2. Hacim nedir?

**Hacim**, içinde duvar olmayan ve kendi tavan yüksekliği olan bir oda boşluğudur. Kodda `VolumeSpec` ile tarif edilir:

| Alan | Anlamı |
|---|---|
| `FloorLevel` | Zemini hangi katta? |
| `LevelSpan` | Kaç kat kaplıyor? (1, 2 ya da 3) |
| `MinCell`, `SizeX`, `SizeY` | Ayak izi: hangi hücrelerin üstünde? |
| `ClearHeightMeters` | Zeminden tavana yükseklik |

Hacim zemininden **yukarı** uzar. Bu kesit oyundaki gerçek bir hacimden alındı: zemini kat 2'de, 2 katlı, 6,5 m yüksek. `#` plaka, `|` duvar.

```
   y
  0.0 #########################   kat 0'ın zemini = hacmin tavan plakası
 -0.5
 -1.0
 -2.0                              kat 1
 -3.0
 -3.5 #####                ####   kat 1'in zemini: ortası yok!
 -4.0 |                       |
 -5.0 |                       |   kat 2
 -6.0 |                       |
 -7.0 #########################   kat 2'nin zemini = hacmin zemini
```

Kat 1'in plakası ortada kesilmiş. Kat 1'de yürürken buraya gelirsen aşağıdaki odayı bir balkondan görürsün.

## 3. Kim karar veriyor?

Üç dosya, üç ayrı soru:

| Dosya | Cevapladığı soru |
|---|---|
| `VolumeSpec.cs` | Bir hacim nasıl tarif edilir? |
| `VolumePlacement.cs` | Bu chunk hangi hacimleri **öneriyor**? (zar atan yer) |
| `VolumeRules.cs` | Öneriler çakışırsa kim kalır? Bu hücrede hacim var mı? |

Zarı yine kendi hash fonksiyonumuz atar. Aynı seed her zaman aynı odaları verir.

İleride hazır oda modülleri eklendiğinde yalnızca `VolumePlacement` değişecek. Sorumlulukları ayırmanın faydası budur: bir parçayı değiştirirken diğerlerini bozmazsın.

## 4. Üst kat, alttaki hacmi nereden biliyor?

Kat 1'in chunk'ı kurulurken kat 2 henüz yüklenmemiş olabilir. Yine de kat 1, zemininde delik açması gerektiğini bilmelidir.

Çözüm: `VolumeRules` **saf fonksiyondur**. Yüklü chunk'lara bakmaz, cevabı seed'den yeniden hesaplar. Kat 1 şunu sorar: "Kat 1, 2 ve 3'te zemini olup bana kadar uzanan hacim var mı?" Cevap, kim önce yüklenirse yüklensin aynıdır.

## 5. Çakışma: iki oda aynı yeri isterse

İki hacmin arasında en az 1 hücre boşluk kalmalıdır. Kalmıyorsa biri elenir. Sıra hep aynıdır:

1. Daha çok katlı olan kazanır.
2. Eşitse zemini daha üstte olan kazanır.
3. Yine eşitse sırası önce gelen kazanır.

Ayrıca hiçbir hacim chunk'ın en dıştaki hücrelerine giremez. Böylece iki komşu chunk'ın odaları asla birbirine değmez.

## 6. Duvar kuralı

- Hacmin **içinde** hiç duvar yoktur.
- Hacmin **kenarında** duvar normal kurala göre çıkar (%35). Açık kalan kenar zeminde kapı, üst katta balkondur.
- Tavan en üst katta 2,5 m'den alçaksa o katın kenarları tamamen duvardır. Yoksa yarım metrelik yarıklar görünürdü.

Dikkat: Balkondan düşebilirsin. Rampalar şimdilik kapalı olduğu için yukarı geri çıkamazsın.

## 7. Bir hata hikâyesi: geçirgen duvarlar

Eskiden her duvarın ayrı bir `BoxCollider`'ı vardı, toplam yaklaşık 7000 tane. Şimdi her chunk'ın duvarları tek bir `MeshCollider`.

İlk denemede bir test kırmızı yandı: havuzdan **ikinci kez** kullanılan chunk'ta collider'ın mesh'i boştu. Oyuncu o duvarların içinden geçebilirdi. Sebep, mesh'i önce `null` yapıp sonra geri vermemizdi. Yalnızca ilk kullanıma bakan bir test bunu kaçırırdı. Havuz kullanan kodda "ikinci kez kullanınca ne oluyor?" sorusunu hep sor.

## 8. Kendin dene

1. Play modunda F3'ü aç ve F5'e bas. HUD'daki "Hacim" satırı ne diyor? Yukarı bak: tavan gerçekten o kadar yüksek mi?
2. F5'e birkaç kez daha bas. Kat numarası neden değişiyor?
3. Kat 0'da zemini olan bir hacim neden hep tek katlıdır? (İpucu: hacim hangi yöne uzuyor?)
4. Zemini kat 5'te, 3 katlı ve 10 m yüksek bir hacmin tavan plakasının üst yüzü hangi y'dedir? Hesapla, sonra `VolumeRulesTests.cs` içindeki `TavanPlakasi_UstYuzu` tablosundan kontrol et.
5. `WorldSettings.cs`'te `volumeProbability` değerini 0.5'ten 1.0'a çıkar ve oyna. Hacim sayısı iki katına çıkıyor mu? Neden? (Sonra değeri geri al; bazı testler varsayılan değere göre yazıldı.)
