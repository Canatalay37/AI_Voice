# Backend + Yazılı Chat (Adım 1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Multi-tenant ASP.NET Core backend (menü, sepet, sipariş) ve bunun üzerinde OpenAI function calling ile çalışan, geliştirme amaçlı yazılı sipariş chat'i.

**Architecture:** Katmanlı çözüm (Domain / Application / Infrastructure / API). Sepet ve sipariş kuralları backend'de; AI yalnızca `ToolExecutor` üzerinden araç çağırır. `ConversationService` kanaldan bağımsızdır; ileride ses kanalı aynı `ToolExecutor`'a bağlanacak. Tenant izolasyonu EF Core Global Query Filter + `ITenantContext` ile.

**Tech Stack:** .NET 10, ASP.NET Core (controllers), EF Core SQL Server, MSSQL 2022 (Docker), `OpenAI` NuGet (Chat Completions), FluentValidation, Swashbuckle, xUnit, Testcontainers.MsSql, Microsoft.AspNetCore.Mvc.Testing.

**Spec:** `docs/superpowers/specs/2026-12-04-backend-text-chat-design.md`

## Global Constraints

- Hedef framework `net10.0`; `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` (Directory.Build.props).
- Bağımlılık yönü: API → Application → Domain; Infrastructure → Application + Domain. Domain hiçbir projeye bağımlı değil.
- Application, `Microsoft.EntityFrameworkCore` paketine bağımlıdır ve veriye `IAppDbContext` üzerinden erişir (repository katmanı yok). *Plan kararı.*
- MediatR yok; düz servis sınıfları. Dapper yok.
- Kimlikler `Guid`; zamanlar UTC `DateTimeOffset`; para `decimal(10,2)`; telefon E.164 string.
- Tenant'a ait her entity `ITenantEntity` uygular ve Global Query Filter'dan geçer. `IgnoreQueryFilters()` yalnızca seed, `/api/dev/tenants` ve konuşmanın tenant'ını çözen tek yerde (`ConversationService`) kullanılır.
- AI araçları hiçbir zaman fiyat, toplam veya TenantId argümanı almaz.
- OpenAI model adı `OpenAI:Model` ayarından, anahtar `OpenAI:ApiKey` user-secrets'tan okunur; koda veya repoya girmez.
- Chat endpoint'leri, `/chat` sayfası, `/api/dev/*` ve seed yalnızca `Development` ortamında kayıtlıdır.
- Kullanıcıya görünen sabit metinler (spec'ten): karşılama `"Merhaba, {Name}! Hoş geldiniz. Size nasıl yardımcı olabilirim?"`; devir yanıtı `"Sizi bir yetkiliye aktardık."`
- Araç döngüsü sınırı: kullanıcı mesajı başına en fazla **8** AI turu.

## Review Focus

1. **AI'ın bozuk/yanlış tipte argüman göndermesi** (`quantity: "iki"`, `0`, `-1`, `500`, eksik alan, geçersiz JSON) → araç 500 değil, `{ "error", "code": "VALIDATION" }` döner; miktar aralığı 1–50. Test: Task 9.
2. **Başka ürüne ait ya da aynı seçeneğin iki kez gönderilmesi** (`optionIds` içinde yabancı grup veya tekrar) → `OPTION_RULES`. Test: Task 6.
3. **Sepete eklendikten sonra ürünün satışa kapanması veya pasifleşmesi** → özet satırı `Available = false` gösterir, `confirm_order` `PRODUCT_UNAVAILABLE` döner. Test: Task 6 ve Task 8.
4. **Aynı konuşmaya eşzamanlı iki mesaj** (çift tıklama) → ikinci istek 409 döner, geçmiş bozulmaz (`(ConversationId, Sequence)` unique). Test: Task 11.
5. **Boş, sadece boşluk veya 2000 karakterden uzun mesaj** → 400; Türkçe karakterler bozulmadan saklanır. Test: Task 12.

---

## Dosya haritası

```
Directory.Build.props, .gitignore, docker-compose.yml, RestaurantAgent.sln
src/RestaurantAgent.Domain/
  Common/Entity.cs, Common/ITenantEntity.cs
  Enums/OrderType.cs, OrderStatus.cs, ConversationChannel.cs, ConversationStatus.cs, MessageRole.cs
  Entities/Tenant.cs, OpeningHour.cs, Category.cs, Product.cs, OptionGroup.cs, Option.cs, Customer.cs,
           Conversation.cs, ConversationMessage.cs, Cart.cs, CartItem.cs, CartItemOption.cs,
           Order.cs, OrderItem.cs, OrderItemOption.cs
  Rules/OpeningSchedule.cs, Rules/OrderStatusTransitions.cs
src/RestaurantAgent.Application/
  Abstractions/IAppDbContext.cs, ITenantContext.cs, IClock.cs, AppException.cs, ErrorCodes.cs
  Menu/MenuAdminService.cs, MenuQueryService.cs, MenuDtos.cs, Validators/*.cs
  Restaurant/RestaurantInfoService.cs, RestaurantDtos.cs
  Cart/CartDtos.cs, CartPricer.cs, CartSummaryHasher.cs, OptionSelectionValidator.cs, CartService.cs
  Orders/OrderService.cs, OrderDtos.cs
  Conversation/IAiChatClient.cs, AiModels.cs, ToolDefinitions.cs, ToolExecutor.cs,
               SystemPromptBuilder.cs, ConversationService.cs, ConversationDtos.cs
  DependencyInjection.cs
src/RestaurantAgent.Infrastructure/
  Persistence/AppDbContext.cs, Configurations/*.cs, Migrations/, DevSeeder.cs
  Tenancy/TenantContext.cs, Time/SystemClock.cs, AI/OpenAiChatClient.cs, AI/OpenAiOptions.cs
  DependencyInjection.cs
src/RestaurantAgent.API/
  Program.cs, Middleware/TenantHeaderMiddleware.cs, Middleware/AppExceptionHandler.cs
  Controllers/Admin/*.cs, Controllers/ChatController.cs, Controllers/DevController.cs
  wwwroot/chat.html
tests/RestaurantAgent.UnitTests/
tests/RestaurantAgent.IntegrationTests/  (MsSqlFixture.cs, ApiFactory.cs, FakeAiChatClient.cs, FakeClock.cs, TestData.cs)
```

---

### Task 1: Çözüm iskeleti, git, Docker MSSQL

**Files:**
- Create: `.gitignore` (`dotnet new gitignore`), `Directory.Build.props`, `docker-compose.yml`, `RestaurantAgent.sln`, 4 src + 2 test projesi
- Test: `tests/RestaurantAgent.UnitTests/SmokeTests.cs`

**Interfaces:**
- Produces: proje isimleri ve referansları; `docker compose up -d` ile `localhost,1433` üzerinde MSSQL (`sa` / `Your_strong_Passw0rd`, yalnızca geliştirme).

- [ ] **Step 1:** `git init`, `dotnet new gitignore`, `dotnet new sln -n RestaurantAgent`.
- [ ] **Step 2:** Projeleri oluştur: `classlib` (Domain, Application, Infrastructure), `webapi --use-controllers` (API), `xunit` (UnitTests, IntegrationTests). Hepsini sln'e ekle. Şablondaki `WeatherForecast` ve `Class1` dosyalarını sil.
- [ ] **Step 3:** Referanslar: Application→Domain; Infrastructure→Application, Domain; API→Application, Infrastructure; UnitTests→Domain, Application; IntegrationTests→API, Infrastructure.
- [ ] **Step 4:** `Directory.Build.props`: `TargetFramework net10.0`, `Nullable enable`, `ImplicitUsings enable`, `TreatWarningsAsErrors true`.
- [ ] **Step 5:** `docker-compose.yml`: servis `mssql`, imaj `mcr.microsoft.com/mssql/server:2022-latest`, `ACCEPT_EULA=Y`, `MSSQL_SA_PASSWORD=Your_strong_Passw0rd`, port `1433:1433`, isimli volume `mssql-data`.
- [ ] **Step 6:** API `appsettings.Development.json`: `ConnectionStrings:Default = "Server=localhost,1433;Database=RestaurantAgent;User Id=sa;Password=Your_strong_Passw0rd;TrustServerCertificate=True"`, `OpenAI:Model` (kullanıcının seçeceği model; varsayılan boş bırakılmaz, `gpt-4.1-mini` yaz ve README'de değiştirilebilir olduğunu belirt), `Ordering:IgnoreOpeningHours = false`. API projesinde `dotnet user-secrets init`.
- [ ] **Step 7:** `SmokeTests.Solution_builds()` → `Assert.True(true)`. Run: `dotnet build` ve `dotnet test tests/RestaurantAgent.UnitTests` → PASS, 0 uyarı.
- [ ] **Step 8:** `docker compose up -d` → `docker compose ps` içinde `mssql` running.
- [ ] **Step 9: Commit** `chore: solution skeleton, docker mssql`

---

### Task 2: Domain modeli, DbContext, tenant izolasyonu

**Files:**
- Create: Domain `Common/*`, `Enums/*`, `Entities/*`; Application `Abstractions/IAppDbContext.cs`, `ITenantContext.cs`, `IClock.cs`, `AppException.cs`, `ErrorCodes.cs`; Infrastructure `Persistence/AppDbContext.cs`, `Configurations/*`, `Tenancy/TenantContext.cs`, `Time/SystemClock.cs`, `DependencyInjection.cs`; ilk migration
- Test: `tests/RestaurantAgent.IntegrationTests/MsSqlFixture.cs`, `TestData.cs`, `Persistence/TenantIsolationTests.cs`

**Interfaces:**
- Produces:
  - `abstract class Entity { Guid Id { get; set; } = Guid.NewGuid(); }`
  - `interface ITenantEntity { Guid TenantId { get; set; } }`
  - Enum'lar: `OrderType { Delivery, Pickup }`, `OrderStatus { Pending, Confirmed, Preparing, Ready, OutForDelivery, Completed, Cancelled }`, `ConversationChannel { Text, Voice }`, `ConversationStatus { Active, Completed, Abandoned, HandedOff }`, `MessageRole { System, User, Assistant, Tool }` (DB'de string olarak saklanır)
  - Entity alanları spec §8'deki gibi, ek olarak: `Tenant.LastOrderNumber int` (sipariş numarası sayacı), `ConversationMessage.Sequence int`. Navigasyonlar: `Tenant.OpeningHours`, `Category.Products`, `Product.OptionGroups`, `OptionGroup.Options`, `Cart.Items`, `CartItem.Options`, `Order.Items`, `OrderItem.Options`, `Conversation.Messages`, `Conversation.Cart`.
  - `ITenantEntity` uygulayanlar: OpeningHour, Category, Product, OptionGroup, Option, Customer, Conversation, Cart, Order. (CartItem/OrderItem/Message'lar üst kayıt üzerinden izole.)
  - `interface ITenantContext { Guid? TenantId { get; } void Set(Guid tenantId); Guid RequireTenantId(); }` — `RequireTenantId` set edilmemişse `InvalidOperationException`.
  - `interface IClock { DateTimeOffset UtcNow { get; } }`
  - `interface IAppDbContext` — her entity için `DbSet<T>` + `Task<int> SaveChangesAsync(CancellationToken ct)` + `DatabaseFacade Database { get; }`
  - `class AppException(string code, string message, int statusCode = 400) : Exception` — `Code`, `StatusCode` özellikleri
  - `static class ErrorCodes` sabitleri: `NOT_FOUND, VALIDATION, PRODUCT_UNAVAILABLE, OPTION_RULES, SUMMARY_STALE, SUMMARY_CHANGED, CART_EMPTY, MISSING_DETAILS, ORDER_TYPE_NOT_ACCEPTED, BELOW_MINIMUM, RESTAURANT_CLOSED, CONVERSATION_COMPLETED, CONVERSATION_HANDED_OFF, INVALID_STATUS_TRANSITION, UNKNOWN_TOOL, TENANT_REQUIRED`
  - `Infrastructure.DependencyInjection.AddInfrastructure(this IServiceCollection, IConfiguration)` — DbContext (connection `Default`), `ITenantContext` scoped, `IClock` singleton, `IAppDbContext` → `AppDbContext`
- Test altyapısı (sonraki task'lar kullanır):
  - `MsSqlFixture : IAsyncLifetime` — tek bir `MsSqlContainer`; `string CreateDatabaseConnectionString()` her çağrıda benzersiz `Database=t_{guid:N}` döner. `[CollectionDefinition("db")]` ile paylaşılır.
  - `TestData.CreateDbContext(string cs, Guid? tenantId)` → migrate edilmiş `AppDbContext`; `TestData.SeedTwoTenantsAsync(AppDbContext)` → `(Tenant A, Tenant B)`; her birine "İçecekler" kategorisi ve **aynı isimli** "Kola" ürünü (A: 40, B: 45).

- [ ] **Step 1: Failing test** `TenantIsolationTests`:

```csharp
[Fact] public async Task Query_returns_only_current_tenant_rows()
{   // A ve B seed edilir; context tenant=A
    var products = await ctxA.Products.ToListAsync();
    Assert.All(products, p => Assert.Equal(a.Id, p.TenantId));
    Assert.DoesNotContain(products, p => p.Id == colaB.Id);
}
[Fact] public async Task New_tenant_entity_gets_current_tenant_id_stamped()
{   ctxA.Categories.Add(new Category { Name = "Tatlı" }); await ctxA.SaveChangesAsync();
    Assert.Equal(a.Id, (await ctxA.Categories.SingleAsync(c => c.Name == "Tatlı")).TenantId); }
[Fact] public async Task Saving_entity_of_other_tenant_throws()
{   ctxA.Categories.Add(new Category { TenantId = b.Id, Name = "X" });
    await Assert.ThrowsAsync<InvalidOperationException>(() => ctxA.SaveChangesAsync()); }
[Fact] public async Task Find_by_id_of_other_tenant_returns_null()
{   Assert.Null(await ctxA.Products.FirstOrDefaultAsync(p => p.Id == colaB.Id)); }
```

- [ ] **Step 2:** Run `dotnet test tests/RestaurantAgent.IntegrationTests --filter TenantIsolationTests` → FAIL (derleme hatası).
- [ ] **Step 3:** Entity'leri, enum'ları, abstractions'ı yaz.
- [ ] **Step 4:** `AppDbContext : DbContext, IAppDbContext` — ctor `(DbContextOptions<AppDbContext>, ITenantContext)`. `OnModelCreating`: `ApplyConfigurationsFromAssembly`; `ITenantEntity` uygulayan her tip için `e => e.TenantId == _tenant.TenantId` filtresi (reflection ile tek döngü). `SaveChangesAsync` override: `Added` durumdaki `ITenantEntity` için `TenantId == Guid.Empty` ise `RequireTenantId()` ata; `Added/Modified` durumdakiler `TenantId != _tenant.TenantId` ise `InvalidOperationException`. Tenant set edilmemişse (seed) damgalama ve kontrol atlanır.
- [ ] **Step 5:** Configurations: decimal'lar `HasPrecision(10,2)`; enum'lar `HasConversion<string>()`; unique index'ler: `Customers(TenantId, Phone)`, `Carts(ConversationId)`, `Orders(ConversationId)`, `Orders(TenantId, OrderNumber)`, `ConversationMessages(ConversationId, Sequence)`, `Tenants(Slug)`. Tüm FK'ler `DeleteBehavior.Restrict` (cascade yok; soft delete kullanılıyor), yalnızca Cart→CartItem→CartItemOption `Cascade`.
- [ ] **Step 6:** `dotnet tool install --global dotnet-ef` (yoksa); `dotnet ef migrations add Initial -p src/RestaurantAgent.Infrastructure -s src/RestaurantAgent.API -o Persistence/Migrations`.
- [ ] **Step 7:** Run test → PASS.
- [ ] **Step 8: Commit** `feat: domain model, dbcontext, tenant isolation`

---

### Task 3: Çalışma saatleri ve sipariş durum geçişleri (saf domain kuralları)

**Files:**
- Create: `src/RestaurantAgent.Domain/Rules/OpeningSchedule.cs`, `Rules/OrderStatusTransitions.cs`
- Test: `tests/RestaurantAgent.UnitTests/Rules/OpeningScheduleTests.cs`, `OrderStatusTransitionsTests.cs`

**Interfaces:**
- Produces:
  - `static bool OpeningSchedule.IsOpen(IReadOnlyCollection<OpeningHour> hours, DateTimeOffset utcNow, string timeZoneId)`
  - `static IReadOnlyList<(TimeOnly Opens, TimeOnly Closes)> OpeningSchedule.RangesFor(IReadOnlyCollection<OpeningHour> hours, DayOfWeek day)` (OpensAt'e göre sıralı)
  - `static bool OrderStatusTransitions.CanTransition(OrderType type, OrderStatus from, OrderStatus to)`

- [ ] **Step 1: Failing tests** (saat dilimi `Europe/Istanbul`, UTC+3):

```csharp
// Pazartesi 11:00–15:00 ve 18:00–23:00
[Theory] [InlineData("2026-12-07T09:00:00Z", true)]  // 12:00 yerel
         [InlineData("2026-12-07T13:00:00Z", false)] // 16:00 yerel, aralar arası
         [InlineData("2026-12-07T19:30:00Z", true)]  // 22:30 yerel
         [InlineData("2026-12-07T20:00:00Z", false)] // 23:00 yerel, kapanış dahil değil
public void Two_ranges_same_day(string utc, bool expected) => ...;

// Cuma 18:00–02:00 (gece yarısını geçer)
[Fact] public void Overnight_range_open_after_midnight_next_day()   // Cumartesi 01:30 yerel → true
[Fact] public void Overnight_range_closed_at_close_time()            // Cumartesi 02:00 yerel → false
[Fact] public void Day_without_rows_is_closed()

[Theory] // OrderStatusTransitions
  [InlineData(OrderType.Delivery, OrderStatus.Pending,  OrderStatus.Preparing,      true)]  // atlama serbest
  [InlineData(OrderType.Delivery, OrderStatus.Ready,    OrderStatus.Confirmed,      false)] // geri yok
  [InlineData(OrderType.Pickup,   OrderStatus.Ready,    OrderStatus.OutForDelivery, false)]
  [InlineData(OrderType.Pickup,   OrderStatus.Ready,    OrderStatus.Completed,      true)]
  [InlineData(OrderType.Delivery, OrderStatus.Preparing,OrderStatus.Cancelled,      true)]
  [InlineData(OrderType.Delivery, OrderStatus.Completed,OrderStatus.Cancelled,      false)]
  [InlineData(OrderType.Delivery, OrderStatus.Cancelled,OrderStatus.Pending,        false)]
  [InlineData(OrderType.Delivery, OrderStatus.Pending,  OrderStatus.Pending,        false)]
```

- [ ] **Step 2:** Run `dotnet test tests/RestaurantAgent.UnitTests` → FAIL.
- [ ] **Step 3:** Uygula. `IsOpen`: yerel zamanı `TimeZoneInfo.FindSystemTimeZoneById` ile hesapla; bugünün aralıklarında `Opens <= t < Closes` (normal) veya `t >= Opens` (gece yarısını geçen); dünün gece yarısını geçen aralıklarında `t < Closes`. Durum sırası enum sırasıdır; `Cancelled` ayrı kural.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: opening schedule and order status rules`

---

### Task 4: API altyapısı ve menü yönetimi endpoint'leri

**Files:**
- Create: Application `Menu/MenuAdminService.cs`, `Menu/MenuDtos.cs`, `Menu/Validators/*.cs`, `Restaurant/RestaurantInfoService.cs` (yalnızca admin get/update kısmı), `DependencyInjection.cs`; API `Middleware/TenantHeaderMiddleware.cs`, `Middleware/AppExceptionHandler.cs`, `Controllers/Admin/RestaurantController.cs`, `CategoriesController.cs`, `ProductsController.cs`, `OptionsController.cs`; `Program.cs`
- Test: `tests/RestaurantAgent.IntegrationTests/ApiFactory.cs`, `FakeClock.cs`, `Admin/MenuAdminTests.cs`

**Interfaces:**
- Consumes: Task 2 abstractions.
- Produces:
  - `Application.DependencyInjection.AddApplication(this IServiceCollection)` — tüm servisler scoped + FluentValidation validator'ları.
  - DTO'lar (`MenuDtos.cs`): `CategoryDto(Guid Id, string Name, int SortOrder, bool IsActive)`, `CategoryRequest(string Name, int SortOrder)`, `ProductDto(Guid Id, Guid CategoryId, string Name, string? Description, decimal BasePrice, bool IsAvailable, bool IsActive, int SortOrder, IReadOnlyList<OptionGroupDto> OptionGroups)`, `ProductRequest(Guid CategoryId, string Name, string? Description, decimal BasePrice, bool IsAvailable, int SortOrder)`, `OptionGroupDto(Guid Id, string Name, bool IsRequired, int MinSelect, int MaxSelect, int SortOrder, IReadOnlyList<OptionDto> Options)`, `OptionGroupRequest(string Name, bool IsRequired, int MinSelect, int MaxSelect, int SortOrder)`, `OptionDto(Guid Id, string Name, decimal PriceDelta, bool IsAvailable, int SortOrder)`, `OptionRequest(string Name, decimal PriceDelta, bool IsAvailable, int SortOrder)`, `RestaurantAdminDto` / `RestaurantUpdateRequest` (Tenant alanları + `IReadOnlyList<OpeningHourDto(DayOfWeek Day, TimeOnly OpensAt, TimeOnly ClosesAt)>`).
  - `MenuAdminService` metotları: `List/Create/Update/DeleteCategory`, `List/Get/Create/Update/DeleteProduct`, `Create/Update/DeleteOptionGroup(productId,...)`, `Create/Update/DeleteOption(groupId,...)`. Delete = `IsActive = false`. Liste metotları yalnızca aktifleri döner. Bulunamayan kayıt → `AppException(NOT_FOUND, ..., 404)`.
  - Validation kuralları: `Name` 1–100 karakter; `BasePrice >= 0`; `PriceDelta >= 0`; `0 <= MinSelect <= MaxSelect`, `MaxSelect >= 1`; `IsRequired` ise `MinSelect >= 1`; `CategoryId` aynı tenant'ta var olmalı. İhlal → `AppException(VALIDATION)`.
  - `TenantHeaderMiddleware`: `/api/admin` ile başlayan isteklerde `X-Tenant-Id` header'ı Guid olarak okunur; yok/geçersiz → 400 `TENANT_REQUIRED`; tenant yok veya pasif → 404; varsa `ITenantContext.Set`.
  - `AppExceptionHandler : IExceptionHandler` → `ProblemDetails { Status = ex.StatusCode, Title = ex.Message }`, `Extensions["code"] = ex.Code`. Diğer exception'lar 500, detay sızdırmaz.
  - `Program.cs`: `AddApplication`, `AddInfrastructure`, controllers, Swashbuckle (`/swagger`, Development), `X-Tenant-Id` Swagger'da header parametresi olarak görünür (operation filter). Development'ta başlangıçta `Database.MigrateAsync()`. `public partial class Program;` (test için).
  - `ApiFactory(MsSqlFixture) : WebApplicationFactory<Program>` — ortam `Development`, `ConnectionStrings:Default` = fixture'dan benzersiz DB, `IClock` → `FakeClock` (`UtcNow` ayarlanabilir), `IAiChatClient` → `FakeAiChatClient` (Task 10'da eklenir), `Seed:Enabled=false`. `HttpClient ClientFor(Guid tenantId)` header'ı ekler.

- [ ] **Step 1: Failing tests** `MenuAdminTests`:

```csharp
[Fact] Missing_tenant_header_returns_400_with_code()      // problem.code == "TENANT_REQUIRED"
[Fact] Create_then_list_product_in_same_tenant()           // POST /api/admin/products → 201; GET listede var
[Fact] Tenant_B_cannot_get_update_or_delete_A_product()     // GET/PUT/DELETE /api/admin/products/{colaA} B ile → 404
[Fact] Product_with_category_of_other_tenant_rejected()     // 400, code "VALIDATION"
[Fact] Delete_product_is_soft()                             // DELETE → 204; listede yok; DB'de IsActive == false
[Fact] Required_group_with_min_zero_rejected()              // 400 VALIDATION
[Fact] Update_opening_hours_replaces_all_rows()             // PUT /api/admin/restaurant iki aralıkla → GET iki aralık döner
```

- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Servisleri, validator'ları, middleware'i, exception handler'ı ve controller'ları yaz (route'lar spec §11). Create → `201` + body; Update → `200`; Delete → `204`.
- [ ] **Step 4:** Run → PASS. `dotnet run --project src/RestaurantAgent.API` → `/swagger` açılıyor.
- [ ] **Step 5: Commit** `feat: admin menu api with tenant header`

---

### Task 5: Seed verisi ve dev endpoint'i

**Files:**
- Create: `src/RestaurantAgent.Infrastructure/Persistence/DevSeeder.cs`, `src/RestaurantAgent.API/Controllers/DevController.cs`
- Modify: `Program.cs`
- Test: `tests/RestaurantAgent.IntegrationTests/Dev/SeedTests.cs`

**Interfaces:**
- Produces:
  - `DevSeeder.SeedAsync(AppDbContext db, CancellationToken ct)` — `Tenants` boşsa çalışır, aksi halde hiçbir şey yapmaz. `Program.cs` Development + `Seed:Enabled != false` iken migrate sonrası çağırır.
  - `GET /api/dev/tenants` → `[{ id, name, slug }]` (`IgnoreQueryFilters`, yalnızca Development).
  - Seed içeriği (spec §13):
    - **Napoli Pizza** (`napoli-pizza`): Delivery+Pickup, `DeliveryFee 30`, `MinOrderAmount 200`, her gün 11:00–23:00. Pizzalar: Margarita 220, Karışık 260, Sucuklu 250 — her birinde "Boy" (zorunlu, 1–1: Küçük +0, Orta +40, Büyük +80) ve "Ekstralar" (0–3: Ekstra Peynir +25, Mantar +15, Zeytin +10). İçecekler: Kola 40, Ayran 25, Su 15. Tatlılar: Tiramisu 90, Sufle 110 (`IsAvailable=false`).
    - **Burger Durağı** (`burger-duragi`): yalnızca Pickup, `DeliveryFee 0`, `MinOrderAmount 0`, Pzt–Per 12:00–00:00, Cuma–Cmt 18:00–02:00, Pazar 12:00–22:00. Burgerler: Klasik 210, Cheeseburger 240 — "Pişirme" (zorunlu 1–1: Az, Orta, İyi pişmiş +0), "Ekstralar" (0–2: Ekstra Peynir +30, Bacon +45). Yan ürünler: Patates 70, Soğan Halkası 80. İçecekler: Kola 45.

- [ ] **Step 1: Failing tests:** `Seeder_creates_two_tenants_with_menus()` (2 tenant; Napoli'de 8 ürün, Burger'de 5); `Seeder_is_idempotent()` (iki kez çağır, tenant sayısı 2); `Dev_tenants_endpoint_lists_both()`.
- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula. **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: dev seed data`

---

### Task 6: Sepet fiyatlandırma ve seçenek kuralları (saf)

**Files:**
- Create: `src/RestaurantAgent.Application/Cart/CartDtos.cs`, `CartPricer.cs`, `CartSummaryHasher.cs`, `OptionSelectionValidator.cs`
- Test: `tests/RestaurantAgent.UnitTests/Cart/CartPricerTests.cs`, `OptionSelectionValidatorTests.cs`, `CartSummaryHasherTests.cs`

**Interfaces:**
- Produces:
  - `record CartLineOption(Guid OptionId, string GroupName, string Name, decimal PriceDelta)`
  - `record CartLine(Guid CartItemId, Guid ProductId, string ProductName, IReadOnlyList<CartLineOption> Options, decimal UnitPrice, int Quantity, decimal LineTotal, string? Note, bool Available)`
  - `record CartSummary(int Version, IReadOnlyList<CartLine> Lines, decimal Subtotal, decimal DeliveryFee, decimal Total, OrderType? OrderType, string? CustomerName, string? CustomerPhone, string? DeliveryAddress, string? Note, IReadOnlyList<string> MissingDetails)`
  - `static CartSummary CartPricer.Price(Cart cart, IReadOnlyDictionary<Guid, Product> products, Tenant tenant)` — `products` OptionGroups.Options dahil yüklü. `UnitPrice = BasePrice + Σ PriceDelta`; `Available = product.IsActive && product.IsAvailable && seçilen her option IsActive && IsAvailable`. `DeliveryFee = OrderType == Delivery ? tenant.DeliveryFee : 0`. Satırlar CartItem ekleniş sırasına göre. `MissingDetails` değerleri: `"orderType"`, `"customerName"`, `"customerPhone"`, `"deliveryAddress"` (yalnızca Delivery'de).
  - `static string CartSummaryHasher.Compute(CartSummary s)` — `Version` ve `MissingDetails` hariç tüm alanların `System.Text.Json` serileştirmesinin SHA-256'sı, hex.
  - `static void OptionSelectionValidator.Validate(Product product, IReadOnlyCollection<Guid> optionIds)` — ihlalde `AppException(OPTION_RULES, <Türkçe açıklama, grubun adıyla>)`; ürün aktif/müsait değilse `AppException(PRODUCT_UNAVAILABLE)`.

- [ ] **Step 1: Failing tests:**

```csharp
// Karışık 260 + Büyük 80 + Ekstra Peynir 25 = 365, adet 2 → 730
[Fact] Unit_price_includes_option_deltas()            // UnitPrice 365, LineTotal 730
[Fact] Delivery_adds_fee_pickup_does_not()            // Delivery: Total = Subtotal + 30; Pickup: DeliveryFee 0
[Fact] Missing_details_for_empty_delivery_cart()      // ["customerName","customerPhone","deliveryAddress"] (orderType=Delivery)
[Fact] Unavailable_product_line_is_flagged()          // Sufle → Available == false, yine de fiyatlanır
// OptionSelectionValidator
[Fact] Required_group_missing_throws()                // Boy seçilmemiş → OPTION_RULES, mesaj "Boy" içerir
[Fact] Too_many_in_group_throws()                     // Küçük + Büyük → OPTION_RULES
[Fact] Option_of_other_product_throws()               // Burger'in "Bacon" id'si pizzaya → OPTION_RULES
[Fact] Duplicate_option_id_throws()                   // [Büyük, Büyük] → OPTION_RULES
[Fact] Inactive_option_throws()                       // IsActive=false option → OPTION_RULES
[Fact] Unavailable_product_throws()                   // Sufle → PRODUCT_UNAVAILABLE
// Hasher
[Fact] Same_summary_same_hash_different_version_same_hash()
[Fact] Price_change_changes_hash()
```

- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula. **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: cart pricing, option rules, summary hash`

---

### Task 7: CartService, menü sorgusu, restoran bilgisi

**Files:**
- Create: `Application/Cart/CartService.cs`, `Application/Menu/MenuQueryService.cs`, `Application/Restaurant/RestaurantInfoService.cs` (bilgi sorgusu kısmı), `RestaurantDtos.cs`
- Test: `tests/RestaurantAgent.IntegrationTests/Cart/CartServiceTests.cs`, `Menu/MenuQueryTests.cs`

**Interfaces:**
- Consumes: Task 3 `OpeningSchedule`, Task 6 tüm tipler, `IClock`, `ITenantContext`.
- Produces (tümü çağrılmadan önce `ITenantContext` set edilmiş olmalı; konuşma o tenant'a ait değilse `NOT_FOUND`):
  - `record OrderDetailsInput(OrderType OrderType, string? CustomerName, string? CustomerPhone, string? DeliveryAddress, string? Note)`
  - `CartService`:
    - `Task<CartSummary> AddItemAsync(Guid conversationId, Guid productId, int quantity, IReadOnlyList<Guid> optionIds, string? note, CancellationToken ct)`
    - `Task<CartSummary> UpdateItemAsync(Guid conversationId, Guid cartItemId, int? quantity, IReadOnlyList<Guid>? optionIds, string? note, CancellationToken ct)` — `quantity == 0` siler
    - `Task<CartSummary> RemoveItemAsync(Guid conversationId, Guid cartItemId, CancellationToken ct)`
    - `Task<CartSummary> SetOrderDetailsAsync(Guid conversationId, OrderDetailsInput input, CancellationToken ct)`
    - `Task<CartSummary> GetSummaryAsync(Guid conversationId, CancellationToken ct)` — `LastSummaryVersion` ve `LastSummaryHash`'i yazar
    - `Task<CartSummary> PeekSummaryAsync(Guid conversationId, CancellationToken ct)` — hiçbir şey yazmaz (chat ekranı için)
    - Her değişiklik `Cart.Version++`. Cart yoksa ilk çağrıda oluşturulur (Version 0). Konuşma `Completed` → `CONVERSATION_COMPLETED`; `HandedOff` → `CONVERSATION_HANDED_OFF` (değiştiren metotlar için).
    - Doğrulama: `quantity` 1–50 (Add), 0–50 (Update) aksi halde `VALIDATION`; `note` ≤ 200; `CustomerPhone` Türkiye için normalize edilip E.164'e çevrilir (`05XXXXXXXXX`, `5XXXXXXXXX`, `+905XXXXXXXXX` kabul; başka biçim → `VALIDATION`). `OrderType` tenant kabul etmiyorsa `ORDER_TYPE_NOT_ACCEPTED`.
  - `MenuQueryService.GetMenuAsync(string? category, CancellationToken ct) -> MenuDto` — `record MenuDto(IReadOnlyList<MenuCategoryDto> Categories)`, kategori → aktif ürünler (`IsAvailable` bilgisiyle) → aktif seçenek grupları/seçenekler. `category` verilirse ada göre büyük/küçük harf ve Türkçe kültür duyarsız eşleşme.
  - `RestaurantInfoService.GetInfoAsync(CancellationToken ct) -> RestaurantInfoDto(string Name, string? Address, string? Phone, bool IsOpenNow, IReadOnlyList<string> TodayHours, bool AcceptsDelivery, bool AcceptsPickup, decimal DeliveryFee, decimal MinOrderAmount, string Currency)` — `TodayHours` `"11:00–23:00"` biçiminde. `Ordering:IgnoreOpeningHours=true` ise `IsOpenNow` her zaman true.

- [ ] **Step 1: Failing tests** `CartServiceTests` (konuşma test içinde doğrudan DB'ye eklenir):

```csharp
[Fact] Add_item_returns_priced_summary_and_bumps_version()   // Version 1, Total 340 (Karışık+Büyük)
[Fact] Adding_other_tenant_product_returns_not_found()        // A konuşmasına colaB → AppException NOT_FOUND
[Fact] Cart_of_other_tenant_conversation_not_accessible()     // tenant=B iken A konuşması → NOT_FOUND
[Fact] Update_quantity_zero_removes_item()
[Fact] Quantity_out_of_range_rejected()                       // 0 ve 51 → VALIDATION
[Fact] Pickup_rejected_by_delivery_only_restaurant()          // Burger'e Delivery → ORDER_TYPE_NOT_ACCEPTED
[Fact] Phone_normalized_to_e164()                             // "0532 123 45 67" → "+905321234567"
[Fact] Get_summary_records_version_and_hash()
[Fact] Peek_summary_records_nothing()
[Fact] Completed_conversation_cart_is_locked()                // CONVERSATION_COMPLETED
```
`MenuQueryTests`: `Menu_excludes_inactive_products_and_options()`, `Category_filter_is_case_insensitive_turkish()` (`"içecekler"` → "İçecekler").

- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula. **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: cart service, menu query, restaurant info`

---

### Task 8: Sipariş onayı ve sipariş yönetimi

**Files:**
- Create: `Application/Orders/OrderService.cs`, `OrderDtos.cs`; `API/Controllers/Admin/OrdersController.cs`
- Test: `tests/RestaurantAgent.IntegrationTests/Orders/ConfirmOrderTests.cs`, `Admin/OrdersAdminTests.cs`

**Interfaces:**
- Consumes: `CartService` (Task 7) iç fiyatlama için `CartPricer`/`CartSummaryHasher` (Task 6), `OpeningSchedule`, `OrderStatusTransitions` (Task 3).
- Produces:
  - `record ConfirmOrderResult(Guid OrderId, int OrderNumber, decimal Total, bool AlreadyExisted)`
  - `Task<ConfirmOrderResult> OrderService.ConfirmAsync(Guid conversationId, int summaryVersion, CancellationToken ct)` — spec §10.3 kuralları bu sırayla, her biri kendi kodu ile:
    1. Bu konuşmanın siparişi varsa → `AlreadyExisted = true` ile onu döner (diğer kontroller yapılmaz).
    2. `summaryVersion != cart.Version || cart.LastSummaryVersion != cart.Version` → `SUMMARY_STALE`
    3. Yeniden fiyatla; hash `!= LastSummaryHash` → `SUMMARY_CHANGED`
    4. Boş sepet → `CART_EMPTY`; `Available == false` satır → `PRODUCT_UNAVAILABLE`; seçenekler `OptionSelectionValidator`'dan tekrar geçer
    5. `MissingDetails` boş değil → `MISSING_DETAILS` (mesajda eksik alanlar)
    6. Delivery'de `Subtotal < MinOrderAmount` → `BELOW_MINIMUM`
    7. Restoran kapalı (ve `IgnoreOpeningHours=false`) → `RESTAURANT_CLOSED`
    - Başarıda tek transaction içinde: Customer upsert (`(TenantId, Phone)`; Name, Delivery ise LastAddress güncellenir); sipariş numarası `UPDATE Tenants SET LastOrderNumber = LastOrderNumber + 1 OUTPUT inserted.LastOrderNumber WHERE Id = @id`; Order + kalemler + seçenekler ad/fiyat kopyalanarak; `Status = Pending`; konuşma `Completed`, `EndedAt = now`. Unique ihlali (`Orders.ConversationId`) yakalanırsa mevcut siparişi `AlreadyExisted = true` ile döner.
  - Admin: `OrderDto` (tüm alanlar + kalemler + seçenekler), `Task<IReadOnlyList<OrderDto>> ListAsync(OrderStatus? status, DateOnly? date, CancellationToken ct)` (date tenant saat dilimine göre, yeniden eskiye), `GetAsync(Guid id, ...)`, `ChangeStatusAsync(Guid id, OrderStatus to, ...)` — geçersiz → `AppException(INVALID_STATUS_TRANSITION, ..., 409)`.
  - Route'lar spec §11: `GET /api/admin/orders?status=&date=`, `GET /api/admin/orders/{id}`, `PUT /api/admin/orders/{id}/status` body `{ "status": "Preparing" }`.

- [ ] **Step 1: Failing tests** `ConfirmOrderTests` (yardımcı: hazır sepetli konuşma kuran `ArrangeReadyCartAsync`; `FakeClock` Napoli açıkken):

```csharp
[Fact] Confirm_creates_pending_order_with_copied_prices()   // Status Pending, OrderItems.UnitPrice 340, ProductName "Karışık"
[Fact] Confirm_without_summary_is_stale()                    // GetSummary çağrılmadan → SUMMARY_STALE
[Fact] Confirm_after_cart_change_is_stale()                  // özet sonra AddItem → SUMMARY_STALE
[Fact] Confirm_after_admin_price_change_is_changed()          // özet sonra BasePrice 260→280 → SUMMARY_CHANGED
[Fact] Confirm_with_unavailable_product_fails()               // özet sonra IsAvailable=false → hash değişir → SUMMARY_CHANGED; yeni özet sonrası → PRODUCT_UNAVAILABLE
[Fact] Missing_phone_fails()                                  // MISSING_DETAILS
[Fact] Below_minimum_for_delivery_fails()                     // sadece Su 15 → BELOW_MINIMUM
[Fact] Closed_restaurant_fails()                              // FakeClock 03:00 yerel → RESTAURANT_CLOSED
[Fact] Second_confirm_returns_same_order()                    // AlreadyExisted == true, sipariş sayısı 1
[Fact] Order_numbers_increment_per_tenant()                   // A: 1,2 ; B: 1
[Fact] Concurrent_confirms_in_two_conversations_get_distinct_numbers() // Task.WhenAll, iki ayrı scope → {1,2}
[Fact] Customer_is_upserted_by_phone()                        // aynı telefonla iki sipariş → 1 Customer, Name güncel
[Fact] Conversation_completed_after_order()
```
`OrdersAdminTests`: `List_shows_only_own_tenant_orders()`, `Invalid_transition_returns_409()`, `Pickup_cannot_go_out_for_delivery()`.

- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula. **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: order confirmation and admin orders`

---

### Task 9: Araç tanımları ve ToolExecutor

**Files:**
- Create: `Application/Conversation/AiModels.cs`, `ToolDefinitions.cs`, `ToolExecutor.cs`
- Test: `tests/RestaurantAgent.IntegrationTests/Conversation/ToolExecutorTests.cs`, `tests/RestaurantAgent.UnitTests/Conversation/ToolDefinitionsTests.cs`

**Interfaces:**
- Consumes: Task 7 `CartService`, `MenuQueryService`, `RestaurantInfoService`; Task 8 `OrderService`.
- Produces:
  - `record ToolDefinition(string Name, string Description, string ParametersJsonSchema)`
  - `static IReadOnlyList<ToolDefinition> ToolDefinitions.All` — spec §10.2'deki 9 araç, isimleri birebir: `get_restaurant_info, get_menu, add_to_cart, update_cart_item, remove_from_cart, set_order_details, get_cart_summary, confirm_order, request_human`. Şemalar JSON Schema (`type: object`, `additionalProperties: false`, zorunlu alanlar `required`'da). `orderType` enum `["Delivery","Pickup"]`. Açıklamalar Türkçe ve araçların ne zaman kullanılacağını söyler (ör. `confirm_order`: "Yalnızca müşteri get_cart_summary ile okunan özete açıkça evet dedikten sonra çağır").
  - `record ToolCallTrace(string Name, string ArgumentsJson, string ResultJson)`
  - `interface IToolExecutor { Task<string> ExecuteAsync(Guid conversationId, string toolName, string argumentsJson, CancellationToken ct); }` → `ToolExecutor`. Sonuç her zaman geçerli JSON:
    - başarı: servis dönüşünün camelCase serileştirmesi (`ConfirmOrderResult`, `CartSummary`'ye `summaryVersion` = `Version` alanı eklenmiş hali, vb.)
    - `AppException` → `{"error": <mesaj>, "code": <kod>}`
    - bilinmeyen araç → `UNKNOWN_TOOL`; parse edilemeyen JSON, eksik zorunlu alan, yanlış tip → `VALIDATION`
    - `request_human` → konuşmayı `HandedOff` yapar, `{"status":"handed_off"}` döner
  - `ToolExecutor` `ITenantContext`'i kendisi set etmez; çağıran (`ConversationService`) set eder.

- [ ] **Step 1: Failing tests:**

```csharp
// Unit
[Fact] All_nine_tools_defined_with_valid_json_schema()   // 9 isim; her şema JsonDocument.Parse ile açılıyor
[Fact] No_tool_accepts_price_total_or_tenant()          // hiçbir şemada "price","total","tenantId" property'si yok
// Integration
[Fact] Add_to_cart_via_tool_returns_summary_json()       // "summaryVersion":1
[Theory] [InlineData("{\"productId\":\"…\",\"quantity\":\"iki\",\"optionIds\":[]}")]
         [InlineData("{\"quantity\":1}")]
         [InlineData("not json")]
Bad_arguments_return_validation_error(string args)       // code == "VALIDATION", exception yok
[Fact] Unknown_tool_returns_error()                      // UNKNOWN_TOOL
[Fact] Business_error_is_returned_as_json()             // Sufle ekle → code PRODUCT_UNAVAILABLE
[Fact] Request_human_hands_off_conversation()
[Fact] Full_flow_add_details_summary_confirm()          // confirm sonucu orderNumber 1
```

- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula (argümanları araç başına `record` + `JsonSerializer.Deserialize`, `JsonException` → VALIDATION). **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: ai tool definitions and executor`

---

### Task 10: Konuşma motoru (sahte AI ile)

**Files:**
- Create: `Application/Conversation/IAiChatClient.cs`, `SystemPromptBuilder.cs`, `ConversationService.cs`, `ConversationDtos.cs`; `tests/RestaurantAgent.IntegrationTests/FakeAiChatClient.cs`
- Modify: `ApiFactory.cs` (FakeAiChatClient kaydı)
- Test: `tests/RestaurantAgent.IntegrationTests/Conversation/ConversationServiceTests.cs`, `tests/RestaurantAgent.UnitTests/Conversation/SystemPromptBuilderTests.cs`

**Interfaces:**
- Consumes: Task 9 `IToolExecutor`, `ToolDefinitions`, `ToolCallTrace`; Task 7 `CartService.PeekSummaryAsync`, `RestaurantInfoService`.
- Produces:
  - `record AiToolCall(string Id, string Name, string ArgumentsJson)`
  - `record AiMessage(MessageRole Role, string? Content, IReadOnlyList<AiToolCall>? ToolCalls = null, string? ToolCallId = null)`
  - `record AiResponse(string? Content, IReadOnlyList<AiToolCall> ToolCalls)`
  - `interface IAiChatClient { Task<AiResponse> CompleteAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<ToolDefinition> tools, CancellationToken ct); }`
  - `static string SystemPromptBuilder.Build(Tenant tenant)` — spec §10.6 maddeleri; restoran adını içerir.
  - `record StartConversationResult(Guid ConversationId, string Greeting)`
  - `record ChatTurnResult(string Reply, IReadOnlyList<ToolCallTrace> ToolCalls, CartSummary Cart, int? OrderNumber, ConversationStatus Status)`
  - `record ConversationDto(Guid Id, Guid TenantId, string TenantName, ConversationStatus Status, IReadOnlyList<ChatMessageDto> Messages, CartSummary Cart, int? OrderNumber)`; `record ChatMessageDto(string Role, string Content, DateTimeOffset CreatedAt)` — yalnızca `user` ve içerikli `assistant` mesajları
  - `ConversationService`:
    - `Task<StartConversationResult> StartAsync(Guid tenantId, ConversationChannel channel, CancellationToken ct)` — tenant yok/pasif → `NOT_FOUND`; Conversation + boş Cart oluşturur; karşılama şablondan (kapalıysa sonuna `" Şu anda kapalıyız, ancak sorularınızı yanıtlayabilirim."`), `assistant` mesajı olarak kaydeder.
    - `Task<ChatTurnResult> SendUserMessageAsync(Guid conversationId, string text, CancellationToken ct)`:
      1. Konuşmayı `IgnoreQueryFilters` ile bul (yoksa `NOT_FOUND`), `ITenantContext.Set(conv.TenantId)`.
      2. `HandedOff` ise kullanıcı mesajını kaydet, `"Sizi bir yetkiliye aktardık."` döndür, AI çağrılmaz.
      3. Kullanıcı mesajını kaydet; geçmişi `[system prompt] + kayıtlı mesajlar` (Sequence sırasıyla) olarak kur.
      4. En fazla 8 tur: `CompleteAsync`; `ToolCalls` boşsa içeriği kaydet ve bitir; değilse assistant mesajını (`ToolCallsJson` ile) kaydet, her aracı `IToolExecutor` ile çalıştır, `tool` mesajı olarak kaydet (`ToolCallId`), trace'e ekle.
      5. 8 tur aşılırsa `"Üzgünüm, bir sorun oluştu. Lütfen tekrar dener misiniz?"` kaydet, `ILogger.LogWarning`.
      6. `Cart = PeekSummaryAsync`, `OrderNumber` varsa ekle.
      - `Sequence` = mevcut max + 1; her mesaj eklendikçe `SaveChangesAsync`. Unique ihlalinde `AppException("CONCURRENT_MESSAGE", ..., 409)` (ErrorCodes'a eklenir).
    - `Task<ConversationDto> GetAsync(Guid conversationId, CancellationToken ct)`
  - `FakeAiChatClient`: `Enqueue(AiResponse)` kuyruğu; her `CompleteAsync` çağrısının aldığı mesajları `Calls` listesinde saklar; kuyruk boşsa `new AiResponse("ok", [])`.

- [ ] **Step 1: Failing tests:**

```csharp
[Fact] Start_saves_template_greeting()                // "Merhaba, Napoli Pizza! Hoş geldiniz. Size nasıl yardımcı olabilirim?"
[Fact] Plain_reply_is_saved_and_returned()
[Fact] Tool_call_round_trip()                         // Fake: [add_to_cart çağrısı] → ["Ekledim"] ; Reply "Ekledim", Cart.Lines.Count 1, ToolCalls.Count 1
[Fact] History_sent_to_ai_starts_with_system_prompt_and_greeting()  // fake.Calls[0][0].Role == System, [1] Assistant greeting
[Fact] Stops_after_eight_rounds()                     // Fake hep araç çağırır → 8 çağrı, fallback reply
[Fact] Handed_off_conversation_does_not_call_ai()     // request_human sonrası mesaj → fake çağrılmaz, devir metni
[Fact] Tenant_comes_from_conversation_not_input()     // B konuşmasında, A'nın ürün id'siyle add_to_cart → tool sonucu NOT_FOUND
[Fact] Order_number_returned_after_confirm()
// Unit
[Fact] System_prompt_contains_restaurant_name_and_rules() // ad, "get_cart_summary", "confirm_order" geçer
```

- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula. **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: conversation engine`

---

### Task 11: Chat API ve OpenAI istemcisi

**Files:**
- Create: `API/Controllers/ChatController.cs`; `Infrastructure/AI/OpenAiChatClient.cs`, `OpenAiOptions.cs`
- Modify: `Infrastructure/DependencyInjection.cs`, `Program.cs`
- Test: `tests/RestaurantAgent.IntegrationTests/Chat/ChatApiTests.cs`, `tests/RestaurantAgent.UnitTests/AI/OpenAiMappingTests.cs`

**Interfaces:**
- Consumes: Task 10 `ConversationService`, `IAiChatClient`.
- Produces:
  - Route'lar (yalnızca Development'ta map edilir — controller'a `[DevelopmentOnly]` gibi bir filtre ya da `Program.cs`'te koşullu `ApplicationParts`; seçim builder'ın):
    - `POST /api/chat/sessions` body `{ "tenantId": guid }` → `201 { sessionId, greeting }`
    - `POST /api/chat/sessions/{id}/messages` body `{ "text": string }` → `200 { reply, cart, toolCalls, orderNumber, status }`; `text` boş/boşluk veya > 2000 karakter → 400 `VALIDATION`
    - `GET /api/chat/sessions/{id}` → `ConversationDto`
  - `OpenAiOptions { string ApiKey; string Model; }` (`OpenAI` bölümü). `ApiKey` boşsa uygulama başlar ama ilk AI çağrısında `AppException("AI_NOT_CONFIGURED", "OpenAI:ApiKey ayarlı değil", 503)` (`AI_NOT_CONFIGURED` ErrorCodes'a eklenir).
  - `OpenAiChatClient : IAiChatClient` — `OpenAI.Chat.ChatClient`; `AiMessage` → `SystemChatMessage` / `UserChatMessage` / `AssistantChatMessage` (tool call'larla) / `ToolChatMessage(toolCallId, content)`; `ToolDefinition` → `ChatTool.CreateFunctionTool(name, description, BinaryData.FromString(schema))`. Mapping'i saf statik metotlara ayır (`OpenAiMapping.ToChatMessages`, `ToChatTools`) ki birim test edilebilsin.

- [ ] **Step 1: Failing tests:**

```csharp
// ChatApiTests (FakeAiChatClient)
[Fact] Create_session_returns_greeting()
[Fact] Send_message_returns_reply_and_cart()
[Theory] [InlineData("")] [InlineData("   ")] Empty_text_returns_400(string t)
[Fact] Text_over_2000_chars_returns_400()
[Fact] Turkish_text_roundtrips()                          // "Çift peynirli, şöyle ğüşıöç" GET ile aynen döner
[Fact] Concurrent_messages_one_gets_409_history_intact()  // fake yanıtı geciktir; iki paralel POST → biri 200, biri 409; Sequence'lar ardışık
[Fact] Unknown_session_returns_404()
[Fact] Chat_endpoints_absent_in_production()              // Environment=Production factory → POST /api/chat/sessions 404
// OpenAiMappingTests
[Fact] Maps_roles_and_tool_calls()                        // 4 rol doğru tipe; assistant tool call id/name/args korunur
[Fact] Maps_tool_definitions()                            // 9 ChatTool, isimler aynı
```

- [ ] **Step 2:** Run → FAIL. **Step 3:** Uygula. **Step 4:** Run → PASS.
- [ ] **Step 5: Commit** `feat: chat api and openai client`

---

### Task 12: Test chat ekranı ve uçtan uca doğrulama

**Files:**
- Create: `src/RestaurantAgent.API/wwwroot/chat.html`, `README.md`
- Modify: `Program.cs` (Development'ta `UseStaticFiles` + `/chat` → `chat.html`)
- Test: `tests/RestaurantAgent.IntegrationTests/Chat/ChatPageTests.cs`

**Interfaces:**
- Consumes: Task 5 `GET /api/dev/tenants`, Task 11 chat route'ları.
- Produces: spec §12'deki ekran. Tek dosya, harici kütüphane yok. Davranış:
  - Açılışta restoran listesi doldurulur; seçim/“Yeni konuşma” → `POST /api/chat/sessions`, karşılama gösterilir.
  - Gönderirken buton ve kutu devre dışı (çift gönderim yok); Enter gönderir.
  - Her yanıttan sonra sağ panel: sepet satırları (`Available=false` olanlar üstü çizili), ara toplam, teslimat, toplam, `v{version}`; altında araç çağrıları (ad, açılır argüman/sonuç JSON'u, hata varsa kırmızı).
  - `orderNumber` gelince "Sipariş #N oluşturuldu" bandı; `status = HandedOff` ise bilgi bandı.
  - Hata yanıtında `ProblemDetails.title` mesaj olarak gösterilir.
  - Kullanıcı metni `textContent` ile basılır (HTML enjeksiyonu yok).

- [ ] **Step 1: Failing tests:** `Chat_page_served_in_development()` (`GET /chat` → 200, `text/html`, içinde `/api/chat/sessions` geçer); `Chat_page_absent_in_production()` → 404.
- [ ] **Step 2:** Run → FAIL. **Step 3:** Sayfayı ve README'yi yaz (README: spec §15 çalıştırma adımları + `OpenAI:Model` değiştirilebilir notu + `Ordering:IgnoreOpeningHours`). **Step 4:** Run → PASS.
- [ ] **Step 5: Tüm testler:** `dotnet test` → hepsi PASS (Docker açık olmalı).
- [ ] **Step 6: Elle uçtan uca (gerçek OpenAI):** `docker compose up -d`; `dotnet user-secrets set "OpenAI:ApiKey" "<anahtar>" --project src/RestaurantAgent.API`; `dotnet run --project src/RestaurantAgent.API`; `/chat`'te Napoli Pizza ile "Büyük karışık pizza ve bir kola istiyorum, teslimat olsun" → AI boy/adres/telefon sorar, özeti okur, "evet" sonrası sipariş numarası görünür; `/swagger`'da `GET /api/admin/orders` (`X-Tenant-Id` = Napoli) siparişi gösterir. İngilizce bir konuşmada AI'ın İngilizce cevap verdiğini kontrol et.
- [ ] **Step 7: Commit** `feat: dev chat page and readme`
