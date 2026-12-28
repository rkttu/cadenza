using Cadenza;

namespace Cadenza.UnitTests;

[CollectionDefinition("Process console and environment", DisableParallelization = true)]
public sealed class ProcessStateCollection;

[Collection("Process console and environment")]
public sealed class PromptTests
{
    [Theory]
    [InlineData("yes", true)]
    [InlineData("0", false)]
    [InlineData("unknown", false)]
    public void InjectionPrecedesCiDefaults(string confirmation, bool expected)
    {
        InConsole(() =>
        {
            Assert.Equal(expected, Prompt.Confirm("Continue now?"));
            Assert.Equal(1, Prompt.Select("Pick one?", ["A", "B"]));
            Assert.Equal("provided", Prompt.Text("Name?", "fallback"));
            Assert.Equal("fake-secret", Prompt.Password("Password?"));
        }, new NoRead(), confirmation, "1", "provided", "fake-secret");
    }

    [Fact]
    public void CiNeverReadsInputAndReportsMissingValues()
    {
        InConsole(() =>
        {
            Assert.True(Prompt.Confirm("Continue now?", true));
            Assert.Equal("fallback", Prompt.Text("Name?", "fallback"));
            Assert.Contains("CADENZA_PROMPT_NAME_", Assert.Throws<InvalidOperationException>(() => Prompt.Text("Name?")).Message);
            Assert.Contains("CADENZA_PROMPT_PASSWORD_", Assert.Throws<InvalidOperationException>(() => Prompt.Password("Password?")).Message);
            Assert.Contains("CADENZA_PROMPT_PICK_ONE_", Assert.Throws<InvalidOperationException>(() => Prompt.Select("Pick one?", ["A"])).Message);
        }, new NoRead());
    }

    [Theory]
    [InlineData("x")]
    [InlineData("-1")]
    [InlineData("2")]
    public void InvalidInjectedSelectionFails(string input)
    {
        InConsole(() => Assert.Throws<InvalidOperationException>(() => Prompt.Select("Pick one?", ["A", "B"])),
            new NoRead(), selection: input);
    }

    [Fact]
    public void FiniteInputRemainsSupported()
    {
        InConsole(() =>
        {
            Assert.True(Prompt.Confirm("Continue now?"));
            Assert.Equal(1, Prompt.Select("Pick one?", ["A", "B"]));
            Assert.Equal("chosen", Prompt.Text("Name?"));
            Assert.Throws<ArgumentException>(() => Prompt.Select("Pick one?", []));
        }, new StringReader("yes\nwrong\n2\nchosen\n"), ci: false);
    }

    private static void InConsole(Action test, TextReader input, string? confirmation = null, string? selection = null,
        string? text = null, string? password = null, bool ci = true)
    {
        var settings = new Dictionary<string, string?>
        {
            ["CI"] = ci ? "true" : null, ["GITHUB_ACTIONS"] = null, ["TF_BUILD"] = null,
            ["BUILDKITE"] = null, ["CIRCLECI"] = null,
            ["CADENZA_PROMPT_CONTINUE_NOW_"] = confirmation, ["CADENZA_PROMPT_PICK_ONE_"] = selection,
            ["CADENZA_PROMPT_NAME_"] = text, ["CADENZA_PROMPT_PASSWORD_"] = password,
        };
        var original = settings.Keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);
        var previousInput = Console.In;
        var previousOutput = Console.Out;
        using var output = new StringWriter();
        try
        {
            foreach (var (key, value) in settings)
                Environment.SetEnvironmentVariable(key, value);
            Console.SetIn(input);
            Console.SetOut(output);
            test();
            Assert.DoesNotContain("fake-secret", output.ToString());
        }
        finally
        {
            Console.SetIn(previousInput);
            Console.SetOut(previousOutput);
            foreach (var (key, value) in original)
                Environment.SetEnvironmentVariable(key, value);
        }
    }

    private sealed class NoRead : StringReader
    {
        public NoRead() : base(string.Empty) { }
        public override string? ReadLine() => throw new IOException("Prompt attempted to read stdin in CI.");
    }
}
