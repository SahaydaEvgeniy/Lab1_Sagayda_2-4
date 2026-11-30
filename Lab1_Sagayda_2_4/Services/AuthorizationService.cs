using Lab1_Sagayda_2_4.Models;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public sealed class AuthorizationService(ISessionService session, ILogger<AuthorizationService> logger)
{
    public bool CanManageStudents => session.IsInRole(UserRole.Administrator);

    public async Task<bool> RequireAdministratorAsync()
    {
        if (CanManageStudents) return true;
        logger.LogWarning("Administrator operation denied for current session");
        if (Shell.Current is { } shell)
            await shell.DisplayAlertAsync("Доступ заборонено", "Ця дія доступна лише адміністратору.", "OK");
        return false;
    }
}
