# 25. Koridor biçimleri: çıkmazlar, kavisli dönüşler, sığınak kesiti

Yalnızca tesis düzeni (bölüm 18). Kayıt biçimi değişmez: biçimler parçanın kutularından, şablonundan ve kayıttan okunur.

## Uçlar ve çıkmazlar

- Koridorun uç kapısının arkasına **aynı eksende düz çıkmaz koridor gelmez**: oda, depo ya da L koridor gelir (kapıdan sonra 3-5 m, sonra yana; toplam en çok 15 m).
- **Kapısız uç:** koridor kurulurken uç kapılarının yaklaşık %20'si yerine koridor 4-10 m uzar ve duvarla biter (`TryBlindMain`, `TryBlindSide`). Son kapıdan sonraki boş kısım en çok 15 m'dir.
- Uçta bağlantı kapısı olacaktıysa ana koridor ancak geride en az 2 bağlantı kapısı ve dünyada en az 3 açık bağlantı kapısı varsa kapısız biter.
- **Tıkanmama:** dünyada 3 ya da daha az açık bağlantı kapısı kaldıysa bağlantı kapısı önce yeni dal dener; geri bağlanma sona kalır, çıkmaz hiç denenmez.

## Dönüş kutusu (`CorridorTurn`)

- Dönüş, kenarı S = r + W olan kare bir hücredir (W iç genişlik, r iç yarıçap). Dik iki yüzünde kapı değil tam kesit açıklık vardır. Kutudan tanınır, ayrıca kaydedilmez.
- r sırayla 6, 4, 2 m denenir. Hash ile %70 kavis, %15 pah (r = 1.5 m), %15 kapılı keskin köşe; sığmazsa keskin köşe.
- Katılar (`CorridorSolids`): içte r yarıçaplı çeyrek daire (tek prizma), dışta S yarıçaplı yayın dışını kapatan üçgen prizmalar. Çeyrekte 16 dilim, zeminden tavana, hem görünür hem çarpışır; yay duvarının normalleri yumuşaktır.
- Yatay bağlantı koridorlarının %35'i L ya da 6-16 m yana kayan S dener; iki dönüşü de kavislidir. Sığmazsa düz kalır.
- Kontrol noktası dolanması ve galeri yolları keskin köşeyle kalır.
- Dönüş kutusunda kapı, yuva, yıkıntı, krater, kolon ve boru olmaz; tavanda tek lamba vardır. Yol ağı yayın orta çizgisinden geçer.

## Sığınak kesiti (`CorridorProfile`)

- Yalnızca **eski** Lojistik sektörünün ana, yan ve yatay bağlantı koridorları (`FacilityState.ProfileFor`, kayıttan hesaplanan saf fonksiyon):
  100 m yatay ve 48 m dikey çevrede Gizli ya da Eski Tesis varsa eski; yoksa ilk sektörden en az 4 kat aşağıdaysa %60 eski. Eski sektörün aşağı bağlantısında Gizli ağırlığı 3 katıdır.
- Sektör başına tek çeşit: **sekizgen** (üstte genişliğin %25'i kadar 45° pah) ya da **tonoz** (üst köşe 8 dilimli yay). İkisinde de altta 0.3 m yatay, 0.9 m dikey eğim: tırmanılamaz.
- Alt eğim yalnızca çizilir; çarpışan, içindeki 0.18 m'lik görünmez dik levhadır (`SolidRole.Guard`, 1.6 m yüksek, uçları inceliyor). Eğimin kendisi çarpışsaydı yaslanan oyuncunun yer kontrolü zemini değil eğimi görür, koşarken hız verilmez ve oyuncu takılırdı.
- Yaklaşık 5 m'de bir 0.3 m eninde, 0.12 m çıkıntılı beton kaburga; yalnızca görünür, çarpışmaz. Dönüşle birleşen yüzü de kaburga kapatır.
- Kapının iki yanında 0.3 m payla düz duvar nişi kalır. Ortadaki 1.8 m'de en az 2.4 m baş yüksekliği vardır.
- Kit: kolon, kiriş, krater, kapatan yıkıntı, boru ve tava yok; tek tür tavan lambası; yerdeki eşya alt eğimin dışında.

## Ölçümler (10 seed × 500 açılış)

Düz kapılı çıkmaz 0 (önce 25), kavisli dönüş 239 (bütün koridor dönüşlerinin %57'si), S bağlantı 34, sekizgen 42, tonoz 38, çarpışma 0, kilit 3/5000. 400 seed × 150 açılışta tıkanan 2 (önceki kodda 5).

Kabul: `CorridorShapeTests`, `CorridorShapeWalkTests` (`docs/testler.md`).
