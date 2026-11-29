using Android.App;
using Android.Runtime;

namespace Lab1_Sagayda_2_4
{
    [Application]
    public class MainApplication : MauiApplication
    {
        public MainApplication(IntPtr handle, JniHandleOwnership ownership)
            : base(handle, ownership)
        {
            AndroidEnvironment.UnhandledExceptionRaiser += (_, args) =>
            {
                global::Lab1_Sagayda_2_4.Services.GlobalExceptionHandlers.ReportUnhandledException(args.Exception, "Android");
                // Preserve the runtime's crash behavior and automatic crash reporting.
            };
        }

        protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
    }
}
