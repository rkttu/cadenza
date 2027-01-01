#!/usr/bin/env -S dotnet --
#:sdk Cadenza.Agent@1.0.17
#:include ./DeployPolicy.cs

using System.Globalization;

HostName = "127.0.0.1";
Port = 18766;
ServedModelName = "deployment-lab";
UseChatClient(new ScriptedChatClient());

Tool("deploy_check", "Evaluate the deployment rule for one service.",
    (string service, int failed, int limit) =>
    {
        var decision = DeployPolicy.Evaluate(service, failed, limit);
        Console.WriteLine($"deploy_check: {decision}");
        return decision;
    });
await Run();

sealed class ScriptedChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var prior = messages.SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>().LastOrDefault();
        if (prior is not null) return Reply($"tool:{prior.Result}");

        var input = messages.LastOrDefault(message => message.Role == ChatRole.User)?.Text;
        var fields = input?.Split('|');
        if (fields is not { Length: 3 } ||
            !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var failed) ||
            !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit))
            return Reply("input-error: use SERVICE|FAILED|LIMIT");

        if (options?.Tools?.OfType<AIFunction>().Any(tool => tool.Name == "deploy_check") != true)
            return Reply("tool-unavailable");

        var arguments = new Dictionary<string, object?>
        {
            ["service"] = fields[0], ["failed"] = failed, ["limit"] = limit
        };
        var call = new FunctionCallContent("gate-1", "deploy_check", arguments);
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This lab uses non-streaming requests.");

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

    private static Task<ChatResponse> Reply(string text) =>
        Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)));
}
