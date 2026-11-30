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
Console.WriteLine($"All {count} inspection checks passed.");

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
