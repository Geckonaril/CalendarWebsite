# Haftalık Çalışmalar

Her hafta tamamlanan işler. Sayılar ve özellikler, o haftanın sonundaki durumu anlatır.

## Hafta 1 — Proje Kurulumu ve Geliştirme Ortamı

- .NET 10 SDK ve ASP.NET Core geliştirme ortamı hazırlandı.
- ASP.NET Core MVC (`Takvim.Web`) ve Web API (`Takvim.Api`) projeleri oluşturuldu.
- Projeler `Takvim.slnx` çözüm dosyası altında birleştirildi.
- PostgreSQL 18 üzerinde `takvim_db` veritabanı oluşturuldu.
- API ile PostgreSQL arasındaki bağlantı yapılandırıldı.
- Veritabanı bağlantı bilgileri .NET User Secrets ile güvenli şekilde saklandı.
- `/api/health/database` endpoint'i geliştirilerek veritabanı bağlantısı test edildi.
- Bootstrap kullanılarak temel web arayüzü oluşturuldu.
- GitHub deposu, `.gitignore` ve başlangıç README dosyası hazırlandı.

## Hafta 2 — Veritabanı Tasarımı ve Takvim Arayüzü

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

## Hafta 3 — Kimlik Doğrulama, Yetkilendirme ve Arayüz Geliştirme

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

## Hafta 4 — Etkinlik API'si ve Swagger

- Etkinlikler için RESTful Web API CRUD endpoint'leri (`/api/events`) geliştirildi.
- Girişte JWT üretilmesi ve API'nin JWT Bearer ile korunması sağlandı.
- Kullanıcıların yalnızca kendi etkinliklerine erişebilmesi için kontroller uygulandı.
- Swagger arayüzü `Authorize` desteğiyle eklendi ve endpoint'ler buradan test edildi.
- Web arayüzünden etkinlik ekleme, listeleme, güncelleme ve silme işlemleri tamamlandı.

## Hafta 5 — Takvim Görünümleri, Takvim ve Kategori Yönetimi

- Günlük, haftalık ve aylık görünümler geliştirildi; yıl ve ajanda görünümleri eklendi.
- Takvim oluşturma, düzenleme, gizleme, varsayılan yapma ve etkinlikleri taşıyarak silme işlemleri eklendi.
- Hazır kategoriler ve kullanıcıya özel kategoriler oluşturuldu.
- Takvim, kategori ve etkinlik düzeyinde renk seçenekleri uygulandı.
- Tekrarlanan etkinlikler ve tek tekrarı, sonrakileri veya tüm seriyi değiştirme desteği eklendi.
- Sürükleyerek etkinlik oluşturma, taşıma ve uzatma; hızlı ekleme ve geri alma özellikleri geliştirildi.
- Türkiye'deki resmî tatiller takvimde gösterildi (harici API kullanılmadan).
- Koyu tema, görünüm ayarları, klavye kısayolları ve telefon düzeni eklendi.
- `AddCalendarManagementAndRecurrence` migration'ı oluşturuldu.

## Hafta 6 — Arama, Hatırlatıcılar ve Veri Doğrulama

- "Etkinliklerim" ekranı eklendi: kullanıcının bütün etkinlikleri yaklaşan ve geçmiş olarak listelenir.
- Türkçe karaktere duyarsız arama; tarih, takvim, kategori, hatırlatıcı ve tekrar filtreleri geliştirildi.
- Hatırlatıcı yönetimi eklendi: hazır ve özel zamanlar, açma/kapatma, "Hatırlatıcılar" ekranı.
- Zamanı gelen etkinlikler için sayfa içi kart ve masaüstü bildirimi, 10 dakika erteleme eklendi.
- Veri doğrulama formda, API'de ve veritabanında (CHECK kısıtları) uygulandı; bütün mesajlar Türkçeleştirildi.
- Aynı saatte başka etkinlik varsa veya tarih geçmişse kullanıcı uyarılır.
- `AddRelativeReminders` migration'ı oluşturuldu; eski hatırlatıcı kayıtları yeni biçime çevrilir.

## Hafta 7 — Yönetici Paneli ve Erişim Güvenliği

- MVC ile yönetici paneli geliştirildi: özet sayılar, kullanıcılar, hazır kategoriler ve duyurular.
- Kullanıcı yönetimi eklendi: arama, filtreleme, yönetici yapma, askıya alma ve silme.
- İçerik yönetimi eklendi: herkesin gördüğü hazır kategoriler ve takvimin üstünde görünen duyurular.
- Rol ve hesap durumu her istekte denetlenir; yetki değişikliği açık oturumlarda hemen geçerli olur.
- API ve Web, özellikle açılmayan her adresi girişe kapatacak biçimde ayarlandı.
- Giriş ve kayıt denemeleri sınırlandı; oturum kapanınca nedeni giriş ekranında gösterilir.
- `AddUserManagement` migration'ı oluşturuldu (hesap durumu, son giriş, `Announcements` tablosu).

## Hafta 8 — Mobil Uyum, Bütünleşik Testler, Hata Yönetimi ve Performans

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

## Hafta 9 — Son Kontroller, Belgeler ve Final

**Tamamlanan eksikler**

- **Hesabım sayfası:** kullanıcı adını ve parolasını değiştirebilir, takvimlerini indirebilir, hesabını parolasıyla onaylayarak silebilir.
- **Beni hatırla:** seçilirse oturum 8 saat yerine 30 gün sürer. Parola değişince diğer cihazlardaki oturumlar hemen kapanır.
- **Unutulan parola:** yönetici, bir saat geçerli ve tek kullanımlık bir bağlantı oluşturur; yeni parolayı kullanıcının kendisi belirler.
- **Takvimi indirme:** etkinlikler, tekrar kuralları ve hatırlatıcılarıyla iCalendar (`.ics`) dosyası olarak alınır; Google Takvim, Outlook ve telefon takvimlerine aktarılabilir.
- Yönetici formlarında bağlantı kesilirse yazılanlar kaybolmaz.
- Hızlı ekleme penceresinde, ekran ölçeği %150'yken alt satıra kayan bitiş saati düzeltildi.

**Son kontroller**

- Bütünleşik test sayısı 94'e çıktı.
- Dışa aktarılan dosyalar bağımsız bir takvim kütüphanesiyle açıldı; 4 saat dilimindeki 210 rastgele etkinliğin 8.770 tekrarı API'nin listesiyle birebir aynı çıktı.
- Uygulama yayın (Production) ayarlarıyla ve boş bir veritabanıyla baştan sona denendi.
- Kurulum belgesi, deponun temiz bir kopyasında adım adım uygulanarak doğrulandı.

**Belgeler ve depo**

- README sadeleştirildi; kurulum, API ve haftalık çalışmalar `docs/` klasöründe toplandı.
- Gösterim için örnek takvim oluşturan `scripts/demo-data.ps1` eklendi.
- Migration aracının sürümü `dotnet-tools.json` ile sabitlendi.
- Kullanılmayan Bootstrap ve jQuery dosyaları kaldırıldı (9,5 MB → 1 MB).
