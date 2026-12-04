# AI Restaurant Agent — Backend + Yazılı Chat (Adım 1) Tasarımı

**Tarih:** 2026-12-04
**Durum:** Taslak, onay bekliyor
**Üst doküman:** "AI Restaurant Voice Agent – Yazılım Gereksinimleri, Sistem Mimarisi ve Teknik Tasarım Dokümanı v2.0"

---

## 1. Amaç ve neden

Telefon ve ses (SIP, OpenAI Realtime) şimdilik ertelendi. Bu adımda hedef, ürünün **backend çekirdeğini** kurmak:
restoranlar, menü, sepet, sipariş ve AI'ın bunları kullandığı araçlar.

Müşteri tarafı bu adımda **yazılı bir chat** olarak çalışır. Bu chat gerçek müşterilere açılmayacak; yalnızca
geliştirme sırasında backend'i ve AI sipariş akışını test etmek için kullanılır. Bu yüzden ekranı basit tutulur,
asıl yatırım backend'e yapılır.

Temel tasarım ilkesi: **Konuşma çekirdeği kanaldan bağımsızdır.** Sepet, araçlar ve iş kuralları backend'de yaşar.
Yazılı chat bu çekirdeğe takılan ilk kanaldır; ileride ses kanalı (Realtime API + sideband) aynı araçları ve aynı
servisleri kullanarak takılır. Ses geldiğinde çekirdek yeniden yazılmamalıdır.

## 2. Hedefler

1. Doküman v2.0 §10'daki katmanlı ASP.NET Core çözümünün iskeleti.
2. Multi-tenant veri modeli ve tenant izolasyonu (EF Core Global Query Filter + otomatik testler).
3. Menü yönetimi: kategori, ürün, ürün seçenek grupları (Swagger üzerinden kullanılır).
4. Sunucu tarafında tutulan, konuşmaya bağlı **sepet**; tüm fiyat hesapları backend'de.
5. OpenAI function calling ile çalışan **konuşma motoru** (araç çağırma döngüsü).
6. Onaylanan siparişin veritabanına kaydedilmesi; sipariş listeleme ve durum değiştirme endpoint'leri.
7. API'nin sunduğu tek sayfalık **test chat ekranı** (`/chat`).
8. İki örnek restoranla seed verisi; `docker compose up` ile MSSQL.

## 3. Kapsam dışı (bu adımda yok)

- Ses, SIP, telefon, Realtime API, çağrı yönlendirme, personel devri (yalnızca araç taslağı var, bkz. §8).
- JWT kimlik doğrulama ve roller → **bir sonraki adım**. Bu adımda geliştirme amaçlı `X-Tenant-Id` başlığı kullanılır.
- React yönetim paneli, SignalR, Redis, Workers projesi, abonelik, ödeme.
- Çok dilli menü (ProductTranslations). AI müşterinin dilinde cevap verir ama menü tek dilde (Türkçe) tutulur.
- Gerçek adres doğrulama/geokodlama. Adres serbest metin olarak alınır.

## 4. Başarısızlık sayılacak durumlar (anti-goals)

Aşağıdakiler olursa sistem "çalışıyor" olsa bile hedef tutmamış demektir:

- AI'ın fiyat, toplam, indirim veya stok bilgisini kendisinin üretmesi ya da backend'e göndermesi.
- TenantId'nin AI'ın araç argümanlarından veya müşteri mesajından alınması.
- Bir restoranın verisinin başka bir restoranın konuşmasında veya API çağrısında görünmesi.
- Müşteri onayı ve güncel sepet özeti olmadan sipariş oluşması; aynı konuşmadan iki sipariş oluşması.
- Chat kanalına özgü mantığın Application katmanına sızması (ses kanalı eklenirken çekirdeğin değişmek zorunda kalması).

## 5. Kısıtlar ve teknoloji

