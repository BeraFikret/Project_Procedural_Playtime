# Tasarım Kararları — dizin

Bölümler `docs/design/` içindedir; numaralar eskisiyle aynıdır, koddaki "DESIGN.md bölüm N" atıfları buradan bulunur.
Yalnızca işinle ilgili bölümü oku.

| No | Dosya (`docs/design/`) | Özet | Şu işten önce oku |
|---|---|---|---|
| 0 | `00-iki-dunya-hatti.md` | Structures ve LegacyGrid hatları, hangisinin çalıştığı | `WorldMode`, hat seçimi |
| 1-5 | arşivde, bkz. `00-eski-hat-gecerli-kurallar.md` | Eski ızgara: dünya, duvar, veri, yükleme, spawn | LegacyGrid kodu ve testleri |
| 6 | `06-isik-ozet.md` | Işığın tek paragraflık özeti | (ayrıntı 21'de) |
| 7 | `07-v1-kapsam.md` | v1.0'da ne var, ne yok | Yeni özellik önerisi |
| 8 | `08-bilinen-sinirlar.md` | Bilerek bırakılan görsel ve teknik sınırlar | Hata gibi görünen şeyi düzeltmek |
| 9 | `09-kesin-kararlar.md` | Hash, koordinat, akış, oda, hücre, kapı, şaft, kırpma, mesh ve bütçe kuralları | Üretim, akış, kapı ya da collider kodu |
| 10-13 | arşivde, bkz. `00-eski-hat-gecerli-kurallar.md` | Katlar, spawn kompleksi, site ağacı, dolu şaftlar, yüzey takibi, uzak halka | Site ağacı, rampa, noclip, `FarRing` |
| 14 | arşivde, bkz. 00 | Lab katları (kaldırılan M6b) | - |
| 15 | `15-motor.md` | Katmanlar, soketler, modüller, kapı modeli standardı | Soket, modül, kapı modeli, site katmanı |
| 16 | `16-kapi-acilinca.md` | Kapı açılınca üretim, `WorldLedger`, `GrowthEngine` | Kayıt, büyüme, kapı isteği |
| 17 | `17-baglam-ve-kurallar.md` | Bağlam, kural satırları, `LoreAsset` | Bölge ve kural verisi |
| 18 | `18-tesis-yerlesimi.md` | Alanlar, sektörler, koridorlar, kapı rolleri, sahanlıklar | Tesis planı, oda ve koridor düzeni |
| 19 | `19-tasiyici-ayak.md` | Taşıyıcı ayak, ucu açık şaft, sonsuz düşüş | Ayak, düşüş, galeri kapısı |
| 20 | `20-kit.md` | Koridor ve merdiven kiti, yıpranma, toplu çizim | Kit parçası, `KitPlanner`, `KitViewSet` |
| 21 | `21-isik.md` | Lamba durumu, ışık kademeleri, ayağın karanlığı | Lamba, gölge, ortam ışığı |
| 22 | `22-atmosfer.md` | Fener, elektrik olayı, alarm, su, gövde kamerası, Kit 2 | Olay, alarm, eşya kümesi, su |
| 23 | `23-yikim-fizik-odalar.md` | Kopuklar, çökme ve baypas, fizikli eşya, oda takımları | Moloz, fizik, oda eşyası |
| 24 | `24-takipci.md` | Görünmez takipçi: yol ağı, durumlar, izler, gerilim | Takipçi, yol bulma, iz |
| 25 | `25-koridor-bicimleri.md` | Koridor biçimleri: çıkmazlar, kavisli dönüş, S bağlantı, sığınak kesiti | Koridor şekli, dönüş, eski Lojistik |

Diğer belgeler: `docs/testler.md` (testler ve çalıştırma), `docs/derlemeler-ve-menuler.md` (derlemeler, Editor menüleri),
`docs/LORE.md` (hikâye ve bölgeler), `docs/ILERIDE.md` (sonraya kalanlar).

Yeni bölüm: `docs/design/NN-kisa-ad.md` dosyasını aç ve bu tabloya bir satır ekle.
