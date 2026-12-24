# Restaurant Agent — Backend + Yazılı Test Chat

Restoran telefon siparişlerini AI ile karşılayacak çok kiracılı (multi-tenant) SaaS'ın ilk adımı:
ASP.NET Core backend (menü, sepet, sipariş) ve üzerinde OpenAI function calling ile çalışan,
**yalnızca geliştirme amaçlı** yazılı sipariş chat'i. Ses/SIP sonraki adımlarda gelecek.

- Tasarım: [`docs/superpowers/specs/2026-12-04-backend-text-chat-design.md`](docs/superpowers/specs/2026-12-04-backend-text-chat-design.md)
- Plan: [`docs/superpowers/plans/2026-12-04-backend-text-chat.md`](docs/superpowers/plans/2026-12-04-backend-text-chat.md)

## Gereksinimler

- .NET 10 SDK
- Docker Desktop (MSSQL 2022 ve entegrasyon testleri için)
- Bir OpenAI API anahtarı (yalnızca `/chat` ile elle deneme için; otomatik testler sahte AI kullanır)

## Çalıştırma

İlk kurulumda (bir kez) gizli ayarları verin; bunlar repoya girmez, yalnızca bu bilgisayarda saklanır:

```powershell
docker compose up -d
dotnet user-secrets set "Jwt:SigningKey" "<en az 32 karakterlik rastgele metin>" --project src/RestaurantAgent.API
dotnet user-secrets set "Auth:AdminEmail" "<admin e-postanız>" --project src/RestaurantAgent.API
dotnet user-secrets set "Auth:AdminPassword" "<en az 8 karakterlik şifre>" --project src/RestaurantAgent.API
dotnet user-secrets set "OpenAI:ApiKey" "<anahtar>" --project src/RestaurantAgent.API
dotnet run --project src/RestaurantAgent.API --launch-profile https
```

`Jwt:SigningKey` yoksa uygulama açılmaz (hata mesajı bunu söyler). İlk açılışta hiç Admin yoksa `Auth:AdminEmail`
ve `Auth:AdminPassword` ile Admin hesabı oluşturulur. Development ortamında migration'lar ve seed verisi
(Napoli Pizza, Burger Durağı) otomatik uygulanır.

- `https://localhost:<port>/chat` — test chat ekranı (restoran seç, yaz; sağda sepet ve araç çağrıları)
- `https://localhost:<port>/swagger` — API. Önce `POST /api/auth/login` ile giriş yapın, dönen `token`'ı sağ üstteki
  **Authorize** düğmesine yapıştırın.

Chat endpoint'leri, `/chat`, `/api/dev/*` ve seed **yalnızca Development** ortamında açıktır.

### Giriş ve roller

