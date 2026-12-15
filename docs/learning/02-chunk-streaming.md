# 02 — Chunk akışı: Veriden gerçek dünyaya

Önceki aşamada dünya yalnızca veriydi. Artık içinde yürünen duvarlar, zemin ve tavan var. Dünya sonsuz ama bilgisayarın belleği değil; bu yüzden yalnızca oyuncunun çevresi kurulu tutulur.

## 1. Yükleme ve boşaltma

Oyuncunun bulunduğu chunk **merkez**dir. Yükleme yarıçapı 3 iken merkezin her yönünde 3 chunk kurulur: 7 × 7 = 49 chunk.

```
. . . . . . . . .      # kurulu chunk
. # # # # # # # .      P oyuncunun chunk'ı
. # # # # # # # .      . kurulu değil
. # # # # # # # .
. # # # P # # # .
. # # # # # # # .
. # # # # # # # .
. # # # # # # # .
. . . . . . . . .
```

Oyuncu başka bir chunk'a geçince `ChunkStreamingPlanner` iki liste çıkarır: kurulacaklar (yakından uzağa) ve sökülecekler (uzaktan yakına). Oyuncu aynı chunk'ta kaldıkça yeni plan yapılmaz.

Uzaklık, yatay ve dikey farkın **büyük olanıdır** (Chebyshev mesafesi). Bu yüzden alan daire değil karedir.

## 2. Histerezis: neden hemen sökmüyoruz?

Yükleme sınırı 3, sökme sınırı 3 + 1 = 4 chunk'tır. Aradaki bu paya **histerezis** denir.

Pay olmasaydı, iki chunk'ın sınırında ileri geri yürüyen oyuncu her adımda 7 chunk yıktırıp 7 chunk kurdururdu. Pay sayesinde 4 uzaklıktaki chunk bekler; geri dönersen zaten oradadır. Evdeki termostat da böyledir: 20 derecede açılır, 22'de kapanır, sürekli aç-kapa yapmaz.

## 3. Nesne havuzu

Bir duvarı `Instantiate` ile yaratmak ve `Destroy` ile yok etmek pahalıdır ve çöp bırakır. Çöp toplayıcı çalışınca oyun takılabilir.

**Havuz**, işi biten duvarı atmaz: kapatır, kenara koyar, sonra başka bir yerde yeniden kullanır.

```
Get()      →  boşta duvar var mı?  evet: onu ver (Reused)     hayır: yeni yap (Created)
Release()  →  boşta yer var mı?    evet: kapat ve sakla       hayır: yok et (Destroyed)
```

F3'e basınca bu sayıları görürsün. Başta `Created` artar; biraz yürüdükten sonra durmalı ve yalnızca `Reused` artmalıdır. Havuzda boşta en fazla 3000 duvar tutulur, böylece bellek sınırsız büyümez.

## 4. Zaman bütçesi ve dilimleme

Saniyede 60 kare için bir karenin toplam süresi 16,6 ms'dir. 7 chunk'ı tek karede kurmak bu süreyi aşabilir ve oyun donar.

İki önlem var:

- **Dilimleme:** Chunk 17 küçük adıma bölünür: 1 adım zemin + tavan, 16 adım birer satır duvar.
- **Bütçe:** Her karede en fazla yaklaşık 2 ms çalışılır, kalan iş sonraki kareye kalır.

```csharp
do
{
    DoOneStep();
}
while (!IsIdle && elapsedMs < buildBudgetMs);
```

`while` yerine `do-while` kullanılması bilinçlidir: koşula bakılmadan önce bir adım atılır. Bütçe 0 olsa bile iş ilerler.

**İstisna:** Oyun başlarken oyuncunun çevresindeki 3 × 3 chunk tek seferde kurulur. Yoksa zemin gelmeden oyuncu düşerdi.

Kurulan chunk'ların belirdiğini görmezsin, çünkü sis 144 m'de her şeyi kapatır. Kurulum ise 3 chunk öteden başlar.

