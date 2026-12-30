# Kurulum

Windows'ta sıfırdan kurulum. Komutlar PowerShell içindir ve deponun ana
klasöründe çalıştırılır. `dotnet` komutları macOS ve Linux'ta da aynıdır.

## 1. Gereken programlar

| Program | Sürüm | Not |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10 | |
| [PostgreSQL](https://www.postgresql.org/download/windows/) | 15 veya üstü | Projede 18 kullanıldı; kurulumda belirlenen `postgres` parolası 3. adımda gerekir |
| [Git](https://git-scm.com/downloads) | Güncel | |

Kontrol için:

```powershell
dotnet --version
Get-Service postgresql*
```

İlk komut `10.` ile başlayan bir sürüm, ikincisi `Running` durumunda bir hizmet
göstermelidir.

## 2. Depoyu indirme

```powershell
git clone https://github.com/Geckonaril/CalendarWebsite.git
cd CalendarWebsite
```

## 3. Ayarlar

Parolalar depoda tutulmaz; `dotnet user-secrets` ile bilgisayarınızda saklanır.

Veritabanı bağlantısı (`PAROLA` yerine PostgreSQL parolanızı yazın):

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=takvim_db;Username=postgres;Password=PAROLA" --project src/Takvim.Api
```

İlk yönetici hesabı (parola en az 8 karakter olmalı; büyük harf, küçük harf ve
rakam içermelidir):

```powershell
dotnet user-secrets set "AdminSeed:Email" "yonetici@ornek.com" --project src/Takvim.Api
dotnet user-secrets set "AdminSeed:Password" "PAROLA" --project src/Takvim.Api
```

Hesap, API ilk açıldığında oluşturulur. Sistemde bir yönetici varsa bu ayarlar
kullanılmaz; sonraki yöneticiler yönetici panelinden atanır.

## 4. Veritabanı

```powershell
dotnet restore
dotnet tool restore
dotnet ef database update --project src/Takvim.Api
```

`takvim_db` yoksa oluşturulur; tablolar ve hazır kategoriler eklenir. Depo
güncellendiğinde yeni bir migration gelmişse son komut yeniden çalıştırılır;
gerekiyorsa API açılışta bunu söyler.

## 5. Çalıştırma

İki ayrı terminalde:

```powershell
dotnet run --project src/Takvim.Api --launch-profile http
```

```powershell
dotnet run --project src/Takvim.Web --launch-profile http
```

| Adres | |
|---|---|
| http://localhost:5129 | Site |
| http://localhost:5055/swagger | API belgesi |
| http://localhost:5055/api/health/database | Veritabanı bağlantı kontrolü |

Durdurmak için terminalde `Ctrl + C`.

## 6. Örnek veri (isteğe bağlı)

API açıkken, gösterim için dolu bir takvim oluşturur. Parola sorulur ve
kaydedilmez:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/demo-data.ps1
```

Hesap: `demo@takvim.test`

## 7. Telefondan açma (isteğe bağlı)

Site `telefon` profiliyle başlatılır, API aynı kalır:

```powershell
dotnet run --project src/Takvim.Web --launch-profile telefon
```

Windows Güvenlik Duvarı sorarsa yalnızca **özel ağlara** izin verin. Bilgisayarın
adresini `ipconfig` ile bulun ("IPv4 Adresi") ve aynı Wi-Fi'deki telefonda
`http://<IPv4-adresi>:5129` açın. API dışarıya açılmaz; telefon yalnızca siteyle
konuşur.

## 8. Testler

```powershell
dotnet test
```

API ve site kapalıyken çalıştırılır. Testler 3. adımdaki sunucuyu kullanır ama
`takvim_db`'ye dokunmaz: her test sınıfı kendi geçici veritabanını
(`takvim_test_...`) oluşturur ve bitince siler. PostgreSQL kullanıcısının
veritabanı oluşturma yetkisi olmalıdır. Başka bir sunucu kullanmak için
`TAKVIM_TEST_CONNECTION` ortam değişkeni tanımlanır.

## Ayarlar listesi

Ayarlar `appsettings.json`, User Secrets veya ortam değişkeninden okunur. Ortam
değişkeninde `:` yerine `__` yazılır, ör. `Jwt__Key`.

| Uygulama | Ayar | Varsayılan | Açıklama |
|---|---|---|---|
| API | `ConnectionStrings:DefaultConnection` | yok | PostgreSQL bağlantısı |
| API | `AdminSeed:Email`, `AdminSeed:Password` | yok | İlk yönetici |
| API | `Jwt:Key` | yalnızca geliştirmede var | Token imzalama anahtarı, en az 32 karakter |
| API | `Jwt:ExpiresMinutes` | 480 | Oturum süresi (dakika) |
| API | `Jwt:RememberDays` | 30 | "Beni hatırla" seçilen oturumun süresi (gün) |
| API | `Auth:AttemptsPerMinute` | 10 | IP adresi başına dakikadaki giriş, kayıt ve parola denemesi |
| Web | `ApiBaseUrl` | `http://localhost:5055` | API'nin adresi |
| Web | `ApiTimeoutSeconds` | 15 | API yanıtının en fazla bekleneceği süre |

## Yayına alma

Geliştirme ortamının imzalama anahtarı herkese açık olduğu için yayında `Jwt:Key`
verilmeden API açılmaz. Swagger yayında kapalıdır, çerezler yalnızca HTTPS ile
gönderilir.

```powershell
dotnet publish src/Takvim.Api -c Release -o yayin/api
dotnet publish src/Takvim.Web -c Release -o yayin/web
```

Rastgele bir anahtar üretmek için:

```powershell
$bytes = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); [Convert]::ToBase64String($bytes)
```

`ConnectionStrings__DefaultConnection`, `Jwt__Key`, `AdminSeed__Email`,
`AdminSeed__Password` ve `ApiBaseUrl` ortam değişkenleri tanımlanır. Siteyi
HTTPS sunan bir sunucunun arkasında çalıştırın; API'yi dışarıya açmayın.

## Sık karşılaşılan sorunlar

| Belirti | Çözüm |
|---|---|
| "Veritabanı bağlantısı bulunamadı" | 3. adımdaki bağlantı ayarını girin |
| "Veritabanına bağlanılamadı" | PostgreSQL hizmetinin çalıştığını ve ayardaki parolayı kontrol edin |
| "Veritabanı güncel değil" | `dotnet ef database update --project src/Takvim.Api` |
| `dotnet ef` çalışmıyor | `dotnet restore`, ardından `dotnet tool restore` |
| "Sunucuya şu anda ulaşılamıyor" | API kapalı; 5. adımdaki ilk komutu çalıştırın |
| "address already in use" | Uygulama başka bir terminalde açık; orada `Ctrl + C` ile durdurun |
| Derlemede "dosya başka bir işlem tarafından kullanılıyor" | API ve siteyi durdurup yeniden deneyin |
| "Çok fazla deneme yaptın" | Bir dakika bekleyin. Aynı hesapta beş hatalı denemeden sonra 10 dakika beklenir |
| Masaüstü bildirimi gelmiyor | Takvim+ bir sekmede açık kalmalıdır; **Ayarlar → Masaüstü bildirimleri → Dene** ile kontrol edin |
| Paroladan sonra giriş ekranı yeniden geliyor | Yayın ayarlarıyla HTTPS olmadan açılmıştır; HTTPS kullanın |

## Yeni migration ekleme

Model değiştirildikten sonra:

```powershell
dotnet ef migrations add Ad --project src/Takvim.Api
```
