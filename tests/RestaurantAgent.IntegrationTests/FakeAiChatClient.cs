using RestaurantAgent.Application.Conversation;

namespace RestaurantAgent.IntegrationTests;

/// <summary>Scripted AI: returns queued responses in order, then <see cref="Default"/>. Records every request.</summary>
public sealed class FakeAiChatClient : IAiChatClient
{
    private readonly Queue<Func<AiResponse>> _queue = new();
    private readonly Lock _lock = new();
    private readonly List<IReadOnlyList<AiMessage>> _calls = [];

    /// <summary>Used when the queue is empty.</summary>
    public Func<AiResponse> Default { get; set; } = () => new AiResponse("ok", []);

    /// <summary>Simulated model latency.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    public IReadOnlyList<IReadOnlyList<AiMessage>> Calls { get { lock (_lock) return _calls.ToList(); } }

    public FakeAiChatClient Enqueue(AiResponse response) => Enqueue(() => response);

    public FakeAiChatClient Enqueue(Func<AiResponse> response)
    {
        lock (_lock) _queue.Enqueue(response);
        return this;
    }

    public FakeAiChatClient Reply(string text) => Enqueue(new AiResponse(text, []));

    public FakeAiChatClient CallTools(params (string Name, string Args)[] calls) =>
        Enqueue(new AiResponse(null, calls.Select(c => new AiToolCall($"call_{Guid.NewGuid():N}", c.Name, c.Args)).ToList()));

    public async Task<AiResponse> CompleteAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<ToolDefinition> tools, CancellationToken ct)
    {
        Func<AiResponse> next;
        lock (_lock)
        {
            _calls.Add(messages.ToList());
            next = _queue.Count > 0 ? _queue.Dequeue() : Default;
        }
        if (Delay > TimeSpan.Zero) await Task.Delay(Delay, ct);
        return next();
    }
}
