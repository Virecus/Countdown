# Countdown v1.0

Knight Online oynarken ekranın üstünde duran, çoklu geri sayım penceresi (Windows).

## Derleme (Windows)

1. `countdown` klasörünü Windows bilgisayara kopyalayın.
2. `build.bat` dosyasına çift tıklayın → `Countdown.exe` oluşur.

Ek bir şey kurmak gerekmez; Windows 10/11'de hazır gelen .NET Framework 4.x derleyicisi kullanılır.

## Kullanım

| İşlem | Nasıl |
|---|---|
| Sayacı baştan başlat | Sayacın üstüne tıklayın (Ayarlar'dan kapatılabilir; kapalıyken çift tık) veya kısayol tuşu (varsayılan **Shift+F1 … Shift+F10**) |
| Başlat / duraklat / devam | Sayacın üstüne gelince çıkan yeşil ▶ düğmesi |
| Sıfırla | Gri ⟳ düğmesi |
| Tümünü sıfırla | **Shift+F12** |
| Pencereyi gizle/göster | **Shift+F11** veya saatin yanındaki simgeye çift tık |
| Taşı | Pencereyi basılı tutup sürükleyin (Ayarlar'dan kilitlenebilir) |
| Ayarlar / Çıkış | Pencereye veya saatin yanındaki simgeye sağ tık |

## Açılış kontrolleri

Program her açılışta sırayla:
1. **Güncelleme kontrolü** yapar (GitHub Releases). Yeni sürüm varsa indirip kendini günceller ve yeniden açılır.
2. **Lisans kontrolü** yapar.

İkisinden biri yapılamazsa (internet yok, sunucuya ulaşılamıyor, lisans geçersiz) **program açılmaz**; "Tekrar dene" / "Giriş" ile yeniden denenebilir.

## Yeni sürüm yayınlama (GitHub)

Güncellemeler `src/Program.cs` → `AppInfo.UpdateRepo` deposundan alınır (`Virecus/Countdown`). Depo **herkese açık** olmalıdır.

1. `src/Program.cs` içinde `AppInfo.Version` değerini artırın (örn. `"1.1"`).
2. `build.bat` ile derleyin.
3. GitHub'da **Releases → Draft a new release**:
   - Etiket (tag): `v1.1` (sürüm numarasıyla aynı, başında `v`)
   - Dosya olarak derlenmiş **`Countdown.exe`** eklenmeli (ad tam olarak bu olmalı).
4. **Publish release**. Kullanıcılar programı bir sonraki açışta yeni sürüme geçer.

Notlar:
- Henüz hiç release yoksa güncelleme kontrolü "güncel" sayılır, program açılır.
- `AppInfo.UpdateRequired = true` (varsayılan): yeni sürüm varsa güncellemeden açılmaz. `false` yapılırsa kullanıcıya sorulur.
- GitHub API yerine `releases/latest` yönlendirmesi kullanıldığı için saatlik istek sınırına takılmaz (aynı IP'yi paylaşan internet kafeler için önemli).
- Program, yazma izni olan bir klasörde olmalı (Masaüstü, Belgeler vb.). `Program Files` içindeyse güncelleme için yönetici izni gerekir.

## Lisans

- Program her açılışta lisans kodunu şu listeden kontrol eder:
  `https://raw.githubusercontent.com/v1rtech/v1rtvbox/refs/heads/master/Countdown/countdown_license_registry.json`
- Kod `licence_code` alanıyla eşleşmeli; `started_at` ile `deadline_at` arasında olmalı. Tarih kontrolünde bilgisayar saati değil, sunucunun saati kullanılır.
- İlk girişte kod istenir ve kaydedilir; sonraki açılışlarda otomatik kontrol edilir. Geçersiz/süresi dolmuşsa kod yeniden istenir.
- İnternet yoksa program açılmaz (`License.cs` → `OfflineGraceDays = 0`; örneğin 3 yapılırsa son başarılı kontrolden sonra 3 gün çevrimdışı açılabilir).
- Program açıkken süre dolarsa program uyarı verip kapanır. Geçerlilik tarihi sağ tık menüsünde ve Ayarlar → Genel sekmesinde görünür.
- Kodu değiştirmek için: sağ tık → **Lisans çıkışı**.
- Kod listede düz yazı yerine SHA-256 özeti olarak da tutulabilir: `"licence_code_sha256": "<kodun sha256 hex'i>"`.

## Ayarlar

- **Sayaç başına:** etiket, süre, kısayol, etiket rengi ve kalınlığı, saat (rakam) rengi ve kalınlığı.
- **Görünüm:** pencere boyutu, başlat/sıfırla düğme boyutu, sütun sayısı, etiket yazı tipi ve yazı boyutu, sayaç yazı tipi.
- **Görünürlük (saydamlık) üç ayrı ayar:** arka plan (0–100), etiket yazıları (10–100), sayaç rakamları (10–100). Örneğin arka plan 0, rakamlar 100 yapılırsa oyunun üstünde sadece yazılar görünür. Ayarlar ekranındaki önizleme renkli zemin üzerinde sonucu gösterir.
- **Sayaç yazı tipi:** varsayılan "Dijital (7 segment)". Listenin başında ★ ile sayaç için en çok tercih edilenler var (Bahnschrift, Segoe UI, Consolas, Impact, Arial, Arial Black, Tahoma, Verdana…); altında bilgisayardaki tüm yazı tipleri. Rakamlar her yazı tipinde sabit genişlikte çizilir, sayaç akarken titremez.
- **Son saniyeler:** son X sn kırmızı (varsayılan 15), son X sn yanıp sönme (varsayılan 5), son X sn uyarı sesi (varsayılan 10). 0 = kapalı.
- **GÜN / SAAT alanları:** varsayılan olarak kapalıdır; açılabilir. SAAT gizliyse dakika alanı toplam dakikayı gösterir. Pencere genişliği görünen alanlara ve en uzun etikete göre otomatik daralır/genişler.
- **Ses:** uyarı sesi ve bitiş sesi ayrı ayrı seçilir, "Dinle" ile denenir. Seçenekler: programın kendi 8 sesi (kısa bip, üçlü bip, dijital saat alarmı, hızlı alarm, ding-dong, melodi, yükselen ton, siren), Windows'un hazır sesleri (Alarm01…10, Ring01…10 vb.) veya kendi .wav dosyanız.
- **Genel:** üstüne tıklayınca başlatma, konum kilidi, kısayollar, lisans bilgisi.

Ayarlar ve çalışan sayaçlar exe'nin yanındaki `Countdown.json` dosyasında saklanır. Eski `KOSayac.json` varsa ilk açılışta otomatik okunur.

## Notlar

- Pencerenin oyunun üstünde görünmesi için Knight Online **pencere modu** veya **çerçevesiz tam ekran** modunda olmalıdır.
- **Kısayollar:** önce Windows'un normal kısayol sistemi denenir. Tuş başka bir programda kayıtlıysa (Discord, NVIDIA/AMD, klavye/mouse yazılımı vb.) Countdown o tuşu klavyeyi dinleyerek yine yakalar; tuş engellenmez, diğer programa da gider. Artık "bazı kısayollar alınamadı" uyarısı çıkmaz.
- Oyun yönetici olarak çalışıyorsa, Windows yönetici olmayan programların oyun penceresindeki tuşları dinlemesine izin vermez. Bu durumda sağ tık → **Yönetici olarak yeniden başlat** (veya exe'ye sağ tık → Yönetici olarak çalıştır).

## Telif

© 2026 Ekardis. Tüm hakları saklıdır.
Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.
