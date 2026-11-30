using System.ComponentModel;
using Lab1_Sagayda_2_4.Models;
using Lab1_Sagayda_2_4.Repositories;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.ViewModels;

public sealed class InspectionDetailViewModel(IInspectionRepository repository, ILogger<InspectionDetailViewModel> logger)
    : INotifyPropertyChanged, IQueryAttributable
{
    private Guid _id;
    public WagonInspection? Inspection { get; private set; }
    public string StatusMessage { get; private set; } = string.Empty;
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("InspectionId", out var value) && value is Guid id) _id = id;
    }
    public async Task LoadAsync()
    {
        try
        {
            Inspection = await repository.GetAsync(_id);
            StatusMessage = Inspection is null ? "Акт не знайдено." : Inspection.HasPhoto ? string.Empty : "Файл фото відсутній на пристрої.";
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load inspection details");
            StatusMessage = "Не вдалося відкрити акт. Поверніться до списку та спробуйте ще раз.";
        }
        PropertyChanged?.Invoke(this, new(nameof(Inspection)));
        PropertyChanged?.Invoke(this, new(nameof(StatusMessage)));
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}
