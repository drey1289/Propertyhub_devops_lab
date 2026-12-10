namespace PropertyHub.Worker;

public sealed class Worker(ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("PropertyHub worker started at {StartedAt}", DateTimeOffset.UtcNow);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("PropertyHub worker stopped at {StoppedAt}", DateTimeOffset.UtcNow);
        }
    }
}
