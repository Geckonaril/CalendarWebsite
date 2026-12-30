# Takvim+

BLM4581 Ağ Tabanlı Teknolojiler ve Uygulamaları dönem projesi: **Xiaomi Takvim
uygulamasının klonunun web tasarımı.**

Kullanıcılar etkinliklerini gün, hafta, ay, yıl ve ajanda görünümlerinde
yönetir, arar ve başlamadan önce hatırlatma alır; yöneticiler kullanıcıları ve
ortak içeriği panelden yönetir. Arayüz ASP.NET Core MVC, veriler ayrı bir REST
API ve PostgreSQL üzerindedir.
Ders için haftalık ilerleme videoları drive linki: https://drive.google.com/drive/folders/10QU7FtGmV58vXLwzoMWMJ1iF_kx4gur6

![Ay görünümü](docs/images/ay.png)

| Hafta görünümü | Hızlı ekleme |
|---|---|
| ![Hafta görünümü](docs/images/hafta.png) | ![Hızlı ekleme](docs/images/form.png) |
| **Arama ve filtreleme** | **Hatırlatıcılar** |
| ![Etkinliklerim](docs/images/etkinlikler.png) | ![Hatırlatıcılar](docs/images/hatirlaticilar.png) |
| **Yönetici paneli** | **Hesabım** |
| ![Yönetici paneli](docs/images/yonetim.png) | ![Hesabım](docs/images/hesabim.png) |

| Telefonda ay | Telefonda 3 gün | Koyu tema |
|---|---|---|
| ![Telefonda ay görünümü](docs/images/telefon-ay.png) | ![Telefonda 3 gün görünümü](docs/images/telefon-3gun.png) | ![Koyu tema](docs/images/telefon-koyu.png) |

## Özellikler

- **Görünümler:** gün, 3 gün, hafta, ay, yıl ve ajanda; telefonda alt çubuk ve parmakla kaydırma
- **Etkinlikler:** oluşturma, düzenleme, sürükleyerek taşıma, geri alınabilir silme, tekrar kuralları
- **Takvim ve kategoriler:** birden çok takvim, renkler, hazır ve kişisel kategoriler
- **Hatırlatıcılar:** her etkinliğe birden çok hatırlatıcı, masaüstü bildirimi, erteleme
- **Arama ve filtreleme:** Türkçe karaktere duyarsız metin; tarih, takvim, kategori, hatırlatıcı ve tekrar ölçütleri
- **Hesap:** kayıt, giriş, "Beni hatırla", ad ve parola değiştirme, takvimi `.ics` olarak indirme, hesabı silme
- **Yönetim:** kullanıcılar, parola sıfırlama, hazır kategoriler ve duyurular (yalnızca `Admin` rolü)
- Türkçe arayüz, açık ve koyu tema, resmî tatiller, klavye kısayolları

## Kurulum

Sıfırdan kurulum, telefondan açma, yayına alma ve sık karşılaşılan sorunlar:
**[docs/KURULUM.md](docs/KURULUM.md)**

Kurulum bir kez yapıldıktan sonra iki ayrı terminalde:

```powershell
dotnet run --project src/Takvim.Api --launch-profile http
```

```powershell
dotnet run --project src/Takvim.Web --launch-profile http
```

Site http://localhost:5129, API belgesi http://localhost:5055/swagger adresindedir.

## Mimari

```mermaid
flowchart LR
    T["Tarayıcı<br/>HTML, CSS, JavaScript"] -- "oturum çerezi" --> W
    subgraph W["Takvim.Web (MVC)"]
        S["Sayfalar"]
        P["ApiProxyController"]
    end
    S -- "HTTP + JWT" --> C
    P -- "HTTP + JWT" --> C
    subgraph A["Takvim.Api (REST)"]
        C["Controller'lar"] --> V["Servisler"] --> E["EF Core"]
    end
    E --> D[("PostgreSQL")]
```

- **Web**, veritabanına bağlanmaz; her şeyi API üzerinden yapar. API token'ı `HttpOnly` çerezde durur, tarayıcıdaki koda hiç verilmez.
- **API**, controller'larda yalnızca HTTP ile ilgilenir; iş kuralları servislerdedir. Tekrarlanan seri tek kayıttır, tekrarları istenen aralıkta hesaplanır.
- **Güvenlik:** parolalar karma olarak saklanır; rol ve hesap durumu her istekte veritabanından denetlenir; açıkça izin verilmeyen her adres giriş ister.

