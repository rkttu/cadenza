#!/usr/bin/env -S dotnet --
#:include ./DeployPolicy.cs

(string Name, string? Service, int? Failed, int? Limit, string Expected)[] cases =
[
    ("ordinary-boundary", "billing", 2, 2, "allow"),
    ("payments-cap", "payments", 1, 2, "blocked"),
    ("payments-zero", "payments", 0, 2, "allow"),
    ("payments-normalized", " PAYMENTS ", 1, 2, "blocked"),
    ("missing-limit", "payments", 0, null, "missing-limit"),
    ("negative-limit", "payments", 0, -1, "negative-limit")
];

var failures = 0;
foreach (var test in cases)
{
    var actual = DeployPolicy.Evaluate(test.Service, test.Failed, test.Limit);
    if (actual == test.Expected)
        Console.WriteLine($"PASS {test.Name}");
    else
    {
        Console.Error.WriteLine($"FAIL {test.Name}: expected {test.Expected}; got {actual}");
        failures++;
    }
}
return failures == 0 ? 0 : 1;
