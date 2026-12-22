# Giriş Sistemi (JWT) ve Roller — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** E-posta/şifre ile JWT girişi; Admin ve RestaurantOwner rolleri; restoran yönetimi `/api/restaurant/*` altında token'daki restoranla, platform yönetimi `/api/admin/tenants` altında yalnızca Admin ile.

**Architecture:** Kendi `Users` tablomuz (ITenantEntity değil) + `PasswordHasher<User>` + ASP.NET JWT Bearer. Kimlik doğrulamadan sonra çalışan `CurrentUserMiddleware` kullanıcının/restoranın hâlâ aktif olduğunu kontrol eder ve restoran sahibinin `tenant_id` claim'ini `ITenantContext`'e yazar; mevcut global query filter böylece aynen çalışır. `TenantHeaderMiddleware` ve `X-Tenant-Id` kaldırılır.

**Tech Stack:** .NET 10, `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15, `Microsoft.Extensions.Identity.Core` 10.0.15, ASP.NET yerleşik rate limiter, xUnit + Testcontainers.

**Spec:** `docs/superpowers/specs/2026-12-22-auth-jwt-roles-design.md`

## Global Constraints

- Microsoft paketleri `10.0.15`'e sabit (11.x net11 istiyor). `TreatWarningsAsErrors` açık.
- Roller tam olarak `Admin` ve `RestaurantOwner` (enum `UserRole`, DB'de string).
- Token süresi 8 saat; HS256; `Jwt:SigningKey` en az 32 bayt, yalnızca user-secrets / ortam değişkeni — repoya girmez.
- Claim adları: `sub`, `email`, `role`, `tenant_id`. `MapInboundClaims = false`.
- Yanlış giriş mesajı her durumda aynı: `401`, code `INVALID_CREDENTIALS`, başlık `"E-posta veya şifre hatalı."`
- E-posta küçük harfe çevrilip trim'lenerek saklanır ve aranır.
- Şifre en az 8 karakter (geçici şifre ve yeni şifre).
- Hata kodları: `INVALID_CREDENTIALS` (401), `UNAUTHORIZED` (401), `FORBIDDEN` (403), `CONFLICT` (409); biçim mevcut `ProblemDetails` + `code`.
- `/api/chat/*`, `/api/dev/*`, `/chat` değişmez (yalnızca Development, girişsiz).
- Kullanıcıya görünen metinler Türkçe.

## Review Focus

1. **Restoran pasif yapıldıktan sonra sahibinin elindeki eski token** → sonraki istek 401 olmalı (Task 3: `Deactivated_tenant_token_is_rejected`).
2. **Admin token'ı ile `/api/restaurant/*`** → 403, restoran sahibi token'ı ile `/api/admin/tenants` → 403 (Task 3 ve 4).
3. **Büyük/küçük harf ve boşluklu e-posta** (`" Owner@Napoli-Pizza.TEST "`) → aynı kullanıcı bulunur; aynı e-postayla ikinci hesap 409 (Task 2 ve 4).
4. **Süresi dolmuş veya başka anahtarla imzalanmış token** → 401 UNAUTHORIZED, 500 değil (Task 2: `Expired_or_forged_token_is_401`).
5. **Arka arkaya çok sayıda giriş denemesi** → sınırdan sonra 429 (Task 5: `Login_is_rate_limited`).

---

## Dosya haritası

```
src/RestaurantAgent.Domain/Enums/UserRole.cs, Entities/User.cs
src/RestaurantAgent.Application/Auth/IPasswordService.cs, ITokenService.cs, AuthDtos.cs, AuthService.cs, AuthClaims.cs
src/RestaurantAgent.Application/Admin/TenantAdminService.cs, TenantAdminDtos.cs
src/RestaurantAgent.Infrastructure/Auth/PasswordService.cs, JwtTokenService.cs, JwtOptions.cs, AdminBootstrapper.cs
src/RestaurantAgent.Infrastructure/Persistence/Configurations/UserConfiguration.cs, Migrations/<ts>_Users
src/RestaurantAgent.API/Controllers/AuthController.cs, Controllers/Admin/TenantsController.cs
src/RestaurantAgent.API/Controllers/Restaurant/*  (mevcut Admin/* buradan taşınır)
src/RestaurantAgent.API/Middleware/CurrentUserMiddleware.cs   (TenantHeaderMiddleware silinir)
src/RestaurantAgent.API/Swagger/  (TenantHeaderOperationFilter silinir; Bearer güvenlik tanımı)
tests/RestaurantAgent.UnitTests/Auth/JwtTokenServiceTests.cs
tests/RestaurantAgent.IntegrationTests/Auth/AuthTests.cs, Auth/RestaurantAccessTests.cs, Admin/TenantAdminTests.cs
```

---

### Task 1: Kullanıcı modeli, şifre ve token servisleri

**Files:**
- Create: `Domain/Enums/UserRole.cs`, `Domain/Entities/User.cs`, `Application/Auth/IPasswordService.cs`, `Application/Auth/ITokenService.cs`, `Application/Auth/AuthClaims.cs`, `Infrastructure/Auth/PasswordService.cs`, `Infrastructure/Auth/JwtTokenService.cs`, `Infrastructure/Auth/JwtOptions.cs`, `Infrastructure/Persistence/Configurations/UserConfiguration.cs`, migration `Users`
- Modify: `Application/Abstractions/IAppDbContext.cs` (+`DbSet<User> Users`), `AppDbContext.cs`, `Infrastructure/DependencyInjection.cs`, `Application/Abstractions/ErrorCodes.cs` (+4 kod)
- Test: `tests/RestaurantAgent.UnitTests/Auth/JwtTokenServiceTests.cs`, `tests/RestaurantAgent.UnitTests/Auth/PasswordServiceTests.cs`

**Interfaces:**
- Produces:
  - `enum UserRole { Admin, RestaurantOwner }`
  - `class User : Entity { string Email; string PasswordHash; UserRole Role; Guid? TenantId; bool IsActive = true; DateTimeOffset CreatedAt; DateTimeOffset? LastLoginAt; }` — ITenantEntity **değil**
  - `interface IPasswordService { string Hash(string password); bool Verify(string hash, string password); }` (Infrastructure: `PasswordHasher<User>` sarmalayıcı)
  - `record IssuedToken(string Token, DateTimeOffset ExpiresAt)`; `interface ITokenService { IssuedToken Issue(User user); }`
  - `static class AuthClaims { const string UserId = "sub", Email = "email", Role = "role", TenantId = "tenant_id"; }`
  - `class JwtOptions { const string Section = "Jwt"; string Issuer = "restaurant-agent"; string Audience = "restaurant-agent"; string SigningKey = ""; int LifetimeHours = 8; }`
  - `ErrorCodes.InvalidCredentials = "INVALID_CREDENTIALS"`, `Unauthorized = "UNAUTHORIZED"`, `Forbidden = "FORBIDDEN"`, `Conflict = "CONFLICT"`
  - `Users` tablosu: unique index `Email`; `Role` string; `TenantId` FK → Tenants Restrict

- [ ] **Step 1: Failing tests**

```csharp
// JwtTokenServiceTests — IClock sahte (2026-12-22T10:00Z), SigningKey 32+ bayt
[Fact] Owner_token_carries_sub_email_role_and_tenant()   // JwtSecurityTokenHandler ile oku: sub=user.Id, email, role="RestaurantOwner", tenant_id=TenantId
[Fact] Admin_token_has_no_tenant_claim()
[Fact] Token_expires_after_configured_hours()            // ExpiresAt == 2026-12-22T18:00Z ve token'daki exp aynı
[Fact] Short_signing_key_is_rejected()                   // 31 bayt → InvalidOperationException ("Jwt:SigningKey")
// PasswordServiceTests
[Fact] Hash_is_not_plaintext_and_verifies()              // Hash("Sifre123!") != "Sifre123!", Verify true, yanlış şifre false
```

- [ ] **Step 2:** `dotnet test tests/RestaurantAgent.UnitTests --filter "JwtTokenService|PasswordService"` → FAIL (derleme).
- [ ] **Step 3:** Paketler: Infrastructure'a `Microsoft.Extensions.Identity.Core` ve `System.IdentityModel.Tokens.Jwt` (JwtBearer ile uyumlu sürüm). Tipleri yaz. `JwtTokenService(IOptions<JwtOptions>, IClock)`; anahtar ctor'da doğrulanır. DI: `IPasswordService` singleton, `ITokenService` singleton.
- [ ] **Step 4:** `dotnet ef migrations add Users -p src/RestaurantAgent.Infrastructure -s src/RestaurantAgent.API -o Persistence/Migrations`
- [ ] **Step 5:** Run Step 2 → PASS; `dotnet build` 0 uyarı.
- [ ] **Step 6: Commit** `feat: user model, password hashing, jwt issuing`

---

### Task 2: Giriş, "ben kimim", şifre değiştirme, ilk Admin

**Files:**
- Create: `Application/Auth/AuthDtos.cs`, `Application/Auth/AuthService.cs`, `Infrastructure/Auth/AdminBootstrapper.cs`, `API/Controllers/AuthController.cs`
- Modify: `Program.cs` (AddAuthentication/JwtBearer, UseAuthentication/UseAuthorization, bootstrapper), `Application/DependencyInjection.cs`, `tests/.../ApiFactory.cs`
- Test: `tests/RestaurantAgent.IntegrationTests/Auth/AuthTests.cs`

**Interfaces:**
- Consumes: Task 1 tümü.
- Produces:
  - `record LoginRequest(string Email, string Password)`; `record LoginResult(string Token, DateTimeOffset ExpiresAt, UserRole Role, Guid? TenantId)`
  - `record MeDto(Guid Id, string Email, UserRole Role, Guid? TenantId, string? TenantName)`
  - `record ChangePasswordRequest(string CurrentPassword, string NewPassword)`
  - `AuthService.LoginAsync(string email, string password, CancellationToken) -> LoginResult` — kullanıcı yok / şifre yanlış / kullanıcı pasif / restoranı pasif → `AppException(INVALID_CREDENTIALS, "E-posta veya şifre hatalı.", 401)`; başarıda `LastLoginAt = clock.UtcNow`
  - `AuthService.GetMeAsync(Guid userId, ct) -> MeDto`; `AuthService.ChangePasswordAsync(Guid userId, string current, string next, ct)` — mevcut yanlış → `INVALID_CREDENTIALS` 401; yeni < 8 → `VALIDATION`
  - `AdminBootstrapper.EnsureAdminAsync(AppDbContext db, IPasswordService hasher, string? email, string? password, ILogger logger, CancellationToken ct)` — hiç Admin yoksa ve ikisi de doluysa oluşturur; eksikse `LogWarning`
  - Routes: `POST /api/auth/login` (anonim), `GET /api/auth/me`, `POST /api/auth/change-password` → `204` (ikisi `[Authorize]`)
  - JwtBearer: `MapInboundClaims=false`, `RoleClaimType="role"`, `NameClaimType="sub"`, `ClockSkew=TimeSpan.Zero`; `OnChallenge`/`OnForbidden` → ProblemDetails `UNAUTHORIZED` 401 / `FORBIDDEN` 403
  - `ApiFactory`: `UseSetting("Jwt:SigningKey", <test key>)`, `Auth:AdminEmail=admin@test.local`, `Auth:AdminPassword=AdminPass123!`; `HttpClient AdminClient()` (Admin girişiyle token alır); `Task<HttpClient> LoginAsync(string email, string password)`

- [ ] **Step 1: Failing tests** `AuthTests`:

```csharp
[Fact] Admin_is_bootstrapped_and_can_log_in()                 // POST login admin@test.local → 200, role "Admin", tenantId null
[Fact] Login_is_case_and_whitespace_insensitive_on_email()    // " ADMIN@Test.Local " → 200
[Theory] [InlineData("admin@test.local","yanlis")] [InlineData("yok@test.local","AdminPass123!")]
Wrong_email_or_password_gives_same_401(string e, string p)    // 401, code INVALID_CREDENTIALS, title "E-posta veya şifre hatalı."
[Fact] Inactive_user_cannot_log_in()                          // DB'de IsActive=false → aynı 401
[Fact] Me_returns_current_user()                              // GET /api/auth/me token ile → email, role
[Fact] Me_without_token_is_401()                              // code UNAUTHORIZED
[Fact] Expired_or_forged_token_is_401()                       // (a) FakeClock ile 9 saat ileri; (b) başka anahtarla imzalı token → ikisi 401 UNAUTHORIZED
[Fact] Change_password_then_login_with_new()                  // eski şifre artık 401, yeni 200
[Fact] Change_password_with_wrong_current_is_401()
[Fact] Password_hash_is_never_plaintext()                     // DB'deki PasswordHash şifreyi içermez
```

- [ ] **Step 2:** `dotnet test tests/RestaurantAgent.IntegrationTests --filter AuthTests` → FAIL.
- [ ] **Step 3:** Paket: API'ye `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15. Uygula. Bootstrapper `Program.cs`'te her ortamda migrate'ten sonra (Development dışında migrate yoksa yine çalışır — tablo yoksa atlar ve uyarı loglar). `IssuerSigningKey` aynı `JwtOptions`'tan; token doğrulama `JwtTokenService` ile aynı anahtar/issuer/audience. Token ömrü doğrulamasında `IClock` kullanılır (`LifetimeValidator`) ki FakeClock testi çalışsın.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: login, me, change password, admin bootstrap`

---

### Task 3: Restoran yönetimi token'la (`/api/restaurant/*`)

**Files:**
- Create: `API/Middleware/CurrentUserMiddleware.cs`, `tests/.../Auth/RestaurantAccessTests.cs`
- Move: `API/Controllers/Admin/{Restaurant,Categories,Products,Options,Orders}Controller.cs` → `API/Controllers/Restaurant/`, route öneki `api/admin` → `api/restaurant`, sınıfa `[Authorize(Roles = nameof(UserRole.RestaurantOwner))]`
- Delete: `API/Middleware/TenantHeaderMiddleware.cs`, `API/Swagger/TenantHeaderOperationFilter.cs`
- Modify: `Program.cs`, `tests/.../ApiFactory.cs` (`ClientFor`), `tests/.../Admin/MenuAdminTests.cs` ve `OrdersAdminTests.cs` (URL'ler `/api/restaurant/...`; dosyalar `Restaurant/` klasörüne taşınır)

**Interfaces:**
- Consumes: Task 1 `AuthClaims`, `ITokenService`; Task 2 Bearer kurulumu.
- Produces:
  - `CurrentUserMiddleware` (UseAuthentication'dan sonra, UseAuthorization'dan önce): kimliği doğrulanmış istekte `sub` ile kullanıcıyı yükler; yok/pasif veya RestaurantOwner'ın restoranı yok/pasif → `401 UNAUTHORIZED` "Oturum geçersiz, lütfen tekrar giriş yapın."; RestaurantOwner ise `ITenantContext.Set(TenantId)`.
  - `ApiFactory.ClientFor(Guid tenantId) -> HttpClient`: o restoran için `owner+{tenantId:N}@test.local` sahibini yoksa DB'ye ekler, `ITokenService` ile token üretip `Authorization: Bearer` ekler. (İmza aynı kalır; mevcut testler yalnızca URL değişikliğiyle geçer.)

- [ ] **Step 1: Failing tests** `RestaurantAccessTests`:

```csharp
[Fact] No_token_is_401()                                    // GET /api/restaurant/categories → 401 UNAUTHORIZED
[Fact] Admin_token_is_403_on_restaurant_routes()            // AdminClient → 403 FORBIDDEN
[Fact] Owner_sees_only_own_tenant()                         // A sahibi /api/restaurant/products → yalnızca A ürünleri; B'nin ürün id'si GET/PUT/DELETE → 404
[Fact] Old_admin_routes_are_gone()                          // ClientFor(A) GET /api/admin/categories → 404
[Fact] Deactivated_tenant_token_is_rejected()               // token al, Tenant.IsActive=false yap → sonraki istek 401
[Fact] Deactivated_user_token_is_rejected()
[Fact] X_Tenant_Id_header_is_ignored()                      // A sahibi token + "X-Tenant-Id: B" → yine A verisi
```

- [ ] **Step 2:** `dotnet test tests/RestaurantAgent.IntegrationTests --filter "RestaurantAccessTests|MenuAdminTests|OrdersAdminTests"` → FAIL.
- [ ] **Step 3:** Uygula; mevcut testlerde yalnızca URL'leri değiştir. `Missing_tenant_header_returns_400_with_code` ve `Unknown_tenant_returns_404` testleri `No_token_is_401` ve `Deactivated_tenant_token_is_rejected` ile değişir (sil).
- [ ] **Step 4:** Run → PASS. `dotnet test` tamamı → PASS.
- [ ] **Step 5: Commit** `feat: restaurant management behind owner token, drop X-Tenant-Id`

---

### Task 4: Admin restoran yönetimi (`/api/admin/tenants`)

**Files:**
- Create: `Application/Admin/TenantAdminDtos.cs`, `Application/Admin/TenantAdminService.cs`, `API/Controllers/Admin/TenantsController.cs` (`[Authorize(Roles = nameof(UserRole.Admin))]`), `tests/.../Admin/TenantAdminTests.cs`
- Modify: `Application/DependencyInjection.cs`

**Interfaces:**
- Consumes: Task 1 `IPasswordService`, `User`; Task 2 `AdminClient()`.
- Produces:
  - `record TenantSummaryDto(Guid Id, string Name, string Slug, bool IsActive, string? OwnerEmail, DateTimeOffset CreatedAt)`
  - `record CreateTenantRequest(string Name, string Slug, string? Phone, string? Address, bool AcceptsDelivery, bool AcceptsPickup, decimal DeliveryFee, decimal MinOrderAmount, string OwnerEmail, string OwnerPassword)`
  - `record SetTenantStatusRequest(bool IsActive)`
  - `TenantAdminService.ListAsync(ct) -> IReadOnlyList<TenantSummaryDto>` (ada göre); `CreateAsync(CreateTenantRequest, ct) -> TenantSummaryDto` — tek transaction; slug `^[a-z0-9-]{3,100}$`, en az bir sipariş türü, ücretler ≥ 0, e-posta biçimi, şifre ≥ 8 → yoksa `VALIDATION`; slug veya e-posta varsa `AppException(CONFLICT, ..., 409)`; `TimeZone = "Europe/Istanbul"`, `Currency = "TRY"`; `SetStatusAsync(Guid id, bool isActive, ct) -> TenantSummaryDto` (yok → 404)
  - Routes: `GET /api/admin/tenants`, `POST /api/admin/tenants` → 201, `PUT /api/admin/tenants/{id}/status` → 200

- [ ] **Step 1: Failing tests** `TenantAdminTests`:

```csharp
[Fact] Admin_creates_tenant_and_owner_can_log_in()          // POST → 201; yeni sahip login → 200, tenantId = yeni restoran; /api/restaurant/restaurant adı döner
[Fact] Duplicate_slug_or_email_is_409()                     // aynı slug → 409 CONFLICT; farklı slug + " OWNER@x.test " (var olanın büyük harfli hali) → 409
[Fact] Invalid_create_request_is_400()                      // slug "AB", şifre "kisa" → 400 VALIDATION; hiçbir kayıt oluşmaz
[Fact] List_shows_tenants_with_owner_email()
[Fact] Deactivate_blocks_owner_login_and_reactivate_restores()
[Fact] Owner_token_is_403_on_admin_routes()
```

- [ ] **Step 2:** `dotnet test tests/RestaurantAgent.IntegrationTests --filter TenantAdminTests` → FAIL.
- [ ] **Step 3:** Uygula. Admin işlemlerinde `ITenantContext` set edilmez; Tenants filtrelenmez, Users ITenantEntity değil.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: admin tenant management`

---

### Task 5: Geliştirme kolaylıkları, Swagger, istek sınırı, README

**Files:**
- Modify: `Infrastructure/Persistence/DevSeeder.cs` (sahip hesapları), `Program.cs` (Swagger Bearer, rate limiter), `API/appsettings.Development.json` (`Seed:OwnerPassword`, `Jwt` Issuer/Audience; anahtar **yok**), `README.md`
- Test: `tests/.../Dev/SeedTests.cs` (ek), `tests/.../Auth/AuthTests.cs` (ek)

**Interfaces:**
- Consumes: Task 1 `IPasswordService`; Task 2 login.
- Produces:
  - `DevSeeder.SeedAsync(AppDbContext db, IPasswordService hasher, string ownerPassword, CancellationToken ct)` — her restoran için `owner@napoli-pizza.test`, `owner@burger-duragi.test` (RestaurantOwner). Çağıranlar güncellenir.
  - `Seed:OwnerPassword = "Owner123!"` (yalnızca `appsettings.Development.json`)
  - Rate limiter politikası `"login"`: fixed window, dakikada `Auth:LoginPermitPerMinute` (varsayılan 10), IP'ye göre; aşımda `429` ProblemDetails code `TOO_MANY_REQUESTS` "Çok fazla deneme. Lütfen biraz sonra tekrar deneyin."
  - Swagger: `AddSecurityDefinition("Bearer", ...)` + tüm işlemlere güvenlik gereksinimi; UI'da "Authorize".

- [ ] **Step 1: Failing tests:** `Seeder_creates_owner_accounts()` (2 RestaurantOwner, doğru TenantId'ler, `Owner123!` ile login 200); `Login_is_rate_limited()` (`Auth:LoginPermitPerMinute=3` ile 4. deneme → 429 `TOO_MANY_REQUESTS`).
- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula. README: ilk kurulum (`dotnet user-secrets set "Jwt:SigningKey" ...`, `Auth:AdminEmail`, `Auth:AdminPassword`), örnek sahip hesapları, Swagger'da giriş, yeni adresler tablosu.
- [ ] **Step 4:** `dotnet test` tamamı → PASS. Elle: uygulamayı başlat, Swagger'da `POST /api/auth/login` (owner@napoli-pizza.test) → Authorize → `GET /api/restaurant/orders` 200; Admin ile `GET /api/admin/tenants` 200.
- [ ] **Step 5: Commit** `feat: dev owner accounts, swagger auth, login rate limit`
