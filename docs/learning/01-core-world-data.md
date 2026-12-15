# 01 — Core: Dünyanın verisi

Bu aşamada ekranda görünen bir şey yok. Yazdığımız şey, "şu iki hücre arasında duvar var mı?" sorusuna her zaman aynı cevabı veren saf C# kodu. Duvar objeleri ileride bu veriye bakılarak kurulacak.

## 1. Seed ve hash

**Seed**, dünyanın numarasıdır. Seed 12345 her bilgisayarda, her açılışta aynı dünyayı verir.

**Hash**, sayıları karıştırıp rastgele *görünen* başka bir sayı üreten fonksiyondur. Görünüşü rastgeledir ama kendisi değildir: aynı girdi hep aynı çıktıyı verir.

```
Hash(seed, x, y, kanal)  →  64 bitlik sayı  →  ToUnitDouble  →  0 ile 1 arası sayı
                                                                 0.35'ten küçükse duvar
```

**Kanal**, aynı hücre için birden fazla bağımsız cevap almamızı sağlar: kuzey duvarı için bir kanal, doğu duvarı için başka bir kanal. Kanal numaraları değiştirilmez, çünkü değişirse bütün dünyalar değişir.

### Neden `Random` yasak?

`Random` bir *sıra* üretir: 1. sayı, 2. sayı, 3. sayı... Hangi chunk'ın hangi sayıyı alacağı, chunk'ları hangi sırayla gezdiğine bağlı olur. Önce doğuya gidip sonra dönersen başka bir dünya görürsün.

Hash'te sıra yoktur. (5, 7) hücresine ilk de gitsen yüzüncü de gitsen cevap aynıdır.

`GetHashCode` da üretimde yasak: `string` gibi türlerde sonucu programın her açılışında değişebilir. `CellCoord` içindeki `GetHashCode` yalnızca `Dictionary` içindir, duvarlara karar vermez.

## 2. Negatif sayılarda bölme

Hücrenin chunk'ını bulmak için 16'ya böleriz. C#'ta tamsayı bölmesi **sıfıra doğru** yuvarlar, bu da negatiflerde yanlış sonuç verir:

| Hücre | C# `/ 16` | `FloorDiv` | C# `% 16` | `FloorMod` |
|------:|----------:|-----------:|----------:|-----------:|
| 15    | 0         | 0          | 15        | 15 |
| 16    | 1         | 1          | 0         | 0  |
| -1    | **0**     | -1         | **-1**    | 15 |
| -16   | -1        | -1         | 0         | 0  |
| -17   | **-1**    | -2         | **-1**    | 15 |

Düz `/` kullansaydık -15..15 arasındaki 31 hücrenin hepsi chunk 0'a düşerdi. `FloorDiv` her zaman **aşağı** yuvarlar; böylece her chunk'ta tam 16 hücre olur. `FloorMod` ise hücrenin chunk içindeki yerini verir ve hep 0..15 arasındadır.

## 3. Hücre, chunk ve kenar sahipliği

- **Hücre**: 4 m × 4 m'lik kare. `CellCoord(X, Y)`; buradaki `Y` yükseklik değil, dünyanın **Z** eksenidir.
- **Chunk**: 16 × 16 hücrelik blok (64 m × 64 m).

Her hücre yalnızca **kuzey** ve **doğu** kenarının sahibidir:

```
        kuzey: benim
      +-------------+
      |             |
batı: |    (x,y)    |  doğu: benim
komşu |             |
      +-------------+
        güney: güneydeki komşunun
```

Batı kenarım, batıdaki komşumun doğu kenarıdır. Her kenarın tek sahibi olduğu için aynı yere iki duvar konamaz.

Chunk sınırı da sorun çıkarmaz. Karar yalnızca kenarın sahibi olan hücrenin koordinatına bağlıdır, komşu chunk'ın yüklü olması gerekmez.

**İstisna:** Orijin çevresindeki 3×3 hücreye değen bütün kenarlar açıktır. Oyuncu böylece kapalı bir kutuda doğmaz.

## 4. Saf fonksiyon ve determinizm

**Saf fonksiyon**, sonucu yalnızca parametrelerine bağlı olan ve dışarıda hiçbir şeyi değiştirmeyen fonksiyondur. `ChunkGenerator.Generate(settings, seed, coord)` böyledir: saate, kareye, önceki çağrılara bakmaz.

**Determinizm** bunun sonucudur: aynı girdi, birebir aynı dünya. Bu sayede uzaklaşılan chunk'ı silebiliriz; geri dönünce aynısı yeniden üretilir.

`WorldSettings` ve `ChunkData` **immutable**'dır, yani oluşturulduktan sonra değişmez. Önbellekteki bir chunk'ı kimse yanlışlıkla bozamaz.

