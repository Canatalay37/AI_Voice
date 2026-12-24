using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Application.Restaurant;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using RestaurantAgent.Domain.Rules;

namespace RestaurantAgent.Application.Orders;

public sealed class OrderService(
    IAppDbContext db,
    CartService carts,
    IOrderNumberAllocator numbers,
    IClock clock,
    IOptions<OrderingOptions> ordering)
{
    /// <summary>
    /// Creates the order from the cart exactly as last read to the customer (spec §10.3).
    /// Idempotent per conversation: a second call returns the existing order with AlreadyExisted = true.
    /// </summary>
    public async Task<ConfirmOrderResult> ConfirmAsync(Guid conversationId, int summaryVersion, CancellationToken ct)
    {
        var conversation = await carts.LoadConversationAsync(conversationId, ct);

        // 1. Already ordered → same order, no other checks.
        if (await FindExistingAsync(conversationId, ct) is { } existing) return existing;
        CartService.EnsureOpenForChanges(conversation);

        var cart = await carts.CartQuery().FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct);

        // 2. The confirmed version is the current one and its summary was actually read.
        if (cart is null || summaryVersion != cart.Version || cart.LastSummaryVersion != cart.Version)
            throw new AppException(ErrorCodes.SummaryStale,
                "Sepet son okunan özetten sonra değişti veya özet alınmadı. get_cart_summary ile güncel özeti alıp müşteriye okuyun.", 409);

        // 3. Re-priced summary is identical to what the customer heard.
        var restaurant = await carts.LoadTenantAsync(ct);
        var summary = await carts.PriceAsync(cart, ct, restaurant);
        if (CartSummaryHasher.Compute(summary) != cart.LastSummaryHash)
            throw new AppException(ErrorCodes.SummaryChanged,
                "Fiyat veya menü bilgisi özet okunduktan sonra değişti. get_cart_summary ile yeni özeti müşteriye okuyun.", 409);

        // 4. Non-empty, every line orderable.
        if (summary.Lines.Count == 0)
            throw new AppException(ErrorCodes.CartEmpty, "Sepet boş.");
        var products = await carts.LoadProductsAsync(cart.Items.Select(i => i.ProductId).Distinct().ToList(), ct);
        foreach (var line in summary.Lines)
        {
            if (!line.Available)
                throw new AppException(ErrorCodes.ProductUnavailable, $"{line.ProductName} şu anda satışta değil; sepetten çıkarılmalı.");
            OptionSelectionValidator.Validate(products[line.ProductId], line.Options.Select(o => o.OptionId).ToList());
        }

        // 5. Details complete, order type still accepted.
        if (summary.MissingDetails.Count > 0)
            throw new AppException(ErrorCodes.MissingDetails, "Eksik bilgiler: " + string.Join(", ", summary.MissingDetails));
        var type = summary.OrderType!.Value;
        if (type == OrderType.Delivery ? !restaurant.AcceptsDelivery : !restaurant.AcceptsPickup)
            throw new AppException(ErrorCodes.OrderTypeNotAccepted, "Restoran bu sipariş türünü kabul etmiyor.");

        // 6. Minimum amount (delivery only).
        if (type == OrderType.Delivery && summary.Subtotal < restaurant.MinOrderAmount)
            throw new AppException(ErrorCodes.BelowMinimum,
                $"Teslimat için minimum sipariş tutarı {restaurant.MinOrderAmount:0.##} {restaurant.Currency}; ara toplam {summary.Subtotal:0.##} {restaurant.Currency}.");

        // 7. Open now.
        var now = clock.UtcNow;
        if (!RestaurantInfoService.IsOpen(restaurant, now, ordering.Value))
            throw new AppException(ErrorCodes.RestaurantClosed, "Restoran şu anda kapalı; sipariş alınamıyor.");

        return await CreateOrderAsync(conversation, restaurant, summary, now, ct);
    }

    private async Task<ConfirmOrderResult> CreateOrderAsync(
        Domain.Entities.Conversation conversation, Tenant restaurant, CartSummary summary, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Locks the tenant row: confirmations for this tenant run one at a time from here on.
            var orderNumber = await numbers.NextAsync(restaurant.Id, ct);

            if (await FindExistingAsync(conversation.Id, ct) is { } raced)
            {
                await tx.RollbackAsync(ct);
                return raced;
            }

            var customer = await UpsertCustomerAsync(summary, now, ct);
            var order = new Order
            {
                ConversationId = conversation.Id, CustomerId = customer.Id, OrderNumber = orderNumber,
                OrderType = summary.OrderType!.Value, Status = OrderStatus.Pending,
                Subtotal = summary.Subtotal, DeliveryFee = summary.DeliveryFee, Total = summary.Total,
                CustomerName = summary.CustomerName!, CustomerPhone = summary.CustomerPhone!,
                DeliveryAddress = summary.OrderType == OrderType.Delivery ? summary.DeliveryAddress : null,
                CustomerNote = summary.Note, CreatedAt = now, UpdatedAt = now,
                Items = summary.Lines.Select(l => new OrderItem
                {
                    ProductId = l.ProductId, ProductName = l.ProductName, UnitPrice = l.UnitPrice,
                    Quantity = l.Quantity, LineTotal = l.LineTotal, Note = l.Note,
                    Options = l.Options.Select(o => new OrderItemOption
                    {
                        OptionId = o.OptionId, OptionGroupName = o.GroupName, OptionName = o.Name, PriceDelta = o.PriceDelta,
                    }).ToList(),
                }).ToList(),
            };
            db.Orders.Add(order);

            conversation.Status = ConversationStatus.Completed;
            conversation.EndedAt = now;
            conversation.CustomerId = customer.Id;

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new ConfirmOrderResult(order.Id, order.OrderNumber, order.Total, false);
        }
        catch (DbUpdateException)
        {
            // Unique index on Orders.ConversationId is the last line of defense against a double order.
            await tx.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return await FindExistingAsync(conversation.Id, ct) ?? throw new InvalidOperationException("Order could not be saved.");
        }
    }

    private async Task<Customer> UpsertCustomerAsync(CartSummary summary, DateTimeOffset now, CancellationToken ct)
    {
        var phone = summary.CustomerPhone!;
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Phone == phone, ct);
        if (customer is null)
        {
            customer = new Customer { Phone = phone, CreatedAt = now };
            db.Customers.Add(customer);
        }
        customer.Name = summary.CustomerName;
        if (summary.OrderType == OrderType.Delivery) customer.LastAddress = summary.DeliveryAddress;
        customer.UpdatedAt = now;
        return customer;
    }

    private async Task<ConfirmOrderResult?> FindExistingAsync(Guid conversationId, CancellationToken ct) =>
        await db.Orders.AsNoTracking().Where(o => o.ConversationId == conversationId)
            .Select(o => new ConfirmOrderResult(o.Id, o.OrderNumber, o.Total, true))
            .FirstOrDefaultAsync(ct);

    // ---- Admin ----

    /// <param name="date">A calendar day in the restaurant's time zone.</param>
    /// <param name="activeOnly">Only unfinished orders (not Completed or Cancelled), of any day.</param>
    public async Task<IReadOnlyList<OrderDto>> ListAsync(OrderStatus? status, DateOnly? date, bool activeOnly, CancellationToken ct)
    {
        var query = OrdersWithItems();
        if (status is { } s) query = query.Where(o => o.Status == s);
        if (activeOnly) query = query.Where(o => o.Status != OrderStatus.Completed && o.Status != OrderStatus.Cancelled);
        if (date is { } d)
        {
            var restaurant = await carts.LoadTenantAsync(ct);
            var tz = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZone);
            var start = LocalMidnightUtc(d, tz);
            var end = LocalMidnightUtc(d.AddDays(1), tz);
            query = query.Where(o => o.CreatedAt >= start && o.CreatedAt < end);
        }
        var orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync(ct);
        return orders.Select(ToDto).ToList();
    }

    public async Task<OrderDto> GetAsync(Guid id, CancellationToken ct) => ToDto(await FindAsync(id, ct));

    public async Task<OrderDto> ChangeStatusAsync(Guid id, OrderStatus to, CancellationToken ct)
    {
        var order = await FindAsync(id, ct);
        if (!OrderStatusTransitions.CanTransition(order.OrderType, order.Status, to))
            throw new AppException(ErrorCodes.InvalidStatusTransition,
                $"Sipariş durumu {order.Status} → {to} olarak değiştirilemez.", 409);
        order.Status = to;
        order.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return ToDto(order);
    }

    private IQueryable<Order> OrdersWithItems() => db.Orders.Include(o => o.Items).ThenInclude(i => i.Options);

    private async Task<Order> FindAsync(Guid id, CancellationToken ct) =>
        await OrdersWithItems().FirstOrDefaultAsync(o => o.Id == id, ct)
        ?? throw new AppException(ErrorCodes.NotFound, "Sipariş bulunamadı.", 404);

    private static DateTimeOffset LocalMidnightUtc(DateOnly day, TimeZoneInfo tz)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, tz.GetUtcOffset(local)).ToUniversalTime();
    }

    private static OrderDto ToDto(Order o) => new(
        o.Id, o.OrderNumber, o.ConversationId, o.CustomerId, o.OrderType, o.Status, o.Subtotal, o.DeliveryFee, o.Total,
        o.CustomerName, o.CustomerPhone, o.DeliveryAddress, o.CustomerNote, o.CreatedAt, o.UpdatedAt,
        o.Items.Select(i => new OrderItemDto(i.Id, i.ProductId, i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal, i.Note,
            i.Options.Select(x => new OrderItemOptionDto(x.OptionId, x.OptionGroupName, x.OptionName, x.PriceDelta)).ToList())).ToList());
}
