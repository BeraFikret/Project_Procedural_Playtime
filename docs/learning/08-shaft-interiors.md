# 08 — Dolu şaftlar, merdivenler ve uzak görüş

Önceki notta siteler ve ağaç vardı: her sitenin ortasında boş bir şaft. Artık şaftların içi dolu: köprüler, merdiven labirentleri, ortada kule. Bu notta üç şeyi öğreneceğiz: içi nasıl ürettik, oyuncu merdivende neden takılmıyor ve 512 m uzağı nasıl ucuza gösteriyoruz.

## 1. Şaftın içi: bantlar

Bir şaft 3000 m derin olabilir. İçini baştan sona tek seferde üretmek hem yavaş hem gereksiz. Bu yüzden şaftı yukarıdan aşağı **28 m'lik bantlara** böldük.

```
  ┌──────────┐  bant 0   ← en üst sahanlık
  │  ═══╗    │
  │     ╚══  │  bant 1
  │   ╔═══   │
  │   ║      │  bant 2   (boş bölge: bütçe 0)
  │          │
  └──────────┘
```

- Her bant yalnızca `(seed, şaft, bant)`'tan üretilir. Sıra önemli değil: önce 50. bandı, sonra 3. bandı üretsen de aynısı çıkar.
- Her bant duvardaki bir sahanlığa bir köprüyle bağlanır. Oradan bir **ağaç** gibi büyür: plaka → köprü → plaka → merdiven → plaka... Havada asılı parça yoktur.
- **Bütçe** bir bantta kaç parça olacağını söyler. Büyük şaftlarda (Ø256) bütçe 3 katına kadar çıkar, yoksa koca boşlukta üç köprü kaybolup giderdi.

## 2. Görünen ile çarpışan aynı şey değil

Bir merdiveni düşün. Gözün basamakları görmek ister. Ama fizik motoru basamaklarla uğraşırsa kapsül her basamakta takılır, zıplar.

Çözüm: her katıya bir **rol** verdik.

| Rol | Çizilir mi? | Çarpışır mı? | Örnek |
|---|---|---|---|
| `Both` | evet | evet | köprü plakası, duvar |
| `Visual` | evet | hayır | basamak kutuları |
| `Collision` | hayır | evet | merdivenin altındaki düz eğik plaka |

Oyuncu basamakları görür ama aslında görünmez, düz bir eğik plakanın üstünde yürür. Bunu PlayMode testinde yüzlerce ışınla kontrol ediyoruz: collider'da hiç basamak yüzü yok.

## 3. Yer kontrolü: ışın yerine küre

Eskiden `CharacterMovement` kapsülün ortasından aşağı tek bir **ışın** atıyordu. Sorun: ışın ince bir korkuluğun yanından geçip gider, "havadayım" sanırsın. Merdivenin girişinde de ışın düz zemini görürken kapsülün önü eğime çarpar.

Şimdi aşağı bir **küre** atıyoruz (`Physics.SphereCast`). Küre kapsül kadar geniş, o yüzden altına giren her şeyi görür. Sonra temas yüzeyinin eğimine bakıyoruz:

- **≤ 60°** → yerdesin, zıplayabilirsin.
- **≤ 40°** → yüzey takibi açık (aşağıda).
- **daha dik** → duvara yaslanmışsın, zıplayamazsın.

Layer'a değil eğime bakmak sayesinde korkuluk üstü, parapet ve kule tepesi de zemin oldu.

## 4. Öngörülü yüzey takibi

Merdiveni çıkarken kapsül eğime çarparsa fizik motoru yatay hızını keser, yavaşlarsın. Bunu önlemek için **bir adım ileriye bakıyoruz**:

1. Küreyi, bir sonraki fizik adımında olacağın yerden de at.
2. Orada kapsülün hangi yükseklikte duracağını bul.
3. Dikey hızı tam o yüksekliğe götürecek kadar ayarla: `vy = (hedef − şimdi) / Δt`.

Böylece kapsül eğime hiç çarpmaz; yürürken merdivenin yüzeyini izler. Takip açıkken yerçekimini `AddForce` ile dengeliyoruz, o yüzden merdivende dururken kaymazsın.

**2 cm'lik deri.** Testte ilginç bir şey çıktı: merdivende yürürken hız tam chunk sınırında %87'ye düşüyordu (bu sayı cos 30°!). Sebep: her chunk'ın kendi collider'ı var. Sınırda iki collider yan yana. Fizik motoru komşunun kenarını 1 cm uzaktan "temas" sayıp kapsülü geri itiyor. Çözüm: takipte kapsül yüzeyin 2 cm üstünde süzülüyor. 2 cm, 1 cm'lik temas payından geniş, kenara hiç değilmiyor.

## 5. 512 m uzağı göstermek: uzak halka

Sis 256 m'de başlar, 512 m'de her şeyi kapatır. Her şeyi 512 m'ye kadar tam detayla, collider'larıyla kurmak çok pahalı olurdu. Bu yüzden iki halka var:

```
        uzak halka (512 m'ye kadar): LOD, collider yok
   ┌───────────────────────────────┐
   │     yakın halka (±192 m)      │
   │   ┌───────────────────────┐   │
   │   │ tam detay + collider  │   │
   │   │          @            │   │   @ = oyuncu
   │   └───────────────────────┘   │
   └───────────────────────────────┘
```

- **LOD** (Level of Detail): uzakta korkuluklar ve basamaklar atlanır. Merdiven düz rampa olarak, köprüler, kule ve duvarlar tam görünür.
- Uzak halkada **collider yok**: oraya zaten basamazsın, yaklaştığında yakın halka devralır.
- Uzak halka da **portal görünürlüğüne** uyar: kapalı kapının arkasını uzakta da çizmeyiz.

**Geçişte delik olmasın.** En zor kısım bu. Kural:

- Yaklaşırken: yakın parça çizilmeye başladığı **aynı karede** uzak parça kapanır.
- Uzaklaşırken: uzak parça hazır olmadan yakın parçayı sökmeyiz. Hazır olunca aynı karede biri kapanır, öteki açılır.

Testte 400 m aşağı inerken her karede kontrol ediyoruz: hiçbir parça bir kare bile boş kalmıyor, hiçbir parça iki kez çizilmiyor.

## 6. Takılma olmasın: arka planda üretim

Bir bandın ilk üretimi en kötü 8 ms sürebiliyordu. 60 FPS'de bir karenin tamamı 16 ms; bu bir takılma demek. Artık bantlar **arka planda** (başka bir iş parçacığında) üretiliyor. Akış, oyuncunun çevresindeki bantları önceden istiyor. Bir parçanın bandı hazır değilse sıradaki hazır parçayı kuruyor.

Sonuç aynı mı? Evet. Üretim saf bir fonksiyon. Hangi iş parçacığında, hangi sırayla üretildiği sonucu değiştirmez. Bunu da EditMode testinde 302 bantla karşılaştırıyoruz.

## 7. Kendin dene

- **V**: noclip (serbest uçuş). **B**: portal süzgecini aç/kapa.
- **N** (noclip açıkken): sıradaki dolgu tipinin en yakın şaftına ışınlanır. Köprüler → merdiven labirenti → merkez kule → boş → ...
- HUD'da şaftın biçimi, boyu ve dolgusu yazar. "Uzak halka" satırı uzak parçaların sayısını ve sisi gösterir.
- Dev şaftın ortasında aşağı bak: geometri sisin içinde yavaşça kaybolmalı, aniden bitmemeli.
