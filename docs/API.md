# API

Temel adres: `http://localhost:5055`. API açıkken bütün uç noktalar Swagger'da
denenebilir: http://localhost:5055/swagger. Hazır istekler:
[`src/Takvim.Api/Takvim.Api.http`](../src/Takvim.Api/Takvim.Api.http).

## Swagger ile deneme

1. `POST /api/account/login` ile giriş yapın, yanıttaki `accessToken` değerini kopyalayın.
2. Sağ üstteki **Authorize** düğmesine token'ı yapıştırın.
3. Uç noktaları **Try it out** ile deneyin.

Kendi yazdığınız istemcide token başlık olarak gönderilir:

```http
Authorization: Bearer <accessToken>
```

Token 8 saat geçerlidir; girişte `"rememberMe": true` gönderilirse 30 gün.

## Uç noktalar

Aksi yazılmadıkça her adres giriş ister. Kullanıcı yalnızca kendi verisine
erişir; başkasının kaydı için de `404` döner.

### Hesap

| Yöntem | Uç nokta | Açıklama |
|--------|----------|----------|
| POST | /api/account/register | Hesap oluşturur (giriş gerekmez) |
| POST | /api/account/login | Giriş yapar, token verir (giriş gerekmez) |
| POST | /api/account/password-reset | Yöneticinin verdiği tek kullanımlık kodla yeni parola belirler (giriş gerekmez) |
| GET, PUT | /api/account/me | Oturumdaki kullanıcı ve güncel rolü; adını değiştirir |
| PUT | /api/account/password | Parolayı değiştirir; eski token'lar geçersiz olur, yenisi döner |
| POST | /api/account/delete | Parola onayıyla hesabı bütün verileriyle siler |
| GET | /api/health/database | Veritabanı bağlantısını denetler (giriş gerekmez) |

### Etkinlikler

| Yöntem | Uç nokta | Açıklama |
|--------|----------|----------|
| GET | /api/events?from=&to= | Etkinlikleri listeler; aralık verilirse tekrarlar tek tek açılır |
| GET | /api/events/search | Etkinliklerde arar, filtreler ve sayfalar |
| GET | /api/events/{id} | Tek etkinlik |
| POST | /api/events | Etkinlik oluşturur (takvim verilmezse varsayılan takvime eklenir) |
| PUT | /api/events/{id}?scope=&occurrence= | Etkinliği günceller |
| DELETE | /api/events/{id}?scope=&occurrence= | Etkinliği siler |

### Hatırlatıcılar

| Yöntem | Uç nokta | Açıklama |
|--------|----------|----------|
| GET | /api/reminders?from=&to= | Aralıkta gerçekleşecek hatırlatmaları kesin zamanlarıyla listeler |
| GET, POST | /api/events/{id}/reminders | Etkinliğin hatırlatıcılarını listeler, hatırlatıcı ekler |
| GET, PUT, DELETE | /api/reminders/{id} | Hatırlatıcıyı getirir, değiştirir (açma/kapatma dahil), siler |

### Takvimler ve kategoriler

| Yöntem | Uç nokta | Açıklama |
|--------|----------|----------|
| GET, POST | /api/calendars | Takvimleri listeler, takvim oluşturur |
| GET, PUT | /api/calendars/{id} | Takvimi getirir; adını, rengini, görünürlüğünü günceller |
| DELETE | /api/calendars/{id}?moveTo= | Takvimi siler; istenirse etkinlikleri başka takvime taşır |
| GET, POST | /api/categories | Hazır ve kişisel kategorileri listeler, kategori oluşturur |
| GET, PUT, DELETE | /api/categories/{id} | Kişisel kategoriyi yönetir (hazır kategoriler salt okunurdur) |
| GET | /api/calendars/export?calendarId= | Takvimleri iCalendar (`.ics`) dosyası olarak indirir |

### Diğer

