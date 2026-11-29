using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public sealed class ExceptionDiagnosticsService(ILogger<ExceptionDiagnosticsService> logger)
{
    public async Task<bool> TestUnobservedTaskAsync()
    {
#if DEBUG
        var marker = $"LAB5-UNOBSERVED-TASK-{Guid.NewGuid():N}";
        var reported = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnReported(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            if (args.Exception.Flatten().InnerExceptions.Any(error => error.Message == marker))
                reported.TrySetResult(args.Observed);
        }

        TaskScheduler.UnobservedTaskException += OnReported;
        try
        {
            logger.LogInformation("Starting diagnostic unobserved Task test: {TestMarker}", marker);
            CreateUnobservedTask(marker);
            // Collection is forced only in this explicit Debug diagnostic, off the UI thread.
            await Task.Run(async () =>
            {
                for (var attempt = 0; attempt < 40 && !reported.Task.IsCompleted; attempt++)
                {
                    await Task.Delay(100);
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
            });

            var success = reported.Task.IsCompletedSuccessfully && await reported.Task;
            if (success)
                logger.LogInformation("Diagnostic Task exception observed; application continues: {TestMarker}", marker);
            else
                logger.LogWarning("Diagnostic Task event not confirmed; retry without debugger: {TestMarker}", marker);
            return success;
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnReported;
        }
#else
        logger.LogDebug("Exception diagnostics disabled in Release");
        await Task.CompletedTask;
        return false;
#endif
    }

    public void TestFatalException()
    {
#if DEBUG
        logger.LogWarning("Starting diagnostic fatal thread test; application will terminate");
        new Thread(() => throw new InvalidOperationException("LAB5-FATAL-THREAD: diagnostic unhandled exception"))
        {
            IsBackground = true,
            Name = "Lab5 diagnostic crash"
        }.Start();
#endif
    }

#if DEBUG
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateUnobservedTask(string marker)
    {
        // Do not await/read Exception here: the test must exercise the real global event.
        _ = Task.Run(() => throw new InvalidOperationException(marker));
    }
#endif
}
