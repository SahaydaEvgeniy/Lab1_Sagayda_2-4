using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Lab1_Sagayda_2_4.Models;
using Lab1_Sagayda_2_4.Repositories;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Extensions.Logging;
namespace Lab1_Sagayda_2_4.ViewModels;
public sealed class IncidentViewModel : INotifyPropertyChanged, IQueryAttributable
{
    private readonly IIncidentRepository _repository;
    private readonly AuthorizationService _authorization;
    private readonly ILogger<IncidentViewModel> _logger;
    private Guid _draftId=Guid.NewGuid();
    private string _description=string.Empty;
    private string _wagonNumber=string.Empty;
    private bool _fromShake;
    public string Description {get=>_description;set{_description=value;Notify(nameof(Description));((Command)SaveCommand).ChangeCanExecute();}}
    public string WagonNumber {get=>_wagonNumber;set{_wagonNumber=value;Notify(nameof(WagonNumber));}}
    public string OriginText => _fromShake ? "Струшування виявлено — опишіть інцидент і збережіть повідомлення." : "Нове повідомлення про інцидент";
    public bool CanCreate=>_authorization.CanManageStudents;
    public bool IsBusy {get;private set;}
    public string StatusMessage {get;private set;}=string.Empty;
    public ObservableCollection<IncidentReport> Reports {get;}=new();
    public ICommand SaveCommand {get;}
    public IncidentViewModel(IIncidentRepository repository,AuthorizationService authorization,ILogger<IncidentViewModel> logger)
    {
        _repository=repository;_authorization=authorization;_logger=logger;
        SaveCommand=new Command(async()=>await RunAsync(async()=>
        {
            if(!await _authorization.RequireAdministratorAsync())return;
            if(string.IsNullOrWhiteSpace(Description))return;
            await _repository.SaveAsync(new IncidentReport{Id=_draftId,WagonNumber=WagonNumber.Trim(),Description=Description.Trim(),Source=_fromShake?"Shake":"Manual"});
            _draftId=Guid.NewGuid();Description=string.Empty;
            StatusMessage="Повідомлення про інцидент збережено на пристрої.";
            await ReloadAsync();
        }),()=>!IsBusy&&CanCreate&&!string.IsNullOrWhiteSpace(Description));
    }
    public void ApplyQueryAttributes(IDictionary<string,object> query)
    {
        _fromShake=query.TryGetValue("OpenedByShake",out var value)&&value is true;
        if(query.TryGetValue("WagonNumber",out var number)&&number is string text)WagonNumber=text;
        Notify(nameof(OriginText));
    }
    public Task LoadAsync()=>RunAsync(ReloadAsync);
    private async Task ReloadAsync()
    {
        var items=await _repository.GetAllAsync();Reports.Clear();foreach(var item in items)Reports.Add(item);
    }
    private async Task RunAsync(Func<Task> operation)
    {
        if(IsBusy)return;IsBusy=true;StatusMessage=string.Empty;Refresh();
        try{await operation();}
        catch(Exception ex){_logger.LogError(ex,"Incident operation failed");StatusMessage="Не вдалося зберегти або завантажити інциденти. Повторіть спробу.";}
        finally{IsBusy=false;Refresh();}
    }
    private void Refresh(){Notify(nameof(IsBusy));Notify(nameof(StatusMessage));((Command)SaveCommand).ChangeCanExecute();}
    private void Notify(string name)=>PropertyChanged?.Invoke(this,new(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}
