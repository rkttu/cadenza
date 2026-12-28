Console.WriteLine("prompt-ready");
try
{
    switch (Environment.GetEnvironmentVariable("CADENZA_TRIAL_PROMPT"))
    {
        case "select":
            Console.WriteLine(Prompt.Select("Pick", ["A", "B"]));
            break;
        case "password":
            Console.WriteLine(Prompt.Password("Password") == "fixture-password" ? "matched" : "unexpected");
            break;
        case "hold":
            await Task.Delay(Timeout.InfiniteTimeSpan);
            break;
        case "workspace":
            Console.WriteLine(Environment.GetEnvironmentVariable("NUGET_PACKAGES"));
            Console.WriteLine(Environment.GetEnvironmentVariable("CADENZA_TRIAL_VALUE"));
            break;
        default:
            Console.WriteLine($"{Prompt.Confirm("Confirm", true)}|{Prompt.Text("Name", "fallback")}");
            break;
    }
    return 0;
}
catch (InvalidOperationException error)
{
    Console.Error.WriteLine(error.Message);
    return 17;
}
