using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using CartEntity = RestaurantAgent.Domain.Entities.Cart;

namespace RestaurantAgent.Application.Cart;

public record OrderDetailsInput(OrderType OrderType, string? CustomerName, string? CustomerPhone, string? DeliveryAddress, string? Note);

/// <summary>
/// The conversation's cart. The tenant context must already be set; a conversation of another tenant is NOT_FOUND.
/// Every change bumps Cart.Version. Prices always come from the current menu.
/// </summary>
public sealed class CartService(IAppDbContext db, ITenantContext tenant)
{
    public const int MaxQuantity = 50;
    public const int MaxItemNoteLength = 200;

    public async Task<CartSummary> AddItemAsync(Guid conversationId, Guid productId, int quantity,
        IReadOnlyList<Guid> optionIds, string? note, CancellationToken ct)
    {
        if (quantity is < 1 or > MaxQuantity)
            throw Validation($"Adet 1 ile {MaxQuantity} arasında olmalı.");
        note = CleanNote(note);

        var cart = await LoadCartForChangeAsync(conversationId, ct);
        var products = await LoadProductsAsync([productId], ct);
        if (!products.TryGetValue(productId, out var product))
            throw new AppException(ErrorCodes.NotFound, "Ürün bulunamadı.", 404);
        OptionSelectionValidator.Validate(product, optionIds);

        var item = new CartItem
        {
            CartId = cart.Id, ProductId = productId, Quantity = quantity, Note = note,
            Position = cart.Items.Count == 0 ? 1 : cart.Items.Max(i => i.Position) + 1,
        };
        item.Options.AddRange(optionIds.Select(id => new CartItemOption { CartItemId = item.Id, OptionId = id }));
        cart.Items.Add(item);
        db.CartItems.Add(item);

        return await SaveAndPriceAsync(cart, ct);
    }

    /// <summary>Null arguments leave the field unchanged; quantity 0 removes the item.</summary>
    public async Task<CartSummary> UpdateItemAsync(Guid conversationId, Guid cartItemId, int? quantity,
        IReadOnlyList<Guid>? optionIds, string? note, CancellationToken ct)
    {
        if (quantity is < 0 or > MaxQuantity)
            throw Validation($"Adet 0 ile {MaxQuantity} arasında olmalı (0 kalemi siler).");

        var cart = await LoadCartForChangeAsync(conversationId, ct);
        var item = FindItem(cart, cartItemId);

        if (quantity == 0)
        {
            RemoveItem(cart, item);
            return await SaveAndPriceAsync(cart, ct);
        }

        if (quantity is { } q) item.Quantity = q;
        if (note is not null) item.Note = CleanNote(note);
        if (optionIds is not null)
        {
            var product = (await LoadProductsAsync([item.ProductId], ct))[item.ProductId];
            OptionSelectionValidator.Validate(product, optionIds);
            db.CartItemOptions.RemoveRange(item.Options);
            item.Options.Clear();
            var newOptions = optionIds.Select(id => new CartItemOption { CartItemId = item.Id, OptionId = id }).ToList();
            item.Options.AddRange(newOptions);
            db.CartItemOptions.AddRange(newOptions);
        }

        return await SaveAndPriceAsync(cart, ct);
    }

    public async Task<CartSummary> RemoveItemAsync(Guid conversationId, Guid cartItemId, CancellationToken ct)
    {
        var cart = await LoadCartForChangeAsync(conversationId, ct);
        RemoveItem(cart, FindItem(cart, cartItemId));
        return await SaveAndPriceAsync(cart, ct);
    }

    /// <summary>Null name/phone/address/note leave the previous value unchanged.</summary>
    public async Task<CartSummary> SetOrderDetailsAsync(Guid conversationId, OrderDetailsInput input, CancellationToken ct)
    {
        var restaurant = await LoadTenantAsync(ct);
        var accepted = input.OrderType == OrderType.Delivery ? restaurant.AcceptsDelivery : restaurant.AcceptsPickup;
        if (!accepted)
            throw new AppException(ErrorCodes.OrderTypeNotAccepted,
                input.OrderType == OrderType.Delivery
                    ? $"{restaurant.Name} teslimat siparişi almıyor, yalnızca gel-al."
                    : $"{restaurant.Name} gel-al siparişi almıyor, yalnızca teslimat.");

        var name = Clean(input.CustomerName, 100, "Ad");
        var address = Clean(input.DeliveryAddress, 500, "Adres");
        var orderNote = Clean(input.Note, 500, "Not");
        var phone = string.IsNullOrWhiteSpace(input.CustomerPhone) ? null : PhoneNumber.NormalizeTurkish(input.CustomerPhone);

        var cart = await LoadCartForChangeAsync(conversationId, ct);
        cart.OrderType = input.OrderType;
        if (name is not null) cart.CustomerName = name;
        if (phone is not null) cart.CustomerPhone = phone;
        if (address is not null) cart.DeliveryAddress = address;
        if (orderNote is not null) cart.CustomerNote = orderNote;

        return await SaveAndPriceAsync(cart, ct, restaurant);
    }

