using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public sealed class CrashReportingService(ILogger<CrashReportingService> logger)
{
    public bool IsEnabled { get; private set; }
    public bool IsAndroid
    {
        get
        {
#if ANDROID
            return true;
#else
            return false;
#endif
        }
    }
    public string Status => !IsAndroid ? "Firebase Crashlytics перевіряється на Android."
        : IsEnabled ? "Firebase Crashlytics увімкнено."
        : "Firebase Crashlytics не ініціалізовано. Перевірте конфігурацію та журнал.";

#if ANDROID
    public void Initialize(global::Android.App.Activity activity)
    {
        if (IsEnabled) return;
        try
        {
            Plugin.Firebase.Core.Platforms.Android.CrossFirebase.Initialize(activity,
                () => Microsoft.Maui.ApplicationModel.Platform.CurrentActivity!);
            // A missing configuration must not disable the student's local app.
            _ = global::Firebase.FirebaseApp.Instance;
            var crashlytics = Plugin.Firebase.Crashlytics.CrossFirebaseCrashlytics.Current;
            crashlytics.SetCrashlyticsCollectionEnabled(true);
            crashlytics.SetCustomKey("lab", "5");
            crashlytics.Log("Student Cabinet Android started");
            IsEnabled = true;
            logger.LogInformation("Firebase Crashlytics initialized; previous execution crashed: {DidCrash}",
                crashlytics.DidCrashOnPreviousExecution());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Firebase Crashlytics initialization failed; local functionality remains available");
        }
    }
#endif

    public void TestCrash()
    {
#if ANDROID && DEBUG
        if (!IsEnabled) throw new InvalidOperationException("Firebase Crashlytics is not initialized.");
        Plugin.Firebase.Crashlytics.CrossFirebaseCrashlytics.Current.Log("LAB5-FIREBASE-TEST-CRASH requested");
        logger.LogWarning("Starting native Firebase diagnostic crash: LAB5-FIREBASE-TEST-CRASH");
        // Java starts its own thread so the SDK receives a real uncaught native fatal exception.
        global::Com.Studentcabinet.Diagnostics.CrashlyticsTestCrash.Start();
#else
        logger.LogDebug("Firebase test crash is available only in Android Debug builds");
#endif
    }
}
