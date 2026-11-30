using System.ComponentModel;
using Microsoft.Maui.Networking;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public interface IUiDispatcher { void Post(Action action); }
public sealed class UiDispatcher : IUiDispatcher
{
    public void Post(Action action) => MainThread.BeginInvokeOnMainThread(action);
}

public sealed class NetworkStatusService : INotifyPropertyChanged, IDisposable
{
    private readonly IConnectivity _connectivity;
    private readonly IUiDispatcher _dispatcher;
    private readonly ILogger<NetworkStatusService> _logger;
    private bool _started;
    public NetworkAccess Access { get; private set; }
    public bool IsOffline => Access is not (NetworkAccess.Internet or NetworkAccess.Local);
    public string ConnectionText { get; private set; } = string.Empty;
    public NetworkStatusService(IConnectivity connectivity, IUiDispatcher dispatcher, ILogger<NetworkStatusService> logger)
    {
        _connectivity = connectivity; _dispatcher = dispatcher; _logger = logger;
        Update(connectivity.NetworkAccess, connectivity.ConnectionProfiles);
    }
    public void Start()
    {
        if (_started) return;
        _started = true; _connectivity.ConnectivityChanged += OnChanged;
        _dispatcher.Post(() => { if (_started) Update(_connectivity.NetworkAccess, _connectivity.ConnectionProfiles); });
    }
    public void Stop()
    {
        if (!_started) return;
        _started = false; _connectivity.ConnectivityChanged -= OnChanged;
    }
    private void OnChanged(object? sender, ConnectivityChangedEventArgs args)
    {
        if (!_started) return;
        var profiles = args.ConnectionProfiles.ToArray();
        _dispatcher.Post(() => { if (_started) Update(args.NetworkAccess, profiles); });
    }
    private void Update(NetworkAccess access, IEnumerable<ConnectionProfile> profiles)
    {
        Access = access;
        var names = profiles.Select(profile => profile switch
        {
            ConnectionProfile.WiFi => "Wi-Fi", ConnectionProfile.Cellular => "мобільна мережа",
            ConnectionProfile.Ethernet => "Ethernet", ConnectionProfile.Bluetooth => "Bluetooth", _ => "інше з’єднання"
        }).Distinct().ToArray();
        var suffix = names.Length > 0 ? $" ({string.Join(", ",names)})" : "";
        ConnectionText = access switch
        {
            NetworkAccess.Internet => "Мережа: онлайн" + suffix,
            NetworkAccess.Local => "Мережа: лише локальний доступ" + suffix,
            NetworkAccess.ConstrainedInternet => "Мережа: обмежений доступ — потрібна авторизація" + suffix,
            NetworkAccess.None => "Офлайн — зміни зберігаються на пристрої.",
            _ => "Мережа: стан з’єднання невідомий."
        };
        _logger.LogInformation("Network status updated: {NetworkAccess}", access);
        foreach (var property in new[]{nameof(Access),nameof(IsOffline),nameof(ConnectionText)})
            PropertyChanged?.Invoke(this,new(property));
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Dispose() => Stop();
}