| Yöntem | Uç nokta | Açıklama |
|--------|----------|----------|
| GET | /api/holidays?from=&to= | Türkiye'deki resmî tatiller |
| GET | /api/announcements | Kullanıcıya gösterilecek duyurular |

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
| POST | /api/admin/users/{id}/password-reset | Bir saat geçerli, tek kullanımlık parola sıfırlama kodu üretir |

## Hata yanıtları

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

## Tekrarlanan etkinlikler

Tekrar kuralı iCalendar (RFC 5545) RRULE biçimindedir:

    FREQ=WEEKLY;BYDAY=MO,WE;COUNT=10     pazartesi ve çarşamba, 10 kez
    FREQ=MONTHLY;BYDAY=-1FR              her ayın son cuması
    FREQ=YEARLY;UNTIL=20301231           31.12.2030'a kadar her yıl

Güncelleme ve silmede `scope` değişikliğin kapsamını belirler: `This`
(yalnızca bu etkinlik), `Following` (bu ve sonrakiler) veya `All` (tümü).
`occurrence`, listeden gelen `occurrenceStartUtc` değeridir.

## Arama ve filtreleme

    /api/events/search?q=ogrenci&calendarId=1&calendarId=2&hasReminder=true&period=Upcoming

`q` başlık, konum, açıklama ve kategori adında aranır; kelimelerin hepsi
geçmelidir. Türkçe karakter ve büyük/küçük harf fark etmez: "ogrenci",
"Öğrenci" kaydını bulur. Diğer ölçütler: `categoryId`, `from`, `to`,
`isRecurring`, `page`, `pageSize`. `period=Past` geçmiş etkinlikleri verir.
Her seri bir kez, en yakın tekrarıyla döner.

## Hatırlatıcı zamanları

Hatırlatıcının zamanı "başlangıçtan kaç dakika önce" olarak tutulur; bu yüzden
serinin her tekrarında geçerlidir ve etkinlik taşınınca doğru kalır. Etkinlik
kaydedilirken aynı istekte de gönderilebilir:

    "reminders": [10, 1440]      10 dakika ve 1 gün önce
    "reminders": [-540, 900]     tüm gün etkinliğinde aynı gün 09.00 ve 1 gün önce 09.00

Bildirimleri tarayıcı gösterir; harici bir servis kullanılmadığı için Takvim+'ın
bir sekmede açık olması gerekir.

## Erişim güvenliği

- Rol ve hesap durumu token'dan değil, her istekte veritabanından okunur. Yetkisi
  alınan, askıya alınan veya silinen kullanıcının erişimi hemen kesilir.
- Açıkça `[AllowAnonymous]` denmeyen her adres giriş ister.
- Parola değişince daha önce verilmiş bütün token'lar geçersiz olur.
- Giriş, kayıt ve parola istekleri IP adresi başına dakikada 10 ile sınırlıdır
  (`Auth:AttemptsPerMinute`); aşılınca `429` döner.
- Yönetici kendi yetkisini alamaz ve hesabını silemez; işlemler sıraya alındığı
  için sistem yöneticisiz kalmaz.
- Yöneticiler etkinliklerin içeriğini değil, yalnızca sayısını görür.
- Parola sıfırlama kodu bir saat geçerlidir, bir kez kullanılır ve veritabanında
  saklanmaz. Kodu hangi yöneticinin kime oluşturduğu günlüğe yazılır.
- Hatalı girişte yanıtın metni de süresi de hesabın var olup olmadığını belli etmez.
- Sayfalar `Content-Security-Policy` ile gelir: yalnızca sitenin kendi betikleri
  çalışır, site başka bir sayfaya gömülemez.
- İstek boyutu 64 KB ile sınırlıdır.

İlk yönetici, API açılırken `AdminSeed:Email` ve `AdminSeed:Password`
ayarlarıyla oluşturulur. Sistemde bir yönetici varsa bu ayarlar kullanılmaz;
sonraki yöneticiler panelden atanır.
