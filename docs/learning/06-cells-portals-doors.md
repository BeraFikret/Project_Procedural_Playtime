# 06 — Hücreler, portallar ve kapılar

Önceki notta odaları boşluğa yerleştirmiştik. Bir kapıdan dışarı bakınca havada asılı başka odalar görünüyordu. Yeraltında olduğumuzu hissettirmek için bunu değiştirdik: **göremeyeceğin oda artık hiç yok.**

## 1. Hücre ve portal

- **Hücre:** görünürlüğün en küçük parçası. Bugün bir hücre = bir oda (şaftta buna rampa ve korkuluk da dahil). Bir hücre ya bütünüyle çizilir ya da hiç çizilmez.
- **Portal:** hücrenin duvarındaki açıklık, yani kapı, pencere ya da tamamen açık kenar.
- **Bağlantı:** "bu kapının arkasında şu hücre var" bilgisi.

Başlangıç bölgesi elle yerleştirilmiş geçici bir test alanı:

```
        [kuzey odası]=[gözlem odası]        = pencere
              +
          (  spawn  )+[==== koridor 60 m ====]+(      şaft, Ø 256 m      )
              +                                              + kapı
        [güney odası]
```

## 2. Portal görünürlüğü neden hızlı?

"Hangi üçgen görünüyor?" diye sormak pahalıdır, binlerce üçgen var. Biz başka bir soru soruyoruz: **"Hangi kapılar açık?"** Bunun için birkaç adım yeter:

1. Oyuncunun hücresinden başla. O görünür.
2. Her portalına bak. Pencere ya da açık kapıysa arkasındaki hücre de görünür.
3. Yeni bulduğun hücrelerde aynısını yap. En çok 4 portal öteye git.

Bu yönteme **enine arama** (BFS) denir; suyun açık kapılardan yayılması gibi düşünebilirsin. Hesap her karede değil, yalnızca oyuncu başka hücreye ya da chunk'a geçince veya bir kapı açılıp kapanınca yapılır.

## 3. İki kademe: çizilen ve hazır bekleyen

Kapıyı açtığın anda arkasındaki oda hazır olmalı. Ama kapı kapalıyken onu çizmek israf. Çözüm:

| Kademe | Kim? | Mesh ve collider |
|---|---|---|
| `Rendered` | Gördüğün hücreler | Hazır ve **açık** |
| `Prepared` | Kapalı kapının hemen arkası | Hazır ama **kapalı** |
| `Hidden` | Diğerleri | Yok |

Kapı açılınca `Prepared` olan hücrenin yalnızca düğmesi açılır. Bu yüzden aynı karede görünür, takılma olmaz.

Kapıyı kapatınca arkadaki hücre gizlenir ama, kapalı kapının hemen arkasında olduğu için, hazır bekler. Onun da ötesinde kalanlar 3 saniye daha saklanır, sonra boşaltılır. Kapıyı hızlıca açıp kapatırsan hiçbir şey yeniden kurulmaz. Bu gecikmenin adı **histerezis**.

## 4. Kapı durumu: yalnızca farkı sakla

Sonsuz dünyada sonsuz kapı var. Hepsinin durumunu saklayamayız. Ama varsayılan durumları zaten hash'ten hesaplanıyor (yaklaşık %75'i kapalı). O zaman yalnızca **senin değiştirdiklerini** saklamak yeter. Buna **delta** (fark) denir.

`DoorStateStore` tam olarak budur: "şu kapı varsayılandan farklı, artık açık" diyen küçük bir sözlük. Kapıyı eski haline getirirsen kayıt silinir. Oda boşaltılıp geri gelse de sözlük durur. Oyunu kapatınca silinir; diske kaydetme daha sonra gelecek.

## 5. Kapı neden kayar?

Menteşeli kapı dönerken oyuncuya çarpar ve onu sıkıştırabilir. Kayar kapı yer istemez.

Küçük bir hile var: kanat aslında kaymıyor, **daralıyor**. Düz renkli olduğu için duvarın içine giriyormuş gibi görünür. Gerçekten kaysaydı köşeye yakın kapılarda duvarın öbür ucundan çıkardı.

## 6. Sarmal rampanın matematiği

Şaft 64 kenarlı bir çokgen. Rampa duvarı kenar kenar takip eder. Bir kat 14 m aşağıda. Kaç kenarda inmeliyiz ki eğim 20 dereceyi geçmesin?

- Bir kenar: `2 × 128 × sin(180° / 64)` = 12,56 m. Rampanın iç tarafı biraz kısadır: 12,17 m.
- 20 derecede bir kenarda en çok `12,17 × tan(20°)` = 4,4 m inilir.
- `14 / 4,4` = 3,2. Yukarı yuvarla: **4 eğimli kenar**.
- Sonra 1 **düz** kenar: iniş platformu. Kat kapıları burada.

Yani her kenarda 3,5 m inilir, en dik yer 16 derecedir ve bir katı inmek yaklaşık 64 m yürümektir.

Yandan, duvarı düz açarsan:

```
 kapı
 ┌─┐
 ▔▔▔▔▔╲                          y = 0    platform
        ╲___
            ╲___                          4 eğimli kenar
                ╲___
                    ╲▁▁▁▁▁╲      y = -14  platform
```

## 7. Dosya haritası

| Dosya | Cevapladığı soru |
|---|---|
| `Core/Structures/StructureCell.cs` | Hücre neyden oluşur? |
| `Core/Structures/CellPortal.cs`, `PortalLink.cs` | Bu kapının arkasında kim var? |
| `Core/Structures/CellLocator.cs` | Oyuncu hangi hücrede? |
| `Core/Structures/CellVisibility.cs` | Hangi hücreler görünüyor? |
| `Core/Structures/DoorId.cs`, `DoorStateStore.cs` | Kapı açık mı? |
| `Core/Structures/ShaftSpec.cs`, `Shaft.cs` | Şaft ve rampa nasıl kurulur? |
| `Core/Structures/TestComplex.cs` | Başlangıç bölgesi (**geçici**) |
| `Core/Streaming/CellStreamingPlanner.cs` | Hangi parça kurulmalı, hangisi boşaltılmalı? |
| `World/DoorView.cs`, `DoorViewSet.cs` | Kapının sahnedeki hali |
| `World/DoorInteractor.cs` | E tuşu ve ekrandaki ipucu |

## 8. Kendin dene

1. F3'ü aç, spawn odasında koridorun kapısını aç ve kapat. "Rendered" ve "Prepared" sayıları nasıl değişiyor? Neden?
2. Kuzey odasına gir, pencereden bak. Gözlem odası neden hep "Rendered"?
3. Kapının tam arasında durup E'ye bas. Ne oluyor? Bunu hangi metot yapıyor? (İpucu: `DoorView.cs` içinde `IsBlocked`.)
4. Güney odasının kapısını aç, F5 ile gez, sonra geri dön. Kapı hâlâ açık mı? Hangi dosya sayesinde?
5. `StructureWorld` objesinde `Max Portal Hops` değerini 1 yap ve bütün kapıları aç. Koridordan bakınca kuzey odası görünür mü? (Sonra 4'e geri al.)
6. Kat aralığı 14 m yerine 10 m olsaydı kaç eğimli kenar gerekirdi? Önce kâğıtta hesapla.
