# İleride (yalnızca not, uygulama yok)

Bu dosya, M8 Aşama 1 kullanıcı testinden çıkan ama şimdilik yapılmayacak fikirleri toplar. Her biri ayrı bir
görev olarak ele alınmalı; sırası ve ayrıntısı o zaman konuşulur.

## Kapı ve geçit

- **Kapı beklemesini gizleyen açma mekanikleri:** kol çevirme, kart okutma, zorlayarak açma. Kapının arkası
  kurulurken geçen kısa süre (bugün HUD'da "E'den kıpırdamaya" diye ölçülüyor) bir animasyonun içine saklanır.
  `RequestOpen`'daki `force` parametresi zorlayarak açma için ayrıldı; şimdilik normal açma gibi davranıyor.
- **Bitişik oda yüzünden kilitli kapı:** kapı "kilitli" kalmak yerine, duvar yıkma animasyonuyla yan odaya ya da
  koridora geçit açılır. Kilit nedeni (niş başka bir parçaya, trunk'a ya da şafta çarpıyor) kayıtta zaten var.
- **Canavarların kapı kırması:** canavarlar da aynı giriş noktasını (`RequestOpen`, isteyen kimliğiyle) kullanır;
  kırma, zorla açmanın bir türü olabilir.
- **Multiplayer:** birden çok oyuncu aynı dünyada. Kayıt sırası (istek karesi, eşitse kapı kimliği) bunun için
  seçildi; sunucu karar verip kaydı oyunculara dağıtabilir.

## Hareket ve dünya

- **Eğilme/sürünme ve ventler:** vent ve kapaklar bugün "henüz açılmıyor"; eğilme ve sürünme gelince büyüyebilirler.
- **Asansör.**
- **Eşyaları fiziksel olarak her yere atma.**
- **Dev şaftlarda kapılar arası yürüyüş:** bugün 450-650 m. Kapı yönlerini 4'ten fazlaya çıkararak (örneğin
  sekizgen şaftta 8 yön) iki kapı arasındaki rampa yürüyüşü kısaltılabilir.

## Performans

- **Prosedürel üretim ve akış için genel optimizasyon turu:** karar süresindeki çöp toplama (GC) sıçramaları,
  kapı açılış gecikmesini kısaltma, site ve bant üretimi, kurulum bütçesi.
