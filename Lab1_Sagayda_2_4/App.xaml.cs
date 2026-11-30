using Lab1_Sagayda_2_4.Services;
using Lab1_Sagayda_2_4.ViewModels;
using Lab1_Sagayda_2_4.Views;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4;

public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly ISessionService _session;
    private readonly DeepLinkService _links;
    private readonly SyncService _sync;
    private readonly NetworkStatusService _network;
    private readonly ILogger<App> _logger;
    private Window? _window;
    private AppShell? _shell;
    private bool _closing;
    private readonly IDispatcherTimer _expiryTimer;

    public App(IServiceProvider services, ISessionService session, ThemeService themeService,
        DeepLinkService links, SyncService sync, ILogger<App> logger, NetworkStatusService network)
    {
        InitializeComponent();
        _services = services;
        _session = session;
        _links = links;
        _sync = sync;
        _network = network;
        _logger = logger;
        UserAppTheme = themeService.SelectedTheme;
        _session.Changed += OnSessionChanged;
        _expiryTimer = Dispatcher.CreateTimer();
        _expiryTimer.Interval = TimeSpan.FromSeconds(15);
        _expiryTimer.Tick += (_, _) =>
        {
            if (_session.CurrentRole is not null && !_session.IsAuthenticated) _session.End();
        };
    }

    protected override void OnAppLinkRequestReceived(Uri uri)
    {
        base.OnAppLinkRequestReceived(uri);
        _links.ReceiveLink(uri);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        _window = new Window(_services.GetRequiredService<LoginPage>());
        _window.Created += (_, _) =>
        {
            _expiryTimer.Start();
            _network.Start();
            _ = InitializeDatabaseAsync();
        };
        _window.Stopped += (_, _) =>
        {
            if (_shell?.CurrentPage?.BindingContext is StudentDetailViewModel details) details.SaveDraft();
            if (_shell?.CurrentPage?.BindingContext is InspectionsViewModel inspections) { inspections.DeactivateSensors(); inspections.CancelLocation(); }
        };
        _window.Resumed += (_, _) =>
        {
            if (!_session.IsAuthenticated)
            {
                if (_session.CurrentRole is not null) _session.End();
                return;
            }
            if (_shell?.CurrentPage?.BindingContext is StudentDetailViewModel details) details.RestoreDraft();
            if (_shell?.CurrentPage?.BindingContext is InspectionsViewModel inspections) inspections.ActivateSensors();
            _ = _sync.SynchronizeAsync();
        };
        _window.Destroying += (_, _) =>
        {
            _closing = true;
            if (_shell?.CurrentPage?.BindingContext is InspectionsViewModel inspections) inspections.DeactivateSensors();
            _services.GetRequiredService<IShakeDetectionService>().Stop();
            _sync.Stop();
            _network.Stop();
            _expiryTimer.Stop();
            _session.Changed -= OnSessionChanged;
            _links.ResetShell();
        };
        return _window;
    }

    private void OnSessionChanged(object? sender, EventArgs args) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (_window is null || _closing) return;
        if (_session.IsAuthenticated)
        {
            _shell = _services.GetRequiredService<AppShell>();
            _window.Page = _shell;
            _sync.Start();
        }
        else
        {
            _sync.Stop();
            _links.ResetShell();
            var state = _services.GetRequiredService<IAppStateService>();
            state.StudentDraft = null;
            state.Students.Clear();
            _shell = null;
            _window.Page = _services.GetRequiredService<LoginPage>();
        }
    });

    private async Task InitializeDatabaseAsync()
    {
        try { await _services.GetRequiredService<Repositories.IStudentRepository>().InitializeAsync(); }
        catch (Exception ex) { _logger.LogError(ex, "Local database initialization failed"); }
    }
}
