static class DeployPolicy
{
    public static string Evaluate(string? service, int? failed, int? limit)
    {
        if (string.IsNullOrWhiteSpace(service)) return "missing-service";
        if (failed is null) return "missing-count";
        if (limit is null) return "missing-limit";
        if (failed < 0) return "negative-count";
        if (limit < 0) return "negative-limit";

        var effectiveLimit = string.Equals(service.Trim(), "payments", StringComparison.OrdinalIgnoreCase)
            ? 0 : limit.Value;
        return failed <= effectiveLimit ? "allow" : "blocked";
    }
}
