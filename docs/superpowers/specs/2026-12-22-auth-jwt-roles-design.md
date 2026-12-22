# Giriş Sistemi (JWT) ve Roller — Tasarım

Tarih: 2026-12-22 · Önceki adım: `2026-12-04-backend-text-chat-design.md` (§17 "JWT + roller")

## Amaç ve neden

Yönetim API'si bugün şifresizdir: restoran kimliğini `X-Tenant-Id` başlığına yazan herkes o restoranın menüsünü ve
siparişlerini değiştirebilir. Sıradaki adımlar (Admin paneli, restoran sahibi paneli) giriş yapmış kullanıcılara
dayanacak. Bu adım, panellerin üzerine kurulacağı güvenli temeli kurar: herkes yalnızca kendi restoranını görür,
platform işlerini yalnızca Admin yapar.

## Hedefler

- E-posta + şifre ile giriş; karşılığında imzalı JWT (8 saat geçerli).
- İki rol: **Admin** (platformu yöneten kişi) ve **RestaurantOwner** (tek bir restorana bağlı).
- Restoran sahibi yalnızca kendi restoranının menüsünü, saatlerini ve siparişlerini yönetir; restoran token'dan okunur.
- Admin restoranları listeler, yeni restoran + sahip hesabı oluşturur, restoranı pasif/aktif yapar.
- `X-Tenant-Id` başlığı kaldırılır.

## Kapsam dışı (bu adımda yok)

- Paneller (React) — sonraki adım.
- Herkese açık kayıt, e-postayla şifre sıfırlama, "beni hatırla" / refresh token.
- Personel (Staff) rolü, restoran başına birden fazla sahip için yönetim ekranı.
- Admin'in restoran menüsünü/siparişlerini düzenlemesi.

## Başarısızlık sayılacak durumlar

- Bir restoran sahibinin başka bir restoranın verisini okuyabilmesi veya değiştirebilmesi.
- Şifrenin veritabanında, loglarda veya yanıtlarda açık metin görünmesi.
- JWT imza anahtarının veya Admin şifresinin repoya girmesi.
- Yanlış girişte e-postanın mı şifrenin mi yanlış olduğunun söylenmesi.
- Pasif yapılan restoranın veya kullanıcının eski token'la çalışmaya devam etmesi.

## Yaklaşımlar

| Yaklaşım | Artı | Eksi |
|---|---|---|
| **A. Kendi `Users` tablomuz + ASP.NET'in şifre hasher'ı + JWT Bearer** (seçilen) | Az kod, tam kontrol, mevcut tenant yapısına doğrudan oturur, öğrenmesi kolay | Şifre sıfırlama, kilitleme gibi özellikler ileride elle eklenir |
| B. ASP.NET Core Identity (tam paket) | Şifre sıfırlama, kilitleme, e-posta onayı hazır | Çok sayıda tablo ve kavram; çoğu bu adımda kullanılmayacak, öğrenme yükü yüksek |
| C. Dış kimlik sağlayıcı (Auth0, Entra ID) | Güvenlik ve özellikler hazır | Ek servis/maliyet, yerel geliştirmede karmaşık, şimdilik gereksiz |

Kullanıcı A'yı onayladı (2026-12-22).

## Tasarım

### Kullanıcılar

