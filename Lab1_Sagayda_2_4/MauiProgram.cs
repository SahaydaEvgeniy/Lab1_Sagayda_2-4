using Microsoft.Extensions.Logging;
using Serilog;
using Lab1_Sagayda_2_4.Services;
using Lab1_Sagayda_2_4.ViewModels;
using Lab1_Sagayda_2_4.Views;

namespace Lab1_Sagayda_2_4
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            var logDirectory = Path.Combine(FileSystem.Current.AppDataDirectory, "logs");
            Directory.CreateDirectory(logDirectory);
            const string outputTemplate =
                "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}";
            var loggerConfiguration = new LoggerConfiguration()
                .Enrich.FromLogContext();
#if DEBUG
            loggerConfiguration.MinimumLevel.Debug();
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
            builder.Logging.AddDebug();
#else
            loggerConfiguration.MinimumLevel.Information();
            builder.Logging.SetMinimumLevel(LogLevel.Information);
#endif
            Log.Logger = loggerConfiguration
                .WriteTo.Console(outputTemplate: outputTemplate)
                .WriteTo.File(Path.Combine(logDirectory, "app-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 7,
                    fileSizeLimitBytes: 5 * 1024 * 1024,
                    rollOnFileSizeLimit: true,
                    buffered: false,
                    shared: true,
                    outputTemplate: outputTemplate)
                .CreateLogger();
            builder.Logging.AddSerilog(Log.Logger, dispose: true);
            GlobalExceptionHandlers.Register();

            builder.Services.AddSingleton<IAppStateService, AppStateService>();
            builder.Services.AddSingleton<ISessionService, SessionService>();
            builder.Services.AddSingleton<IAuthenticationApi>(services =>
            {
                using var resource = typeof(App).Assembly.GetManifestResourceStream("StudentCabinet.AuthRoot.cer")
                    ?? throw new InvalidOperationException("Run the API --setup-security command before building the app.");
                using var bytes = new MemoryStream();
                resource.CopyTo(bytes);
                using var pinResource = typeof(App).Assembly.GetManifestResourceStream("StudentCabinet.AuthServerPin.txt")
                    ?? throw new InvalidOperationException("Run the API --setup-security command to export the server pin.");
                using var pinReader = new StreamReader(pinResource);
                var pin = pinReader.ReadToEnd();
                return new AuthenticationApi(new Uri(DeviceInfo.Platform == DevicePlatform.Android
                    ? "https://10.0.2.2:5443/" : "https://127.0.0.1:5443/"), bytes.ToArray(), pin);
            });
            builder.Services.AddSingleton<IAuthService, AuthService>();
            builder.Services.AddSingleton<AuthorizationService>();
#if ANDROID
            builder.Services.AddSingleton<IFingerprintService, Platforms.Android.AndroidFingerprintService>();
#else
            builder.Services.AddSingleton<IFingerprintService, UnsupportedFingerprintService>();
#endif
            builder.Services.AddSingleton<FingerprintLoginService>();
            builder.Services.AddTransient<LoginViewModel>();
            builder.Services.AddTransient<LoginPage>();
            builder.Services.AddSingleton<Microsoft.Maui.Storage.ISecureStorage>(Microsoft.Maui.Storage.SecureStorage.Default);
            builder.Services.AddSingleton<IStudentCardProtection, StudentCardProtection>();
            builder.Services.AddSingleton<Repositories.IStudentRepository>(services =>
                new Repositories.StudentRepository(
                    Path.Combine(FileSystem.Current.AppDataDirectory, "students.db3"),
                    services.GetRequiredService<IStudentCardProtection>(),
                    services.GetRequiredService<ILogger<Repositories.StudentRepository>>()));
            builder.Services.AddSingleton<Microsoft.Maui.Media.IMediaPicker>(Microsoft.Maui.Media.MediaPicker.Default);
            builder.Services.AddSingleton<Microsoft.Maui.Devices.Sensors.IGeolocation>(Microsoft.Maui.Devices.Sensors.Geolocation.Default);
            builder.Services.AddSingleton<IPermissionService, PermissionService>();
            builder.Services.AddSingleton<IInspectionPhotoService, InspectionPhotoService>();
            builder.Services.AddSingleton<IDeviceLocationService, DeviceLocationService>();
            builder.Services.AddSingleton<Repositories.IInspectionRepository>(services =>
                new Repositories.InspectionRepository(Path.Combine(FileSystem.Current.AppDataDirectory, "inspections.db3"),
                    services.GetRequiredService<ILogger<Repositories.InspectionRepository>>()));
            builder.Services.AddSingleton<Microsoft.Maui.ApplicationModel.IMap>(Microsoft.Maui.ApplicationModel.Map.Default);
            builder.Services.AddSingleton<IInspectionMapsService, InspectionMapsService>();
            builder.Services.AddSingleton<LeafletMapDocument>();
            builder.Services.AddTransient<InspectionMapViewModel>();
            builder.Services.AddTransient<InspectionMapPage>();
            builder.Services.AddSingleton<Microsoft.Maui.Devices.Sensors.IAccelerometer>(Microsoft.Maui.Devices.Sensors.Accelerometer.Default);
            builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
            builder.Services.AddSingleton<IShakeDetectionService, ShakeDetectionService>();
            builder.Services.AddSingleton<IUiDispatcher, UiDispatcher>();
            builder.Services.AddSingleton<NetworkStatusService>();
            builder.Services.AddSingleton<Repositories.IIncidentRepository>(services =>
                new Repositories.IncidentRepository(Path.Combine(FileSystem.Current.AppDataDirectory, "inspections.db3"),
                    services.GetRequiredService<ILogger<Repositories.IncidentRepository>>()));
            builder.Services.AddTransient<IncidentViewModel>();
            builder.Services.AddTransient<IncidentPage>();
            builder.Services.AddTransient<InspectionsViewModel>();
            builder.Services.AddTransient<InspectionsPage>();
            builder.Services.AddTransient<InspectionDetailViewModel>();
            builder.Services.AddTransient<InspectionDetailPage>();
            builder.Services.AddSingleton<ThemeService>();
            builder.Services.AddSingleton<DeepLinkService>();
            builder.Services.AddSingleton<Microsoft.Maui.Networking.IConnectivity>(Microsoft.Maui.Networking.Connectivity.Current);
            builder.Services.AddSingleton<HttpClient>(services =>
                ((AuthenticationApi)services.GetRequiredService<IAuthenticationApi>()).Client);
            builder.Services.AddSingleton<SyncService>();
            builder.Services.AddSingleton<ExceptionDiagnosticsService>();
            builder.Services.AddSingleton<CrashReportingService>();
            builder.Services.AddSingleton(new LocalLogService(logDirectory));
            builder.Services.AddTransient<LogsViewModel>();
            builder.Services.AddTransient<LogsPage>();
            builder.Services.AddTransient<SettingsViewModel>();
            builder.Services.AddTransient<SettingsPage>();
            builder.Services.AddTransient<StudentViewModel>();
            builder.Services.AddTransient<StudentDetailViewModel>();
            builder.Services.AddTransient<MainPage>();
            builder.Services.AddTransient<StudentDetailPage>();
            builder.Services.AddTransient<AppShell>();

            var app = builder.Build();
            app.Services.GetRequiredService<ILogger<App>>().LogInformation(
                "Application started. Log directory: {LogDirectory}", logDirectory);
            return app;
        }
    }
}
