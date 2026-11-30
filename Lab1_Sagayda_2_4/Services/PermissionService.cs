using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public interface IPermissionService
{
    Task<bool> EnsureAsync<TPermission>(string explanation)
        where TPermission : Permissions.BasePermission, new();
}

public sealed class PermissionService(ILogger<PermissionService> logger) : IPermissionService
{
    public Task<bool> EnsureAsync<TPermission>(string explanation)
        where TPermission : Permissions.BasePermission, new() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        var status = await Permissions.CheckStatusAsync<TPermission>();
        if (status == PermissionStatus.Granted) return true;
        if (Permissions.ShouldShowRationale<TPermission>() && Shell.Current is { } shell)
            await shell.DisplayAlertAsync("Потрібен дозвіл", explanation, "Зрозуміло");
        status = await Permissions.RequestAsync<TPermission>();
        if (status != PermissionStatus.Granted)
            logger.LogWarning("Device permission denied: {Permission}; status: {Status}", typeof(TPermission).Name, status);
        return status == PermissionStatus.Granted;
    });
}

public sealed class DeviceActionException(string message) : Exception(message);
