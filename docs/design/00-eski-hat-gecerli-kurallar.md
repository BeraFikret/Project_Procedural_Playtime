# 00. Arşivlenen bölümlerden hâlâ geçerli olan kurallar

Kaynak: arşivdeki bölüm 1-5 ve 10-13 (parantezdeki sayı bölüm numarasıdır). Bölüm 14 yalnızca arşivdedir, taranmadı.
"(doğrulanmadı)": kural metinden alındı, koda ya da teste tek tek bakılmadı.

## Eski ızgara hattı (`LegacyGrid`; testleri yeşil kalmalı)
- (1) Hücre 4 m, chunk 16 × 16 hücre (64 m), duvar 3 m yüksek, 0.2 m kalın, yalnızca 90°.
- (2) Her hücre yalnızca kuzey ve doğu kenarının sahibidir; karar `hash(seed, x, z, eksen) < olasılık` (~0.35). Komşu chunk'a bakılmaz.
- (3) `ChunkData` saf veridir, GameObject içermez. Aynı seed + kat + koordinat, üretim sırasından bağımsız, birebir aynıdır.
- (3) Görünüm havuza döner; veri LRU önbellektedir, önbellekli ve önbelleksiz sonuç aynıdır.
- (4) Yükleme yalnızca chunk koordinatı değişince tetiklenir, yarıçap 3, karelere yayılır; sis belirmeyi gizler.
- (5) Spawn çevresindeki 3 × 3 hücrenin kenarlarında duvar yoktur.
- (10) Kat aralığı 3.5 m (3 m duvar + 0.5 m plaka), zemin üstü `y = -kat × 3.5`. Kat 0'ın seed'i `worldSeed`, diğerleri `WorldHash.LevelSeed`.
- (10) Rampalar varsayılan kapalıdır (`WorldSettings.EnableRamps`); testler açarak çalışır. Rampa hacme değerse hacim kazanır.
- (10) Hacim (`VolumeSpec`) 1-3 kat kaplar, zemininden yukarı uzar, kat 0'ı aşmaz. İç yükseklik 0.5 m adımlı, en çok `kat × 3.5 - 0.5`.
- (10) Hacim chunk'ın kenar hücrelerine ve spawn bloğuna (+1 hücre) taşmaz. Çakışmada sıra: çok katlı, sonra zemini üstte, sonra yer sırası (doğrulanmadı).
- (10) Hacmin içi açık; sınır kenarı normal duvar kuralına uyar; üst kattaki açık kenar balkondur; en üst katta 2.5 m'den alçak açıklık dolu duvardır (doğrulanmadı).
- (10) `VolumeRules` saf fonksiyondur: üst kat chunk'ı alttaki chunk yüklü olmadan aynı hacmi bulur.

## Spawn kompleksi ve noclip (`TestComplex`, `NoclipController`)
- (11) Spawn kompleksi seed'den bağımsızdır: spawn odası orijinde, yarıçap 10 m, yükseklik 4 m, y = 0, 16 kenarlı, yarım adım kaydırılmış (kapılı kenarlar +X, +Z, -Z'ye bakar).
- (11) Koridor 60 × 4 × 3 m, yan odalar 6 × 6 × 3 m; gözlem odasına yalnızca pencereden bakılır. (Tesis yerleşimi kendi girişini kullanır, bkz. 18.)
- (11) Noclip `CharacterMovement`'ı değiştirmez, `Behaviour` alanıyla geçici kapatır; `PlayerLook` açık kalır. Kapanınca hız sıfırlanır, her şey geri gelir.
- (11) Noclip açıkken gövde kinematiktir, çarpışma ve düşme güvenliği kapalıdır. V aç/kapa, B bütün hücreler, tekerlek 5-300 m/sn, Shift × 4, Ctrl × 0.25.
- (11) Noclip yalnızca Editor ve Development build'dedir.

