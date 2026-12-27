# LORE: bağlam ve kurallar

Bu dosya üreticinin karar verirken bildiği hikâyeyi ve kuralların lore gerekçelerini toplar. Somut içerik (oda türü, prefab, mobilya, eşya, model, doku, ışık, tabela) burada **yoktur**; odaları kullanıcı kendisi yapar. Burada yazmayan hikâye ayrıntısı uydurulmaz; bilinmeyenler aşağıda "Açık sorular"dadır.

Teknik karşılığı: `DESIGN.md`, bölüm 17.

## Bağlam

- Yüzeyde **yasal bir yetimhane** var.
- Altında, yetimler üzerinde **gizli deneyler** yapan bir tesis çalışıyor.
- En dipte **önceki tesis** duruyor. Orada bir trajedi yaşanmış ve üstü örtülmüş; yenisi onun üzerine kurulmuş.

Oyuncunun hissedeceği şey:
- Yukarısı yasal, parlak ve düzenli.
- İndikçe yalnızca belli personelin girebildiği karanlık bölümler başlar.
- En altta, yukarıdaki yerlerin eski ve gizlenmiş benzerleri vardır.

Düzen fikri: departman departman bir yer (Half-Life 1'deki Black Mesa gibi). İlgili departmanlar birbirine yakındır (laboratuvarın yanında laboratuvar). Her departman grubunun bir rengi vardır.

## Katmanlar

Katman derinlikten gelir (spawn'ın altındaki metre). Sınırlar bölge hücresi başına en çok ±16 m oynar.

| Katman | Kimlik | Derinlik | Erişim | Aydınlık |
|---|---|---|---|---|
| YASAL | `yasal` | 0-150 m | 0 | 1.0 |
| KISITLI | `kisitli` | 150-2200 m | 1 (900 m altında 2) | 0.7'den 0.2'ye |
| ESKİ TESİS | `eski_tesis` | 2200-3000 m | 3 | 0.05 |

Erişim ve aydınlık şimdilik yalnızca bilgidir (hiçbir sistem okumuyor; HUD gösterir).

## Gruplar ve departmanlar

| Katman | Grup (kimlik) | Renk | Departmanlar (kimlik) |
|---|---|---|---|
| YASAL | Yönetim (`yonetim`) | beyaz | İdare (`idare`), Kayıt (`kayit`) |
| YASAL | Çocuk Bakımı (`cocuk_bakimi`) | sarı | Yatakhaneler (`yatakhaneler`), Eğitim (`egitim`) |
| YASAL, KISITLI | Personel (`personel`) | yeşil | Personel (`personel_dep`) |
| KISITLI | Araştırma (`arastirma`) | mavi | Laboratuvarlar (`laboratuvarlar`), Test Alanı (`test_alani`), Numune (`numune`) |
| KISITLI | Tıbbi (`tibbi`) | kırmızı | Tıp (`tip`), Cerrahi (`cerrahi`) |
| KISITLI | Teknik (`teknik`) | turuncu | Bakım (`bakim`), Enerji (`enerji`) |
| KISITLI, yalnızca 900 m altı | Özel Projeler (`ozel_projeler`) | mor | Özel Projeler (`ozel_projeler_dep`), Tutma (`tutma`) |
| ESKİ TESİS | Eski Laboratuvar (`eski_laboratuvar`) | soluk mavi | Eski Laboratuvar (`eski_laboratuvar_dep`) |
| ESKİ TESİS | Eski Yetimhane (`eski_yetimhane`) | soluk sarı | Eski Yetimhane (`eski_yetimhane_dep`) |
| ESKİ TESİS | Eski Teknik (`eski_teknik`) | soluk turuncu | Eski Teknik (`eski_teknik_dep`) |

- Spawn çevresi her zaman **Yönetim**'dir (oyuncu yasal binanın idaresinde başlar).
- Bölge yalnızca bir **etikettir** (Minecraft biyomu gibi); oda kararı değildir. Kapının arkasında, açılana kadar hiçbir karar yoktur.

## Kurallar ve gerekçeleri

| # | Şart | Etki | Gerekçe |
|---|---|---|---|
| 1 | Grup değişiyor | önce "geçiş" dene (kısa koridor) | Departmanlar arası kontrol noktası. |
| 2 | Erişim artıyor | geçiş "kontrollü" işaretlenir (yalnızca bilgi) | Aşağıya yalnızca belli personel girer. |
| 3 | Yolda art arda 3 koridor/köşe/kavşak | yenisi yasak | Ritim: koridor bitmeli, bir yere varılmalı. |
| 4 | Son 4 parçada büyük oda var | büyük oda yasak | Büyük alan özel hissettirsin. |
| 5 | Yönetim ve Personel | küçük oda x3 | Ofis düzeni. |
| 6 | Test Alanı ve Enerji | büyük oda x3 | Deney ve makine alanı. |
| 7 | Eski Tesis | koridor x2, büyük oda x0.3 | Dar, boğucu, üstü örtülmüş. |
| 8 | Aynı modül yolun son 3 parçasında | o modül x0.1 | Tekrar hissini önlemek. |

## Açık sorular

Hikâyede yazmayan, üreticinin şimdilik en basit varsayımla doldurduğu yerler (cevaplanınca veriden değişir, kod değişmez):
- Grupların ve departmanların **ağırlıkları** verilmedi. Şimdilik: YASAL'da Yönetim 3, Çocuk Bakımı 3, Personel 2; KISITLI'da Araştırma 3, Tıbbi 2, Teknik 2, Personel 1, Özel Projeler 2; ESKİ TESİS'te hepsi 1; bütün departmanlar 1.
- Eski Tesis gruplarının **departmanları** verilmedi. Şimdilik her grubun kendi adıyla tek departmanı var.
- Eski Tesis'te Personel ya da Özel Projeler'in eski karşılığı var mı?
- Spawn çevresinin büyüklüğü verilmedi. Şimdilik spawn'dan yatayda 128 m, YASAL katmanında.
- Trajedinin ne olduğu, ne zaman olduğu ve yetimhanenin bunu bilip bilmediği.
- Erişim seviyeleri oyunda neye karşılık gelecek (kart, kilit, personel kılığı)?
- Aydınlık ve renk ileride neyi değiştirecek (ışık, duvar çizgisi, tabela)? Bu iş kapsamında hiçbiri yapılmadı.