| Konu | Karar | Kaynak |
|---|---|---|
| Runtime | .NET 10, ASP.NET Core Web API (controller tabanlı) | Doküman v2.0 + makinede kurulu SDK |
| Veritabanı | MSSQL 2022, Docker (docker-compose) | Doküman v2.0 |
| ORM | EF Core (SQL Server provider), code-first migration | Doküman v2.0 |
| AI | OpenAI Chat Completions + function calling, resmi `OpenAI` .NET NuGet paketi | Bu tasarım |
| Model adı | `appsettings`'ten okunur (`OpenAI:Model`), koda gömülmez | Bu tasarım |
| API anahtarı | `dotnet user-secrets` (`OpenAI:ApiKey`); repoya asla girmez | Bu tasarım |
| Para | `decimal(10,2)`, para birimi TRY (tenant alanı olarak tutulur) | Bu tasarım |
| Test chat ekranı | `wwwroot/chat.html`, düz HTML + JS, Node/React yok | Kullanıcı seçti |
| Testler | xUnit; entegrasyon testleri gerçek MSSQL'e karşı (Testcontainers) | Bu tasarım |
| Platform | Windows geliştirme makinesi, Docker Desktop | Ortam |

## 6. Değerlendirilen yaklaşımlar

**Test chat ekranı için üç seçenek konuşuldu:**

1. **API'nin sunduğu tek HTML sayfası** — Seçildi. Ek kurulum yok; sohbetin yanında sepet ve AI'ın araç çağrıları
   görülebiliyor, bu da hata ayıklamayı kolaylaştırıyor. Bedeli: ileride atılacak küçük bir HTML/JS dosyası.
2. **C# konsol uygulaması** — Elendi. Sepet ve araç çağrılarını izlemek zor, iki süreç çalıştırmak gerekiyor.
3. **Yalnızca Swagger / `.http` dosyası** — Elendi. Çok turlu bir sohbeti elle JSON yazarak yürütmek zahmetli.

**Mimari:** Doküman v2.0'da zaten karar verilmiş olan katmanlı yapı (API / Domain / Application / Infrastructure /
Tests) kullanılır. Ayrıca tartışılmadı.

## 7. Çözüm yapısı

```
RestaurantAgent.sln
src/
  RestaurantAgent.Domain/          Entity'ler, enum'lar, domain kuralları (sepet toplamı, sipariş oluşturma)
  RestaurantAgent.Application/     Servisler, DTO'lar, arayüzler, konuşma motoru, araç tanımları
  RestaurantAgent.Infrastructure/  EF Core DbContext, konfigürasyonlar, migration'lar, seed, OpenAI istemcisi
  RestaurantAgent.API/             Controller'lar, middleware, DI, wwwroot/chat.html
tests/
  RestaurantAgent.UnitTests/
  RestaurantAgent.IntegrationTests/
docker-compose.yml                 MSSQL
```

Bağımlılık yönü: API → Application → Domain; Infrastructure → Application + Domain. Domain hiçbir şeye bağımlı değil.

