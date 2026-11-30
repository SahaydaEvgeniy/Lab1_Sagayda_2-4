using Lab1_Sagayda_2_4.Models;
using Lab1_Sagayda_2_4.Repositories;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Networking;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

var checks=0;
void Check(bool value,string text){if(!value)throw new Exception(text);checks++;Console.WriteLine("PASS: "+text);}
var sensor=new Sensor();var clock=new Clock();var shake=new ShakeDetectionService(sensor,clock,NullLogger<ShakeDetectionService>.Instance);
var detected=0;shake.ShakeDetected+=(_,_)=>detected++;
Check(shake.Start()&&shake.Start()&&sensor.Starts==1&&sensor.Subscribers==1,"Repeated appearing starts sensor and attaches handler once");
sensor.Raise();sensor.Raise();Check(detected==1,"Shake burst debounced");
clock.Now=clock.Now.AddSeconds(4);sensor.Raise();Check(detected==2,"New shake accepted after cooldown");
shake.Stop();shake.Stop();sensor.Raise();Check(sensor.Stops==1&&sensor.Subscribers==0&&!shake.IsMonitoring&&detected==2,"Disappearing detaches handler and stops sensor once");
clock.Now=clock.Now.AddSeconds(4);Check(shake.Start(),"Sensor can restart after page resume");shake.Stop();
var absent=new Sensor{IsSupported=false};var unsupported=new ShakeDetectionService(absent,clock,NullLogger<ShakeDetectionService>.Instance);
Check(!unsupported.Start()&&absent.Subscribers==0&&absent.Starts==0,"Unsupported sensor never starts");
var busy=new Sensor{IsMonitoring=true};var busyService=new ShakeDetectionService(busy,clock,NullLogger<ShakeDetectionService>.Instance);
Check(!busyService.Start(),"Already monitored sensor not stolen");busyService.Stop();Check(busy.Stops==0,"Unowned sensor not stopped");
var failing=new Sensor{FailStart=true};var failure=new ShakeDetectionService(failing,clock,NullLogger<ShakeDetectionService>.Instance);
Check(!failure.Start()&&failing.Subscribers==0,"Failed start rolls back subscription");
var network=new Network();var dispatcher=new ImmediateDispatcher();var status=new NetworkStatusService(network,dispatcher,NullLogger<NetworkStatusService>.Instance);
status.Start();status.Start();Check(network.Subscribers==1,"Network observer subscribes only once");
network.Raise(NetworkAccess.None);Check(status.IsOffline&&status.ConnectionText.Contains("Офлайн")&&dispatcher.Posts>0,"Offline indicator updated through UI dispatcher");
network.Raise(NetworkAccess.Local);Check(!status.IsOffline&&status.ConnectionText.Contains("локальний"),"Local-only connection identified separately");
network.Raise(NetworkAccess.Internet);Check(status.ConnectionText.Contains("Wi-Fi"),"Online indicator includes connection type");
status.Stop();var text=status.ConnectionText;network.Raise(NetworkAccess.None);
Check(network.Subscribers==0&&status.ConnectionText==text,"Network observer stops delivering after dispose/stop");
var queue=new QueueRepository();queue.Add();var net=new Network();var handler=new Handler();var session=new SessionService();session.Start("admin",UserRole.Administrator,DateTimeOffset.UtcNow.AddHours(1));
using var sync=new SyncService(queue,new HttpClient(handler){BaseAddress=new Uri("https://localhost/")},net,NullLogger<SyncService>.Instance,session,new Auth(),dispatcher);
sync.Start();Check(handler.Calls==0&&await queue.GetPendingChangeCountAsync()==1,"Offline start retains queue without HTTP");
net.Raise(NetworkAccess.Internet);
var deadline=DateTime.UtcNow.AddSeconds(5);
while(await queue.GetPendingChangeCountAsync()!=0){if(DateTime.UtcNow>deadline)throw new TimeoutException();await Task.Delay(10);}
Check(handler.Calls==1&&handler.Bearer=="test-token"&&sync.PendingChangeCount==0,"Connection restoration automatically sends and acknowledges queue with Bearer");
sync.Stop();queue.Add();net.Raise(NetworkAccess.Internet);await Task.Delay(20);
Check(handler.Calls==1&&await queue.GetPendingChangeCountAsync()==1,"Stopped synchronization ignores connectivity events");
var studentSession=new SessionService();studentSession.Start("student",UserRole.Student,DateTimeOffset.UtcNow.AddHours(1));
using var denied=new SyncService(queue,new HttpClient(handler){BaseAddress=new Uri("https://localhost/")},net,NullLogger<SyncService>.Instance,studentSession,new Auth(),dispatcher);
await denied.SynchronizeAsync();Check(handler.Calls==1&&await queue.GetPendingChangeCountAsync()==1,"Student cannot send queued administrator operations");
var folder=Path.Combine(AppContext.BaseDirectory,"test-data",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);var db=Path.Combine(folder,"inspections.db3");
var repo=new IncidentRepository(db,NullLogger<IncidentRepository>.Instance);
var report=new IncidentReport{WagonNumber="123",Description="Тестовий інцидент",Source="Shake"};await repo.SaveAsync(report);
var reopened=new IncidentRepository(db,NullLogger<IncidentRepository>.Instance);var reports=await reopened.GetAllAsync();
Check(reports.Count==1&&reports[0].Id==report.Id&&reports[0].Source=="Shake"&&reports[0].Description==report.Description,"Incident and shake origin survive repository recreation");
try{await reopened.SaveAsync(new IncidentReport{Description=" ",Source="Shake"});throw new Exception("Invalid report accepted");}catch(ArgumentException){}
Check((await repo.GetAllAsync()).Count==1,"Invalid incident cannot mutate database");
Console.WriteLine($"All {checks} lifecycle/network/incident checks passed.");

