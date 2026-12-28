using System.Text;
using System.Text.Json;
using Cadenza.Agent;
using CandidateFixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;

namespace Cadenza.UnitTests;

[Collection("Agent process state")]
public sealed class AgentRequestTests
{
    [Fact]
    public void ChatRequestKeepsMessageAndToolCall()
    {
        var request = JsonSerializer.Deserialize("""
            {"model":"fixture","messages":[
                {"role":"user","content":"ping"},
                {"role":"assistant","tool_calls":[{"id":"call_1","type":"function","function":{"name":"echo","arguments":"{}"}}]}
            ],"max_tokens":12}
            """, OpenAiWireJsonCtx.Default.ChatCompletionRequest);

        Assert.NotNull(request);
        Assert.Equal("fixture", request.Model);
        Assert.Equal("ping", request.Messages[0].Content?.GetString());
        var call = Assert.Single(request.Messages[1].ToolCalls!);
        Assert.Equal("call_1", call.Id);
        Assert.Equal("echo", call.Function.Name);
        Assert.Equal(12, request.MaxTokens);
    }

    [Fact]
    public async Task ResponsesRequestMapsMessageAndToolResult()
    {
        using var client = new DeterministicChatClient();
        global::Cadenza.Agent.Agent.UseChatClient(client);
        var context = new DefaultHttpContext();
        using var request = new MemoryStream(Encoding.UTF8.GetBytes("""
            {"instructions":"test instructions","store":false,"input":[
                {"type":"message","role":"user","content":[{"type":"input_text","text":"ping"}]},
                {"type":"function_call","name":"echo","call_id":"call_1","arguments":"{}"},
                {"type":"function_call_output","call_id":"call_1","output":"pong"}
            ]}
            """));
        using var response = new MemoryStream();
        context.Request.Body = request;
        context.Response.Body = response;

        await AgentResponsesEndpoint.HandleAsync(context.Request, context.Response, CancellationToken.None);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Collection(client.LastMessages,
            system => { Assert.Equal(ChatRole.System, system.Role); Assert.Equal("test instructions", system.Text); },
            user => { Assert.Equal(ChatRole.User, user.Role); Assert.Equal("ping", user.Text); },
            assistant =>
            {
                var call = Assert.IsType<FunctionCallContent>(Assert.Single(assistant.Contents));
                Assert.Equal("call_1", call.CallId);
                Assert.Equal("echo", call.Name);
            },
            tool =>
            {
                var result = Assert.IsType<FunctionResultContent>(Assert.Single(tool.Contents));
                Assert.Equal("call_1", result.CallId);
                Assert.Equal("pong", result.Result);
            });
    }
}
