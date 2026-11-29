using System.Diagnostics;
using Serilog;

namespace Lab1_Sagayda_2_4.Services;

public static class GlobalExceptionHandlers
{
    private static int _registered;
    private static int _terminating;

    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
            return;

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => CloseLog();
        Log.ForContext("SourceContext", nameof(GlobalExceptionHandlers))
            .Information("Global exception handlers registered");
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
    {
        ReportUnhandledException(args.ExceptionObject as Exception, "AppDomain", args.IsTerminating);
    }

    public static void ReportUnhandledException(Exception? exception, string source, bool isTerminating = true)
    {
        // A platform callback and AppDomain can report the same fatal exception.
        if (isTerminating && Interlocked.Exchange(ref _terminating, 1) != 0)
            return;

        try
        {
            Log.ForContext("SourceContext", nameof(GlobalExceptionHandlers))
                .Fatal(exception, "Unhandled exception in {ExceptionSource}; terminating: {IsTerminating}",
                    source, isTerminating);
        }
        catch (Exception loggingException)
        {
            Debug.WriteLine($"[Global Exceptions] Failed to write fatal log: {loggingException.GetType().Name}");
        }
        finally
        {
            if (isTerminating)
                CloseLog();
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        try
        {
            Log.ForContext("SourceContext", nameof(GlobalExceptionHandlers))
                .Error(args.Exception, "Unobserved Task exception; marked as observed");
        }
        catch (Exception loggingException)
        {
            Debug.WriteLine($"[Global Exceptions] Failed to write task log: {loggingException.GetType().Name}");
        }
        finally
        {
            // This event does not normally terminate modern .NET. Keep the logger open.
            args.SetObserved();
        }
    }

    private static void CloseLog()
    {
        try
        {
            Log.CloseAndFlush();
        }
        catch (Exception loggingException)
        {
            Debug.WriteLine($"[Global Exceptions] Failed to close log: {loggingException.GetType().Name}");
        }
    }
}
