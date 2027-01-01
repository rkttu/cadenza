#!/usr/bin/env -S dotnet --
#:sdk Cadenza.Worker@1.0.17
#:include ./DeployPolicy.cs

using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

bool once = args is ["--once", ..];
var input = once ? args[1..] : args;
if (input.Length != 3 ||
    !int.TryParse(input[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var failed) ||
    !int.TryParse(input[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit))
{
    Console.Error.WriteLine("usage: worker [--once] SERVICE FAILED LIMIT");
    return 2;
}

await Run(async (services, stoppingToken) =>
{
    var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
    try
    {
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var decision = DeployPolicy.Evaluate(input[0], failed, limit);
            Console.WriteLine($"tick {input[0]}: {decision}");
            if (once)
            {
                services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
        }
    }
    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
    {
        Console.WriteLine("worker-cancelled");
    }
    finally
    {
        timer.Dispose();
        Console.WriteLine("worker-cleaned");
    }
});
return 0;
