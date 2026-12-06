using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LocalGearMail;

public sealed record DebugRaidSnapshot(string Session,string ServerId,bool Pmc,JsonElement Profile,bool Settled=false){
 public static string Key(string session,string server)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(session+"\n"+server)));
 public DebugRaidSnapshot Validate(string session,string server){
  if(Session!=session||ServerId!=server||Profile.ValueKind!=JsonValueKind.Object)
   throw new InvalidDataException("调试战局快照与当前战局不匹配。");
  var inventory=Field(Profile,"Inventory");
  if(inventory.ValueKind!=JsonValueKind.Object||Field(inventory,"Items").ValueKind!=JsonValueKind.Array)
   throw new InvalidDataException("调试战局的入局库存快照不完整，已阻止结算。");
  return this;
 }
 public static JsonElement Field(JsonElement value,string name){
  if(value.ValueKind==JsonValueKind.Object)foreach(var field in value.EnumerateObject())
   if(field.Name.Equals(name,StringComparison.OrdinalIgnoreCase))return field.Value;
  return default;
 }
 public void Write(string directory){
  Validate(Session,ServerId);Directory.CreateDirectory(directory);
  string path=Path.Combine(directory,Key(Session,"active")+".json"),temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllText(temporary,JsonSerializer.Serialize(this),new UTF8Encoding(false));
  File.Move(temporary,path,true);
 }
 public static DebugRaidSnapshot? Read(string directory,string session,string server){
  string path=Path.Combine(directory,Key(session,"active")+".json");
  if(!File.Exists(path))return null;
  var snapshot=JsonSerializer.Deserialize<DebugRaidSnapshot>(File.ReadAllText(path))??throw new InvalidDataException("调试战局快照无法读取，已阻止结算。");
  if(snapshot.Session!=session)throw new InvalidDataException("调试战局快照的角色不匹配。");
  return snapshot.ServerId!=server?null:snapshot.Validate(session,server);
 }
 public static DebugRaidSnapshot? Active(string directory,string session){
  string path=Path.Combine(directory,Key(session,"active")+".json");
  if(!File.Exists(path))return null;
  var snapshot=JsonSerializer.Deserialize<DebugRaidSnapshot>(File.ReadAllText(path))??throw new InvalidDataException("调试战局快照无法读取。");
  snapshot.Validate(session,snapshot.ServerId);return snapshot.Settled?null:snapshot;
 }
 public static void ClearActive(string directory,string session)=>File.Delete(Path.Combine(directory,Key(session,"active")+".json"));
}

public sealed record LatestDebugRaid(DebugRaidSnapshot Entry,JsonElement Result,string Ended,bool Recovered=false,JsonElement? BeforeRecovery=null){
 static string FileName(string directory,string session)=>Path.Combine(directory,DebugRaidSnapshot.Key(session,"latest")+".json");
 void Validate(string session){
  Entry.Validate(session,Entry.ServerId);
  if(Result.ValueKind==JsonValueKind.Object)(Entry with{Profile=Result}).Validate(session,Entry.ServerId);
  else if(Result.ValueKind!=JsonValueKind.Null)throw new InvalidDataException("调试结算库存快照无效。");
  if(BeforeRecovery is {} before)(Entry with{Profile=before}).Validate(session,Entry.ServerId);
 }
 public void Write(string directory){
  Validate(Entry.Session);Directory.CreateDirectory(directory);string path=FileName(directory,Entry.Session),temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllText(temporary,JsonSerializer.Serialize(this),new UTF8Encoding(false));File.Move(temporary,path,true);
 }
 public static LatestDebugRaid? Read(string directory,string session){
  string path=FileName(directory,session);if(!File.Exists(path))return null;
  var value=JsonSerializer.Deserialize<LatestDebugRaid>(File.ReadAllText(path))??throw new InvalidDataException("最近一次调试结算快照无法读取。");
  value.Validate(session);return value;
 }
}
