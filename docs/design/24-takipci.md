# 24. Görünmez takipçi

Amaç: oyuncu hiçbir şey görmez ama "burada benden başka biri var" der. Modeli, sesi, saldırısı, kovalaması ve ölümü yoktur; yalnızca
var olan sistemleri kullanır. Kaydı **yalnızca okur**: çözülmemiş kapıyı çözdürmez, üretim başlatmaz. Açık ve kapalıyken kayıt aynıdır.

**Yol ağı** (`Core/Nav`; `NavGraphBuilder` → `NavGraph`): kayıt satırı satırı okunur (karede en çok 4), ağ yalnızca büyür.
- Hücrenin her kapısının 0.7 m içinde bir nokta vardır. Kapı çözülünce eşiğine bir düğüm konur ve iki tarafın iç noktalarını bağlar;
  çözülmemiş ya da kilitli kapının eşiği yoktur, yani duvardır. Çözülmüş ama kapalı kapıdan takipçi geçer.
- Oda: ortası ve kapı içleri birbirine bağlıdır. Koridor: eksende en çok 6 m arayla zincir. Yıkıntı zinciri keser; yol baypastan gider.
- Merdiven: yol kolların orta çizgisinden. Taşıyıcı ayak: rampanın orta çizgisi (rampa arka planda hazır olunca eklenir).
- Hazır modülün `ModuleAiNode`'ları düğümdür. Kutular arası iç açıklığın eşiği `Opening` düğümüdür.
- Noktalar parçanın kutularından ve soketlerinden gelir; hücre kurdurulmaz. Mobilya hesaba katılmaz (takipçi görünmezdir).
- `NavSearch`: A* (hedefli) ya da uzaklık alanı (hedefsiz); karede 64 / 48 düğüm, kalanı sonraki karede.

**Takipçi** (`World/Stalker`; `StalkerBrain`): kenarlarda 1.6-3.5 m/sn yürür. Rastgelelik tohum + sayaç.

| Durum | Ne yapar |
|---|---|
| Uzak | Ağda 40-80 m uzakta gezinir |
| Takip | Oyuncunun geçtiği düğümlerden, yaklaşık 24 m geriden (18-35 m) |
| Önde | Bakılan yönde 20-40 m ileride, açılmış bir yerde |
| Çekilme | Oyuncu 12 m'ye gelince, onun çevresinden geçmeyen bir yoldan en az 40 m uzağa |
| Olay | Elektrik olayında 12-18 m'ye yaklaşır; olay bitince Çekilme |

Noclip'te, sonsuz düşüşte ve taşıyıcı ayakta bekler. 110 m'den uzakta ya da yolsuz kalırsa 4 sn sonra oyuncunun görmediği ve 40 m'den uzak
bir düğüme taşınır. İz zamanı gelince görünen hücrelerden geçmeye çalışır.

**İzler** (`StalkerTraces`): yalnızca oyuncunun görebileceği, ama yakınında olmayan yerde.
- Sensörlü lamba: takipçinin geçtiği dilim yanar (`LampSensor.Touch`), oyuncu en az 20 m uzaktaysa. Sensör yalnızca raylı uzun koridordadır.
- Kapı: 1-10 m önce geçtiği **açık** kapıyı `RequestClose` ile kapatır; oyuncu 8 m'den uzaksa. Kilitlemez, E ile açılır.
- Lamba: yatayda 6 m içindeki en çok 3 lamba 0.5-2 sn titrer (`LampOutage.BeginShiver`). Elektrik olayı varken olmaz, olay başlarsa biter.
- Eşya: 3 m yakınındaki bir eşyayı 0.8-1.4 m/sn iter (`KitPropSet.TryShove`).
- Yer değiştirme: oyuncunun 15 m'den gördüğü bir sandalye, odası 20 sn görünmez kalınca 1-3 m kayar ve en yakın kapıya döner. Çakışmaz,
  kapılar arası 1.2 m yol kalır (`FloorPlan`), eşya başına bir kez. Yalnızca tek kutulu, hazır modül olmayan odada.

**Gerilim** (`StalkerTension`, 0-100): erişim seviyesi, son izden beri geçen süre ve elektrik olayıyla artar, her izden sonra 35 düşer.
Ara, alanın en çok süresinden en az süresine gerilimle iner. Aynı tür art arda iki kez olmaz. Alana girince ilk 60 sn iz yoktur.
Sayılar `Assets/_Project/Settings/Takipci.asset`'tedir; satırı olmayan alanda (Halka Açık, Personel) iz yoktur.
En az süre kesindir. En çok süre hedeftir: o an hiçbir iz uygun değilse yarım saniyede bir yeniden denenir.
`KitPropEvents` ("az önce biri geçti") aynı saati paylaşır (`TraceClock`): biri olunca öbürü de bekler. İz olmayan alanda o olay eskisi gibidir.

**Hata ayıklama** (Editor/debug build): **T** kapsül ve yol çizgisi ile durum kutusu, **G** süreye ve alana bakmadan uygun bir izi dener,
olmazsa her türün nedenini yazar.

Ölçüm (batchmode, 30 dk): ortalama 0.001 ms, en uzun 0.8 ms; yürürken bellek ayırmaz.
