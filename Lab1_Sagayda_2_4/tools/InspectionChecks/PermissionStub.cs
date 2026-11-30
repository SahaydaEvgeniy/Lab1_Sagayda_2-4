using Microsoft.Maui.ApplicationModel;
namespace Lab1_Sagayda_2_4.Services;
public interface IPermissionService
{
 Task<bool> EnsureAsync<TPermission>(string explanation) where TPermission : Permissions.BasePermission,new();
}
public sealed class DeviceActionException(string message) : Exception(message);