sealed class Clock:TimeProvider{public DateTimeOffset Now=DateTimeOffset.UtcNow;public override DateTimeOffset GetUtcNow()=>Now;}
sealed class Sensor:IAccelerometer
{
 public bool IsSupported{get;set;}=true;public bool IsMonitoring{get;set;}public bool FailStart;public int Starts,Stops;private EventHandler? _shake;public int Subscribers=>_shake?.GetInvocationList().Length??0;
 public event EventHandler? ShakeDetected{add=>_shake+=value;remove=>_shake-=value;}
 public event EventHandler<AccelerometerChangedEventArgs>? ReadingChanged { add{} remove{} }
 public void Start(SensorSpeed speed){Starts++;if(FailStart)throw new InvalidOperationException();IsMonitoring=true;}
 public void Stop(){Stops++;IsMonitoring=false;}public void Raise()=>_shake?.Invoke(this,EventArgs.Empty);
}
sealed class Network:IConnectivity
{
 public NetworkAccess NetworkAccess{get;private set;}=NetworkAccess.None;
 public IEnumerable<ConnectionProfile> ConnectionProfiles=>new[]{ConnectionProfile.WiFi};
 private EventHandler<ConnectivityChangedEventArgs>? _changed;public int Subscribers=>_changed?.GetInvocationList().Length??0;
 public event EventHandler<ConnectivityChangedEventArgs>? ConnectivityChanged{add=>_changed+=value;remove=>_changed-=value;}
 public void Raise(NetworkAccess access){NetworkAccess=access;_changed?.Invoke(this,new(access,ConnectionProfiles));}
}
sealed class ImmediateDispatcher:IUiDispatcher{public int Posts;public void Post(Action action){Posts++;action();}}
sealed class Auth:IAuthService
{
 public Task<string?> GetTokenAsync()=>Task.FromResult<string?>("test-token");public Task<bool> LoginAsync(string u,string p)=>throw new NotSupportedException();public Task LogoutAsync()=>Task.CompletedTask;
}
sealed class Handler:HttpMessageHandler
{
 public int Calls;public string? Bearer;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
 {
  Calls++;Bearer=request.Headers.Authorization?.Parameter;
  using var json=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var value=json.RootElement;
  return new(HttpStatusCode.OK){Content=JsonContent.Create(new{operationId=value.GetProperty("operationId").GetGuid(),studentId=value.GetProperty("studentId").GetGuid(),status="Applied",applied=true,duplicate=false})};
 }
}
sealed class QueueRepository:IStudentRepository
{
 readonly List<SyncQueueItem> _items=new();public void Add(){lock(_items)_items.Add(new(){StudentId=Guid.NewGuid(),Operation="Insert",PayloadJson="{}"});}
 public Task<int> GetPendingChangeCountAsync(){lock(_items)return Task.FromResult(_items.Count);}
 public Task<List<SyncQueueItem>> GetPendingChangesAsync(){lock(_items)return Task.FromResult(_items.ToList());}
 public Task<bool> AcknowledgeChangeAsync(Guid id){lock(_items)return Task.FromResult(_items.RemoveAll(x=>x.OperationId==id)>0);}
 public Task InitializeAsync()=>Task.CompletedTask;public Task<List<Student>> GetAllAsync()=>Task.FromResult(new List<Student>());public Task<Student?> GetByIdAsync(Guid id)=>Task.FromResult<Student?>(null);
 public Task<int> SaveAsync(Student s)=>throw new NotSupportedException();public Task<int> DeleteAsync(Student s)=>throw new NotSupportedException();
}
