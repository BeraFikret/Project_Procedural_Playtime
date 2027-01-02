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

**Takipçiler** (`World/Stalker`; `StalkerPack` → en çok 3 `StalkerBrain`): yol ağı ve oyuncu uzaklık alanı (`StalkerField`) ortaktır,
yalnızca yol aramaları ayrıdır; karede bir takipçi hedef seçer. Her birinin tohumu farklıdır. Sayılar `Takipci.asset`'in alan satırındadır:

| Alan | Takipçi | Hız m/sn | İki iz arası sn | Girişte izsiz sn | Geçerken lamba | Olay çarpanı | Çekilme | Yerleşme |
|---|---|---|---|---|---|---|---|---|
| Halka Açık, Personel (satır yok) | 0 | - | - | - | - | 1 | - | - |
| Lojistik | 1 | 2-4.5 | 150-300 | 60 | %5 | 1 | 12 m | 40-80 m |
| Üst Düzey | 1 | 2-4.5 | 100-200 | 60 | %8 | 1.15 | 12 m | 40-80 m |
| Gizli | 2 | 3-6 | 45-100 | 30 | %15 | 1.3 | 9 m | 25-50 m |
| Eski Tesis | 3 | 4-7.5 | 30-70 | 20 | %20 | 1.5 | 7 m | 25-50 m |

Alan değişince sayı 5 sn'de bir, birer birer değişir: yenisi görünmeyen yerde belirir, fazlası görünmeyen yerdeyken kaybolur.

| Durum | Ne yapar |
|---|---|
| Uzak | Yerleşme uzaklığında gezinir |
| Takip | Oyuncunun geçtiği düğümlerden, yaklaşık 24 m geriden (18-35 m); aynı anda en çok biri |
| Önde | Bakılan yönde 20-40 m ileride, açılmış bir yerde |
| Çekilme | Oyuncu çekilme uzaklığına gelince, onun çevresinden geçmeyen bir yoldan yerleşme uzaklığına |
| Olay | Elektrik olayında 18 m'nin içine yaklaşır; olay bitince Çekilme |

Uzak / Takip / Önde payı üst alanlarda %30 / %45 / %25, Gizli ve Eski Tesis'te %10 / %50 / %40. İki takipçinin hedefleri arasında en az 15 m vardır.

**Kopmama:** ağ mesafesi 60 m'yi aşınca alanın en yüksek hızıyla yürür; 90 m'yi 3 sn aşarsa ya da yol yoksa görünmeyen bir düğüme taşınır.
Noclip'te, sonsuz düşüşte ve taşıyıcı ayakta bekler; bitince (ışınlanınca da) hemen 25-45 m'ye taşınır. Yer yoksa aralık 0.5 sn sonra biraz,
3 sn sonra 90 m'ye kadar genişler. Çıkmazda köşeye sıkışan da taşınır: oyuncunun içinden geçmez, dokunmaz, saldırmaz.

**Geçerken lamba** (`StalkerPassing`): takipçi sağlam ve yanan bir lambanın 5 m yakınından ilk kez geçince satırdaki şansla en yakın 1-2 lamba
0.3-1.2 sn titrer. İz sayılmaz, iz saatini kullanmaz; takipçi başına en az 12 sn ara; elektrik olayında olmaz. Son 64 lamba hatırlanır.

**Elektrik olayı şansı:** bir takipçi ağ üzerinden 20 m'den yakınsa `PowerEvent.Pace` satırdaki çarpandır (toplanmaz), değilse 1.
`MinimumGap` aynen geçerlidir; takipçi olayı başlatmaz.

**İzler** (`StalkerTraces`): yalnızca oyuncunun görebileceği, ama yakınında olmayan yerde.
- Sensörlü lamba: takipçinin geçtiği dilim yanar (`LampSensor.Touch`), oyuncu en az 20 m uzaktaysa. Sensör yalnızca raylı uzun koridordadır.
- Kapı: 1-10 m önce geçtiği **açık** kapıyı `RequestClose` ile kapatır; oyuncu 8 m'den uzaksa. Kilitlemez, E ile açılır.
- Lamba: yatayda 6 m içindeki en çok 3 lamba 0.5-2 sn titrer (`LampOutage.BeginShiver`). Elektrik olayı varken olmaz, olay başlarsa biter.
- Eşya: 3 m yakınındaki bir eşyayı 0.8-1.4 m/sn iter (`KitPropSet.TryShove`).
- Yer değiştirme: oyuncunun 15 m'den gördüğü bir sandalye, odası 20 sn görünmez kalınca 1-3 m kayar ve en yakın kapıya döner. Çakışmaz,
  kapılar arası 1.2 m yol kalır (`FloorPlan`), eşya başına bir kez. Yalnızca tek kutulu, hazır modül olmayan odada.

**Gerilim** (`StalkerTension`, 0-100): erişim seviyesi, son izden beri geçen süre ve elektrik olayıyla artar, her izden sonra 35 düşer.
Ara, alanın en çok süresinden en az süresine gerilimle iner. Aynı tür art arda iki kez olmaz. Gerilim ve iz saati bütün takipçilere ortaktır.
Sayılar `Assets/_Project/Settings/Takipci.asset`'tedir; satırı olmayan alanda (Halka Açık, Personel) iz yoktur.
En az süre kesindir. En çok süre hedeftir: o an hiçbir iz uygun değilse yarım saniyede bir yeniden denenir.
`KitPropEvents` ("az önce biri geçti") aynı saati paylaşır (`TraceClock`): biri olunca öbürü de bekler. İz olmayan alanda o olay eskisi gibidir.

**Hata ayıklama** (Editor/debug build): **T** her takipçiyi ayrı renkte kapsül ve yol çizgisiyle, kutuda durum, ağ mesafesi,
hız, ortak iz saati ve olay çarpanıyla gösterir, **G** süreye ve alana bakmadan uygun bir izi dener,
olmazsa her türün nedenini yazar.

Ölçüm (batchmode, 30 dk, oyuncu 5 m/sn, 3 seed): en yakın takipçinin ağ mesafesi ortancası Lojistik 29-35 m, Gizli 24-26 m, Eski Tesis
21-24 m. Sahnede ortalama 0.002 ms, en uzun 0.74 ms; yürürken bellek ayırmaz (yalnızca yol ağı büyürken).
