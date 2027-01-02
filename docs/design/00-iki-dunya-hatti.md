## 0. İki dünya hattı
- Oyun artık "her yer labirent" değildir. Dünya varsayılan olarak **boştur / kayadır**; içinde yalnızca yapılar (oyulmuş boşluklar) vardır: şaftlar, büyük mağaralarda asılı laboratuvarlar, grid'li test kompleksleri, organik maden.
- Hangi hattın çalışacağını `generatorMode` belirler:

| Mod | Dünya | Nerede anlatılıyor |
|---|---|---|
| `Structures` (varsayılan) | Boşlukta, serbest yükseklikte, çokgen tabanlı odalar | 9 "Yapı hattı" ve 11 |
| `LegacyGrid` | Hücre ızgarası, katlar, rampalar, hacimler | 1-5 ve 10 |

- Hash, havuz, bütçeli akış ve gri görünüm ikisinde de ortaktır. Legacy kodda kalır ve testleri yeşil tutulur. **1-5 ve 10. bölümlerdeki ızgara, kat ve duvar kuralları yalnızca `LegacyGrid` için geçerlidir.**

