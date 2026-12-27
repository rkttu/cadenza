using System.Text.Json;

namespace Cadenza.PackageTests;

public sealed class McpPackageTests
{
    [Fact]
    public async Task CandidateInitializesAndCallsToolOnStdio()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("mcp");
        var proof = await trial.BuildAsync(app, "Cadenza.Mcp");
        using var process = trial.Start(["run", "--no-build", "--file", app]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            async Task<JsonElement> Request(string message, int id)
            {
                await process.StandardInput.WriteLineAsync(message);
                await process.StandardInput.FlushAsync(timeout.Token);
                while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
                {
                    using var envelope = JsonDocument.Parse(line);
                    var root = envelope.RootElement;
                    Assert.Equal("2.0", root.GetProperty("jsonrpc").GetString());
                    if (root.TryGetProperty("id", out var responseId) && responseId.ValueKind == JsonValueKind.Number &&
                        responseId.GetInt32() == id)
                        return root.GetProperty("result").Clone();
                }
                throw new InvalidOperationException($"MCP stdout ended before response {id}: {await stderr}");
            }

            var initialized = await Request("""
                {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"candidate-test","version":"1.0"}}}
                """, 1);
            Assert.False(string.IsNullOrEmpty(initialized.GetProperty("protocolVersion").GetString()));
            await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            var tools = await Request("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""", 2);
            Assert.Contains(tools.GetProperty("tools").EnumerateArray(),
                tool => tool.GetProperty("name").GetString() == "echo_candidate");
            var called = await Request("""
                {"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"echo_candidate","arguments":{"text":"ping"}}}
                """, 3);
            Assert.Equal("candidate:ping", called.GetProperty("content")[0].GetProperty("text").GetString());
        }
        finally { await TrialWorkspace.StopAsync(process); }
        trial.Record("sdk.mcp", proof);
    }
}
