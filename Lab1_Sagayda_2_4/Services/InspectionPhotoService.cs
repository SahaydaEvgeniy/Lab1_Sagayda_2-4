using Microsoft.Maui.Media;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Services;

public interface IInspectionPhotoService
{
    Task<string?> GetPhotoAsync(bool capture);
}

public sealed class InspectionPhotoService(IMediaPicker picker, IPermissionService permissions,
    ILogger<InspectionPhotoService> logger) : IInspectionPhotoService
{
    public async Task<string?> GetPhotoAsync(bool capture)
    {
        if (capture)
        {
            if (!picker.IsCaptureSupported)
                throw new FeatureNotSupportedException("Камера недоступна. Оберіть фото з галереї.");
            if (!await permissions.EnsureAsync<Permissions.Camera>("Камера потрібна для фотофіксації дефекту вагона."))
                throw new DeviceActionException("Доступ до камери не надано. Дозвольте його в налаштуваннях Android або оберіть фото з галереї.");
        }
        var result = await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (capture) return await picker.CapturePhotoAsync(new MediaPickerOptions { Title = "Фото дефекту вагона" });
            var selected = await picker.PickPhotosAsync(new MediaPickerOptions { Title = "Оберіть фото дефекту", SelectionLimit = 1 });
            return selected.FirstOrDefault();
        });
        if (result is null)
        {
            logger.LogInformation("Inspection photo selection canceled; capture: {Capture}", capture);
            return null;
        }
        var directory = Path.Combine(FileSystem.Current.AppDataDirectory, "inspection-photos");
        Directory.CreateDirectory(directory);
        var extension = Path.GetExtension(result.FileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".heic" or ".heif")) extension = ".jpg";
        var target = Path.Combine(directory, Guid.NewGuid().ToString("N") + extension);
        var temporary = target + ".partial";
        try
        {
            await using (var source = await result.OpenReadAsync())
            await using (var destination = File.Create(temporary))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer)) > 0)
                {
                    total += read;
                    if (total > 25 * 1024 * 1024) throw new DeviceActionException("Фото завелике. Оберіть зображення розміром до 25 МБ.");
                    await destination.WriteAsync(buffer.AsMemory(0, read));
                }
                if (total == 0) throw new DeviceActionException("Файл фото порожній. Оберіть інше зображення.");
            }
            File.Move(temporary, target);
            logger.LogInformation("Inspection photo copied to application storage");
            return target;
        }
        catch { if (File.Exists(temporary)) File.Delete(temporary); throw; }
    }
}
