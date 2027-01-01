#:sdk Cadenza@1.0.17

(string? Service, int? Failed, int? Limit, string Expected)[] cases =
[
    ("billing", 1, 2, "allow"),
    ("billing", 2, 2, "allow"),
    ("billing", 3, 2, "blocked"),
    ("billing", 0, 0, "allow"),
    (" ", 0, 2, "missing-service"),
    ("billing", null, 2, "missing-count"),
    ("billing", 2, null, "missing-limit"),
    ("billing", -1, 2, "negative-count"),
    ("billing", 0, -1, "negative-limit")
];

foreach (var test in cases)
{
    var actual = DeployPolicy.Evaluate(test.Service, test.Failed, test.Limit);
    if (actual != test.Expected)
        throw new InvalidOperationException($"Expected {test.Expected}; got {actual}.");
    WriteLine(actual);
}

static class DeployPolicy
{
    public static string Evaluate(string? service, int? failed, int? limit)
    {
        if (string.IsNullOrWhiteSpace(service)) return "missing-service";
        if (failed is null) return "missing-count";
        if (limit is null) return "missing-limit";
        if (failed < 0) return "negative-count";
        if (limit < 0) return "negative-limit";

        return failed <= limit ? "allow" : "blocked";
    }
}
