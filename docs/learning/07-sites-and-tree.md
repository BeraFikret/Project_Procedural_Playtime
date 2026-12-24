# 07 — Siteler ve ağaç

Önceki notta tek bir şaft ve elle yerleştirilmiş birkaç oda vardı. Kapılar çoğu zaman boşluğa açılıyordu. Artık dünyanın **iskeleti** var: her yer birbirine bağlı ve sonsuza kadar uzuyor. Hem de her şey yalnızca `(seed, koordinat)`'tan hesaplanıyor.

## 1. Site ızgarası

Dünyayı 640 m'lik karelere böldük. Her kareye **site** diyoruz. Her sitenin ortasında bir şaft var, çevresinde de koridorlar ve odalar.

```
   (-1, 1)      (0, 1)      (1, 1)
      o -------- o -------- o          o  = şaft
      |          |                     -- | = trunk koridoru
   (-1, 0)      (0, 0)      (1, 0)
      o -------- @ -------- o          @  = kök (spawn şaftı)
                 |          |
   (-1,-1)      (0,-1)      (1,-1)
      o -------- o          o
```

- Izgara, **kök şaftın merkezi** bir site merkezi olacak şekilde kaydırıldı. Böylece M4b'deki spawn odası, koridor ve şaft olduğu yerde kaldı.
- **Tier** = köke Manhattan uzaklığı: `|x| + |z|`. (1, 1) sitesinin tier'ı 2'dir. Tier arttıkça şaftlar derine inmeye eğilimlidir.

## 2. Ağaç neden hiç döngü yapmaz ve neden her yer bağlıdır?

Kök dışındaki her site bir **ebeveyn** seçer: 4 komşusundan **köke bir adım daha yakın** olanlardan biri. Bu yalnızca bir kuraldır, ama iki önemli sonucu var:

1. **Döngü olamaz.** Her ebeveyn adımında tier tam 1 azalır. 5 → 4 → 3 ... Sayı hep küçülüyorsa aynı siteye geri dönemezsin.
2. **Her site köke bağlanır.** Tier 0'a inene kadar adım atarsın; tier 0 yalnızca kökün kendisidir. (3, 2) sitesi kökte tam 5 adımda biter.

İki aday varsa (örneğin (3, 2) için batı ve güney) hash seçer. Tek aday varsa (eksen üstündeki siteler) o seçilir. Karar yalnızca `(seed, site)`'a bağlı. Komşulara sormak gerekmez, bu yüzden hangi sırayla yüklersen yükle aynı ağaç çıkar.

Ağaç tek başına biraz sıkıcıdır: iki komşu arasında hep tek bir yol olur. Bu yüzden ağaçta olmayan her komşu çifti için %15 olasılıkla bir **ek bağlantı** daha var. Bu karar **iki uçtan da aynı** çıkmalı, yoksa koridorun bir ucu olur, öbürü olmaz. Çözüm: kenarın kimliğini hep aynı uçtan (batı ya da güney sitesinden) hesaplamak. Buna **kanonik kimlik** denir.

## 3. Trunk: iki şaft arasındaki uzun koridor

Bağlı iki şaft arasında, merkezleri birleştiren eksende düz bir koridor var: 4 m geniş, 3 m yüksek, 382-575 m uzun. İki ucunda kapı var.

- Kapının yüksekliği `y = -3.5 × k`. k'yi hash seçer, ama bir kuralla: doğu-batı trunk'ları ve kuzey-güney trunk'ları farklı **yükseklik sınıflarındadır** (k mod 8 = 0, 2, 4 ya da 6). Bu yüzden bir şaftın dört trunk kapısı arasında hep en az 7 m olur ve rampa hepsine uğrayabilir.
- Köke bağlanan trunk'lar spawn kapısından (y = 0) en az 7 m aşağıdadır. Batı trunk'ı en az 14 m aşağıdadır, çünkü spawn kompleksinin tam altından geçer.

## 4. RampPlanner: rampa kapılara nasıl uğrar?

M4b'de rampa sabitti: 14 m'de bir platform. Şimdi şaftın kapıları siteden siteye değişiyor. **RampPlanner** bir kapı listesi alır (kenar, y) ve tek bir sarmal rampa kurar:

