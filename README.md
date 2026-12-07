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

```powershell
docker compose up -d
dotnet user-secrets set "OpenAI:ApiKey" "<anahtar>" --project src/RestaurantAgent.API
dotnet run --project src/RestaurantAgent.API --launch-profile https
```

Development ortamında başlangıçta migration'lar ve seed verisi (Napoli Pizza, Burger Durağı) otomatik uygulanır.

- `https://localhost:<port>/chat` — test chat ekranı (restoran seç, yaz; sağda sepet ve araç çağrıları)
- `https://localhost:<port>/swagger` — yönetim API'si; `/api/admin/*` istekleri `X-Tenant-Id` başlığı ister
  (restoran id'leri `GET /api/dev/tenants` ile alınır)

Chat endpoint'leri, `/chat`, `/api/dev/*` ve seed **yalnızca Development** ortamında açıktır.

## Ayarlar (`appsettings.Development.json`)

| Anahtar | Açıklama |
|---|---|
| `ConnectionStrings:Default` | Docker'daki MSSQL (`sa` / `Your_strong_Passw0rd`, yalnızca yerel geliştirme) |
| `OpenAI:Model` | Kullanılan model; varsayılan `gpt-4.1-mini`, istediğiniz Chat Completions modeline değiştirilebilir |
| `OpenAI:Endpoint` | Boş = OpenAI. OpenAI uyumlu başka bir servis için adres, ör. GitHub Models: `https://models.github.ai/inference` (model adı `openai/gpt-4.1-mini`, anahtar olarak `models:read` izinli GitHub token'ı) |
| `OpenAI:ApiKey` | Repoya girmez; `dotnet user-secrets` ile verilir. Boşsa uygulama açılır, ilk AI çağrısı 503 `AI_NOT_CONFIGURED` döner |
| `Ordering:IgnoreOpeningHours` | `true` ise restoran her zaman açık sayılır (gece test ederken kullanışlı). Varsayılan `false` |
| `Seed:Enabled` | `false` ise başlangıçta seed çalışmaz |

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
src/RestaurantAgent.API             controller'lar, X-Tenant-Id middleware, ProblemDetails, /chat sayfası
tests/                              birim ve entegrasyon testleri
```