## 5. LRU önbellek

Aynı chunk'ı tekrar tekrar üretmemek için son kullanılanları `ChunkDataCache` içinde tutarız. Yer dolunca **en uzun süredir kullanılmayan** (Least Recently Used) atılır. Kapasite 2 iken:

```
Get(A)  →  [A]
Get(B)  →  [B, A]
Get(A)  →  [A, B]      A yeniden öne geçti (isabet / hit)
Get(C)  →  [C, A]      B atıldı (ıska / miss)
```

İçeride iki yapı birlikte çalışır: `Dictionary` chunk'ı hemen bulur, `LinkedList` kullanım sırasını tutar. İkisinde de işlem süresi önbelleğin büyüklüğüne bağlı değildir; buna O(1) denir.

## 6. asmdef neden var?

`.asmdef` dosyası, bulunduğu klasördeki kodu ayrı bir derleme birimine (assembly) koyar.

- **Koruma:** Core'da `noEngineReferences` açık. Core içinde `UnityEngine.Random` yazarsan kod derlenmez.
- **Hız:** Bir assembly değişince yalnızca o ve ona bağlı olanlar yeniden derlenir.
- **Test:** Test kodu ayrı durur, oyunun build'ine girmez.

## 7. EditMode testlerini okumak

EditMode testleri Play'e basmadan çalışır. Unity'de **Window > General > Test Runner > EditMode > Run All**. Yeşil geçti, kırmızı kaldı demektir.

```csharp
[TestCase(-17, -2, 15)]                       // bu girdilerle çalıştır
public void FloorDivVeFloorMod_Tablo(int a, int expectedDiv, int expectedMod)
{
    Assert.AreEqual(expectedDiv, WorldMath.FloorDiv(a, 16));   // önce beklenen, sonra gerçek
}
```

- `[Test]`: tek bir test. `[TestCase(...)]`: aynı testi farklı sayılarla çalıştırır.
- `Assert...`: "bu doğru olmalı". Değilse test kırmızı olur ve beklenen/gerçek değerleri yazar.
- **Altın değer testi** (`WorldHashTests`): hash'in bilinen çıktılarını sabitler. Kırılırsa formül değişmiş, yani bütün dünyalar değişmiştir.
- **Tanılama testleri** (`WorldDiagnosticsTests`): seçince altta haritayı ve erişilebilirlik oranlarını görürsün.

## 8. Dosya haritası

`Assets/_Project/Scripts/Core/`

| Dosya | Görevi |
|---|---|
| `Coordinates/CellCoord.cs`, `ChunkCoord.cs` | Hücre ve chunk koordinatları |
| `Coordinates/WorldMath.cs` | FloorDiv/FloorMod, konum → hücre → chunk dönüşümleri |
| `Hashing/WorldHash.cs` | Hash fonksiyonu |
| `Hashing/HashChannel.cs` | Hash kanalları |
| `Generation/WorldSettings.cs` | Hücre boyutu, duvar olasılığı gibi ayarlar |
| `Generation/WallAxis.cs` | Kuzey / Doğu |
| `Generation/WallRules.cs` | "Burada duvar var mı?" kuralı |
| `Generation/ChunkData.cs` | Bir chunk'ın duvarları (yalnızca veri) |
| `Generation/ChunkGenerator.cs` | ChunkData üretir |
| `Generation/ChunkDataCache.cs` | LRU önbellek |

`Assets/_Project/Tests/EditMode/`

| Dosya | Görevi |
|---|---|
| `*Tests.cs` | Testler |
| `AsciiMapRenderer.cs` | Dünyayı metin haritası olarak çizer |
| `ReachabilityAnalyzer.cs` | Orijinden ulaşılabilen hücreleri sayar (BFS) |

## 9. Kendin dene

1. Hücre boyutu 4 m iken dünya konumu x = -9 hangi hücrededir? O hücre hangi chunk'tadır?
2. (3, 5) hücresinin güney duvarının sahibi hangi hücredir? Hangi ekseni?
3. `WorldDiagnosticsTests` içinde haritanın seed'ini 12345'ten 7'ye çevir ve testi çalıştır. Ne değişti, orijin çevresinde ne aynı kaldı?
4. `WorldHash.Mix64` içindeki 30 sayısını 29 yap. Hangi testler kırılıyor, hangileri geçmeye devam ediyor? Neden? (Sonra geri al!)
5. Kapasitesi 3 olan bir önbellekte sırayla A, B, C, A, D istenirse hangi chunk atılır?
6. `WallRules.cs` içine `UnityEngine.Random.value` yazmayı dene. Unity ne diyor, neden?
