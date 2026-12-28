#:sdk Cadenza.Agent@CANDIDATE_VERSION@
#:include ContractChatClient.cs
using CandidateFixtures;

HostName = Environment.GetEnvironmentVariable("CADENZA_TRIAL_HOST") ?? "127.0.0.1";
Port = 0;
UseChatClient(new ContractChatClient());
Tool("fixture_tool", "Returns a fixture marker", () => "tool-result");
await Run();
