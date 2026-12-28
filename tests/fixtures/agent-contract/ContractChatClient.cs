using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;

namespace CandidateFixtures;

internal sealed class ContractChatClient : IChatClient
{
    public IReadOnlyList<ChatMessage> LastMessages { get; private set; } = [];

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        LastMessages = messages.ToArray();
        var input = LastMessages.LastOrDefault(message => message.Role == ChatRole.User)?.Text;
        if (input?.StartsWith("history:", StringComparison.Ordinal) == true)
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, History(LastMessages))));
        if (input == "server-tool" && !LastMessages.Any(message => message.Role == ChatRole.Tool))
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [Call("call_server")])));
        if (input == "server-tool")
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "server-tool-invoked")));
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "cadenza-fixture")));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        LastMessages = messages.ToArray();
        var input = LastMessages.LastOrDefault(message => message.Role == ChatRole.User)?.Text;
        if (input == "cancel")
        {
            yield return new ChatResponseUpdate(ChatRole.Assistant, "before cancellation");
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            yield break;
        }
        foreach (var content in input switch
        {
            "mixed" => new AIContent[] { new TextContent("before"), Call("call_1"), new TextContent("after") },
            "tools" => [Call("call_1"), Call("call_2")],
            "tool" => [Call("call_1")],
            _ when input?.StartsWith("history:", StringComparison.Ordinal) == true => [new TextContent(History(LastMessages))],
            _ => [new TextContent("cadenza-fixture")],
        })
            yield return new ChatResponseUpdate(ChatRole.Assistant, [content]);
    }

    private static FunctionCallContent Call(string id) => new(id, "fixture_tool", new Dictionary<string, object?>());
    private static string History(IEnumerable<ChatMessage> messages) =>
        string.Join('|', messages.Where(message => message.Role == ChatRole.User).Select(message => message.Text));

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
