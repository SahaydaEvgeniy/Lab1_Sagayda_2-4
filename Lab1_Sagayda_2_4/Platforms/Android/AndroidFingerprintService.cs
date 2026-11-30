using Android.Content;
using Android.Hardware.Biometrics;
using Android.OS;
using Java.Lang;
using Lab1_Sagayda_2_4.Services;

namespace Lab1_Sagayda_2_4.Platforms.Android;

public sealed class AndroidFingerprintService : IFingerprintService
{
    public async Task<bool> AuthenticateAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30))
            throw new NotSupportedException("Для цього входу потрібен Android 11 або новіший. Скористайтеся паролем.");
        var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("Android activity unavailable.");
        if (activity.PackageManager?.HasSystemFeature("android.hardware.fingerprint") != true)
            throw new NotSupportedException("На пристрої немає сканера відбитка пальця. Скористайтеся паролем.");
        var manager = (BiometricManager?)activity.GetSystemService(Context.BiometricService);
        const int strong = 15; // BIOMETRIC_STRONG, no PIN/password fallback.
        if (manager?.CanAuthenticate(strong) != BiometricCode.Success)
            throw new NotSupportedException("Спочатку додайте відбиток пальця в налаштуваннях Android. Або увійдіть паролем.");
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var signal = new CancellationSignal();
        using var registration = cancellationToken.Register(() =>
        {
            signal.Cancel();
            completion.TrySetCanceled(cancellationToken);
        });
        using var negative = new CancelListener(() => completion.TrySetResult(false));
        using var callback = new Callback(completion);
        using var builder = new BiometricPrompt.Builder(activity);
        using var prompt = builder.SetTitle("Вхід за відбитком пальця")!
            .SetSubtitle("Підтвердьте вхід до збереженого облікового запису")!
            .SetAllowedAuthenticators(strong)!
            .SetNegativeButton("Скасувати", activity.MainExecutor!, negative)!.Build()!;
        cancellationToken.ThrowIfCancellationRequested();
        prompt.Authenticate(signal, activity.MainExecutor!, callback);
        try { return await completion.Task; }
        finally { signal.Cancel(); }
    }

    private sealed class CancelListener(Action cancel) : Java.Lang.Object, IDialogInterfaceOnClickListener
    {
        public void OnClick(IDialogInterface? dialog, int which) => cancel();
    }
    [System.Runtime.Versioning.SupportedOSPlatform("android28.0")]
    private sealed class Callback(TaskCompletionSource<bool> completion) : BiometricPrompt.AuthenticationCallback
    {
        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult? result) => completion.TrySetResult(true);
        public override void OnAuthenticationError(BiometricErrorCode errorCode, ICharSequence? errString)
        {
            if (errorCode is BiometricErrorCode.UserCanceled or BiometricErrorCode.Canceled)
                completion.TrySetResult(false);
            else completion.TrySetException(new InvalidOperationException("Не вдалося перевірити відбиток. Спробуйте ще раз або увійдіть паролем."));
        }
        // A mismatched finger keeps the system prompt open for retry.
    }
}