## Site ağacı (`WorldDefinition.ShaftSites`, `SiteStructureSource`)
- (12) Site ızgarası 640 m; kök şaftın merkezi bir site merkezidir. `SiteGenerator.Generate` saf fonksiyondur; yeni hash kanalı hep sona eklenir.
- (12) Her site köke yaklaştıran bir komşusunu ebeveyn seçer: zincir tier adımda köke varır, döngü olamaz. Ek bağlantı olasılığı 0.15, iki uçtan aynı karar çıkar.
- (12) Hiçbir yapının tabanı -3000 m'nin altına inmez; derinlikler `WorldSettings`'ten okunur. Kök şaft 900 m, diğerleri 300-3000 m.
- (12) Kenar sayısı 8'in katıdır; şaft duvarı 1 m. Bölüm başına bir kenarda tek kapı; kapı bant sınırına taşmaz. (84 m'lik bölüm boyu eskidir, bugün 28 m.)
- (12) Trunk: 4 × 3 m düz koridor, `y = -3.5 × k`, dört trunk en az 7 m aralıklı. Köke bağlananlar y ≤ -7 m, batıdaki ≤ -14 m. Uçlar şaft yüzüne ±1e-3 m oturur.
- (12) Bir site yalnızca kendi karesine yapı koyar; istisna sahibi olduğu doğu ve kuzey trunk'larıdır. Kaynak bu yüzden batı ve güney komşuyu da okur.
- (12) Kararlar tamsayıdır (1/16 m, `IntTrig`), float trigonometriye bağlı değildir.
- (12) Site önbelleği 64 site, LRU. Arka planda üretilen site, eşzamanlı üretilenle birebir aynıdır; biten işler ana iş parçacığında alınır.
- (12) `VerticalRuns`: bir chunk sorgusunun maliyeti şaftın boyuna bağlı değildir.
- (12) Spawn'dan bütün hücrelere portal grafında ulaşılır (gözlem odası yalnızca pencereden).

## Rampa (`RampPlanner`)
- (12) Tek, monoton sarmal; her kapıda düz platform; eğim ≤ 20°; turlar arası ≥ 4 m net boşluk; 4 m geniş, 0.4 m kalın, 1.1 m korkuluk.
- (12) İstek sırası sonucu değiştirmez; olanaksız istek hata metniyle reddedilir. Tek kapılı plan M4b rampasıyla birebir aynıdır.
- (13) Ara sahanlık eğimi ~15.8°'nin üstüne çıkaracaksa daha az sahanlık konur: 5 m/sn yürüyüşte kapsül yerden ayrılmamalı.
- (13) Dikdörtgen şaftta kapılar yalnızca dört yanın ortasındadır; köşeler düzdür ve kat sahanlığı sayılmaz.

## Şaft içi dolgu (`Core/Interiors`)
- (13) Dolgu 28 m'lik bantlarda, (seed, şaft, bant) ile bağımsız üretilir; sıra sonucu değiştirmez. Boş bant oranı dolgu türü başına ≤ %10.
- (13) Havada parça yok: her yürünen parça bir duvar sahanlığından ulaşılır. Merkez kule yalnızca dev dikdörtgendedir.
- (13) Üst üste parçalar arasında ≥ 2.5 m; merdiven planı 30°, sınır 32°; korkuluk 1.1 m, yalnızca bağlı ağızlarda açık.
- (13) Önbellek şaft başına 64 bant; `Prefetch` arka planda üretir, sonuç eşzamanlı üretimle aynıdır.

## Merdiven ve çarpışma
- (13) Merdiven = görünen basamaklar (`Visual`) + düz eğik çarpışma plakası (`Collision`) + korkuluk (`Both`). Hiçbir collider'da basamak yüzü yoktur.
- (13) Zemine 2.5 m'den yakın parçaların altı kaideyle doludur; oyuncunun sıkışacağı boşluk kalmaz (doğrulanmadı).
- (13) LOD'da detay ve `Visual` katılar atlanır, `Collision` katılar çizilir.

## Oyuncunun yer kuralı (`CharacterMovement`; testteki kopyası `PlayerMotor`)
- (13) Zemin kararı layer'a değil temas eğimine bakar: ≤ 60° yerde ve zıplanabilir, ≤ 40° yüzey takibi. `groundMask` = Default + Ground.
- (13) Takipte kapsül yüzeyin 2 cm üstünde durur: chunk sınırındaki hayalet temasları önler.
- (13) Zıplanan adımda takip yoktur; zıplamadan sonra 0.1 sn takip ve ikinci zıplama yoktur.

## Uzak halka (`FarRing`)
- (13) Sis 256 m'de başlar, 512 m'de biter. Yakın halka (3 chunk yatay, 5 dikey) tam detay ve collider'lıdır; ötesi LOD ve collider'sızdır.
- (13) Yakın ve uzak parça aynı karede değişir: delik, üst üste binme ve bir karelik boşluk yoktur. Kapalı kapının arkası uzakta da çizilmez.
- (13) Kurma döngüsü, tahmini süresi bütçeyi aşacak adımı başlatmaz; her karede en az bir adım atılır.
