# 12. Bölgeler ve kurallar

Dünya artık her noktaya bir **bölge etiketi** veriyor: katman (Yasal, Kısıtlı, Eski Tesis), grup (ör. Araştırma) ve departman (ör. Laboratuvarlar). Etiket yalnızca bir isimdir; oda üretmez. Kapı açılınca motor bu etiketi ve kapıya giden yolu okur, **kural satırlarına** göre hangi parçanın geleceğini ağırlıklandırır.

Hikâye ve kimlik listesi: `docs/LORE.md`. Teknik ayrıntı: `DESIGN.md`, bölüm 17.

## Nerede görürüm?
Play'e bas, F3'e bas. Alt satırlarda:
- `Bölge: Kısıtlı / Araştırma / Laboratuvarlar, erişim 1` → bulunduğun yer.
- `Son kapı: ... (Ordered)` → son açtığın kapının bölgesi ve kararın aşaması.
- Altında o kararda şartı tutan kuralların kimliği ve gerekçesi (ör. `5-ofis: Ofis düzeni.`).

## Lore verisini düzenlemek
1. Project penceresinde sağ tık → `Create > ProjectProceduralPlaytime > Lore Data`. Asset başlangıç verisiyle dolu gelir.
2. Sahnede `ChunkStreamer3D` olan nesneyi seç, `Lore` alanına bu asset'i sürükle.
3. Asset'te katman, grup, departman ve kural listelerini değiştirebilirsin. Kod gerekmez.

## Kendi kuralını eklemek (örnek)
`Rules` listesine bir satır ekle:
- `id`: `benim-kuralim` (tekil olmalı)
- `reason`: `Bakım katında depo odaları sık olsun.`
- `effect`: `Multiply`
- `targets`: `small_room` (şablon kimliği; `tag:room` gibi bir etiket ya da `*` de olur)
- `factorPerMille`: `2000` (binde: 2000 = x2, 500 = x0.5)
- `departments`: `bakim`

Boş bırakılan şart "hepsi" demektir. `Forbid` (yasak) her çarpanı ezer; her şey yasaklanırsa en düşük `priority`'li yasak gevşer. `PreferFirst` hedefi önce dener. `Note` yalnızca bilgi yazar.

## Hazır modülüne bölge vermek
Modülün `Tags` listesine bir bölge kimliği yaz (ör. `arastirma`, `laboratuvarlar` ya da `kisitli`). Modül yalnızca o bölgede büyür. Bölge etiketi yoksa büyümez; Bake sana uyarı verir.
