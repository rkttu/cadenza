#:sdk Cadenza.Worker@CANDIDATE_VERSION@
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

await Run(async (services, cancellationToken) =>
{
    Console.WriteLine("worker-started");
    await Console.In.ReadLineAsync();
    services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
    try
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        Console.WriteLine("worker-cancelled");
    }
});
