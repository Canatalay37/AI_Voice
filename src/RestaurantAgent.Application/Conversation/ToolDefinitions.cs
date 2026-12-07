namespace RestaurantAgent.Application.Conversation;

public record ToolDefinition(string Name, string Description, string ParametersJsonSchema);

/// <summary>
/// The single source of the AI tools (name, description, JSON Schema). Text chat and the future voice
/// channel both use these. No tool takes a price, total or tenant id.
/// </summary>
public static class ToolDefinitions
{
    public const string GetRestaurantInfo = "get_restaurant_info";
    public const string GetMenu = "get_menu";
    public const string AddToCart = "add_to_cart";
    public const string UpdateCartItem = "update_cart_item";
    public const string RemoveFromCart = "remove_from_cart";
    public const string SetOrderDetails = "set_order_details";
    public const string GetCartSummary = "get_cart_summary";
    public const string ConfirmOrder = "confirm_order";
    public const string RequestHuman = "request_human";

    private const string NoArgs = """{"type":"object","properties":{},"additionalProperties":false}""";

    public static IReadOnlyList<ToolDefinition> All { get; } =
    [
        new(GetRestaurantInfo,
            "Restoranın adı, adresi, telefonu, şu an açık olup olmadığı, bugünkü çalışma saatleri, teslimat/gel-al kabulü, teslimat ücreti ve minimum sipariş tutarı. Çalışma saatleri, adres veya teslimat koşulları sorulduğunda kullan.",
            NoArgs),
        new(GetMenu,
            "Menüyü getirir: kategoriler, ürünler (id, ad, açıklama, taban fiyat, şu an satışta mı) ve seçenek grupları (zorunlu mu, en az/en çok seçim, seçenek id'leri ve fiyat farkları). Ürün veya fiyat hakkında konuşmadan ve sepete eklemeden önce kullan; fiyatı asla tahmin etme.",
            """
            {"type":"object","properties":{
              "category":{"type":"string","description":"İsteğe bağlı kategori adı (ör. \"İçecekler\"). Boş bırakılırsa tüm menü döner."}
            },"additionalProperties":false}
            """),
        new(AddToCart,
            "Sepete ürün ekler. productId ve optionIds değerlerini get_menu sonucundan al. Zorunlu seçenek grupları (ör. boy) için müşteriye sormadan ekleme. Güncel sepet özetini döner.",
            """
            {"type":"object","properties":{
              "productId":{"type":"string","format":"uuid","description":"get_menu'deki ürün id'si"},
              "quantity":{"type":"integer","minimum":1,"maximum":50,"description":"Adet (1–50)"},
              "optionIds":{"type":"array","items":{"type":"string","format":"uuid"},"description":"Seçilen seçeneklerin id'leri; seçenek yoksa boş dizi"},
              "note":{"type":"string","maxLength":200,"description":"Kaleme özel not (ör. \"az pişmiş\")"}
            },"required":["productId","quantity","optionIds"],"additionalProperties":false}
            """),
        new(UpdateCartItem,
            "Sepetteki bir kalemin adedini, seçeneklerini veya notunu değiştirir. cartItemId sepet özetinden gelir. quantity = 0 kalemi siler. Verilmeyen alanlar değişmez; optionIds verilirse seçeneklerin tamamı bununla değiştirilir.",
            """
            {"type":"object","properties":{
              "cartItemId":{"type":"string","format":"uuid"},
              "quantity":{"type":"integer","minimum":0,"maximum":50},
              "optionIds":{"type":"array","items":{"type":"string","format":"uuid"}},
              "note":{"type":"string","maxLength":200}
            },"required":["cartItemId"],"additionalProperties":false}
            """),
        new(RemoveFromCart,
            "Sepetteki bir kalemi siler. cartItemId sepet özetinden gelir.",
            """
            {"type":"object","properties":{
              "cartItemId":{"type":"string","format":"uuid"}
            },"required":["cartItemId"],"additionalProperties":false}
            """),
        new(SetOrderDetails,
            "Sipariş türünü (teslimat/gel-al) ve müşteri bilgilerini kaydeder. Bilgileri öğrendikçe çağırabilirsin; verilmeyen alanlar önceki değerini korur. Telefon her siparişte, adres yalnızca teslimatta gerekir.",
            """
            {"type":"object","properties":{
              "orderType":{"type":"string","enum":["Delivery","Pickup"],"description":"Delivery = teslimat, Pickup = gel-al"},
              "customerName":{"type":"string","maxLength":100},
              "customerPhone":{"type":"string","description":"Türkiye cep telefonu, ör. 0532 123 45 67"},
              "deliveryAddress":{"type":"string","maxLength":500},
              "note":{"type":"string","maxLength":500,"description":"Siparişe genel not"}
            },"required":["orderType"],"additionalProperties":false}
            """),
        new(GetCartSummary,
            "Sepetin güncel özetini getirir: kalemler, birim ve satır fiyatları, ara toplam, teslimat ücreti, toplam, eksik bilgiler (missingDetails) ve summaryVersion. Siparişi onaylatmadan hemen önce çağır ve özeti müşteriye oku.",
            NoArgs),
        new(ConfirmOrder,
            "Siparişi oluşturur ve sipariş numarasını döner. Yalnızca müşteri get_cart_summary ile okunan özete açıkça evet dedikten sonra çağır; o özetin summaryVersion değerini gönder. SUMMARY_STALE veya SUMMARY_CHANGED dönerse get_cart_summary'yi tekrar çağırıp yeni özeti müşteriye oku.",
            """
            {"type":"object","properties":{
              "summaryVersion":{"type":"integer","description":"Müşteriye okunan get_cart_summary sonucundaki summaryVersion"}
            },"required":["summaryVersion"],"additionalProperties":false}
            """),
        new(RequestHuman,
            "Müşteri bir yetkiliyle görüşmek isterse, ciddi bir şikayet varsa veya yardımcı olamıyorsan konuşmayı bir yetkiliye aktarır. Bundan sonra sen cevap vermezsin.",
            """
            {"type":"object","properties":{
              "reason":{"type":"string","description":"Aktarma nedeni"}
            },"required":["reason"],"additionalProperties":false}
            """),
    ];
}
