#:sdk Cadenza.Agent@CANDIDATE_VERSION@
#:include DeterministicChatClient.cs
using CandidateFixtures;

HostName = "127.0.0.1";
Port = 0;
UseChatClient(new DeterministicChatClient());
await Run();
