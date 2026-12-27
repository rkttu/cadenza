#:sdk Cadenza.Web@CANDIDATE_VERSION@
App.Urls.Add("http://127.0.0.1:0");
Get("/candidate", () => "cadenza-web");
await Run();