## 5. Assembly'lerin yönü

```
Player (oyuncu kodu)

World  ────────►  Core
  ▲                 ▲
  │                 │
Tests.PlayMode ─────┤
Tests.EditMode ─────┘
```

Ok, "kullanır" demektir. World, Core'u kullanır; Core, World'ün varlığından habersizdir. Bu yüzden Core'u Unity sahnesi olmadan test edebiliyoruz.

World, oyuncu kodunu da tanımaz. Yalnızca bir `Transform` ister: "kimin çevresini kurayım?" Testlerde oraya oyuncu yerine boş bir obje veriyoruz.

## 6. EditMode ve PlayMode testleri

| | EditMode | PlayMode |
|---|---|---|
| Ne zaman çalışır? | Play'e basmadan | Unity testi Play modunda çalıştırır |
| Neyi dener? | Saf C#: hesap, plan, havuz | `Awake`, `Update`, fizik, GameObject'ler |
| Yazımı | `[Test]` | `[UnityTest]` ve `yield return null` (bir kare bekle) |
| Hız | Çok hızlı | Daha yavaş |

Kural: Unity'siz test edilebilen şey EditMode'da test edilir. PlayMode yalnızca parçaların sahnede birlikte çalıştığını doğrular.

## 7. Dosya haritası

`Assets/_Project/Scripts/Core/` (yeni olanlar)

| Dosya | Görevi |
|---|---|
| `Geometry/WallGeometry.cs`, `WallPlacement.cs` | Duvarın yeri ve boyutu |
| `Geometry/ChunkSurfaces.cs`, `SurfaceBox.cs` | Zemin ve tavanın yeri ve boyutu |
| `Streaming/ChunkStreamingPlanner.cs` | Ne kurulacak, ne sökülecek? |
| `Pooling/SimplePool.cs` | Genel nesne havuzu |

`Assets/_Project/Scripts/World/`

| Dosya | Görevi |
|---|---|
| `ChunkStreamer.cs` | Her şeyi yöneten bileşen: plan, kuyruk, bütçe |
| `ChunkView.cs`, `ChunkViewState.cs` | Sahnedeki tek bir chunk; adım adım kurulur ve sökülür |
| `GameObjectPool.cs` | `SimplePool`'un GameObject sürümü |
| `ChunkObjectPools.cs` | Duvar, zemin, tavan ve chunk kökü havuzları |
| `WorldAtmosphere.cs` | Sis, ortam ışığı, kamera arka planı |
| `StreamingDebugHud.cs` | F3 ile açılan sayılar |
| `ChunkGizmoPreview.cs` | Eski çizim önizlemesi (sahnede kapalı) |

Diğerleri

| Dosya | Görevi |
|---|---|
| `Assets/_Project/Editor/ProjectSetupMenu.cs` | Sahneyi ve materyalleri hazırlayan menü |
| `Assets/_Project/Tests/PlayMode/*Tests.cs` | PlayMode testleri |

## 8. Kendin dene

1. Play modunda F3'ü aç ve düz bir yönde yürü. `Created` ne zaman duruyor? `Reused` neden artmaya devam ediyor?
2. Yükleme yarıçapı 4 olsaydı kaç chunk kurulurdu? Sis kaç metrede biterdi?
3. `WorldStreamer` üzerinde **Unload Margin**'i 0 yap. Bir chunk sınırında ileri geri yürürken HUD'da ne değişiyor?
4. **Build Budget Ms**'i 0 yap. Dünya yine kuruluyor mu? Neden? Koşarken kurulumun gerisinde kalıyor musun?
5. Play modundayken Hierarchy'de `WorldStreamer > Chunks` ve `Pool` altına bak. Yürürken duvarlar hangisinden hangisine geçiyor?
6. `ChunkView.cs` neden `Random` kullanmıyor ve neden duvarın var olup olmadığına kendisi karar vermiyor?
