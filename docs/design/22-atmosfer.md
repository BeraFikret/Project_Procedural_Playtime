## 22. Atmosfer

Hedef: `docs/hedef/kit2_hedef.png`. Tek sert ışık, gerisi karanlık; yansıyan su; terk edilmiş tesis. Yerleşim, kayıt ve altın özetler
değişmez. Fener, olay ve gövde kamerasının sayıları `Assets/_Project/Settings/Atmosfer.asset`'te, su ve Kit 2'ninkiler
`Koridor_Kiti.asset`'in "decor" satırlarındadır. `Tools/ProjectProceduralPlaytime/Atmosfer Kur` (`AtmosphereSetupMenu`) sahneye
bağlar; `CharacterMovement` ve `PlayerLook`'a dokunulmaz.

**El feneri** (`Flashlight`, F): dış 46°, iç 18°, 35 m, 2048 gölge haritası (atlasta 16 birim). Işık kameranın ortasından değil sağ
elden çıkar (0.25 m sağ, 0.2 m aşağı); gölgeler bu yüzden nesnenin yanında görünür. Deseni kodla üretilir (`FlashlightCookie`).
El, bakışı 0.1 sn gecikmeyle izler, yürürken sallanır; duvar küre taramasıyla yoklanır, ışık içine girmez. Işının vurduğu yerde
yüzeyin renginde gölgesiz zayıf bir nokta ışık sekmeyi taklit eder. 12 m'den yakında güç uzaklığın karesiyle azalır: fiziksel
sönümle yakındaki beyaz duvar bembeyaz patlıyordu.

**Elektrik olayı** (`PowerEvent`, H): kesinti → çılgın titreme → tam karanlık → tek tek dönüş. Lambanın parlaklığı yalnızca zamana,
olayın tohumuna ve lambanın fazına bağlıdır (`LampOutage`); tüp, ışık ve hale aynı yerden sorar.
- Giriş noktası: `Begin(süre, şiddet)`, `End()`, `IsRunning`, `Started` / `Ended`. Canavar ve ses buna bağlanacak.
- Satırı olmayan alanda (Halka Açık, Personel, Lojistik) sayaç durur ve lambalar etkilenmez. Zamanlama oynanıştır, üretim değildir.
- **Fener** (`FlashlightBursts`): 0.4-3 sn arayla patlamalar; her birinde 2-7 kesinti (0.03-0.15 sn, parlaklık 0-0.5), bazen 0.5-1.5 sn 0.05'e
  iner. Olayın en az %55'inde tam yanar.
- **Döner alarm** (`AlarmLightSet`, `Alarm_Govde` + `Alarm_Kafa`): yalnızca olayda. Kafa 1.6 sn'de bir döner (alarm başına ayrı faz), iki zıt
  yöne 45°, 12 m'lik kırmızı koni atar. En yakın 6 alarm ışık verir, 2'si gölgelidir; olay bitince 1-2 sn'de söner. Tavan
  alçaksa kapı önünde tavandadır; yüksekse duvarda, kapının üstünde (kenarından tavana en az 0.12 m), sığmazsa yanında (en çok 2.85 m
  yüksekte). Duvardaki alarm duvara yatıktır: koniler ve kafa aynı eksende, duvara dik eksen çevresinde döner (`KitAlarm.ConeAt`).
- "Titremeyi azalt": bütün değişimler 0.4 sn'lik ortak adımlara oturur (saniyede en çok 2.5).

**Boyalı zemin** (`FloorPalette`): alan ve yıpranma basamağı başına bir malzeme. Renk alanın renginin koyu, soluk hâlidir (doygunluk %40).
Pürüzsüzlük Halka Açık ve Üst Düzey 0.8, Personel 0.65, Lojistik 0.5, Gizli 0.35, Eski Tesis 0.1; yıpranma azaltır. 0.3'ten parlak zemin
ekran uzayı yansımasını kullanır; gökyüzü yansıması kapalıdır (yeraltı). İki alanın birleştiği eşikte 0.1 m beyaz çizgi (`AreaStripes`).

**Su** (`KitWater`, `WaterMesh`, `WaterView`, `Shaders/Water`): birikintinin şekli hash'tendir; birbirine değenler tek şekle birleşir, aynı yerde
iki yüzey olmaz. İlk görüldüğünde son boyunun %35'idir, 60-180 sn'de yavaşlayarak büyür; boyu oturumda hatırlanır. Üstünden boru ya da
kablo geçiyorsa 2-5 sn'de bir damla halkası çıkar (shader).
Yansıma URP'nin ekran uzayı yansımasıdır (`URP_SCREEN_SPACE_REFLECTION` tanımı, yalnızca Standalone); `BodycamView` onu yalnızca
görünürde su ya da parlak zemin varken açar. Ekranda olmayan şey yansımaz; yerine ortam rengi gelir.

