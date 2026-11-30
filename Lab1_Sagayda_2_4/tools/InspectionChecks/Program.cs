using Lab1_Sagayda_2_4.Models;
using Lab1_Sagayda_2_4.Repositories;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Devices.Sensors;
using System.Reflection;
using SQLite;

var dir = Path.Combine(AppContext.BaseDirectory,"test-data",Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
var path = Path.Combine(dir,"inspections.db3"); var photo = Path.Combine(dir,"test.jpg"); await File.WriteAllBytesAsync(photo,new byte[]{1,2,3});
var count = 0;
void Check(bool ok,string label) { if(!ok) throw new Exception(label); count++; Console.WriteLine("PASS: " + label); }
var repository = new InspectionRepository(path,NullLogger<InspectionRepository>.Instance);
var initial = await Task.WhenAll(Enumerable.Range(0,8).Select(_=>repository.GetAllAsync()));
Check(initial.All(x=>x.Count==0),"Concurrent initialization preserves empty database");
var item = new WagonInspection {WagonNumber="12345678",DefectDescription="Дефект",PhotoPath=photo,Latitude=50.4501,Longitude=30.5234,AccuracyMeters=12,LocationTimestampUtc=DateTime.UtcNow};
await repository.SaveAsync(item);
var reopened = new InspectionRepository(path,NullLogger<InspectionRepository>.Instance);
var found = await reopened.GetAsync(item.Id);
Check(found is not null && found.WagonNumber==item.WagonNumber && found.DefectDescription==item.DefectDescription,"Inspection persists across repository recreation");
Check(found!.PhotoPath==photo && found.HasPhoto && found.Latitude==50.4501 && found.Longitude==30.5234,"Photo path and exact coordinates persist");
using(var db = new SQLiteConnection(path)) Check(db.ExecuteScalar<int>("SELECT COUNT(*) FROM pragma_table_info('WagonInspections') WHERE upper(type)='BLOB'")==0,"No photo bytes stored in SQLite");
try { await repository.SaveAsync(item); throw new Exception("Duplicate accepted"); } catch(SQLiteException) {}
Check((await reopened.GetAllAsync()).Count==1,"Duplicate draft Id cannot insert twice");
foreach(var bad in new[]{new WagonInspection {WagonNumber="A",DefectDescription="D",PhotoPath=photo,Latitude=91,Longitude=0},new WagonInspection {WagonNumber="A",DefectDescription="D",PhotoPath=photo},new WagonInspection {WagonNumber="A",DefectDescription="D",PhotoPath="missing",Latitude=0,Longitude=0}})
{ try{await repository.SaveAsync(bad);throw new Exception("Invalid inspection accepted");}catch(ArgumentException){} }
Check((await repository.GetAllAsync()).Count==1,"Invalid coordinates, absent position and missing photo rejected without mutation");
var permissions = new Permission();
var geo = DispatchProxy.Create<IGeolocation,GeoProxy>(); var proxy=(GeoProxy)(object)geo;
var fresh=new Location(50,30){Timestamp=DateTimeOffset.UtcNow,Accuracy=20};
proxy.Read = ()=>Task.FromResult<Location?>(fresh);
var location = new DeviceLocationService(geo,permissions,NullLogger<DeviceLocationService>.Instance);
var reading=await location.GetCurrentAsync(CancellationToken.None);
Check(!reading.IsCached && reading.Latitude==50 && permissions.Requests==1,"Fresh position requested after permission");
permissions.Granted=false;var calls=proxy.Calls;
try{await location.GetCurrentAsync(CancellationToken.None);throw new Exception("Denied permission ignored");}catch(DeviceActionException){}
Check(proxy.Calls==calls,"Permission denial prevents geolocation API call");
permissions.Granted=true;proxy.Read=()=>Task.FromResult<Location?>(null);proxy.Last=fresh;
Check((await location.GetCurrentAsync(CancellationToken.None)).IsCached,"Recent last-known position explicitly marked cached");
proxy.Last=new Location(50,30){Timestamp=DateTimeOffset.UtcNow.AddHours(-1)};
try{await location.GetCurrentAsync(CancellationToken.None);throw new Exception("Stale cache accepted");}catch(DeviceActionException){}
Check(true,"Stale last-known position rejected");
proxy.Read=()=>throw new FeatureNotEnabledException();
try{await location.GetCurrentAsync(CancellationToken.None);throw new Exception("Disabled GPS ignored");}catch(FeatureNotEnabledException){}
Check(true,"Disabled GPS preserved as specific actionable failure");
proxy.Read=()=>Task.FromResult<Location?>(fresh);
try{await location.GetCurrentAsync(new CancellationToken(true));throw new Exception("Cancellation ignored");}catch(OperationCanceledException){}
Check(true,"Canceled request cannot return coordinates");
WagonInspection Point(double lat,double lon) => new() { Latitude=lat,Longitude=lon };
Check(InspectionMapViewportCalculator.Calculate(Array.Empty<WagonInspection>()) is null,"Empty map has no viewport");
Check(InspectionMapViewportCalculator.Calculate(new[]{Point(91,0),new WagonInspection()}) is null,"Invalid and missing coordinates excluded from map");
var zero = InspectionMapViewportCalculator.Calculate(new[]{Point(0,0)})!;
Check(zero.Latitude==0 && zero.Longitude==0 && zero.RadiusMeters==500,"Zero coordinates are valid and single marker has usable zoom");
var dateline = InspectionMapViewportCalculator.Calculate(new[]{Point(0,179.9),Point(0,-179.9)})!;
Check(Math.Abs(Math.Abs(dateline.Longitude)-180)<0.01 && dateline.RadiusMeters<30000,"Markers across date line share local viewport rather than world zoom");
var normal = InspectionMapViewportCalculator.Calculate(new[]{Point(50,30),Point(50.1,30.1)})!;
Check(Math.Abs(normal.Latitude-50.05)<0.001 && Math.Abs(normal.Longitude-30.05)<0.001 && normal.RadiusMeters>500,"Multiple markers determine map center and radius");
var polar = InspectionMapViewportCalculator.Calculate(new[]{Point(90,0),Point(-90,180)})!;
Check(double.IsFinite(polar.RadiusMeters) && polar.RadiusMeters<=20000000 && Math.Abs(polar.Latitude)<=85,"Polar/global coordinates produce bounded viewport");
var renderer = new LeafletMapDocument();
var attack = new WagonInspection {WagonNumber="123",DefectDescription="</script><script>window.pwned=true</script>",Latitude=50,Longitude=30};
var html = renderer.Render(new[]{new InspectionPinItem(attack)},InspectionMapViewportCalculator.Calculate(new[]{attack}));
Check(!html.Contains(attack.DefectDescription) && html.Contains("\\u003C/script\\u003E"),"Inspection text cannot break out of embedded JSON script");
Check(html.Contains("https://tile.openstreetmap.org/{z}/{x}/{y}.png") && html.Contains("OpenStreetMap</a> contributors"),"OSM HTTPS tiles retain visible copyright attribution");
Check(!html.Contains("__MAP_DATA__") && !html.Contains("__LEAFLET_JS__") && !html.Contains("__LEAFLET_CSS__"),"Leaflet assets and payload bundled without CDN dependency");
var emptyHtml = renderer.Render(Array.Empty<InspectionPinItem>(),null);
Check(emptyHtml.Contains("\"Points\":[]"),"Empty collection produces valid map payload");
var preview = new[]{Point(37.421998,-122.084),Point(37.424,-122.080)};
preview[0].WagonNumber="123";preview[0].DefectDescription="Пошкоджене покриття";
preview[1].WagonNumber="456";preview[1].DefectDescription="Тестовий акт";
await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory,"leaflet-preview.html"),renderer.Render(preview.Select(x=>new InspectionPinItem(x)),InspectionMapViewportCalculator.Calculate(preview)));
Console.WriteLine($"All {count} inspection/map checks passed.");


sealed class Permission : IPermissionService
{
 public bool Granted=true;public int Requests;
 public Task<bool> EnsureAsync<T>(string text) where T:Permissions.BasePermission,new(){Requests++;return Task.FromResult(Granted);}
}
public class GeoProxy : DispatchProxy
{
 public Func<Task<Location?>> Read = ()=>Task.FromResult<Location?>(null);public Location? Last;public int Calls;
 protected override object? Invoke(MethodInfo? method,object?[]? args)
 {
  if(method?.Name=="GetLocationAsync"){Calls++;return Read();}
  if(method?.Name=="GetLastKnownLocationAsync")return Task.FromResult(Last);
  throw new NotSupportedException(method?.Name);
 }
}
