# Devir Belgesi — Nerede Kaldık? (2026-12-27)

Bu belge, projeyi yeni bir bilgisayarda yeni bir Claude sohbetiyle kaldığımız yerden sürdürmek için yazıldı.
Yeni sohbete bu dosyayı verip "bu belgeyi oku, kaldığımız yerden devam edelim" demen yeterli.

---

## 1. Proje nedir?

Restoranlara gelen telefon siparişlerini yapay zekâyla karşılayan, çok kiracılı (multi-tenant) bir SaaS.
Her restoran bir "tenant"; menüsü, siparişleri ve sahibi ayrıdır.

- **Backend:** ASP.NET Core (.NET 10), EF Core, MSSQL (Docker'da)
- **AI:** OpenAI uyumlu Chat Completions + function calling. Geliştirmede ücretsiz **Google Gemini** kullanılıyor.
- **Panel:** React (`web/` klasörü)
- **Repo:** https://github.com/Canatalay37/AI_Voice — ana dal `main`
- Orijinal kapsam dokümanı: kullanıcının masaüstündeki "Document 10.pdf" (v2.0)

### Aşama sırası (karar 2026-12-04)
1. ✅ Backend + yalnızca geliştirme amaçlı yazılı test chat'i → **v0.1.x**
2. ✅ JWT giriş + roller (Admin / RestaurantOwner) → **v0.2.0**
3. ✅ React panelleri (Admin + restoran sahibi) → **v0.3.0**
4. ⏭️ **SIRADAKİ: Ses kanalı** (telefon görüşmesini sese çevirip aynı konuşma çekirdeğine bağlamak)
5. ⏭️ SIP / gerçek telefon hattı

Test chat ekranı gerçek müşteriye açılmayacak; ona yatırım yapılmıyor. Konuşma çekirdeği (ToolExecutor vb.)
kanaldan bağımsız tutuldu ki ses kanalı aynı çekirdeğe bağlanabilsin.

---

## 2. Claude ile çalışma kuralları (yeni sohbette de geçerli)

- **Kullanıcı öğreniyor:** Her değişiklikte hangi dosya, hangi satırlar, nasıl ve **neden** değiştiğini açıkla. Türkçe konuş.
- **Sürüm etiketi:** `main`'e her birleştirmede açıklamalı semver etiketi `vX.Y.Z` verilir ve push edilir.
  - Yeni özellik → ortadaki sayı (0.3.0 → 0.4.0); düzeltme → son sayı (0.3.0 → 0.3.1); ilk gerçek sürüme kadar baş sayı 0.
  - Komut: `git tag -a vX.Y.Z -m "vX.Y.Z — açıklama"` → `git push origin vX.Y.Z`
- **Birleştirme akışı (PR'sız, `gh` CLI kurulu değil):** özellik dalında çalış → `git push -u origin <dal>` →
  `git checkout main` → `git merge --ff-only <dal>` → `git push origin main` → etiket.
- **İş akışı:** Her büyük adım önce tasarım (spec, `docs/superpowers/specs/`), sonra plan (`docs/superpowers/plans/`),
  sonra testle (önce kırmızı, sonra yeşil) uygulama, en sonda bağımsız bir inceleme ve bulguların düzeltilmesi.
- **Güvenlik:**
  - API anahtarlarını / şifreleri Claude girmez; kullanıcı kendisi `dotnet user-secrets` ile ekler.
  - Anahtar ve token'lar asla repoya girmez. Anahtar kontrol edilirken yalnızca önek ve uzunluğa bakılır, yazdırılmaz.
  - Kullanıcının veritabanında test Admin hesabı oluşturulmaz (Admin yoksa ilk açılışta kullanıcınınki oluşur; test hesabı bunu engeller).
  - `git add` her zaman dosya adlarıyla, tek tek yapılır (aşağıdaki iki dosya yanlışlıkla commit'e girmesin diye).
  - Sistem kurulumlarından önce kullanıcıya sorulur.
- `.claude/launch.json` yerel kalır, commit edilmez.

---

## 3. Yeni bilgisayarda kurulum

Eski bilgisayardaki **user-secrets** (anahtarlar, şifreler) yeni bilgisayara **gelmez**; yeniden girilmeli.

1. Gerekenleri kur: **.NET 10 SDK**, **Docker Desktop**, **Git**, **Node.js LTS** (`winget install OpenJS.NodeJS.LTS`).
2. Repoyu al (klasör OneDrive ile gelmediyse):
   ```powershell
   git clone https://github.com/Canatalay37/AI_Voice.git
   cd AI_Voice
   ```
3. Veritabanını başlat: `docker compose up -d`
4. Gizli ayarları gir (değerleri sen yaz):
   ```powershell
   dotnet user-secrets set "Jwt:SigningKey" "<en az 32 karakterlik rastgele metin>" --project src/RestaurantAgent.API
   dotnet user-secrets set "Auth:AdminEmail" "<admin e-postan>" --project src/RestaurantAgent.API
   dotnet user-secrets set "Auth:AdminPassword" "<en az 8 karakterlik şifre>" --project src/RestaurantAgent.API
   dotnet user-secrets set "OpenAI:Endpoint" "https://generativelanguage.googleapis.com/v1beta/openai/" --project src/RestaurantAgent.API
   dotnet user-secrets set "OpenAI:Model" "gemini-3.5-flash-lite" --project src/RestaurantAgent.API
   dotnet user-secrets set "OpenAI:ApiKey" "<Gemini AIza... anahtarın>" --project src/RestaurantAgent.API
   ```
   Gemini anahtarı: https://aistudio.google.com → "Get API key" (ücretsiz).
5. API: `dotnet run --project src/RestaurantAgent.API --launch-profile https` → `https://localhost:7089`
   (`/swagger`, `/chat` yalnızca Development'ta)
6. Panel (ikinci terminal): `cd web` → `npm install` (ilk sefer) → `npm run dev` → http://localhost:5173
7. Testler: `dotnet test` (Docker açık olmalı; Testcontainers kendi MSSQL'ini açar) ve `cd web` → `npm test`

Deneme hesapları (yalnızca yerel seed): `owner@napoli-pizza.test`, `owner@burger-duragi.test` — şifre `Owner123!`.
Admin: user-secrets'a girdiğin e-posta/şifre. Gece denerken restoran "kapalı" derse: `Ordering:IgnoreOpeningHours=true`.

---

## 4. Ne yaptık? (sürüm sürüm)

| Etiket | Commit | İçerik |
|---|---|---|
| v0.1.0 | 3de9fb5 | Backend (menü, sepet, sipariş, multi-tenant) + AI function calling + yazılı test chat'i `/chat` |
| v0.1.1 | d13c125 | `OpenAI:Endpoint` ayarı (OpenAI uyumlu başka servisler için) |
| v0.1.2 | 46b6b93 | Gemini 3 `thought_signature` düzeltmesi (`AiToolCall.ProviderJson` ile geri gönderiliyor) |
| v0.2.0 | 40cd819 | JWT giriş, Admin / RestaurantOwner rolleri, şifre değiştirme, giriş hız sınırı |
| v0.3.0 | c0b37fb | React paneller: canlı siparişler, menü, ayarlar, admin restoran yönetimi |

Her adımın tasarımı ve planı:
- `docs/superpowers/specs/2026-12-04-backend-text-chat-design.md` + `plans/2026-12-04-backend-text-chat.md`
- `docs/superpowers/specs/2026-12-22-auth-jwt-roles-design.md` + `plans/2026-12-22-auth-jwt-roles.md`
- `docs/superpowers/specs/2026-12-24-panels-design.md` + `plans/2026-12-24-panels.md`

### AI servisi seçimi (neden Gemini?)
- OpenAI hesabında kredi yok. GitHub Models bu makinede her isteğe düz "OK" döndürdü, kullanılamadı.
- `gemini-2.5-flash` yeni kullanıcılara kapalı; `gemini-3.5-flash` ücretsizde dakikada 5 istek (çok dar).
- Sonuç: `gemini-3.5-flash-lite`, OpenAI uyumlu uç nokta üzerinden. Uçtan uca sipariş bununla doğrulandı.

---

## 5. Mimari özeti

**Katmanlar:** `src/RestaurantAgent.Domain` / `Application` / `Infrastructure` / `API`;
testler `tests/RestaurantAgent.UnitTests` ve `tests/RestaurantAgent.IntegrationTests`.

- **Multi-tenant:** EF Core global query filter, `ITenantContext` üzerinden. Restoran kimliği token'dan okunur (`X-Tenant-Id` kaldırıldı).
- **Auth:** HS256 JWT, 8 saat. Claim'ler: `sub`, `email`, `role`, `tenant_id` (`MapInboundClaims=false`).
  `CurrentUserMiddleware` pasif kullanıcı/restoranı 401 ile reddeder. Roller `[Authorize(Roles=...)]` ile.
  Başarısız girişte bilinmeyen e-postada da sahte hash ile tek şifre kontrolü yapılır (zamanlamadan hesap sızmasın).
- **Adresler:**
  - `/api/auth/login|me|change-password`
  - `/api/restaurant/{restaurant,categories,products,option-groups,options,orders}` (sahip; `orders?active=true`, `?date=&status=`)
  - `/api/admin/tenants` (Admin)
  - `/api/chat/*`, `/api/dev/*`, `/chat` (yalnızca Development)
- **Paketler:** Microsoft paketleri **10.0.16**'ya sabit (10.0.15'te güvenlik uyarıları vardı; 11.x .NET 11 istiyor).
  Infrastructure'da `Microsoft.Bcl.Cryptography` 10.0.16 ve `System.IdentityModel.Tokens.Jwt` 8.19.2 sabit.
- **Panel (`web/`):** Vite 8, React 19, TypeScript 7, Mantine 9, React Router 8, TanStack Query 5;
  testler Vitest 5 + Testing Library + MSW 3. `/api` istekleri Vite proxy ile `https://localhost:7089`'a gider.
  - Siparişler 10 sn'de bir (arka planda da) yenilenir; yeni sipariş vurgulanır, bildirim + bip sesi.
    Ses için tarayıcı izni gerektiğinden sayfaya bir kez tıklamak gerekiyor.
  - Son test sonuçları: web 62/62, .NET 54 unit + 143 entegrasyon — hepsi geçti.

---

## 6. Açık işler / dikkat edilecekler

**Commit edilmemiş iki dosya (eski bilgisayarda):** `src/RestaurantAgent.Domain/Common/Entity.cs` ve
`src/RestaurantAgent.Infrastructure/Tenancy/TenantContext.cs` — kullanıcının kendi yaptığı birer boş satır değişikliği.
Git ile yeni bilgisayara gelmez; önemsiz. Bunları commit'lere karıştırma.

**Ertelenen küçük bulgular — paneller:**
- Sipariş ayrıntı paneli açıkken durum değişirse güncellenmiyor (kapatıp açınca güncel).
- "3 dk önce" süreleri yalnızca liste yenilenince ilerliyor.
- İki siparişe çok hızlı art arda tıklanınca ilkinin düğmeleri erken aktifleşiyor.
- Durum filtrelerinde "Onaylandı" yok.
- Seçenek grubu / seçenek silerken onay sorulmuyor.
- Onay pencereleri kapanırken bir an "undefined" görünüyor.
- Yükleniyor göstergesi yok.
- Boş bırakılan saat kutusu kaydedilince genel "Geçersiz istek" hatası.
- Oturum süresi dolunca açıklama yok; Ayarlar'daki kaydedilmemiş değişiklikler kayboluyor.
- Admin'deki aktif/pasif anahtarı istek sürerken tekrar tıklanabiliyor.
- Admin paneli elle denenmedi (yalnızca otomatik testler); ses yalnızca testlerle doğrulandı.

**Ertelenen küçük bulgular — backend:**
- Proxy arkasında giriş hız sınırı herkese aynı IP'yi görebilir (deploy aşamasında ele alınacak).
- Şifre değişince eski token'lar süreleri dolana kadar geçerli kalıyor.

---

## 7. Sıradaki adım: Ses kanalı

Henüz tasarımına başlanmadı. Yeni sohbette ilk iş: ses kanalı için tasarım konuşması (hangi konuşma-yazı /
yazı-konuşma servisi, gerçek zamanlı mı, maliyet, Türkçe kalitesi), sonra spec → plan → uygulama.
Ses kanalı mevcut konuşma çekirdeğine (yazılı chat'in kullandığı ToolExecutor) bağlanmalı. SIP ondan sonra.
