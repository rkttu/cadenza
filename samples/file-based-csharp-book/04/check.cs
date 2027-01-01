#:sdk Cadenza@1.0.17

using System.Globalization;

var input = args;
if (args is ["--prompt"])
{
    try
    {
        input =
        [
            Prompt.Text("Service name"),
            Prompt.Text("Failed count"),
            Prompt.Text("Allowed limit")
        ];
    }
    catch (InvalidOperationException ex) when (Env.IsCi)
    {
        return Invalid(ex.Message);
    }
}
if (input.Length < 3) return Invalid("missing-argument");
if (input.Length > 3) return Invalid("unexpected-argument");

if (!TryNumber(input[1], out var failed)) return Invalid("invalid-count");
if (!TryNumber(input[2], out var limit)) return Invalid("invalid-limit");

var decision = DeployPolicy.Evaluate(input[0], failed, limit);
if (decision is not ("allow" or "blocked")) return Invalid(decision);

WriteLine($"{input[0].Trim()}: {decision}");
return decision == "allow" ? 0 : 1;

static int Invalid(string code)
{
    Console.Error.WriteLine(code);
    return 2;
}

static bool TryNumber(string text, out int? number)
{
    number = null;
    if (string.IsNullOrWhiteSpace(text)) return true;
    if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        return false;

    number = value;
    return true;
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