    /// <summary>The summary the customer is read; records its version and hash for confirm_order.</summary>
    public async Task<CartSummary> GetSummaryAsync(Guid conversationId, CancellationToken ct)
    {
        await LoadConversationAsync(conversationId, ct);
        var cart = await LoadOrCreateCartAsync(conversationId, ct);
        var summary = await PriceAsync(cart, ct);
        cart.LastSummaryVersion = cart.Version;
        cart.LastSummaryHash = CartSummaryHasher.Compute(summary);
        await db.SaveChangesAsync(ct);
        return summary;
    }

    /// <summary>Read-only view (chat screen); writes nothing, not even an empty cart.</summary>
    public async Task<CartSummary> PeekSummaryAsync(Guid conversationId, CancellationToken ct)
    {
        await LoadConversationAsync(conversationId, ct);
        var cart = await CartQuery().AsNoTracking().FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct)
                   ?? new CartEntity { ConversationId = conversationId };
        return await PriceAsync(cart, ct);
    }

    /// <summary>Prices a loaded cart against the current menu (used by order confirmation).</summary>
    internal async Task<CartSummary> PriceAsync(CartEntity cart, CancellationToken ct, Tenant? restaurant = null)
    {
        restaurant ??= await LoadTenantAsync(ct);
        var products = await LoadProductsAsync(cart.Items.Select(i => i.ProductId).Distinct().ToList(), ct);
        return CartPricer.Price(cart, products, restaurant);
    }

    internal async Task<Dictionary<Guid, Product>> LoadProductsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Products.Include(p => p.OptionGroups).ThenInclude(g => g.Options)
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

    internal IQueryable<CartEntity> CartQuery() =>
        db.Carts.Include(c => c.Items).ThenInclude(i => i.Options);

    internal async Task<Domain.Entities.Conversation> LoadConversationAsync(Guid conversationId, CancellationToken ct) =>
        await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, ct)
        ?? throw new AppException(ErrorCodes.NotFound, "Konuşma bulunamadı.", 404);

    internal async Task<Tenant> LoadTenantAsync(CancellationToken ct)
    {
        var id = tenant.RequireTenantId();
        return await db.Tenants.Include(t => t.OpeningHours).FirstAsync(t => t.Id == id, ct);
    }

    internal static void EnsureOpenForChanges(Domain.Entities.Conversation conversation)
    {
        switch (conversation.Status)
        {
            case ConversationStatus.Completed:
                throw new AppException(ErrorCodes.ConversationCompleted,
                    "Bu konuşmanın siparişi tamamlandı; sepet değiştirilemez. Yeni sipariş için yeni konuşma açılmalı.", 409);
            case ConversationStatus.HandedOff:
                throw new AppException(ErrorCodes.ConversationHandedOff, "Konuşma bir yetkiliye aktarıldı.", 409);
        }
    }

    private async Task<CartEntity> LoadCartForChangeAsync(Guid conversationId, CancellationToken ct)
    {
        EnsureOpenForChanges(await LoadConversationAsync(conversationId, ct));
        return await LoadOrCreateCartAsync(conversationId, ct);
    }

    private async Task<CartEntity> LoadOrCreateCartAsync(Guid conversationId, CancellationToken ct)
    {
        var cart = await CartQuery().FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct);
        if (cart is not null) return cart;
        cart = new CartEntity { ConversationId = conversationId, Version = 0 };
        db.Carts.Add(cart);
        return cart;
    }

    private async Task<CartSummary> SaveAndPriceAsync(CartEntity cart, CancellationToken ct, Tenant? restaurant = null)
    {
        cart.Version++;
        await db.SaveChangesAsync(ct);
        return await PriceAsync(cart, ct, restaurant);
    }

    private void RemoveItem(CartEntity cart, CartItem item)
    {
        cart.Items.Remove(item);
        db.CartItems.Remove(item);
    }

    private static CartItem FindItem(CartEntity cart, Guid cartItemId) =>
        cart.Items.FirstOrDefault(i => i.Id == cartItemId)
        ?? throw new AppException(ErrorCodes.NotFound, "Sepette bu kalem yok.", 404);

    private static string? CleanNote(string? note) => Clean(note, MaxItemNoteLength, "Not");

    private static string? Clean(string? value, int maxLength, string field)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength) throw Validation($"{field} en fazla {maxLength} karakter olabilir.");
        return trimmed;
    }

    private static AppException Validation(string message) => new(ErrorCodes.Validation, message);
}