`Users` tablosu: `Id`, `Email` (küçük harfe çevrilmiş, unique), `PasswordHash`, `Role` (`Admin` | `RestaurantOwner`, string),
`TenantId` (RestaurantOwner için zorunlu, Admin için boş), `IsActive`, `CreatedAt`, `LastLoginAt`.
`User`, `ITenantEntity` **değildir** (Admin'in restoranı yoktur; giriş tüm kullanıcılar arasında e-postayla arar).
Şifreler `Microsoft.Extensions.Identity.Core` içindeki `PasswordHasher<User>` ile hash'lenir.

### Giriş ve token

- `POST /api/auth/login` `{ email, password }` → `200 { token, expiresAt, role, tenantId }`.
  Hatalı e-posta, hatalı şifre, pasif kullanıcı veya pasif restoran → hepsi aynı `401 INVALID_CREDENTIALS`
  "E-posta veya şifre hatalı." Başarılı girişte `LastLoginAt` güncellenir.
- `GET /api/auth/me` → giriş yapan kullanıcının e-postası, rolü, restoranı.
- `POST /api/auth/change-password` `{ currentPassword, newPassword }` → Admin'in verdiği geçici şifreyi değiştirmek için.
  Yeni şifre en az 8 karakter.
- JWT: HS256, `Jwt:SigningKey` (en az 32 bayt, user-secrets'ta), `Jwt:Issuer`, `Jwt:Audience`, süre 8 saat.
  Claim'ler: `sub` (kullanıcı id), `email`, `role`, `tenant_id` (yalnızca restoran sahibinde).
- Her korumalı istekte kullanıcının hâlâ aktif olduğu ve (restoran sahibiyse) restoranının aktif olduğu kontrol edilir;
  değilse `401`. Böylece pasif yapma anında etkili olur.

### Adresler ve yetkiler

| Adres | Kim | Not |
|---|---|---|
| `/api/auth/login` | herkes | |
| `/api/auth/me`, `/api/auth/change-password` | giriş yapmış herkes | |
| `/api/restaurant/...` | yalnızca RestaurantOwner | Bugünkü `/api/admin/...` restoran yönetimi adresleri buraya taşınır (aynı alt yollar: `restaurant`, `categories`, `products`, `option-groups`, `options`, `orders`). Tenant `tenant_id` claim'inden `ITenantContext`'e yazılır. |
| `/api/admin/tenants` (GET, POST), `/api/admin/tenants/{id}/status` (PUT) | yalnızca Admin | Restoran listesi; restoran + sahip hesabı oluşturma; aktif/pasif |
| `/api/chat/*`, `/api/dev/*`, `/chat` | değişmez | Yalnızca Development, girişsiz |

Token yok veya geçersiz → `401`; rol uygun değil → `403 FORBIDDEN`. Hatalar mevcut `ProblemDetails` + `code` biçiminde.

`POST /api/admin/tenants` gövdesi: restoran bilgileri (ad, slug, telefon, adres, teslimat/gel-al, teslimat ücreti,
minimum tutar) + `ownerEmail` + `ownerPassword` (geçici, en az 8 karakter). Restoran ve sahip tek transaction'da oluşur.
Slug veya e-posta zaten varsa `409`.

### İlk Admin

Uygulama açılışta hiç Admin yoksa ve `Auth:AdminEmail` + `Auth:AdminPassword` ayarlıysa (user-secrets) Admin'i oluşturur.
Ayarlar yoksa uyarı loglar ve devam eder. Her ortamda çalışır (production'da ayarlar ortam değişkeninden gelir).

### Geliştirme kolaylığı

Development seed'i her örnek restoran için bir sahip hesabı da oluşturur (`owner@napoli-pizza.test`,
`owner@burger-duragi.test`); şifre `Seed:OwnerPassword` ayarından (`appsettings.Development.json`, yalnızca yerel —
Docker'daki `sa` şifresi gibi). Swagger'a "Authorize" düğmesi eklenir (Bearer token).

## Builder'a bırakılanlar (benim kararlarım, düzeltilebilir)

- Giriş uç noktasına IP başına basit bir istek sınırı (ASP.NET yerleşik rate limiter, ör. dakikada 10) — kaba kuvvet denemelerine karşı.
- Her istekte kullanıcı/restoran aktiflik kontrolünün tek bir middleware'de yapılması.
- Mevcut entegrasyon testlerindeki `X-Tenant-Id` kullanımının test yardımcısında token üretimine çevrilmesi.
- Hata kodları: `INVALID_CREDENTIALS` (401), `UNAUTHORIZED` (401), `FORBIDDEN` (403), `CONFLICT` (409).
