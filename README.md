# Bir kahve?

Krem ve kahve tonlarında kişisel bir davet. Davet edilen kişi bağlantıdan cevap verir ve kabul ederse bir buluşma saati önerebilir.

| Klasör | İçerik |
| --- | --- |
| `docs/` | GitHub Pages’te yayınlanan HTML, CSS ve JavaScript |
| `api/` | ASP.NET Core API ve SMTP bildirim işçisi |
| `database/` | SQL Server tabloları ve saklı yordamlar |

## 1. VS Code’da önizleme

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) ve güncel .NET 10 güvenlik yamalarını kur. Bu klasörü VS Code’da aç ve entegre PowerShell terminalinde çalıştır:

```powershell
$env:DOTNET_ENVIRONMENT = 'Development'
dotnet run --project api/CoffeeInvite.csproj
```

Tarayıcıda [yerel önizlemeyi](http://127.0.0.1:5080/?demo=1#isim=Deniz) aç. Her cevabı denemek için sayfayı yenile. Bu modda tarih seçimi ve konfeti dahil ekran akışı çalışır. SQL kaydı ve e-posta gönderimi devre dışıdır. Görünüm ve metinleri `docs/styles.css`, `docs/index.html` ve `docs/app.js` dosyalarından düzenleyebilirsin.

## 2. SQL Server’ı hazırla

SSMS veya VS Code MSSQL eklentisiyle yerel SQL Server’a bağlan. Veritabanı oluşturma yetkisi olan bir hesapla `database/schema.sql` dosyasını açıp tamamını çalıştır. Betik `CoffeeInvite` veritabanını yoksa oluşturur, ardından tabloları ve saklı yordamları kurar.

API’yi çalıştıran Windows hesabının veritabanına erişimi olmalı. Yalnızca bu iş için ayrılmış bir hesap kullanıyorsan, sunucuda Windows girişi oluşturup veritabanında üç saklı yordam için `EXECUTE` izni ver. Örnekteki hesap adını kendi Windows hesabınla değiştir. Giriş veya kullanıcı zaten varsa ilgili `CREATE` satırını atla.

```sql
USE master;
CREATE LOGIN [BILGISAYAR\Kullanici] FROM WINDOWS;
GO
USE CoffeeInvite;
CREATE USER [BILGISAYAR\Kullanici] FOR LOGIN [BILGISAYAR\Kullanici];
GRANT EXECUTE ON dbo.SaveCoffeeResponse TO [BILGISAYAR\Kullanici];
GRANT EXECUTE ON dbo.NextCoffeeNotice TO [BILGISAYAR\Kullanici];
GRANT EXECUTE ON dbo.CompleteCoffeeNotice TO [BILGISAYAR\Kullanici];
```

## 3. API’yi ve SMTP’yi yapılandır

Yeni bir PowerShell terminali aç. Aşağıdaki değerleri düzenle ve aynı terminalde çalıştır. `FrontendOrigin` yalnızca şema ve alan adını içerir. GitHub Pages’in depo yolu (`/kahve/`) buraya girilmez. SMTP sağlayıcının kullanıcı adı ve parola ile doğrulamayı desteklemesi gerekir. Sağlayıcın gerektiriyorsa uygulama parolası kullan. API `587` için zorunlu STARTTLS, `465` için doğrudan TLS kullanır.

```powershell
$env:DOTNET_ENVIRONMENT = 'Production'
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ConnectionStrings__CoffeeInvite = 'Server=lpc:localhost;Database=CoffeeInvite;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5'
$env:Invitation__FrontendOrigin = 'https://KULLANICI.github.io'.ToLowerInvariant()
$env:Smtp__Host = 'smtp.saglayicin.example'
$env:Smtp__Port = '587'
$env:Smtp__User = 'gonderen@example.com'
$env:Smtp__From = 'gonderen@example.com'
$env:Smtp__To = 'bildirim-alan@example.com'
$env:Smtp__Password = [System.Net.NetworkCredential]::new('', (Read-Host 'SMTP parolası' -AsSecureString)).Password
```

Örnek SQL bağlantısı aynı bilgisayardaki varsayılan instance’a Shared Memory (`lpc:`) ve Windows kimliğiyle bağlanır. Adlandırılmış instance varsa `Server=lpc:localhost\SQLEXPRESS` gibi düzelt. Yerel sunucudaki kendinden imzalı sertifika için örnekte `TrustServerCertificate=True` kullanılır. Uzak bir SQL Server’a geçersen güvenilir sunucu sertifikasıyla `TrustServerCertificate=False` kullan.

İlk seferde 32 baytlık rastgele bir davet kodu üret. Sonraki açılışlarda aynı kodu parola yöneticinden al. Yeni kod, yeni bir davet oluşturur ve eski bağlantıyı geçersiz kılar.

```powershell
$coffeeBytes = New-Object byte[] 32
$coffeeRandom = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$coffeeRandom.GetBytes($coffeeBytes)
$coffeeRandom.Dispose()
$env:Invitation__Token = [System.BitConverter]::ToString($coffeeBytes).Replace('-', '').ToLowerInvariant()
```

Sonraki açılışlarda kodu yeniden üretmek yerine şunu kullan:

```powershell
$env:Invitation__Token = [System.Net.NetworkCredential]::new('', (Read-Host 'Mevcut davet kodu' -AsSecureString)).Password
```

Ortam değişkenleri terminal oturumu içindir. Parolayı, SQL bağlantı dizesini, davet kodunu ve tünel kimlik bilgilerini depoya ekleme. API’yi çalıştır:

```powershell
dotnet run --project api/CoffeeInvite.csproj
```

## 4. HTTPS tünelini kur

Kalıcı bağlantı için Cloudflare hesabı ve Cloudflare DNS’te yönetilen bir alan adı kullan. Cloudflare One panelinde **Networks → Connectors → Cloudflare Tunnels** bölümünden yeni bir `cloudflared` tüneli oluştur. Windows için paneldeki kurulum ve bağlayıcı komutlarını bu bilgisayarda çalıştır. Ardından tünele bir **Published application** rotası ekle:

| Ayar | Örnek |
| --- | --- |
| Public hostname | `kahve-api.ornekalanadi.com` |
| Service type | `HTTP` |
| Service URL | `127.0.0.1:5080` |

Tarayıcı `https://kahve-api.ornekalanadi.com` adresine bağlanır. Cloudflare bağlayıcısı aynı bilgisayardaki loopback adresine iletir. API sadece `127.0.0.1` üzerinde dinler. Modemde API veya SQL Server portu açmaya gerek yok. `docs/config.js` içindeki `apiBaseUrl` değerini tünelin **HTTPS** adresine ayarla. Bu adres frontend’de görülebilir. [Cloudflare Tunnel kurulum kılavuzu](https://developers.cloudflare.com/tunnel/get-started/)

## 5. GitHub Pages’te yayınla

GitHub’da boş bir depo oluştur ve bu klasörden çalıştır. Örnekteki URL’yi kendi deponla değiştir.

```powershell
git init -b main
git add .
git status --short
git commit -m "Kahve daveti sitesini ekle"
git remote add origin https://github.com/KULLANICI/kahve.git
git push -u origin main
```

Depoda **Settings → Pages → Build and deployment** altında **Deploy from a branch**, `main` ve `/docs` seçip kaydet. Yayın tamamlanınca site adresini Pages ekranından kopyala ve **Enforce HTTPS** seçeneğini etkinleştir. API, SQL ve SMTP işlemleri yerel bilgisayarda çalışır. [GitHub Pages yayın kaynağı](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site)

## 6. Bağlantıyı hazırla ve kontrol et

API’yi başlattığın terminalde `Ctrl+C` ile durdur. Aşağıdaki komutlar aynı terminalde davet bağlantısını panoya kopyalar. Alan adını, depo yolunu ve hitap adını düzenle. Son komut API’yi tekrar başlatır.

```powershell
$coffeeSite = 'https://KULLANICI.github.io/kahve/'
$coffeeName = [Uri]::EscapeDataString('Deniz')
Set-Clipboard -Value "$coffeeSite#kod=$($env:Invitation__Token)&isim=$coffeeName"
dotnet run --project api/CoffeeInvite.csproj
```

`#` sonrasındaki kod ve isim, GitHub Pages’in sayfa isteğinde sunucuya gitmez. Tarayıcı kodu yalnızca cevap verirken API’ye `Authorization` başlığında gönderir. Bağlantıyı alan kişi daveti yanıtlayabildiği için bağlantıyı özelden paylaş. Alan adı ve rota ayarlanınca, tarayıcıdan daveti açmadan önce tünele boş bir `PUT` isteğiyle ulaşılabildiğini kontrol edebilirsin:

```powershell
curl.exe -i -X PUT https://kahve-api.ornekalanadi.com/api/invitation/response -H 'Content-Type: application/json' -d '{}'
```

Yapılandırılmış API `401` dönmeli. Uçtan uca prova için ayrı bir geçici kodla olumlu cevap ve saat önerisi gönder. SQL kayıtlarını ve gelen iki bildirimi kontrol et. Olumsuz akış için başka bir geçici kod kullan ve sonunda gerçek davet koduyla API’yi yeniden başlat. İlk cevap ve ilk saat önerisi kaydedilir. Aynı istek tekrar gelirse ikinci bir kayıt ya da kuyruk girdisi oluşmaz.

```sql
SELECT Accepted, RespondedAt, MeetingAt, MeetingSuggestedAt FROM dbo.CoffeeResponse;
SELECT Id, RecordedAt, MeetingAt, SentAt FROM dbo.CoffeeNotice ORDER BY Id DESC;
```

Cevap ve önerinin kayıt zamanı UTC, önerilen buluşma saati cihazın UTC farkıyla saklanır. API ve tünel cevap geldiğinde açık olmalı. SQL kaydı başarılıysa SMTP kapalı olsa bile cevap korunur. Yerel API tek örnek olarak çalışır ve etkin davetin bekleyen bildirimlerini işler. Teslimi bekleyen bir deneme bildirimi varken kodu değiştirirsen onu işlemek için o kodla yeniden başlatman gerekir. SMTP mesajı alıp süreç `SentAt` yazamadan durursa aynı bildirim bir kez daha ulaşabilir.
