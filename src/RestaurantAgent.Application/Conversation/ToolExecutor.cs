using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Application.Orders;
using RestaurantAgent.Application.Restaurant;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Conversation;

public interface IToolExecutor
{
    /// <summary>Runs one AI tool for the conversation. Always returns a JSON object; errors are
    /// <c>{"error": "...", "code": "..."}</c>, never exceptions. The caller sets the tenant context.</summary>
    Task<string> ExecuteAsync(Guid conversationId, string toolName, string argumentsJson, CancellationToken ct);
}

public sealed class ToolExecutor(
    IAppDbContext db,
    CartService carts,
    MenuQueryService menu,
    RestaurantInfoService restaurant,
    OrderService orders,
    IClock clock,
    ILogger<ToolExecutor> logger) : IToolExecutor
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep Turkish readable
    };

    private record GetMenuArgs(string? Category = null);
    private record AddToCartArgs(Guid ProductId, int Quantity, IReadOnlyList<Guid>? OptionIds = null, string? Note = null);
    private record UpdateCartItemArgs(Guid CartItemId, int? Quantity = null, IReadOnlyList<Guid>? OptionIds = null, string? Note = null);
    private record RemoveFromCartArgs(Guid CartItemId);
    private record SetOrderDetailsArgs(OrderType OrderType, string? CustomerName = null, string? CustomerPhone = null,
        string? DeliveryAddress = null, string? Note = null);
    private record ConfirmOrderArgs(int SummaryVersion);
    private record RequestHumanArgs(string? Reason = null);

    public async Task<string> ExecuteAsync(Guid conversationId, string toolName, string argumentsJson, CancellationToken ct)
    {
        try
        {
            object result = toolName switch
            {
                ToolDefinitions.GetRestaurantInfo => await restaurant.GetInfoAsync(ct),
                ToolDefinitions.GetMenu => await menu.GetMenuAsync(Args<GetMenuArgs>(argumentsJson).Category, ct),
                ToolDefinitions.AddToCart => await AddToCart(conversationId, Args<AddToCartArgs>(argumentsJson), ct),
                ToolDefinitions.UpdateCartItem => await UpdateCartItem(conversationId, Args<UpdateCartItemArgs>(argumentsJson), ct),
                ToolDefinitions.RemoveFromCart => Summary(await carts.RemoveItemAsync(conversationId, Args<RemoveFromCartArgs>(argumentsJson).CartItemId, ct)),
                ToolDefinitions.SetOrderDetails => await SetOrderDetails(conversationId, Args<SetOrderDetailsArgs>(argumentsJson), ct),
                ToolDefinitions.GetCartSummary => Summary(await carts.GetSummaryAsync(conversationId, ct)),
                ToolDefinitions.ConfirmOrder => await orders.ConfirmAsync(conversationId, Args<ConfirmOrderArgs>(argumentsJson).SummaryVersion, ct),
                ToolDefinitions.RequestHuman => await RequestHuman(conversationId, Args<RequestHumanArgs>(argumentsJson), ct),
                _ => throw new AppException(ErrorCodes.UnknownTool, $"Bilinmeyen araç: {toolName}"),
            };
            return result is JsonNode node ? node.ToJsonString(Json) : JsonSerializer.Serialize(result, result.GetType(), Json);
        }
        catch (AppException ex)
        {
            return Error(ex.Code, ex.Message);
        }
    }

    public static string Error(string code, string message) =>
        new JsonObject { ["error"] = message, ["code"] = code }.ToJsonString(Json);

    private static T Args<T>(string argumentsJson)
    {
        try
        {
            var json = string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson;
            return JsonSerializer.Deserialize<T>(json, Json)
                   ?? throw new AppException(ErrorCodes.Validation, "Argümanlar bir JSON nesnesi olmalı.");
        }
        catch (JsonException ex)
        {
            throw new AppException(ErrorCodes.Validation,
                $"Geçersiz argümanlar ({ex.Path ?? "$"}): tipleri ve zorunlu alanları araç şemasına göre düzelt.");
        }
    }

    private async Task<object> AddToCart(Guid conversationId, AddToCartArgs a, CancellationToken ct) =>
        Summary(await carts.AddItemAsync(conversationId, a.ProductId, a.Quantity, a.OptionIds ?? [], a.Note, ct));

    private async Task<object> UpdateCartItem(Guid conversationId, UpdateCartItemArgs a, CancellationToken ct) =>
        Summary(await carts.UpdateItemAsync(conversationId, a.CartItemId, a.Quantity, a.OptionIds, a.Note, ct));

    private async Task<object> SetOrderDetails(Guid conversationId, SetOrderDetailsArgs a, CancellationToken ct) =>
        Summary(await carts.SetOrderDetailsAsync(conversationId,
            new OrderDetailsInput(a.OrderType, a.CustomerName, a.CustomerPhone, a.DeliveryAddress, a.Note), ct));

    private async Task<object> RequestHuman(Guid conversationId, RequestHumanArgs a, CancellationToken ct)
    {
        var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, ct)
                           ?? throw new AppException(ErrorCodes.NotFound, "Konuşma bulunamadı.", 404);
        if (conversation.Status != ConversationStatus.HandedOff)
        {
            conversation.Status = ConversationStatus.HandedOff;
            conversation.EndedAt ??= clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        logger.LogInformation("Conversation {ConversationId} handed off to a human: {Reason}", conversationId, a.Reason);
        return new JsonObject { ["status"] = "handed_off" };
    }

    /// <summary>CartSummary plus "summaryVersion" (= Version), the value confirm_order expects.</summary>
    private static JsonNode Summary(CartSummary summary)
    {
        var node = JsonSerializer.SerializeToNode(summary, Json)!.AsObject();
        node["summaryVersion"] = summary.Version;
        return node;
    }
}