1. Kapıları yukarıdan aşağıya sıralar.
2. İki kapı arasındaki inişi, aradaki kenarlara eşit böler.
3. Eğim 20°'yi geçecekse araya **tam bir tur** ekler (rampa daha uzun yoldan iner).
4. Her kapının önüne düz bir platform koyar, eşiği tam platform hizasında.
5. Bir tur alttaki rampayla arada en az 4 m boşluk var mı, diye bakar. Yoksa açık bir hata verir.

Aynı kenarda iki kapı da olabilir (kök şaftın batısında spawn kapısı ve batı trunk'ı). O zaman şaft iki **bölüme** ayrılır: üst bölümün zemini, alt bölümün tavanı yoktur. Dışarıdan tek bir şaft gibi görünür.

## 5. Odalar ve çarpışma (SAT)

Her şaftın boş yönlerinden 0-4 **kol** çıkar: kısa bir koridor (8-40 m) ve ucunda bir oda. Bazen odanın başka bir kapısından bir koridor ve oda daha. Ama odalar birbirine, trunk'lara ya da şafta girmemeli.

İki dışbükey şeklin çakışıp çakışmadığını **ayıran eksen teoremi** (SAT) söyler:

> İki dışbükey şekil arasına bir çizgi çekebiliyorsan çakışmıyorlardır. Böyle bir çizgi varsa, şekillerden birinin kenarına paralel olanlardan biri mutlaka işe yarar.

Yani her kenar yönü için iki şeklin o yöndeki "gölgesine" bakarız. Gölgeler bir yönde bile ayrıksa şekiller çakışmaz. Biz buna 1 m boşluk ve Y aralığını da ekliyoruz. Üst üste farklı yükseklikteki iki oda çakışmaz.

Önemli ayrıntı: bu hesap **tamsayılarla** yapılıyor (1/16 m birimi ve tam derecelik bir kosinüs tablosu, `IntTrig`). Neden? Float trigonometrisi farklı bilgisayarlarda son hanede farklı sonuç verebilir. "Bu oda var mı yok mu?" kararı o son haneye bağlı olursa iki oyuncu farklı dünya görür.

## 6. Önbellek: aynı siteyi neden tekrar tekrar üretmiyoruz?

Bir site üretmek, şaft ne kadar derinse o kadar uzun sürer: 300 m'lik bir şaft birkaç ms, 3000 m'lik bir şaft Unity'de ~18 ms. Oyuncu yürürken aynı siteye her karede birçok kez sorulur (hangi hücredeyim, ne görünüyor, kapının arkasında ne var). **SiteCache** son kullanılan 64 siteyi tutar (LRU: en uzun süredir kullanılmayanı atar). Önbellek yalnızca hızdır: kapatınca sonuç **birebir aynıdır**. Bunu bir test denetliyor.

## 6b. Kilometrelerce derinlik

Harita artık **3000 m** derin (`WorldSettings.MaxWorldDepthMeters`). Kök şaft 900 m, diğerleri 300-3000 m. Bu kadar uzun bir şaftı akıcı tutmak için üç fikir var:

- **Sabit bölümler.** Bir odanın her kenarına tek kapı konabilir. 3000 m'lik bir şaftta aynı kenara çok kapı düşer, o yüzden şaftı **84 m'lik** üst üste dilimlere (bölümlere) bölüyoruz. Bölüm sınırları dünyada sabittir: y = -0.5, -84.5, -168.5, ... Böylece komşu site, bizim şaftımızı hiç üretmeden "trunk kapısı hangi bölümde?" sorusunu cevaplayabilir. Kapının numarası `bölüm × 64 + kenar`.
- **Y indeksi.** Rampa binlerce dilimden oluşur. Oyuncunun bulunduğu 32 m'lik chunk için hepsine tek tek bakmak yavaş olurdu. Dilimler aşağı doğru sıralı olduğu için **ikili arama** (binary search) ile o yüksekliğe değen dilimleri hemen buluyoruz (`VerticalRuns`). Şaft 300 m de olsa 3000 m de olsa sorgu aynı hızdadır.
- **Arka planda üretim.** Derin bir site 2 ms'den uzun sürer: bir karede yapılırsa oyun takılır. Bu yüzden komşu siteleri başka bir iş parçacığında (`Task.Run`) önceden üretiyoruz. Üretim saf fonksiyon olduğu için hangi iş parçacığında yapılırsa yapılsın sonuç birebir aynıdır.

Oda sayısı da derinlikle büyür: ortalama **her ~80 m'de bir** kol kapısı (`ChamberDoorSpacingMeters`).

## 6c. Noclip: dünyayı uçarak gezmek

F5 ışınlanması kaldırıldı; yerine **noclip** geldi (yalnızca Editor ve Development build'de):

| Tuş | Ne yapar |
|---|---|
| V | Noclip aç/kapa |
| WASD | Bakış yönünde uç |
| Space | Yukarı |
| Ctrl / Shift | Yavaş / hızlı |
| Fare tekerleği | Temel hız (5-300 m/sn, F3 ekranında) |
| B | Portal süzgeci: kapalıyken çevredeki bütün hücreler görünür |

Noclip açıkken çarpışma, yerçekimi ve düşme güvenliği kapalıdır. `CharacterMovement` kodu **değişmedi**: `NoclipController` onu sadece geçici olarak kapatıyor (`enabled = false`), noclip kapanınca geri açıyor. Bu, başkasının yazdığı bir bileşene dokunmadan davranışı değiştirmenin yaygın bir yoludur.

## 7. Dosya haritası

| Dosya | Cevapladığı soru |
|---|---|
| `Core/Sites/SiteCoord.cs`, `SiteMath.cs` | Bu nokta hangi sitede? Sitenin merkezi nerede? |
| `Core/Sites/SiteTree.cs` | Ebeveynim kim? Bu iki komşu bağlı mı? |
| `Core/Sites/SiteShafts.cs`, `ShaftShape.cs` | Şaft ne kadar geniş ve derin? Üstü açık mı? |
| `Core/Sites/SiteTrunks.cs` | Trunk hangi yükseklikte? |
| `Core/Sites/ChamberShapes.cs`, `ReservedShape.cs`, `IntTrig.cs` | Oda biçimi; çakışıyor mu? |
| `Core/Sites/SiteGenerator.cs` | Bir sitenin bütün hücreleri |
| `Core/Sites/SiteCache.cs`, `SiteStructureSource.cs` | Bu bölgede hangi hücreler var? |
| `Core/Structures/VerticalRuns.cs` | Bu yüksekliğe hangi rampa dilimleri değiyor? |
| `World/NoclipController.cs` | Noclip (V, B, tekerlek) |
| `Tests/PlayMode/SiteTour.cs` | Testlerin uğrak noktaları (eski F5 durakları) |
| `Core/Structures/RampPlanner.cs` | Rampa kapılara nasıl uğrar? |
| `Core/Structures/TestComplex.cs` | Spawn kompleksi (kök sitenin sabit içeriği) |
| `World/StreamingDebugHud.cs` | F3 ekranındaki site, tier ve şaft bilgisi |

## 8. Kendin dene

1. F3'ü aç, V ile noclip'e geç ve komşu sitelere uç. Her sitede "Site", "Tier" ve "Ebeveyn" nasıl değişiyor? Komşu sitede ebeveyn neden hep köke doğru?
2. Kâğıda (2, 1) sitesinden köke giden iki olası yolu çiz. İkisi de kaç adım? Neden hiçbiri 3'ten uzun olamaz?
3. Bir şaftın doğu ve kuzey trunk'ları aynı yüksekliğe düşebilir mi? `SiteTrunks.ClassOf`'a bakıp cevapla.
4. `WorldSettings.ExtraLinkProbability` 0 olsaydı haritada kaç döngü olurdu? 1 olsaydı?
5. Bir tur 64 kenarlı Ø256 şaftta 20 m aşağıdaki bir sonraki kenara kapı istenirse ne olur? (İpucu: `RampPlanner` eğimi 20°'nin altında tutmak için ne ekler?)
6. EditMode testlerini çalıştır ve `Diagnostics_TreeMap_AndStatistics` çıktısındaki haritada kendi yaptığın bir ebeveyn zincirini oklarla takip et.
7. Noclip'te bir şafttan aşağı 300 m/sn ile in (tekerleği yukarı çevir). F3'teki GameObject sayısı inerken büyüyor mu? Neden büyümemesi gerekir?
8. y = -1000 m'deki bir kapı kaçıncı bölümdedir? (İpucu: bant sınırları -0.5 - 84·j.)
9. B'ye bas: hangi hücreler birden göründü? Normalde onları neden çizmiyoruz?
