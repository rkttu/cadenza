using System.Text;
using System.Text.Json;
using Cadenza.Agent;
using CandidateFixtures;
using Microsoft.AspNetCore.Http;

namespace Cadenza.UnitTests;

[CollectionDefinition("Agent process state", DisableParallelization = true)]
public sealed class AgentStateCollection;

[Collection("Agent process state")]
public sealed class AgentStreamingContractTests
{
    [Fact]
    public async Task MixedOutputPreservesEveryFinalItem()
    {
        using var client = new ContractChatClient();
        global::Cadenza.Agent.Agent.UseChatClient(client);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("""{"input":"mixed","stream":true,"store":false}"""));
        using var output = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Request.Body = input;
        context.Response.Body = output;

        await AgentResponsesEndpoint.HandleAsync(context.Request, context.Response, CancellationToken.None);

        var events = Encoding.UTF8.GetString(output.ToArray()).Split('\n')
            .Where(line => line.StartsWith("data: ", StringComparison.Ordinal))
            .Select(line => JsonSerializer.Deserialize<JsonElement>(line.AsSpan(6))).ToArray();
        var completed = Assert.Single(events, row => row.GetProperty("type").GetString() == "response.completed");
        var finishedItems = events.Where(row => row.GetProperty("type").GetString() == "response.output_item.done")
            .Select(row => row.GetProperty("item").GetProperty("id").GetString());
        var finalItems = completed.GetProperty("response").GetProperty("output").EnumerateArray().ToArray();
        Assert.Equal(new[] { "message", "function_call", "message" }, finalItems.Select(item => item.GetProperty("type").GetString()));
        Assert.Equal(finishedItems, finalItems.Select(item => item.GetProperty("id").GetString()));
    }
}