**Gövde kamerası** (`BodycamView`, J): balıkgözü, vignette, kumlanma, renk kayması, bloom ve göz alışması çalışırken kurulan bir
Volume'dur. Ortalama parlaklık 64×36'lık kopyadan beklemeden okunur (`LuminanceProbe`); pozlama -0.45 / +0.6 EV ile sınırlıdır,
ayağın karanlığı griye açılmaz. Sallanma kameraya yalnızca çizim sırasında eklenip geri alınır: bakış ve kapı ışını etkilenmez.

**Kit 2** (`Koridor_Kiti_2.fbx`, 26 parça; `KitDecorPlanner`, `KitClutterPlanner`): kendi hash kanalları (50-53). Kit 1'den sonra
eklenir ve onu değiştirmez; tek istisna floresanın yerine gelen ampuldür (yeri ve durumu aynı kalır).

| Alan | tutamak | kanal | küme | birikinti | ampul | projektör / fan |
|---|---|---|---|---|---|---|
| Halka Açık | %70 | - | - | - | - | - |
| Üst Düzey | %70 | - | %2 | - | - | - |
| Personel | %40 | %30 | %6 | - | - | - |
| Lojistik | %15 | %60 | %18 | %6 | - | 150 / 200 m |
| Gizli | %15 | %40 | %15 | %15 | %15 | 150 / 200 m |
| Eski Tesis | %15 | %50 | %35 | %40 | %35 | - |

- Küme ve birikinti 4 m'lik bölme başınadır ve yıpranmayla (0.5-1.5) çarpılır. Kırık kolon, kiriş ya da sarkan kablo olan bölmede
  küme şansı iki katıdır ve ilk parça moloz ya da kablo yığınıdır.
- **Yürüme yolu:** her koridorda baştan sona 1.4 m'lik düz bir şerit ayrılır; eşya ona ve kapıların 1.5 m önüne giremez.
  0.3 m'den yüksek parça havuzlu kutuyla çarpışır. Eşyanın küçük açıları tamsayı kosinüs tablosundandır.
- **Ray** Lojistik kanalının ve galerilerin %50'sindedir; kararı parçanındır, hücreler arasında kesilmez. Kapalı uçta tampon durur.
- **Her kare hesaplananlar** (`KitMover`): sallanan ampul, dönen pervane, olayda sönen projektör.
- **Işıklar** (`KitLampKind`) bölüm 21'in havuzuna ve bütçesine girer. Ampulün ışığı modeliyle birlikte sallanır. Fanın ışığı
  duvarın 0.25 m arkasındadır, gölgesinin yakın düzlemi (0.3 m) duvarı atlar ama kanatları atlamaz; yalnızca en yakın fan
  gölgelidir. Fan kanalla aynı duvara gelmez, önünden kiriş ya da tava geçmez ve koridorun ucundan en az 3 m uzaktadır.
  Projektörün önünde en az 6 m boşluk ayrılır.

**Kare süresi** (RTX 5070 Ti dizüstü, 1600×900, fener + gövde kamerası açık; hedef ≤ 12 ms):

| Sahne | CPU (ms) | Kare (ms) | Atlas birimi |
|---|---|---|---|
| Sulu koridor (yansıma açık) | 3.36 | 5.87 | 44 |
| 3×3 koridor | 1.13 | 2.22 | 28 |
| 5×4 koridor | 2.21 | 3.21 | 36 |
| Galeri | 4.80 | 6.66 | 54 |
| Kare şaft | 5.36 | 7.50 | 54 |
| Ayak / ayağın ortasına | 1.06 / 1.23 | 2.22 / 2.22 | 32 |

Bütçe aşılmadı: atlas 8192, orta kademe 24 gölge, yansıma tam ayarında kaldı.

**Testler:** `KitDecorTests` (10 seed), `KitWalkTests` (3 seed'de eşyalı koridor), `PowerEventTests`, `BodycamTests`. Görüntüler:
`AtmosphereScreenshots` → `Masaüstü/PPP-Screenshots/Atmosfer`. Batchmode'da ekran yoktur: dokuya çizmeyen `Camera.Render()`
Unity'yi çökertir (boş sahnede de); testler hep dokuya çizer.

