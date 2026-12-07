using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Application.Restaurant;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using ConversationEntity = RestaurantAgent.Domain.Entities.Conversation;
using CartEntity = RestaurantAgent.Domain.Entities.Cart;

namespace RestaurantAgent.Application.Conversation;

/// <summary>
/// Channel-independent conversation engine: loads history from the DB, runs the AI tool loop, saves every message.
/// The tenant comes from the conversation record, never from the caller (after StartAsync).
/// </summary>
public sealed class ConversationService(
    IAppDbContext db,
    ITenantContext tenant,
    IAiChatClient ai,
    IToolExecutor tools,
    CartService carts,
    IClock clock,
    IOptions<OrderingOptions> ordering,
    ILogger<ConversationService> logger)
{
    public const int MaxAiRounds = 8;
    public const int MaxMessageLength = 2000;
    public const string HandedOffReply = "Sizi bir yetkiliye aktardık.";
    public const string FallbackReply = "Üzgünüm, bir sorun oluştu. Lütfen tekrar dener misiniz?";
    private const string ClosedSuffix = " Şu anda kapalıyız, ancak sorularınızı yanıtlayabilirim.";

    /// <summary>A turn left unfinished (crash) stops blocking new messages after this long.</summary>
    private static readonly TimeSpan TurnLockTimeout = TimeSpan.FromMinutes(2);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<StartConversationResult> StartAsync(Guid tenantId, ConversationChannel channel, CancellationToken ct)
    {
        tenant.Set(tenantId); // before loading: OpeningHours are tenant-filtered
        var restaurant = await db.Tenants.Include(t => t.OpeningHours)
                             .FirstOrDefaultAsync(t => t.Id == tenantId && t.IsActive, ct)
                         ?? throw new AppException(ErrorCodes.NotFound, "Restoran bulunamadı.", 404);

        var now = clock.UtcNow;
        var conversation = new ConversationEntity { Channel = channel, Status = ConversationStatus.Active, StartedAt = now };
        db.Conversations.Add(conversation);
        db.Carts.Add(new CartEntity { ConversationId = conversation.Id, Version = 0 });

        var greeting = $"Merhaba, {restaurant.Name}! Hoş geldiniz. Size nasıl yardımcı olabilirim?";
        if (!RestaurantInfoService.IsOpen(restaurant, now, ordering.Value)) greeting += ClosedSuffix;
        db.ConversationMessages.Add(new ConversationMessage
        {
            ConversationId = conversation.Id, Sequence = 1, Role = MessageRole.Assistant, Content = greeting, CreatedAt = now,
        });

        await db.SaveChangesAsync(ct);
        return new StartConversationResult(conversation.Id, greeting);
    }

    public async Task<ChatTurnResult> SendUserMessageAsync(Guid conversationId, string text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new AppException(ErrorCodes.Validation, "Mesaj boş olamaz.");
        if (text.Length > MaxMessageLength)
            throw new AppException(ErrorCodes.Validation, $"Mesaj en fazla {MaxMessageLength} karakter olabilir.");

        var conversation = await LoadConversationAsync(conversationId, ct);
        var history = await db.ConversationMessages.Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.Sequence).ToListAsync(ct);
        EnsureNoTurnInProgress(history.LastOrDefault());

        var turn = new Turn(db, clock, conversationId, history.LastOrDefault()?.Sequence ?? 0);

        if (conversation.Status == ConversationStatus.HandedOff)
        {
            await turn.AppendAsync(MessageRole.User, text, ct: ct);
            await turn.AppendAsync(MessageRole.Assistant, HandedOffReply, ct: ct);
            return await ResultAsync(conversation, HandedOffReply, [], ct);
        }

        var userMessage = await turn.AppendAsync(MessageRole.User, text, ct: ct);
        history.Add(userMessage);

        var restaurant = await db.Tenants.FirstAsync(t => t.Id == conversation.TenantId, ct);
        var messages = new List<AiMessage> { new(MessageRole.System, SystemPromptBuilder.Build(restaurant)) };
        messages.AddRange(ToAiHistory(history));

        var traces = new List<ToolCallTrace>();
        try
        {
            for (var round = 0; round < MaxAiRounds; round++)
            {
                var response = await ai.CompleteAsync(messages, ToolDefinitions.All, ct);
                if (response.ToolCalls.Count == 0)
                {
                    var reply = string.IsNullOrWhiteSpace(response.Content) ? FallbackReply : response.Content;
                    await turn.AppendAsync(MessageRole.Assistant, reply, ct: ct);
                    return await ResultAsync(conversation, reply, traces, ct);
                }

                await turn.AppendAsync(MessageRole.Assistant, response.Content,
                    toolCallsJson: JsonSerializer.Serialize(response.ToolCalls, Json), ct: ct);
                messages.Add(new AiMessage(MessageRole.Assistant, response.Content, response.ToolCalls));

                foreach (var call in response.ToolCalls)
                {
                    var result = await tools.ExecuteAsync(conversationId, call.Name, call.ArgumentsJson, ct);
                    await turn.AppendAsync(MessageRole.Tool, result, toolCallId: call.Id, ct: ct);
                    messages.Add(new AiMessage(MessageRole.Tool, result, ToolCallId: call.Id));
                    traces.Add(new ToolCallTrace(call.Name, call.ArgumentsJson, result));
                }
            }

            logger.LogWarning("Conversation {ConversationId}: AI exceeded {MaxRounds} tool rounds for one message",
                conversationId, MaxAiRounds);
            await turn.AppendAsync(MessageRole.Assistant, FallbackReply, ct: ct);
            return await ResultAsync(conversation, FallbackReply, traces, ct);
        }
        catch (Exception ex) when (ex is not AppException { Code: ErrorCodes.ConcurrentMessage })
        {
            // Close the turn so the customer can write again, then surface the original error.
            logger.LogError(ex, "Conversation {ConversationId}: turn failed", conversationId);
            try { await turn.AppendAsync(MessageRole.Assistant, FallbackReply, ct: CancellationToken.None); }
            catch (Exception closeEx) { logger.LogError(closeEx, "Conversation {ConversationId}: could not close failed turn", conversationId); }
            throw;
        }
    }

    public async Task<ConversationDto> GetAsync(Guid conversationId, CancellationToken ct)
    {
        var conversation = await LoadConversationAsync(conversationId, ct);
        var restaurant = await db.Tenants.FirstAsync(t => t.Id == conversation.TenantId, ct);
        var messages = await db.ConversationMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId
                        && (m.Role == MessageRole.User || (m.Role == MessageRole.Assistant && m.Content != null && m.Content != "")))
            .OrderBy(m => m.Sequence)
            .Select(m => new ChatMessageDto(m.Role == MessageRole.User ? "user" : "assistant", m.Content!, m.CreatedAt))
            .ToListAsync(ct);
        return new ConversationDto(conversation.Id, conversation.TenantId, restaurant.Name, conversation.Status, messages,
            await carts.PeekSummaryAsync(conversationId, ct), await OrderNumberAsync(conversationId, ct));
    }

    private async Task<ConversationEntity> LoadConversationAsync(Guid conversationId, CancellationToken ct)
    {
        // The one place a conversation is looked up across tenants: its tenant becomes the request's tenant.
        var conversation = await db.Conversations.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == conversationId, ct)
                           ?? throw new AppException(ErrorCodes.NotFound, "Konuşma bulunamadı.", 404);
        tenant.Set(conversation.TenantId);
        return conversation;
    }

    private void EnsureNoTurnInProgress(ConversationMessage? last)
    {
        if (last is null) return;
        var unfinished = last.Role is MessageRole.User or MessageRole.Tool
                         || (last.Role == MessageRole.Assistant && last.ToolCallsJson is not null);
        if (unfinished && clock.UtcNow - last.CreatedAt < TurnLockTimeout)
            throw ConcurrentMessage();
    }

    private async Task<ChatTurnResult> ResultAsync(ConversationEntity conversation, string reply,
        IReadOnlyList<ToolCallTrace> traces, CancellationToken ct) =>
        new(reply, traces, await carts.PeekSummaryAsync(conversation.Id, ct), await OrderNumberAsync(conversation.Id, ct),
            conversation.Status);

    private Task<int?> OrderNumberAsync(Guid conversationId, CancellationToken ct) =>
        db.Orders.Where(o => o.ConversationId == conversationId).Select(o => (int?)o.OrderNumber).FirstOrDefaultAsync(ct);

    /// <summary>
    /// Saved messages as model input. A turn interrupted between a tool call and its result (crash, client
    /// disconnect) leaves an unanswered call, which the model API rejects on every later request; such calls
    /// get a synthetic TOOL_FAILED result so the conversation can continue.
    /// </summary>
    private static List<AiMessage> ToAiHistory(IReadOnlyList<ConversationMessage> history)
    {
        var result = new List<AiMessage>();
        for (var i = 0; i < history.Count; i++)
        {
            var message = ToAiMessage(history[i]);
            result.Add(message);
            if (message.ToolCalls is not { Count: > 0 }) continue;

            var answered = new HashSet<string>();
            while (i + 1 < history.Count && history[i + 1].Role == MessageRole.Tool)
            {
                var toolMessage = ToAiMessage(history[++i]);
                result.Add(toolMessage);
                if (toolMessage.ToolCallId is not null) answered.Add(toolMessage.ToolCallId);
            }
            foreach (var call in message.ToolCalls.Where(c => !answered.Contains(c.Id)))
                result.Add(new AiMessage(MessageRole.Tool,
                    ToolExecutor.Error("TOOL_FAILED", "Araç çalıştırılırken işlem yarıda kaldı; gerekirse tekrar çağır."),
                    ToolCallId: call.Id));
        }
        return result;
    }

    private static AiMessage ToAiMessage(ConversationMessage m) => new(
        m.Role, m.Content,
        m.ToolCallsJson is null ? null : JsonSerializer.Deserialize<List<AiToolCall>>(m.ToolCallsJson, Json),
        m.ToolCallId);

    private static AppException ConcurrentMessage() =>
        new(ErrorCodes.ConcurrentMessage, "Önceki mesaj hâlâ yanıtlanıyor; lütfen yanıtı bekleyin.", 409);

    /// <summary>Appends messages with consecutive Sequence numbers; a unique-index clash means another request won.</summary>
    private sealed class Turn(IAppDbContext db, IClock clock, Guid conversationId, int lastSequence)
    {
        private int _sequence = lastSequence;

        public async Task<ConversationMessage> AppendAsync(MessageRole role, string? content,
            string? toolCallsJson = null, string? toolCallId = null, CancellationToken ct = default)
        {
            var message = new ConversationMessage
            {
                ConversationId = conversationId, Sequence = _sequence + 1, Role = role, Content = content,
                ToolCallsJson = toolCallsJson, ToolCallId = toolCallId, CreatedAt = clock.UtcNow,
            };
            db.ConversationMessages.Add(message);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Entries<ConversationMessage>().Single(e => e.Entity == message).State = EntityState.Detached;
                throw ConcurrentMessage();
            }
            _sequence = message.Sequence;
            return message;
        }
    }
}
