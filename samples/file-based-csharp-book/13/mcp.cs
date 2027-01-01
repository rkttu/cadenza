#!/usr/bin/env -S dotnet --
#:sdk Cadenza.Mcp@1.0.17
#:include ./DeployPolicy.cs

Tool("deploy_check", "Evaluate the deployment rule for one service.",
    (string? service, int? failed, int? limit) =>
        DeployPolicy.Evaluate(service, failed, limit));

await Run();
