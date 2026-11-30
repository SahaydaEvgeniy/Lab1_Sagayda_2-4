using Microsoft.Maui.Devices.Sensors;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public interface IShakeDetectionService
{
    bool IsMonitoring { get; }
    string StatusMessage { get; }
    bool Start();
    void Stop();
    event EventHandler? ShakeDetected;
}

public sealed class ShakeDetectionService(IAccelerometer accelerometer, TimeProvider clock,
    ILogger<ShakeDetectionService> logger) : IShakeDetectionService
{
    private readonly object _gate = new();
    private bool _subscribed;
    private DateTimeOffset? _lastShake;
    public bool IsMonitoring => _subscribed && accelerometer.IsMonitoring;
    public string StatusMessage { get; private set; } = "Виявлення струшування зупинено.";
    public event EventHandler? ShakeDetected;
    public bool Start()
    {
        lock (_gate)
        {
            if (_subscribed) return IsMonitoring;
            if (!accelerometer.IsSupported)
            {
                StatusMessage = "Акселерометр недоступний. Для інциденту скористайтеся кнопкою.";
                logger.LogInformation("Shake detection unavailable: accelerometer unsupported"); return false;
            }
            if (accelerometer.IsMonitoring)
            {
                StatusMessage = "Сенсор зайнятий. Для інциденту скористайтеся кнопкою."; return false;
            }
            try
            {
                accelerometer.ShakeDetected += OnShake;
                _subscribed = true;
                accelerometer.Start(SensorSpeed.Game);
                StatusMessage = "Струсніть пристрій, щоб відкрити повідомлення про інцидент.";
                logger.LogInformation("Shake detection started"); return true;
            }
            catch (Exception ex)
            {
                accelerometer.ShakeDetected -= OnShake; _subscribed = false;
                StatusMessage = "Не вдалося запустити сенсор. Скористайтеся кнопкою інциденту.";
                logger.LogWarning(ex, "Shake detection could not start"); return false;
            }
        }
    }
    public void Stop()
    {
        lock (_gate)
        {
            if (!_subscribed) return;
            accelerometer.ShakeDetected -= OnShake; _subscribed = false;
            try { if (accelerometer.IsMonitoring) accelerometer.Stop(); }
            catch (Exception ex) { logger.LogWarning(ex, "Accelerometer stop failed"); }
            StatusMessage = "Виявлення струшування зупинено.";
            logger.LogInformation("Shake detection stopped; handler detached");
        }
    }
    private void OnShake(object? sender, EventArgs args)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            if (!_subscribed || (_lastShake is { } last && now-last < TimeSpan.FromSeconds(3))) return;
            _lastShake = now;
        }
        logger.LogInformation("Device shake detected");
        ShakeDetected?.Invoke(this, EventArgs.Empty);
    }
}
