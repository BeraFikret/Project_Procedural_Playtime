## 8. Bilinen sınırlar
- Gölge mesafesi 50 m'dir (URP asset'leri), sis ise 144 m'de biter. 50 m'den uzaktaki zemin ve duvarlar güneş alır, biraz daha aydınlık görünür. Bilerek böyle bırakıldı.
- Kat 0'da duvarların tavana değdiği yerde ince, açık renkli bir güneş sızıntısı görülebilir. Gölge bias'ını değiştirmek bunu gidermedi.
- Yapı hattında da 50 m gölge sınırı geçerlidir; şaftın uzak duvarı bu yüzden daha aydınlıktır. Yüksek odaların köşelerinde küçük güneş lekeleri görülebilir; geometride delik yoktur (40.000 ışınla denendi).
- Koridorda görülen büyük güneş kaması giderildi: uzun tavan üçgenleri güneşin gölge kamerasının yakın düzleminde eziliyordu. `WorldAtmosphere` bu düzlemi 10 m geri alır (`shadowNearPlane`).
- **Rampada koşmak:** yürürken (5 m/sn) kapsül rampadan hiç ayrılmaz. Koşarken (7.5 m/sn) eğimle düz platform arasındaki geçişte en çok ~0.4 m havalanır. `CharacterMovement` bunu "havada" sayıp koşuyu keser. Çözümü oyuncu kodundadır (yere yapıştırma), bu yüzden dokunulmadı.
- Boşluğa açılan kapıdan bakınca çevredeki odalar **görünmez**, yalnızca gri vardır. Bu bilerek böyledir (bkz. 9, "Hücre ve görünürlük").
- Hacimlerin üst kat kenarları açık kalabilir: oyuncu balkondan düşebilir ve rampalar kapalıyken **geri çıkamaz**.
- Başlangıç noktasından çok uzaklaşınca **float hassasiyeti** nedeniyle titreme olur. Çözüm (**origin shifting**) v1.0 sonrasına bırakıldı.
- **Derin siteler ağırdır:** 3000 m'lik bir site Mono'da ~18-63 ms'de üretilir ve ~2.4 MB tutar (64'lük önbellek ~150 MB). Üretim arka plandadır, ama oyun başlarken ilk kare ~70-150 ms sürer ve büyük site ayırmaları (GC) ara sıra birkaç ms'lik kare takılması yapabilir. Çözüm adayları: rampa ve korkuluk katılarını sıkıştırmak, önbelleği küçültmek.
- **Noclip'te uzağa ışınlanma yok:** F5 kaldırıldı; uzak bir yere noclip ile uçulur (en çok 300 m/sn, Shift ile 1200 m/sn). 1200 m/sn'de önceden üretim yetişmeyebilir; o zaman site ana iş parçacığında üretilir (kısa takılma).