| Rol | Ne yapar | Adresler |
|---|---|---|
| **Admin** | Restoranları listeler, yeni restoran + sahip hesabı oluşturur, restoranı aktif/pasif yapar | `/api/admin/tenants` |
| **RestaurantOwner** | Yalnızca kendi restoranının bilgisini, menüsünü ve siparişlerini yönetir (restoran token'dan okunur) | `/api/restaurant/...` |
| Herkes | Giriş, kendi bilgisi, şifre değiştirme | `/api/auth/login`, `/api/auth/me`, `/api/auth/change-password` |

Development seed'inin deneme hesapları (yalnızca yerel): `owner@napoli-pizza.test` ve `owner@burger-duragi.test`,
şifre `Seed:OwnerPassword` (varsayılan `Owner123!`). Token 8 saat geçerlidir. Restoran veya kullanıcı pasif yapılınca
eldeki token hemen geçersiz olur. Giriş denemeleri IP başına dakikada `Auth:LoginPermitPerMinute` (varsayılan 10) ile sınırlıdır.

## Ayarlar (`appsettings.Development.json`)

| Anahtar | Açıklama |
|---|---|
| `ConnectionStrings:Default` | Docker'daki MSSQL (`sa` / `Your_strong_Passw0rd`, yalnızca yerel geliştirme) |
| `OpenAI:Model` | Kullanılan model; varsayılan `gpt-4.1-mini`, istediğiniz Chat Completions modeline değiştirilebilir |
| `OpenAI:Endpoint` | Boş = OpenAI. OpenAI uyumlu başka bir servis için adres, ör. GitHub Models: `https://models.github.ai/inference` (model adı `openai/gpt-4.1-mini`, anahtar olarak `models:read` izinli GitHub token'ı) |
| `OpenAI:ApiKey` | Repoya girmez; `dotnet user-secrets` ile verilir. Boşsa uygulama açılır, ilk AI çağrısı 503 `AI_NOT_CONFIGURED` döner |
| `Ordering:IgnoreOpeningHours` | `true` ise restoran her zaman açık sayılır (gece test ederken kullanışlı). Varsayılan `false` |
| `Seed:Enabled` | `false` ise başlangıçta seed çalışmaz |
| `Seed:OwnerPassword` | Deneme restoran sahibi hesaplarının şifresi (yalnızca Development) |
| `Jwt:SigningKey` | Token imza anahtarı, en az 32 bayt. Repoya girmez; `dotnet user-secrets` ile verilir |
| `Jwt:Issuer`, `Jwt:Audience` | Token'ın kimden/kime olduğu (varsayılan `restaurant-agent`) |
| `Auth:AdminEmail`, `Auth:AdminPassword` | İlk Admin hesabı (yalnızca hiç Admin yokken kullanılır). Repoya girmez |
| `Auth:LoginPermitPerMinute` | IP başına dakikadaki giriş denemesi sınırı (varsayılan 10) |

## Panel (React)

Admin ve restoran sahipleri için web paneli `web/` klasöründedir (Vite + React + TypeScript, Mantine).

İlk kurulumda (bir kez) Node.js LTS gerekir:

```powershell
winget install OpenJS.NodeJS.LTS
cd web
npm install
```

Çalıştırma: önce API'yi yukarıdaki gibi `--launch-profile https` ile başlatın (`https://localhost:7089`), sonra ikinci
bir terminalde:

```powershell
cd web
npm run dev
```

Panel `http://localhost:5173` adresinde açılır; `/api` istekleri otomatik olarak API'ye yönlendirilir.

- **Restoran sahibi** (deneme: `owner@napoli-pizza.test` / `Owner123!`): Siparişler (10 saniyede bir yenilenir; yeni
  sipariş vurgulanır, "Sesli uyarı" açıksa bip sesi çalar), Menü (kategori, ürün, seçenek; "Satışta" anahtarı),
  Ayarlar (restoran bilgileri, çalışma saatleri, şifre).
- **Admin** (`Auth:AdminEmail` / `Auth:AdminPassword`): Restoranlar (liste, yeni restoran + sahip hesabı, aktif/pasif).

Panel testleri: `cd web` → `npm test`. Üretim derlemesi: `npm run build` (çıktı `web/dist`).

## Testler

```powershell
dotnet test
```

Entegrasyon testleri Testcontainers ile kendi MSSQL konteynerini açar; Docker çalışıyor olmalı.

## Proje yapısı

```
src/RestaurantAgent.Domain          entity'ler, enum'lar, saf kurallar (çalışma saatleri, sipariş durumları)
src/RestaurantAgent.Application     servisler: menü, sepet, sipariş, AI araçları (ToolExecutor), konuşma motoru
src/RestaurantAgent.Infrastructure  EF Core + SQL Server, tenant filtresi, OpenAI istemcisi, seed
web/                                React paneli (Admin + restoran sahibi)
src/RestaurantAgent.API             controller'lar, JWT doğrulama, CurrentUser middleware, ProblemDetails, /chat sayfası
tests/                              birim ve entegrasyon testleri
```
