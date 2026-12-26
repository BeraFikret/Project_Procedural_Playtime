# 11 — Kapı açılınca üretim (M8)

Şimdiye kadar dünya baştan, seed'den çiziliyordu: şaftın yanındaki her oda, sen daha oraya gitmeden "vardı". Artık öyle değil. Bu notta üç fikir var: **iskelet**, **kayıt** ve **karar**.

## 1. İskelet ve arkası boş kapılar

- İskelet hâlâ saf fonksiyondur: şaftlar, rampalar, trunk koridorları, spawn. Aynı seed her zaman aynı iskeleti verir.
- İskelette çok kapı var: şaft sahanlıklarında (dev şaftta ~28 m, orta şaftta ~14 m inişte bir) ve trunk'ların iki yanında (~24 m'de bir).
- Bu kapıların arkasında **hiçbir şey yoktur**. Oda yok, plan yok, "burası dolu" notu bile yok. Kapı kilitli de değildir.

## 2. E'ye basınca: karar

Kapıya E'ye bastığın karede `GrowthEngine.Open` sırayla şunu dener:

1. **(a)** Kapının tam karşısında aynı ölçüde başka bir boş kapı var mı? Varsa ikisi bağlanır (halka kapanır).
2. **(b)** Yoksa bir parça türü seçilir: koridor, köşe, T kavşak, oda, merdiven boşluğu ya da senin modülün. Seçim `hash(seed, kapının kimliği)` ile yapılır. Bu yüzden aynı kapı, hangi sırayla açarsan aç, sığdığı sürece aynı türü alır.
3. **(c)** Seçilen sığmazsa sıradaki türler, en sonda en küçük parçalar (küçük oda, kısa koridor, 2.5 m'lik niş) denenir.
4. **(d)** Hiçbiri sığmazsa kapı **kilitlenir** ve nedeni yazılır ("Kilitli: niş: şaft" gibi). Kilit yalnızca burada doğar.

"Sığmak" ne demek: parçanın kutuları ne daha önce büyümüş parçalara ne de iskelete (henüz üretilmemiş komşu siteler dahil, seed'den hesaplanır) değmemeli.

Kapı hemen açılmaz: önce arkasındaki parça çizilir ve collider'ı hazırlanır, sonra kapı kayar. Boşluğa bakan bir kapı göremezsin.

## 3. Kayıt (`WorldLedger`)

Her karar sıralı bir listeye yazılır: hangi kapı, hangi şablon, hangi sürüm, nereye. Kayıt kalıcıdır:

- Uzaklaşınca odaların GameObject'leri havuza döner, ama kayıt kalır. Dönünce aynı odalar aynı yerde kurulur.
- Kayıt metne yazılıp okunabilir (`Write` / `Read`). Diske kaydetme aşama 2'de bunu kullanacak.
- Aynı seed + aynı açılış sırası = birebir aynı dünya.

## Denemek için

Play'e bas, bir trunk koridorunda yan duvardaki kapıya bak: ipucu "E: kapıyı aç" der (kilitli değil). E'ye bas. HUD'daki "Büyüme" satırı son kararı ve süresini, parça sayısını yazar. Arkasından çıkan parçanın kapılarını da açabilirsin; dünya sen açtıkça büyür.