### Veritabanı

```mermaid
erDiagram
    Users ||--o{ Calendars : "sahibidir"
    Users |o--o{ Categories : "kişisel kategoriler"
    Calendars ||--o{ Events : "içerir"
    Categories |o--o{ Events : "gruplar"
    Events ||--o{ Reminders : "hatırlatıcıları"
    Events |o--o{ Events : "seriden ayrılan"

    Users {
        int Id PK
        string Name
        string Email
        string PasswordHash
        bool IsActive
    }
    Calendars {
        int Id PK
        int UserId FK
        string Name
        string ColorHex
        bool IsDefault
    }
    Events {
        int Id PK
        int CalendarId FK
        int CategoryId FK
        int SeriesId FK
        string Title
        datetime StartAtUtc
        datetime EndAtUtc
        string RecurrenceRule
    }
    Categories {
        int Id PK
        int UserId FK
        string Name
        string ColorHex
    }
    Reminders {
        int Id PK
        int EventId FK
        int MinutesBefore
        bool IsEnabled
    }
    Announcements {
        int Id PK
        string Title
        string Message
        date LastDay
    }
```

Roller ASP.NET Core Identity tablolarındadır (`AspNetRoles`, `AspNetUserRoles`).

## Teknolojiler

| Katman | Kullanılanlar |
|---|---|
| Web | ASP.NET Core MVC (.NET 10), HTML5, CSS3, JavaScript modülleri, Bootstrap |
| API | ASP.NET Core Web API (.NET 10), ASP.NET Core Identity, JWT, Swagger / OpenAPI |
| Veri | PostgreSQL, Entity Framework Core |
| Test | xUnit, `WebApplicationFactory` |

Harici bir API kullanılmaz; resmî tatiller projede hesaplanır.

## Klasör yapısı

| Klasör | İçerik |
|---|---|
| `src/Takvim.Web/` | Web arayüzü |
| `src/Takvim.Api/` | REST API ve migration'lar |
| `tests/Takvim.Tests/` | Bütünleşik testler |
| `scripts/` | Örnek veri betiği |
| `docs/` | Belgeler ve ekran görüntüleri |

## Testler

```powershell
dotnet test
```

94 test uygulamanın tamamını çalıştırır: tarayıcı gibi davranan istemci →
Takvim.Web → Takvim.Api → geçici bir PostgreSQL veritabanı.

| Dosya | Kapsam |
|-------|--------|
| EventTests | Etkinlik CRUD, doğrulama, kullanıcıların birbirinden ayrılması |
| RecurrenceTests | Tekrarlanan etkinlikler ve değişikliğin üç kapsamı |
| SearchAndReminderTests | Arama, filtreler, sayfalama, hatırlatma zamanları |
| AccountTests | Hesabım, "Beni hatırla", parola sıfırlama, eski oturumların kapanması |
| ExportTests | Takvimlerin `.ics` dosyası olarak indirilmesi |
| AccessControlTests | Bütün adreslerin yetkisi, askıya alma, deneme sınırı |
| FailureTests | Veritabanı veya API kapalı, geciken yanıt, eşzamanlı değişiklik |
| WebTests | Kayıttan etkinliğe uçtan uca akış, oturum, güvenlik başlıkları |
| RuleTests | Veritabanı gerektirmeyen kurallar |

## Belgeler

- [Kurulum](docs/KURULUM.md)
- [API](docs/API.md)
- [Haftalık çalışmalar](docs/HAFTALIK-CALISMALAR.md)

| Hafta | Konu |
|---|---|
| 1 | Geliştirme ortamı, MVC ve API iskeletleri, PostgreSQL bağlantısı |
| 2 | Veritabanı tasarımı, migration, aylık takvim |
| 3 | Kayıt, giriş ve roller |
| 4 | Etkinlik CRUD API'si, Swagger, JWT |
| 5 | Takvim görünümleri, takvim ve kategori yönetimi, tekrarlar |
| 6 | Arama, filtreleme, hatırlatıcılar, veri doğrulama |
| 7 | Yönetici paneli ve erişim güvenliği |
| 8 | Mobil uyum, bütünleşik testler, hata yönetimi, performans |
| 9 | Eksik işlevler, son kontroller, belgeler ve final |

## Geliştiren

Serhat Burak Özbakır ([@Geckonaril](https://github.com/Geckonaril))
