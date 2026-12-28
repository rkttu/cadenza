#:sdk Cadenza.Web@CANDIDATE_VERSION@
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

Web.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, FixtureJson.Default));
Web.App.Urls.Add("http://127.0.0.1:0");
Web.App.MapPost("/candidate", (Request input) => TypedResults.Ok(new Response(input.Value + "-response")));
await Run();

record Request(string Value);
record Response(string Value);

[JsonSerializable(typeof(Request))]
[JsonSerializable(typeof(Response))]
partial class FixtureJson : JsonSerializerContext;
