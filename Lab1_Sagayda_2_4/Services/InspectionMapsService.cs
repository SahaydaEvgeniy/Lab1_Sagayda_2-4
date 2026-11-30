using Lab1_Sagayda_2_4.Models;
using Microsoft.Maui.ApplicationModel;

namespace Lab1_Sagayda_2_4.Services;

public interface IInspectionMapsService
{
    Task OpenExternalAsync(WagonInspection inspection);
}

public sealed class InspectionMapsService(IMap map) : IInspectionMapsService
{
    public Task OpenExternalAsync(WagonInspection inspection)
    {
        if (!inspection.HasLocation) throw new ArgumentException("Акт не має коректних координат.");
        return map.OpenAsync(inspection.Latitude!.Value, inspection.Longitude!.Value,
            new MapLaunchOptions { Name = $"Огляд вагона {inspection.WagonNumber}" });
    }
}
