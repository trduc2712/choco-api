using Choco.Infrastructure.Options;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Choco.Infrastructure.Jobs;

internal sealed partial class JobWorker(
    JobProcessor processor,
    IOptions<JobsOptions> options,
    TimeProvider timeProvider,
    ILogger<JobWorker> logger) : BackgroundService
{
    private readonly ILogger<JobWorker> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        JobsOptions jobsOptions = options.Value;

        if (!jobsOptions.WorkerEnabled)
        {
            LogWorkerDisabled();
            return;
        }

        LogWorkerStarted(jobsOptions.PollInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            bool processed;

            try
            {
                processed = await processor.ProcessNextAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogPollFailed(exception);
                processed = false;
            }

            if (processed)
            {
                continue;
            }

            try
            {
                await Task.Delay(jobsOptions.PollInterval, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Job worker started; it polls every {PollInterval} when the queue is empty")]
    private partial void LogWorkerStarted(TimeSpan pollInterval);

    [LoggerMessage(Level = LogLevel.Information, Message = "Job worker is disabled by configuration; jobs wait in the queue")]
    private partial void LogWorkerDisabled();

    [LoggerMessage(Level = LogLevel.Error, Message = "Job worker could not take or finish a job; it tries again after the poll interval")]
    private partial void LogPollFailed(Exception exception);
}
