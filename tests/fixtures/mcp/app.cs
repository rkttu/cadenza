#:sdk Cadenza.Mcp@CANDIDATE_VERSION@
Tool("echo_candidate", "Echo test text.", (string text) => $"candidate:{text}");
await Run();
