# Admin ve Restoran Sahibi Panelleri (React) — Tasarım

Tarih: 2026-12-24 · Önceki adım: `2026-12-22-auth-jwt-roles-design.md` · Hedef sürüm: `v0.3.0`

## Amaç ve neden

AI'ın aldığı siparişleri restoran görüp hazırlayabilmeli ve menüsünü Swagger'a girmeden kendisi yönetebilmeli.
Platformu yöneten kişi (Admin) restoranları bir ekrandan ekleyip açıp kapatabilmeli. Backend bunların neredeyse
tamamını sunuyor (`/api/restaurant/*`, `/api/admin/tenants`, `/api/auth/*`); bu adım onun üzerine bir web arayüzü kurar.

## Hedefler (kullanıcı onayladı, 2026-12-24)

- Tek bir React uygulaması; giriş ekranından sonra rolüne göre **Admin** veya **Restoran** bölümü açılır.
- Türkçe arayüz; bilgisayar ve tablette rahat kullanılır.
- **Restoran sahibi:**
  - **Siparişler (açılış sayfası):** liste kendini birkaç saniyede bir yeniler; yeni sipariş vurgulanır ve sesli
    uyarı çalar; her siparişte yalnızca geçerli sonraki durumlar buton olarak görünür (ör. "Hazırlanıyor", "Yolda",
    "İptal"). Siparişe tıklayınca ayrıntı (kalemler, seçenekler, müşteri, adres, not, tutarlar).
  - **Menü:** kategoriler → ürünler → seçenek grupları → seçenekler; ekle, düzenle, sil; tek tıkla "şu an yok".
  - **Restoran bilgileri ve çalışma saatleri** (birden fazla aralık, gece yarısını geçen saatler).
  - **Şifre değiştirme.**
- **Admin:** restoran listesi (ad, slug, sahip e-postası, durum), "Yeni restoran" formu (restoran bilgileri + sahip
  e-postası + geçici şifre), aktif/pasif düğmesi.
- Oturum 8 saat sonra biter; panel giriş ekranına döner.

## Kapsam dışı

- Ses kanalı, SIP (sonraki adımlar).
- Panelin internete yayınlanması / production barındırma (yayına alma adımında); bu adımda yerel geliştirme.
- Admin'in restoran bilgilerini veya menüsünü düzenlemesi, kullanıcı yönetimi, raporlar/istatistik.
- Ürün görselleri, çoklu dil arayüzü, mobil uygulama.

## Başarısızlık sayılacak durumlar

- Yeni bir siparişin, panel açıkken fark edilmeden kalması.
- Panelin, backend'in izin vermediği bir durum geçişini göstermesi (ör. gel-al siparişinde "Yolda").
- Hatalı girişte/başarısız işlemde kullanıcıya hiçbir şey söylenmemesi; backend'in Türkçe hata mesajı gösterilmeli.
- Restoran sahibinin başka bir restoranın verisini görmesi (backend zaten engelliyor; panel tenant id göndermez).
- Şifre değiştirmede yanlış mevcut şifrenin kullanıcıyı oturumdan atması (backend 400 döner; panel 401'i yalnızca
  "oturum bitti" olarak yorumlar).

## Yaklaşımlar (nasıl yapılacağı)

| Yaklaşım | Artı | Eksi |
|---|---|---|
| **A. Ayrı React projesi (`web/`, Vite + TypeScript); geliştirmede Vite sunucusu `/api` isteklerini backend'e yönlendirir** (seçilen, benim kararım) | Endüstri standardı, hızlı geliştirme, tip güvenliği, test edilebilir; CORS gerekmez | Node.js kurulumu gerekir; iki ayrı çalışan süreç (API + panel) |
| B. React'i derleme adımı olmadan `wwwroot` içine koymak | Kurulum yok | Büyüdükçe yönetilemez, test zor, gerçek projeye uygun değil |
| C. Next.js | Güçlü | Sunucu tarafı render gereksiz; ikinci bir backend gibi davranır, öğrenme yükü yüksek |

Kullanıcı React'i seçti; nasıl yapılacağını bana bıraktı.

## Teknik kararlar (benim kararlarım, düzeltilebilir)

- **Vite + React + TypeScript**, `web/` klasöründe. Geliştirmede `npm run dev`; Vite `/api` isteklerini
  `https://localhost:7089`'a yönlendirir (proxy), böylece CORS ayarı gerekmez.
- **Mantine** bileşen kütüphanesi (form, tablo, modal, bildirim) — az CSS ile düzgün görünüm, Türkçe metinler bizden.
- **React Router** (sayfalar), **TanStack Query** (API çağrıları, önbellek, periyodik yenileme).
- **Canlı siparişler: 10 saniyede bir yeniden sorgulama (polling).** Anlık bağlantı (SignalR) daha karmaşık;
  restoran için 10 saniye yeterli. Daha önce görülmemiş bir sipariş id'si gelince vurgu + ses.
- **Ses:** tarayıcılar kullanıcı etkileşimi olmadan ses çalmaz; siparişler sayfasında "Sesli uyarı: Açık/Kapalı"
  düğmesi olur, açılınca ses çalabilir hale gelir; tercih tarayıcıda hatırlanır.
- **Sipariş listesi varsayılanı: "Aktif"** — tarihten bağımsız tüm bitmemiş siparişler (gece yarısından önce gelip
  hâlâ bekleyen sipariş kaybolmasın). Ayrıca "Bugün" (backend `date` filtresi) ve tek tek durum filtreleri.
- **Durum butonları** backend'deki kuralın aynısını izler: yalnızca ileri; `OutForDelivery` yalnızca teslimatta;
  `Cancelled` tamamlanmamış her siparişte. (Backend yine de son sözü söyler; 409 gelirse mesaj gösterilir.)
- **Token** tarayıcının `localStorage`'ında tutulur (sayfa yenilenince oturum kalsın diye). XSS riskine karşı
  panelde kullanıcı metni her zaman düz metin basılır (React varsayılanı). Herhangi bir istekte `401` gelirse
  token silinir ve giriş ekranına dönülür.
- **Testler:** Vitest + React Testing Library + MSW (sahte API) ile kritik davranışlar: giriş ve role göre
  yönlendirme, 401'de çıkış, yeni siparişin vurgulanması, durum butonlarının kuralları, form hatalarının gösterilmesi.
  Backend'e dokunulursa .NET testleri de eklenir.
- **README:** Node.js kurulumu (`winget install OpenJS.NodeJS.LTS`), `npm install`, `npm run dev`.

## Builder'a bırakılanlar

- Sayfa düzeni ve renkler (Mantine varsayılanları üzerine sade bir tema).
- Menü ekranının düzeni (ör. solda kategoriler, sağda ürünler).
- Backend'de küçük eksik çıkarsa (ör. bir alanın DTO'da olmaması) en küçük değişiklikle eklenmesi.
