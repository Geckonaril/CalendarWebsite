# Xiaomi Takvim Web Uygulaması

BLM4581 Ağ Tabanlı Teknolojiler ve Uygulamaları
dersi için geliştirilen takvim yönetim sistemi.

## Teknolojiler

- ASP.NET Core MVC (.NET 10)
- ASP.NET Core Web API
- PostgreSQL 18
- Entity Framework Core
- HTML, CSS, JavaScript, Bootstrap

## Proje Yapısı

- src/Takvim.Web: Web arayüzü
- src/Takvim.Api: REST API
- tests/Takvim.Tests: Bütünleşik testler
- Takvim.slnx: Çözüm dosyası

## Geliştirme Ortamı

- Windows 11 (WSL 2 / Ubuntu üzerinde de çalışır)
- .NET 10 SDK
- PostgreSQL 18

## Çalıştırma

Komutlar deponun ana klasöründe, iki ayrı terminalde çalıştırılır.

API uygulaması (http://localhost:5055):

    dotnet run --project src/Takvim.Api --launch-profile http

Web uygulaması (http://localhost:5129):

    dotnet run --project src/Takvim.Web --launch-profile http

Aynı ağdaki telefondan denemek için Web `telefon` profiliyle başlatılır ve
telefonda `http://<bilgisayarın-IP-adresi>:5129` açılır. API dışarıya açılmaz:

    dotnet run --project src/Takvim.Web --launch-profile telefon

## Veritabanı

PostgreSQL üzerinde takvim_db veritabanı kullanılır.

Bağlantı bilgileri .NET User Secrets ile saklanır.

Yeni bir migration geldiğinde veritabanı güncellenmelidir; güncellenmezse
API açılışta bunu söyleyerek durur:

    dotnet ef database update --project src/Takvim.Api

## Testler

    dotnet test

Testler uygulamanın tamamını çalıştırır: tarayıcı gibi davranan istemci →
Takvim.Web → Takvim.Api → gerçek PostgreSQL. Her test sınıfı kendi geçici
veritabanını (`takvim_test_...`) oluşturur ve bitince siler; `takvim_db`
kullanılmaz. Sunucu bilgisi API'nin User Secrets'ından okunur, istenirse
`TAKVIM_TEST_CONNECTION` ortam değişkeniyle verilir. PostgreSQL kullanıcısının
veritabanı oluşturma yetkisi olmalıdır.

| Dosya | Kapsam |
|-------|--------|
| EventTests | Etkinlik CRUD, doğrulama, kullanıcıların birbirinden ayrılması |
| RecurrenceTests | Tekrarlanan etkinlikler ve değişikliğin üç kapsamı |
| SearchAndReminderTests | Arama, filtreler, sayfalama, hatırlatma zamanları |
| AccessControlTests | Bütün adreslerin yetkisi, askıya alma, deneme sınırı |
| FailureTests | Veritabanı veya API kapalı, geciken yanıt, eşzamanlı değişiklik |
| WebTests | Kayıttan etkinliğe uçtan uca akış, oturum, güvenlik başlıkları |
| RuleTests | Veritabanı gerektirmeyen kurallar |

## REST API

Bütün uç noktalar JWT Bearer ile korunur. Kullanıcı yalnızca kendi
takvimlerine, kategorilerine ve etkinliklerine erişebilir.

| Yöntem | Uç nokta | Açıklama |
|--------|----------|----------|
| GET | /api/events?from=&to= | Etkinlikleri listeler; aralık verilirse tekrarlar tek tek açılır |
| GET | /api/events/search | Etkinliklerde arar, filtreler ve sayfalar |
| GET | /api/events/{id} | Tek etkinlik |
| POST | /api/events | Etkinlik oluşturur (takvim verilmezse varsayılan takvime eklenir) |
| PUT | /api/events/{id}?scope=&occurrence= | Etkinliği günceller |
| DELETE | /api/events/{id}?scope=&occurrence= | Etkinliği siler |
| GET, POST | /api/calendars | Takvimleri listeler, takvim oluşturur |
| GET, PUT | /api/calendars/{id} | Takvimi getirir; adını, rengini, görünürlüğünü günceller |
| DELETE | /api/calendars/{id}?moveTo= | Takvimi siler; istenirse etkinlikleri başka takvime taşır |
| GET, POST | /api/categories | Hazır ve kişisel kategorileri listeler, kategori oluşturur |
| GET, PUT, DELETE | /api/categories/{id} | Kişisel kategoriyi yönetir (hazır kategoriler salt okunurdur) |
| GET | /api/reminders?from=&to= | Aralıkta gerçekleşecek hatırlatmaları kesin zamanlarıyla listeler |
| GET, POST | /api/events/{id}/reminders | Etkinliğin hatırlatıcılarını listeler, hatırlatıcı ekler |
| GET, PUT, DELETE | /api/reminders/{id} | Hatırlatıcıyı getirir, değiştirir (açma/kapatma dahil), siler |
| GET | /api/holidays?from=&to= | Türkiye'deki resmî tatiller |
| GET | /api/announcements | Kullanıcıya gösterilecek duyurular |
| GET | /api/account/me | Oturumdaki kullanıcı ve güncel rolü |

### Yönetici uç noktaları

Yalnızca `Admin` rolü erişebilir; diğer kullanıcılar `403`, giriş yapmayanlar
`401` alır.

| Yöntem | Uç nokta | Açıklama |
|--------|----------|----------|
| GET | /api/admin/stats | Kullanıcı ve içerik sayılarının özeti |
| GET | /api/admin/users?q=&role=&isActive= | Kullanıcıları arar, filtreler ve sayfalar |
| GET, DELETE | /api/admin/users/{id} | Kullanıcı bilgisi; hesabı bütün verileriyle siler |
| PUT | /api/admin/users/{id}/role | Yönetici yapar veya yetkisini alır |
| PUT | /api/admin/users/{id}/status | Hesabı askıya alır veya yeniden açar |
| GET, POST, PUT, DELETE | /api/admin/categories | Herkesin gördüğü hazır kategoriler |
| GET, POST, PUT, DELETE | /api/admin/announcements | Duyurular |

### Erişim güvenliği

- Rol ve hesap durumu token'dan değil, her istekte veritabanından okunur. Yetkisi
  alınan, askıya alınan veya silinen kullanıcının erişimi hemen kesilir.
- Açıkça `[AllowAnonymous]` denmeyen her adres giriş ister.
- Giriş ve kayıt istekleri IP adresi başına dakikada 10 ile sınırlıdır
  (`Auth:AttemptsPerMinute`); aşılınca `429` döner.
- Yönetici kendi yetkisini alamaz ve hesabını silemez; işlemler sıraya alındığı
  için sistem yöneticisiz kalmaz.
- Yöneticiler etkinliklerin içeriğini değil, yalnızca sayısını görür.
- Hatalı girişte yanıtın metni de süresi de hesabın var olup olmadığını belli etmez.
- Sayfalar `Content-Security-Policy` ile gelir: yalnızca sitenin kendi betikleri
  çalışır, site başka bir sayfaya gömülemez.
- İstek boyutu 64 KB ile sınırlıdır.

İlk yönetici, geliştirme ortamında API açılırken User Secrets'taki
`AdminSeed:Email` ve `AdminSeed:Password` ile oluşturulur. Sistemde bir yönetici
varsa bu ayarlar kullanılmaz; sonraki yöneticiler panelden atanır.

### Hata yanıtları

Bütün hatalar `application/problem+json` (RFC 9457) biçimindedir ve `title`
alanı kullanıcıya gösterilebilecek Türkçe bir açıklamadır.

| Kod | Ne zaman |
|-----|----------|
| 400 | Bilgiler geçersiz; `errors` alan adlarını ve mesajları içerir |
| 401, 403 | Oturum yok veya kapatılmış, yetki yetersiz |
| 404 | Kayıt yok veya başka bir kullanıcıya ait |
| 409 | Kayıt aynı anda başka bir yerden değiştirilmiş veya kural çakışması |
| 429 | Çok fazla giriş denemesi |
| 500 | Beklenmeyen hata; `traceId` günlükteki kaydı gösterir |
| 503 | Veritabanına ulaşılamıyor |
| 504 | API zamanında yanıt vermedi (Web uygulamasından) |

### Tekrarlanan etkinlikler

Tekrar kuralı iCalendar (RFC 5545) RRULE biçimindedir:

    FREQ=WEEKLY;BYDAY=MO,WE;COUNT=10     pazartesi ve çarşamba, 10 kez
    FREQ=MONTHLY;BYDAY=-1FR              her ayın son cuması
    FREQ=YEARLY;UNTIL=20301231           31.12.2030'a kadar her yıl

Güncelleme ve silmede `scope` değişikliğin kapsamını belirler: `This`
(yalnızca bu etkinlik), `Following` (bu ve sonrakiler) veya `All` (tümü).
`occurrence`, listeden gelen `occurrenceStartUtc` değeridir.

### Arama ve filtreleme

    /api/events/search?q=ogrenci&calendarId=1&calendarId=2&hasReminder=true&period=Upcoming

`q` başlık, konum, açıklama ve kategori adında aranır; kelimelerin hepsi
geçmelidir. Türkçe karakter ve büyük/küçük harf fark etmez: "ogrenci",
"Öğrenci" kaydını bulur. Diğer ölçütler: `categoryId`, `from`, `to`,
`isRecurring`, `page`, `pageSize`. `period=Past` geçmiş etkinlikleri verir.
Her seri bir kez, en yakın tekrarıyla döner.

### Hatırlatıcılar

Hatırlatıcının zamanı "başlangıçtan kaç dakika önce" olarak tutulur; bu yüzden
serinin her tekrarında geçerlidir ve etkinlik taşınınca doğru kalır. Etkinlik
kaydedilirken aynı istekte de gönderilebilir:

    "reminders": [10, 1440]      10 dakika ve 1 gün önce
    "reminders": [-540, 900]     tüm gün etkinliğinde aynı gün 09.00 ve 1 gün önce 09.00

Bildirimleri tarayıcı gösterir; harici bir servis kullanılmadığı için Takvim+'ın
bir sekmede açık olması gerekir.

### Swagger ile test

1. API'yi çalıştırın ve http://localhost:5055/swagger adresini açın.
2. `POST /api/account/login` ile giriş yapın, yanıttaki `accessToken` değerini kopyalayın.
3. Sağ üstteki **Authorize** düğmesine token'ı yapıştırın; ardından uç noktaları deneyin.

Alternatif olarak `src/Takvim.Api/Takvim.Api.http` dosyasındaki hazır istekler kullanılabilir.

### JWT yapılandırması

`Jwt:Key` geliştirme ortamında `appsettings.Development.json` içinde tanımlıdır.
Üretim ortamında bu anahtar mutlaka User Secrets veya ortam değişkeni ile değiştirilmelidir:

    dotnet user-secrets set "Jwt:Key" "<en-az-32-karakterlik-gizli-anahtar>"

Web uygulaması girişte aldığı token'ı oturum çerezinde saklar. Tarayıcıdaki
JavaScript API'ye doğrudan değil, token'ı ekleyen `ApiProxyController` üzerinden ulaşır.

## Haftalık Geliştirme Süreci

### Hafta 1 — Proje Kurulumu ve Geliştirme Ortamı

- .NET 10 SDK ve ASP.NET Core geliştirme ortamı hazırlandı.
- ASP.NET Core MVC (`Takvim.Web`) ve Web API (`Takvim.Api`) projeleri oluşturuldu.
- Projeler `Takvim.slnx` çözüm dosyası altında birleştirildi.
- PostgreSQL 18 üzerinde `takvim_db` veritabanı oluşturuldu.
- API ile PostgreSQL arasındaki bağlantı yapılandırıldı.
- Veritabanı bağlantı bilgileri .NET User Secrets ile güvenli şekilde saklandı.
- `/api/health/database` endpoint'i geliştirilerek veritabanı bağlantısı test edildi.
- Bootstrap kullanılarak temel web arayüzü oluşturuldu.
- GitHub deposu, `.gitignore` ve başlangıç README dosyası hazırlandı.

### Hafta 2 — Veritabanı Tasarımı ve Takvim Arayüzü

- PostgreSQL için beş temel veri modeli oluşturuldu:
  - `Users`: Kullanıcı bilgileri
  - `Calendars`: Kullanıcı takvimleri
  - `Events`: Takvim etkinlikleri
  - `Categories`: Etkinlik kategorileri
  - `Reminders`: Etkinlik hatırlatıcıları
- Entity Framework Core kullanılarak `AppDbContext` sınıfı oluşturuldu.
- Tablolar arasında bire-çok ilişkiler ve foreign key bağlantıları tanımlandı.
- `InitialCreate` migration oluşturuldu ve PostgreSQL veritabanına uygulandı.
- MVC üzerinde aylık takvim arayüzü geliştirildi.
- Önceki/sonraki aylar arasında geçiş, bugüne dönme ve gün seçme özellikleri eklendi.
- JavaScript ile dinamik takvim oluşturma işlemleri gerçekleştirildi.
- Takvim arayüzü farklı ekran boyutlarına uyumlu hâle getirildi.

### Hafta 3 — Kimlik Doğrulama, Yetkilendirme ve Arayüz Geliştirme

- ASP.NET Core Identity altyapısı projeye entegre edildi.
- Kullanıcı modeli `IdentityUser<int>` tabanlı yapıya dönüştürüldü.
- Identity veritabanı tabloları için `AddIdentity` migration işlemleri gerçekleştirildi.
- Kullanıcı kayıt ve giriş işlemleri için REST API endpoint'leri geliştirildi:
  - `POST /api/account/register`
  - `POST /api/account/login`
- Kullanıcı parolalarının Identity üzerinden güvenli şekilde hashlenmesi sağlandı.
- Parola uzunluğu, büyük/küçük harf ve rakam gereksinimleri uygulandı.
- MVC tarafında cookie tabanlı oturum yönetimi gerçekleştirildi.
- Kullanıcı giriş, kayıt ve çıkış işlemleri web arayüzüne entegre edildi.
- `Admin` ve `User` rolleri tanımlandı.
- `[Authorize]` ve `[Authorize(Roles = "Admin")]` kullanılarak sayfa erişim kontrolleri eklendi.
- Normal kullanıcıların yönetici sayfasına erişimi engellendi ve yetkisiz erişim ekranı oluşturuldu.
- Geliştirme ortamında yönetici hesabı oluşturmak için User Secrets tabanlı yapılandırma eklendi.
- Takvim+ arayüzü modern ve responsive bir tasarımla yenilendi.
- Sol navigasyon menüsü, aylık takvim, seçili gün paneli ve giriş/kayıt ekranları yeniden tasarlandı.
- Form doğrulamaları, hatalı parola ve kullanıcı oturum testleri gerçekleştirildi.

### Hafta 4 — Etkinlik API'si ve Swagger

- Etkinlikler için RESTful Web API CRUD endpoint'leri (`/api/events`) geliştirildi.
- Girişte JWT üretilmesi ve API'nin JWT Bearer ile korunması sağlandı.
- Kullanıcıların yalnızca kendi etkinliklerine erişebilmesi için kontroller uygulandı.
- Swagger arayüzü `Authorize` desteğiyle eklendi ve endpoint'ler buradan test edildi.
- Web arayüzünden etkinlik ekleme, listeleme, güncelleme ve silme işlemleri tamamlandı.

### Hafta 5 — Takvim Görünümleri, Takvim ve Kategori Yönetimi

- Günlük, haftalık ve aylık görünümler geliştirildi; yıl ve ajanda görünümleri eklendi.
- Takvim oluşturma, düzenleme, gizleme, varsayılan yapma ve etkinlikleri taşıyarak silme işlemleri eklendi.
- Hazır kategoriler ve kullanıcıya özel kategoriler oluşturuldu.
- Takvim, kategori ve etkinlik düzeyinde renk seçenekleri uygulandı.
- Tekrarlanan etkinlikler ve tek tekrarı, sonrakileri veya tüm seriyi değiştirme desteği eklendi.
- Sürükleyerek etkinlik oluşturma, taşıma ve uzatma; hızlı ekleme ve geri alma özellikleri geliştirildi.
- Türkiye'deki resmî tatiller takvimde gösterildi (harici API kullanılmadan).
- Koyu tema, görünüm ayarları, klavye kısayolları ve telefon düzeni eklendi.
- `AddCalendarManagementAndRecurrence` migration'ı oluşturuldu.

### Hafta 6 — Arama, Hatırlatıcılar ve Veri Doğrulama

- "Etkinliklerim" ekranı eklendi: kullanıcının bütün etkinlikleri yaklaşan ve geçmiş olarak listelenir.
- Türkçe karaktere duyarsız arama; tarih, takvim, kategori, hatırlatıcı ve tekrar filtreleri geliştirildi.
- Hatırlatıcı yönetimi eklendi: hazır ve özel zamanlar, açma/kapatma, "Hatırlatıcılar" ekranı.
- Zamanı gelen etkinlikler için sayfa içi kart ve masaüstü bildirimi, 10 dakika erteleme eklendi.
- Veri doğrulama formda, API'de ve veritabanında (CHECK kısıtları) uygulandı; bütün mesajlar Türkçeleştirildi.
- Aynı saatte başka etkinlik varsa veya tarih geçmişse kullanıcı uyarılır.
- `AddRelativeReminders` migration'ı oluşturuldu; eski hatırlatıcı kayıtları yeni biçime çevrilir.

### Hafta 7 — Yönetici Paneli ve Erişim Güvenliği

- MVC ile yönetici paneli geliştirildi: özet sayılar, kullanıcılar, hazır kategoriler ve duyurular.
- Kullanıcı yönetimi eklendi: arama, filtreleme, yönetici yapma, askıya alma ve silme.
- İçerik yönetimi eklendi: herkesin gördüğü hazır kategoriler ve takvimin üstünde görünen duyurular.
- Rol ve hesap durumu her istekte denetlenir; yetki değişikliği açık oturumlarda hemen geçerli olur.
- API ve Web, özellikle açılmayan her adresi girişe kapatacak biçimde ayarlandı.
- Giriş ve kayıt denemeleri sınırlandı; oturum kapanınca nedeni giriş ekranında gösterilir.
- `AddUserManagement` migration'ı oluşturuldu (hesap durumu, son giriş, `Announcements` tablosu).

### Hafta 8 — Mobil Uyum, Bütünleşik Testler, Hata Yönetimi ve Performans

**Mobil uyum**

- Telefonda bölümler alt çubuğa taşındı; başlık ve tarih için üstte yer açıldı.
- "3 Gün" görünümü eklendi; parmakla kaydırınca yeni tarih o yönden gelir.
- Telefon yan çevrilince ay solda, seçili günün etkinlikleri sağda gösterilir.
- Dokunmatik ekranda düğme ve form alanları büyütüldü, çentik ve alt çizgi boşlukları eklendi.
- Ana ekrana eklenebilir: uygulama simgesi ve `manifest.webmanifest`.
- Bütün ekran ve pencereler 320 ile 1366 piksel arasında 7 boyutta taşma için denetlendi.

**Bütünleşik testler**

- `tests/Takvim.Tests` projesi eklendi: Web, API ve gerçek PostgreSQL birlikte çalışan 70 test.

**Hata yönetimi**

- API'deki bütün hatalar tek yerde uygun koda ve Türkçe mesaja çevrilir; veritabanı kapalıysa `503`, eşzamanlı değişiklikte `409` döner.
- Bağlantı kopunca takvim ekranda kalır, artan aralıklarla kendiliğinden yeniden bağlanır.
- Yanıtı gelmeyen kaydetmede kullanıcı uyarılır ve takvim sunucudaki gerçek durumla yenilenir.
- Boş 404 ve 400 yanıtlarının yerini açıklama sayfası aldı.

**Güvenlik**

- `Content-Security-Policy` ve diğer güvenlik başlıkları eklendi; satır içi betik ve stiller kaldırıldı.
- Giriş yanıtının süresinden kayıtlı adreslerin anlaşılması engellendi.
- Bilinen açığı olan iki paket güncellendi (CVE-2026-136581, CVE-2026-128145).

**Performans** (10.000 etkinlik ve 300 seri içeren test kullanıcısıyla)

| Ölçüm | Önce | Sonra |
|-------|------|-------|
| Dört aylık etkinlik listesinin aktarım boyutu | 5,8 MB | 0,16 MB |
| Bir yıllık etkinlik listesinin aktarım boyutu | 21,2 MB | 0,57 MB |
| "Etkinliklerim" listesinin açılması | 356 ms | 58 ms |
| Telefonda ay görünümünün çizilmesi | 124 ms | 31 ms |

- Yanıtlar sıkıştırılır; arama, ayrıntıları yalnızca gösterilen sayfa için okur; takvim, etkinlikleri güne göre dizinler.
- JavaScript modülleri birlikte ve sürümlü adresle yüklenir; güncellemeden sonra eski dosya önbellekten gelmez.

### Hafta 9 — Planlanan Geliştirmeler

- Son kontroller ve eksik işlevlerin tamamlanması.
- README ve kurulum belgesinin son hâli.
- Final gösteriminin hazırlanması.
