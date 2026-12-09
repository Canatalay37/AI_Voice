using System.ClientModel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI.Chat;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Conversation;

namespace RestaurantAgent.Infrastructure.AI;

/// <summary>OpenAI Chat Completions with function calling. The app starts without a key; the first call then fails with 503.</summary>
public sealed class OpenAiChatClient(IOptions<OpenAiOptions> options, ILogger<OpenAiChatClient> logger) : IAiChatClient
{
    private readonly Lazy<ChatClient?> _client = new(() =>
        string.IsNullOrWhiteSpace(options.Value.ApiKey) ? null : CreateClient(options.Value));

    /// <summary>OpenAI by default; any OpenAI-compatible service when Endpoint is set.</summary>
    public static ChatClient CreateClient(OpenAiOptions o)
    {
        var clientOptions = new OpenAI.OpenAIClientOptions();
        if (!string.IsNullOrWhiteSpace(o.Endpoint)) clientOptions.Endpoint = new Uri(o.Endpoint);
        return new ChatClient(o.Model, new ApiKeyCredential(o.ApiKey), clientOptions);
    }
    

    public async Task<AiResponse> CompleteAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<ToolDefinition> tools, CancellationToken ct)
    {
        var client = _client.Value
                     ?? throw new AppException(ErrorCodes.AiNotConfigured, "OpenAI:ApiKey ayarlı değil", 503);

        var request = new ChatCompletionOptions();
        foreach (var tool in OpenAiMapping.ToChatTools(tools)) request.Tools.Add(tool);

        try
        {
            ChatCompletion completion = await client.CompleteChatAsync(OpenAiMapping.ToChatMessages(messages), request, ct);
            return OpenAiMapping.FromCompletion(completion);
        }
        catch (ClientResultException ex)
        {
            // The SDK only parses OpenAI-shaped errors; other services' explanations live in the raw body.
            var body = ex.GetRawResponse()?.Content?.ToString();
            logger.LogError(ex, "OpenAI request failed with status {Status}. Response body: {Body}", ex.Status, body);
            throw new AppException(ErrorCodes.AiUnavailable, "Yapay zekâ servisine şu anda ulaşılamıyor.", 502);
        }
    }
}
