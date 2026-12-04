# Kapı Aç

Hikvision diyafon kapısını **Hik-Connect** hesabı üzerinden tek tıkla açar. Diyafon ayrı bir ağda olsa bile çalışır (bulut üzerinden).

## İndir
[Son sürüm (Releases)](../../releases/latest)
- **KapiAc.zip** — Windows kurulumu (İleri → Son)
- **Kapi-Ac.apk** — Android uygulaması (1×1 küçük widget'lı)

## Windows
- Kurulum `C:\Program Files\Kapı Aç` içine kurar, Başlat menüsüne ekler, Windows ile birlikte saatin yanında açılır.
- Masaüstü kısayolunu programdan oluşturursun (saatin yanındaki simge → sağ tık → Masaüstüne "Kapıyı Aç" kısayolu).
- Büyük **KAPIYI AÇ** düğmesi
- **Görüntü Al**: kapı kamerasından anlık görüntü (birkaç saniye sürer). Görüntü şifreliyse cihaz etiketindeki doğrulama kodu bir kez sorulur.
- **Zil çalınca haber ver**: zil çalınca pencere öne gelir, ses çalar, görüntü otomatik gelir.
- **Masaüstüne "Kapıyı Aç" kısayolu**: pencere açmadan tek tıkla kapıyı açar.
- Saat yanında simge: sağ tık → Kapıyı Aç.
- Windows ile başlatma seçeneği, Beyaz/Siyah tema.

## Android
- Uygulamada **KAPIYI AÇ** ve **Görüntü Al**.
- **1×1 widget**: ana ekrana küçük yuvarlak düğme; dokununca kapı açılır (yeşil ✓ = açıldı, kırmızı ✗ = hata).

## Güvenlik
- Şifre programın içinde **yoktur**; ilk açılışta girilir.
- Windows: Windows DPAPI ile yalnızca o kullanıcıya özel şifreli saklanır.
- Android: şifrenin kendisi değil özeti, Android Keystore ile şifreli saklanır.

Resmi olmayan Hik-Connect API'si kullanılır ([tomasbedrich/hikconnect](https://github.com/tomasbedrich/hikconnect) çalışmasından).

Hazırlayan: Önsel Özden