Workers projesi bu adımda oluşturulmaz (doküman §10'da var; arka plan işi olmadığı için ertelendi).

**Benim kararım:** MediatR/CQRS kütüphanesi kullanılmaz; Application katmanında düz servis sınıfları
(`MenuService`, `CartService`, `OrderService`, `ConversationService`) ve arayüzler. Öğrenme ve hata ayıklama açısından
daha sade. Doğrulama için FluentValidation.

## 8. Veri modeli

Tüm tenant'a ait tablolar `ITenantEntity { Guid TenantId }` uygular ve Global Query Filter'a girer.
Kimlikler `Guid`. Zaman damgaları UTC (`CreatedAt`, `UpdatedAt`).

**Tenants** — Id, Name, Slug, Phone, Address, Currency ("TRY"), TimeZone ("Europe/Istanbul"),
IsActive, AcceptsDelivery, AcceptsPickup, DeliveryFee, MinOrderAmount, CreatedAt, UpdatedAt

**OpeningHours** — Id, TenantId, DayOfWeek, OpensAt (time), ClosesAt (time).
Gece yarısını geçen saatler (ör. 18:00–02:00) desteklenir: `ClosesAt < OpensAt` ise ertesi güne taşar.
Bir gün için kayıt yoksa o gün kapalı. *Benim kararım:* aynı gün için birden fazla aralık olabilir
(ör. öğle 11:00–15:00, akşam 18:00–23:00); `(TenantId, DayOfWeek)` unique değildir. "Şu an açık mı" kontrolü,
önceki günden taşan aralık dahil tüm aralıklara bakar.

**Categories** — Id, TenantId, Name, SortOrder, IsActive

**Products** — Id, TenantId, CategoryId, Name, Description, BasePrice, IsAvailable, IsActive, SortOrder, CreatedAt, UpdatedAt
- `IsAvailable = false`: geçici olarak satışa kapalı (AI "şu an yok" der). `IsActive = false`: menüden kaldırılmış.

**OptionGroups** — Id, TenantId, ProductId, Name (ör. "Boy", "Ekstralar"), IsRequired, MinSelect, MaxSelect, SortOrder, IsActive
**Options** — Id, TenantId, OptionGroupId, Name (ör. "Büyük"), PriceDelta, IsAvailable, IsActive, SortOrder
- Silme soft delete'tir (`IsActive = false`); `CartItemOptions` / `OrderItemOptions` FK'leri hiçbir zaman kırılmaz.
  `get_menu` ve sepet doğrulaması yalnızca `IsActive = true` kayıtları kabul eder.
- Kural: seçimler grup başına `MinSelect..MaxSelect` aralığında olmalı; `IsRequired` grup boş bırakılamaz.

**Customers** — Id, TenantId, Phone (E.164, zorunlu), Name, LastAddress, CreatedAt, UpdatedAt.
Benzersizlik: `(TenantId, Phone)`. *Benim kararım:* telefon numarası hem teslimat hem gel-al siparişinde zorunludur
(restoranın müşteriye ulaşabilmesi için; ses kanalında zaten arayan numaradan gelecek). Customer kaydı `confirm_order`
sırasında telefona göre bulunur ya da oluşturulur (upsert); her siparişte `Name` ve (teslimatsa) `LastAddress` güncellenir.
Bu adımda AI müşterinin önceki adresini önermez; bu ses kanalıyla birlikte gelecek.

**Conversations** — Id, TenantId, Channel (`Text` | `Voice`), Status (`Active` | `Completed` | `Abandoned` | `HandedOff`),
CustomerId (nullable), LanguageCode (nullable, AI tespit eder), StartedAt, EndedAt

**ConversationMessages** — Id, ConversationId, Sequence, Role (`system` | `user` | `assistant` | `tool`),
Content (nvarchar(max)), ToolCallsJson (nullable), ToolCallId (nullable), CreatedAt.
Konuşma geçmişi veritabanında tutulur; API durumsuz (stateless) kalır, her istekte geçmiş DB'den yüklenir.

**Carts** — Id, TenantId, ConversationId (unique), Version (int), OrderType (`Delivery` | `Pickup`, nullable),
CustomerName, CustomerPhone, DeliveryAddress, CustomerNote,
LastSummaryVersion (nullable), LastSummaryHash (nullable)

`get_cart_summary` her çağrıldığında özetin (kalemler, seçenekler, birim fiyatlar, ara toplam, teslimat ücreti, toplam)
kanonik bir JSON'unun SHA-256 özetini `LastSummaryHash`'e, sepet versiyonunu `LastSummaryVersion`'a yazar.

**CartItems** — Id, CartId, ProductId, Quantity, Note
**CartItemOptions** — Id, CartItemId, OptionId

Sepetteki her değişiklik `Version`'ı 1 artırır. Fiyatlar sepette saklanmaz; her özet isteğinde güncel menüden hesaplanır.

**Orders** — Id, TenantId, ConversationId (unique → konuşma başına tek sipariş, idempotency), CustomerId (zorunlu),
OrderNumber (int, tenant bazında artan; `(TenantId, OrderNumber)` unique), OrderType, Status,
Subtotal, DeliveryFee, Total, CustomerName, CustomerPhone, DeliveryAddress, CustomerNote, CreatedAt, UpdatedAt

**OrderItems** — Id, OrderId, ProductId, ProductName, UnitPrice, Quantity, LineTotal, Note
**OrderItemOptions** — Id, OrderItemId, OptionId, OptionGroupName, OptionName, PriceDelta

Siparişte ürün/seçenek adı ve fiyatı **o anki haliyle kopyalanır** (menü sonradan değişse de sipariş değişmez).

**OrderStatus:** `Pending` → `Confirmed` → `Preparing` → `Ready` → `OutForDelivery` → `Completed`.
AI'ın oluşturduğu sipariş `Pending` başlar. *Benim kararım* (geçiş kuralları):
- Durum yalnızca **ileri** gider; ara adımlar atlanabilir (ör. `Pending` → `Preparing`). Geri dönüş yok.
- `OutForDelivery` yalnızca teslimat siparişlerinde geçerlidir; gel-al siparişi `Ready` → `Completed` gider.
- `Cancelled`, `Completed` hariç her durumdan yapılabilir. `Completed` ve `Cancelled` son durumlardır, değiştirilemez.
- Geçersiz geçiş 409 + `ProblemDetails` döner.

**OrderNumber üretimi:** Tenant başına sayaç. Eşzamanlı iki sipariş aynı numarayı almamalı; tenant satırı üzerinde
kilitli bir artırma (ör. `Tenants.LastOrderNumber` + `UPDLOCK` içeren transaction) veya unique index + yeniden deneme.
Yöntem builder'a bırakılmıştır, ama unique index zorunludur.

## 9. Tenant izolasyonu

- `ITenantContext` (scoped): o isteğin `TenantId`'sini taşır. `DbContext` Global Query Filter'ı buradan okur.
- **Yönetim endpoint'leri** (`/api/admin/...`): TenantId `X-Tenant-Id` başlığından okunur. Bu yalnızca bu adım için geçici;
  JWT gelince claim'den okunacak. Başlık yoksa 400.
- **Chat endpoint'leri:** TenantId yalnızca oturum oluşturulurken bir kez alınır; sonrasında her istekte
  `Conversation` kaydından okunur. AI araçları TenantId parametresi **almaz**.
- Yazma sırasında `SaveChanges` tenant'a ait yeni entity'lere TenantId'yi otomatik atar; farklı TenantId'li bir entity'yi
  kaydetmeye çalışmak hata fırlatır.
- `IgnoreQueryFilters()` yalnızca seed ve dev endpoint'lerinde (`/api/dev/tenants`) kullanılabilir.
- Dapper bu adımda kullanılmaz (Global Query Filter'ı atlayacağı için).
- **Zorunlu entegrasyon testleri:** A restoranının ürünü/siparişi/konuşması B'nin bağlamında hiçbir endpoint'ten ve hiçbir
  AI aracından okunamaz veya değiştirilemez; B'nin ürün ID'si A'nın sepetine eklenemez.

## 10. Konuşma motoru ve AI araçları

### 10.1 Katmanlar

```
ChatController (API, kanal: Text)
      │
ConversationService (Application)   ← ses kanalı ileride buraya değil, ToolExecutor'a bağlanacak
      │  geçmişi yükler, AI'ı çağırır, araç döngüsünü yürütür, mesajları kaydeder
      ├── IAiChatClient (Application arayüzü) ── OpenAiChatClient (Infrastructure)
      └── ToolExecutor (Application)   ← kanaldan bağımsız; araç adı + JSON argüman → JSON sonuç
              └── MenuService, CartService, OrderService, RestaurantInfoService
```

- `ToolDefinitions`: araçların adı, açıklaması ve JSON şeması tek bir yerde tanımlanır. Chat ve ileride Realtime
  aynı tanımları kullanır.
- `ToolExecutor.ExecuteAsync(conversationId, toolName, argumentsJson)` → sonuç JSON. Bilinmeyen araç, şema hatası veya
  iş kuralı ihlali exception değil, AI'ın okuyabileceği bir hata nesnesi döner (`{ "error": "...", "code": "..." }`).
- Araç döngüsü: AI yanıtında araç çağrısı varsa çalıştır, sonuçları ekle, tekrar AI'ı çağır. Kullanıcı mesajı başına
  en fazla **8** tur; aşılırsa kullanıcıya genel bir hata mesajı döner ve olay loglanır.
- `IAiChatClient` testlerde sahte (fake) bir uygulamayla değiştirilebilir; böylece motor OpenAI olmadan test edilir.

### 10.2 Araçlar

| Araç | Argümanlar | Ne yapar |
|---|---|---|
| `get_restaurant_info` | — | Ad, adres, şu an açık mı, bugünkü saatler, teslimat/gel-al, teslimat ücreti, minimum tutar |
| `get_menu` | `category?` | Aktif kategoriler → ürünler (ad, açıklama, taban fiyat, müsaitlik) → seçenek grupları ve seçenekler |
| `add_to_cart` | `productId`, `quantity`, `optionIds[]`, `note?` | Ürünü ve seçenekleri doğrular, sepete ekler, güncel sepet özetini döner |
| `update_cart_item` | `cartItemId`, `quantity?`, `optionIds[]?`, `note?` | Kalemi günceller (`quantity = 0` → siler) |
| `remove_from_cart` | `cartItemId` | Kalemi siler |
| `set_order_details` | `orderType`, `customerName?`, `customerPhone?`, `deliveryAddress?`, `note?` | Teslimat/gel-al ve müşteri bilgilerini yazar |
| `get_cart_summary` | — | Kalemler, birim ve satır fiyatları, ara toplam, teslimat ücreti, toplam, eksik bilgiler listesi ve `summaryVersion` |
| `confirm_order` | `summaryVersion` | Siparişi oluşturur (bkz. 10.3) ve sipariş numarasını döner |
| `request_human` | `reason` | Konuşmayı `HandedOff` yapar ve loglar. Yazılı kanalda gerçek aktarım yok; ses kanalı için yer tutucu |

AI hiçbir araçta fiyat, toplam veya TenantId göndermez. Sepet ve sipariş araçlarının hepsi o konuşmanın sepetine bağlıdır.

### 10.3 Sipariş onay kuralları (`confirm_order`)

Sipariş yalnızca şunların hepsi doğruysa oluşur, aksi halde neden açıklanan bir hata döner:

1. Gönderilen `summaryVersion` sepetin güncel `Version`'ına ve `LastSummaryVersion`'a eşit
   (AI eski bir özeti onaylatmış olamaz; bu versiyon için özet gerçekten alınmış).
2. Özet o anki menü fiyatlarıyla yeniden hesaplanır ve hash'i `LastSummaryHash`'e eşit. Arada yönetici fiyat, seçenek
   farkı veya teslimat ücreti değiştirdiyse hash tutmaz → `SUMMARY_CHANGED` hatası döner, AI yeni özeti müşteriye okumalıdır.
3. Sepet boş değil; her kalem aktif ve müsait; seçenek kuralları sağlanıyor.
4. `orderType` seçilmiş ve restoran bu türü kabul ediyor; müşteri adı ve telefon dolu; teslimatsa adres dolu.
5. Ara toplam ≥ `MinOrderAmount` (teslimatta).
6. Restoran şu an açık (tenant saat dilimine göre).
7. Bu konuşma için henüz sipariş yok. Varsa yeni sipariş oluşturulmaz, mevcut sipariş numarası döner (idempotent).

Müşterinin "evet" dediğini backend doğrulayamaz; bu prompt'un görevidir. Backend'in garanti ettiği şey, onaylanan
şeyin müşteriye okunan özetle birebir aynı olmasıdır.

### 10.4 Konuşma durumları (*benim kararım*)

- **Active:** normal akış.
- **Completed:** `confirm_order` başarılı olunca. Müşteri yazmaya devam edebilir, AI cevap verir (ör. "siparişim ne
  zaman gelir?"), ama sepet değiştiren araçlar ve `confirm_order` `CONVERSATION_COMPLETED` hatası döner. Yeni sipariş için
  yeni konuşma açılır.
- **HandedOff:** `request_human` sonrası. Yazılı kanalda AI'a artık istek gönderilmez; mesaj endpoint'i sabit bir
  "Sizi bir yetkiliye aktardık" yanıtı döner. Durum geri alınamaz.
- **Abandoned:** bu adımda hiçbir şey bu durumu atamaz (Workers projesi yok). Enum değeri ileride kullanılmak üzere durur.

### 10.5 Karşılama mesajı

Oturum oluşturulurken karşılama **şablondan** üretilir, AI çağrılmaz:
"Merhaba, {RestoranAdı}! Hoş geldiniz. Size nasıl yardımcı olabilirim?" (Türkçe ek uyumu sorunu olmasın diye restoran adına ek getirilmez) (restoran kapalıysa bunu da söyler).
Bu metin `assistant` rolüyle geçmişe kaydedilir ve modele giden geçmişin bir parçasıdır.

### 10.6 Sistem prompt'u

Her konuşmada tenant bilgisiyle üretilir. İçeriği:
- Restoranın adı ve rolü (restoranın sipariş asistanı).
- Müşteri hangi dilde yazıyorsa o dilde cevap ver.
- Fiyat, indirim, stok, teslimat süresi uydurma; menü ve fiyat için yalnızca araçları kullan.
- Siparişi onaylatmadan önce `get_cart_summary` çağır, özeti müşteriye oku, açık "evet" almadan `confirm_order` çağırma.
- Menü dışı ürün istenirse olmadığını söyle, alternatif öner.
- Kısa ve doğal cevaplar ver (ileride sese uyum için).

Prompt metni bir dosya/sabit olarak Application katmanında durur, koda dağılmaz.

## 11. API

**Yönetim** (`X-Tenant-Id` başlığı gerekli, Swagger'dan kullanılır)
```
GET/PUT    /api/admin/restaurant                       mevcut tenant bilgisi + çalışma saatleri
GET/POST   /api/admin/categories      PUT/DELETE /api/admin/categories/{id}
GET/POST   /api/admin/products        GET/PUT/DELETE /api/admin/products/{id}
POST       /api/admin/products/{id}/option-groups      PUT/DELETE /api/admin/option-groups/{id}
POST       /api/admin/option-groups/{id}/options       PUT/DELETE /api/admin/options/{id}
GET        /api/admin/orders?status=&date=             GET /api/admin/orders/{id}
PUT        /api/admin/orders/{id}/status
```
Silme işlemleri soft delete'tir (`IsActive = false`); geçmiş siparişler bozulmaz.

**Chat**
```
POST /api/chat/sessions                  { tenantId }            → { sessionId, greeting }
POST /api/chat/sessions/{id}/messages    { text }                → { reply, cart, toolCalls[], orderNumber? }
GET  /api/chat/sessions/{id}                                     → geçmiş + sepet
```
`toolCalls[]` her araç çağrısının adını, argümanlarını ve sonucunu içerir.

*Benim kararım:* chat endpoint'lerinin tamamı **yalnızca Development ortamında** kayıtlıdır. Kimlik doğrulaması olmadan
istekten `tenantId` aldığı için production'da açık olmamalıdır. Gerçek bir müşteri kanalı (ses veya kimlik doğrulamalı
bir yazı kanalı) sonraki adımlarda ayrıca tasarlanacak.

**Geliştirme**
```
GET /api/dev/tenants        → seed edilmiş restoranların listesi (yalnızca Development ortamında açık)
```

Hata yanıtları `ProblemDetails` formatında.

## 12. Test chat ekranı (`/chat`)

```
┌───────────────────────────────────────────────────────────────────────┐
│ Restoran: [Napoli Pizza ▾]   [Yeni konuşma]                          │
├───────────────────────────────────────────┬───────────────────────────┤
│  AI: Merhaba, Napoli Pizza'ya hoş geldin… │ SEPET  (v3)               │
│  Sen: büyük karışık pizza ve kola         │ 1× Karışık Pizza (Büyük)  │
│  AI: Büyük karışık pizza 320 TL, kola…    │              320,00 TL    │
│                                           │ 1× Kola        40,00 TL   │
│                                           │ Toplam        360,00 TL   │
│                                           ├───────────────────────────┤
│                                           │ ARAÇ ÇAĞRILARI            │
│                                           │ ▸ get_menu                │
│                                           │ ▸ add_to_cart {…} → ok    │
│ [ mesaj yaz…                    ] [Gönder]│                           │
└───────────────────────────────────────────┴───────────────────────────┘
```

Tek dosya `wwwroot/chat.html`, harici kütüphane yok. Sipariş oluşunca sipariş numarası ekranda gösterilir.
Yalnızca Development ortamında sunulur.

## 13. Seed verisi

Development ortamında, veritabanı boşsa otomatik yüklenir:
- **Napoli Pizza** — teslimat + gel-al, teslimat ücreti, minimum tutar; Pizzalar (Boy grubu zorunlu, Ekstralar
  çoklu seçim), İçecekler, Tatlılar; bir ürün `IsAvailable = false`.
- **Burger Durağı** — yalnızca gel-al; Burgerler (Pişirme derecesi zorunlu, Ekstra peynir vb.), Yan ürünler, İçecekler;
  gece yarısını geçen çalışma saatleri.

İki menüde de aynı isimli bir ürün (ör. "Kola") farklı fiyatla bulunur; izolasyon testleri bunu kullanır.

Geliştirme sırasında "restoran kapalı" kuralı testi zorlaştırmasın diye `Development` ortamında
`Ordering:IgnoreOpeningHours` ayarı vardır (varsayılan `false`).

## 14. Testler

- **Birim:** sepet toplam hesabı, seçenek grubu kuralları, gece yarısını geçen saatler, `confirm_order` kurallarının
  her biri, idempotency, sahte `IAiChatClient` ile araç döngüsü (tur sınırı dahil).
- **Entegrasyon (gerçek MSSQL, Testcontainers):** tenant izolasyonu (§9), sipariş oluşturma uçtan uca (sahte AI ile),
  eşzamanlı siparişlerde OrderNumber çakışmaması.
- Gerçek OpenAI'a giden test otomatik test setinde yok; elle `/chat` ekranından denenir.

## 15. Çalıştırma

1. `docker compose up -d` (MSSQL)
2. `dotnet user-secrets set "OpenAI:ApiKey" "<anahtar>"` (API projesinde)
3. `dotnet run --project src/RestaurantAgent.API` → migration'lar ve seed otomatik uygulanır (yalnızca Development)
4. Tarayıcıda `/chat` ve `/swagger`

## 16. Builder'a bırakılanlar

- Klasör/sınıf isimlendirmesinin ayrıntısı, DI uzantı metotları, mapping yöntemi (elle mapping önerilir).
- OrderNumber üretim tekniği (unique index şartıyla).
- Loglama kurulumu (varsayılan `ILogger` yeterli; Serilog opsiyonel).
- Chat ekranının görsel ayrıntıları.

## 17. Sonraki adım (bu dokümanın kapsamı dışında, bilgi için)

JWT + roller (Platform Admin / Owner / Staff) → `X-Tenant-Id` başlığının kaldırılması → React panel → ses kanalı
(Realtime API, aynı `ToolExecutor`'a bağlanır) → SIP.
