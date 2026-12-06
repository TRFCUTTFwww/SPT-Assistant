using System.Text.Json;
using Path=System.IO.Path;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;
namespace LocalGearMail;

internal static class DebugRaidSettlement {
 const string SecureKey="localMiscScavSecure";
 static string Home=>Path.Combine(AppContext.BaseDirectory,"user","mods","LocalGearMail","debug-raids");
 internal static JsonElement InventoryJson(PmcData profile,JsonUtil json){
  using var doc=JsonDocument.Parse(json.Serialize(profile)??throw new InvalidDataException("角色无法序列化。"));
  return JsonSerializer.SerializeToElement(doc.RootElement.EnumerateObject().Where(p=>
   p.Name.Equals("Inventory",StringComparison.OrdinalIgnoreCase)||p.Name.Equals("InsuredItems",StringComparison.OrdinalIgnoreCase))
   .ToDictionary(p=>p.Name,p=>p.Value.Clone()));
 }
 internal static DebugRaidSnapshot Capture(MongoId session,bool pmc,PmcData profile,JsonUtil json)=>
  new DebugRaidSnapshot(session.ToString(),"",pmc,InventoryJson(profile,json)).Validate(session.ToString(),"");
 internal static void Started(DebugRaidSnapshot snapshot,string server){
  if(string.IsNullOrEmpty(server))throw new InvalidDataException("调试战局未返回有效的战局标识。");
  (snapshot with{ServerId=server}).Write(Home);
 }
 internal static DebugRaidSnapshot? Find(MongoId session,EndLocalRaidRequestData request)=>
  string.IsNullOrEmpty(request.ServerId)?null:DebugRaidSnapshot.Read(Home,session.ToString(),request.ServerId);
 internal static bool Active(MongoId session)=>DebugRaidSnapshot.Active(Home,session.ToString())!=null;
 internal static void NormalStart(MongoId session)=>DebugRaidSnapshot.ClearActive(Home,session.ToString());
 internal static LatestDebugRaid? Outcome(DebugRaidSnapshot snapshot){
  var latest=LatestDebugRaid.Read(Home,snapshot.Session);
  return latest?.Entry.ServerId==snapshot.ServerId?latest:null;
 }
 static PmcData Copy(JsonElement profile,JsonUtil json)=>json.Deserialize<PmcData>(profile.GetRawText())??throw new InvalidDataException("调试战局库存快照无法还原。");
 internal static void Prepare(DebugRaidSnapshot snapshot,EndLocalRaidRequestData request,JsonUtil json){
  if(request.Results?.Profile?.Inventory==null)throw new InvalidDataException("调试结算缺少库存数据。");
  _=Copy(snapshot.Profile,json);
 }
 internal static async Task Complete(Task task,DebugRaidSnapshot snapshot,MongoId session,EndLocalRaidRequestData request,SaveServer saves,JsonUtil json){
  await task;if(snapshot.Settled)return;
  var full=saves.GetProfile(session)??throw new InvalidDataException("调试结算的角色已不存在。");
  var current=(snapshot.Pmc?full.CharacterData?.PmcData:full.CharacterData?.ScavData)??throw new InvalidDataException("调试结算的出战角色已不存在。");
  if(Outcome(snapshot)==null){
   bool recoverable=snapshot.Pmc||request.Results?.Result?.ToString() is "SURVIVED" or "RUNNER" or "TRANSIT";
   var outcome=recoverable?InventoryJson(current,json):JsonSerializer.SerializeToElement<object?>(null);
   new LatestDebugRaid(snapshot,outcome,DateTime.UtcNow.ToString("O")).Write(Home);
  }
  await Apply(snapshot.Profile,snapshot.Pmc,session,saves,json);
  (snapshot with{Settled=true}).Write(Home);
 }
 static async Task Apply(JsonElement inventory,bool pmc,MongoId session,SaveServer saves,JsonUtil json){
  new DebugRaidSnapshot(session.ToString(),"",pmc,inventory).Validate(session.ToString(),"");
  var entry=Copy(inventory,json);
  var full=saves.GetProfile(session)??throw new InvalidDataException("角色已不存在。");
  var current=(pmc?full.CharacterData?.PmcData:full.CharacterData?.ScavData)??throw new InvalidDataException("出战角色已不存在。");
  var oldInventory=current.Inventory;var oldInsurance=current.InsuredItems;
  bool hadSecure=full.ExtensionData?.TryGetValue(SecureKey,out _)==true;
  object? oldSecure=hadSecure?full.ExtensionData![SecureKey]:null;
  current.Inventory=entry.Inventory;current.InsuredItems=entry.InsuredItems;
  if(!pmc){full.ExtensionData??=[];full.ExtensionData[SecureKey]=ScavSecureRules.Capture(entry.Inventory!);}
  try{await saves.SaveProfileAsync(session,CancellationToken.None);}
  catch{
   current.Inventory=oldInventory;current.InsuredItems=oldInsurance;
   if(!pmc){if(hadSecure)full.ExtensionData![SecureKey]=oldSecure!;else full.ExtensionData?.Remove(SecureKey);}
   throw;
  }
 }
 internal static object RecoveryInfo(MongoId session){
  var latest=LatestDebugRaid.Read(Home,session.ToString());
  return new{available=latest is {Recovered:false}&&latest.Result.ValueKind==JsonValueKind.Object,
   ended=latest?.Ended??"",side=latest?.Entry.Pmc==false?"Scav":"PMC",serverId=latest?.Entry.ServerId??""};
 }
 internal static async Task RestoreLatest(MongoId session,string expectedServer,SaveServer saves,JsonUtil json){
  var latest=LatestDebugRaid.Read(Home,session.ToString())??throw new ArgumentException("没有最近一次调试结算快照。");
  if(latest.Entry.ServerId!=expectedServer)throw new ArgumentException("最近一次调试结算已改变，请刷新后重新确认。");
  if(latest.Recovered)throw new ArgumentException("这份调试结算库存已经恢复过。");
  if(latest.Result.ValueKind!=JsonValueKind.Object)throw new ArgumentException("最近一次调试局没有可恢复的撤离库存。");
  var current=(latest.Entry.Pmc?saves.GetProfile(session)?.CharacterData?.PmcData:saves.GetProfile(session)?.CharacterData?.ScavData)??throw new ArgumentException("目标角色不存在。");
  if(latest.BeforeRecovery==null){latest=latest with{BeforeRecovery=InventoryJson(current,json)};latest.Write(Home);}
  await Apply(latest.Result,latest.Entry.Pmc,session,saves,json);
  (latest with{Recovered=true}).Write(Home);
 }
 internal static bool AllowInsurance(MongoId __0,EndLocalRaidRequestData __2)=>Find(__0,__2)==null;
 internal static bool AllowTransfer(MongoId __0,EndLocalRaidRequestData __1)=>Find(__0,__1)==null;
 internal static bool AllowDeposit(MongoId __0,ref Task<int> __result){
  if(!Active(__0))return true;
  __result=Task.FromResult(0);return false;
 }
}
