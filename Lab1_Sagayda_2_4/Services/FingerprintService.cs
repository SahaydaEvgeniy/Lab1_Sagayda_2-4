namespace Lab1_Sagayda_2_4.Services;

public interface IFingerprintService
{
    Task<bool> AuthenticateAsync(CancellationToken cancellationToken);
}

public sealed class UnsupportedFingerprintService : IFingerprintService
{
    public Task<bool> AuthenticateAsync(CancellationToken cancellationToken) =>
        throw new NotSupportedException("Вхід за відбитком налаштовано для Android. Скористайтеся паролем.");
}
