using Microsoft.AspNetCore.Mvc;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.API.Controllers;

/// <summary>Development-only text chat. It takes a tenant id without authentication, so it must never run in production.</summary>
[ApiController]
[DevelopmentOnly]
[Route("api/chat/sessions")]
public sealed class ChatController(ConversationService conversations) : ControllerBase
{
    public record CreateSessionRequest(Guid TenantId);
    public record CreateSessionResponse(Guid SessionId, string Greeting);
    public record SendMessageRequest(string Text);
    public record SendMessageResponse(string Reply, CartSummary Cart, IReadOnlyList<ToolCallTrace> ToolCalls, int? OrderNumber, ConversationStatus Status);

    [HttpPost]
    public async Task<ActionResult<CreateSessionResponse>> Create(CreateSessionRequest request, CancellationToken ct)
    {
        var started = await conversations.StartAsync(request.TenantId, ConversationChannel.Text, ct);
        return Created($"/api/chat/sessions/{started.ConversationId}", new CreateSessionResponse(started.ConversationId, started.Greeting));
    }

    [HttpPost("{id:guid}/messages")]
    public async Task<SendMessageResponse> Send(Guid id, SendMessageRequest request, CancellationToken ct)
    {
        var turn = await conversations.SendUserMessageAsync(id, request.Text, ct);
        return new SendMessageResponse(turn.Reply, turn.Cart, turn.ToolCalls, turn.OrderNumber, turn.Status);
    }

    [HttpGet("{id:guid}")]
    public Task<ConversationDto> Get(Guid id, CancellationToken ct) => conversations.GetAsync(id, ct);
}
