#!/usr/bin/env -S dotnet --
#:sdk Cadenza.Web@1.0.17
#:include ./DeployPolicy.cs

using Microsoft.AspNetCore.Http;

App.Urls.Add("http://127.0.0.1:18765");
Get("/health", () => "ready");

Post("/checks", (DecisionRequest request) =>
{
    var decision = DeployPolicy.Evaluate(request.Service, request.Failed, request.Limit);
    return decision is "allow" or "blocked"
        ? Results.Json(new { decision })
        : Results.BadRequest(new { decision });
});

await Run();

record DecisionRequest(string? Service, int? Failed, int? Limit);
