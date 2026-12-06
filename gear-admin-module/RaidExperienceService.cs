using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HarmonyLib;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.InRaid;
using SPTarkov.Server.Core.Utils;
namespace LocalGearMail;

internal static class RaidExperienceService {
 const string Key="localLatestRaidExperience";
 internal sealed record Entry(string Server,string Profile,string ResultProfile,string Side,string Ended,int Original,int Earned,int[] LevelCosts);
 sealed record Pending(Entry Entry);
 static SaveServer saves=null!;
 internal static void Install(Harmony h,SaveServer server){
  saves=server;
  h.Patch(AccessTools.Method(typeof(LocationLifecycleService),"EndLocalRaidAsync"),prefix:new(typeof(RaidExperienceService),nameof(Before)),postfix:new(typeof(RaidExperienceService),nameof(After)));
 }
 static Dictionary<string,Entry> Entries(SptProfile full){
  if(full.ExtensionData?.TryGetValue(Key,out var value)!=true)return [];
  return JsonSerializer.Deserialize<Dictionary<string,Entry>>(JsonSerializer.Serialize(value))??[];
 }
 static void Before(LocationLifecycleService __instance,MongoId __0,EndLocalRaidRequestData __1,out Pending? __state){
  __state=null;var incoming=__1.Results?.Profile;
  if(incoming?.Info==null||incoming.Stats?.Eft?.TotalSessionExperience is not {} gained||gained<0||string.IsNullOrEmpty(__1.ServerId))return;
  var full=saves.GetProfile(__0);var pmc=full.CharacterData?.PmcData;var scav=full.CharacterData?.ScavData;
  string side=incoming.Id==pmc?.Id?"PMC":incoming.Id==scav?.Id?"Scav":"";
  if(side.Length==0)return;
  var helper=(ProfileHelper)AccessTools.Field(typeof(LocationLifecycleService),"<profileHelper>P").GetValue(__instance)!;
  var globals=(GlobalTable)AccessTools.Field(typeof(ProfileHelper),"<globalTable>P").GetValue(helper)!;
  string id=incoming.Id.ToString()??"";if(id.Length==0)return;
  __state=new(new(__1.ServerId,id,id,side,DateTime.UtcNow.ToString("O"),gained,gained,globals.Configuration.Exp.Level.ExperienceTable.Select(e=>e.Experience).ToArray()));
 }
 static void After(MongoId __0,Pending? __state,ref Task __result){if(__state!=null)__result=Complete(__result,__0,__state);}
 static async Task Complete(Task native,MongoId session,Pending pending){
  await native;
  var gate=GearMailService.SessionLock(session);await gate.WaitAsync();
  try{
   var full=saves.GetProfile(session);var entries=Entries(full);
   if(entries.TryGetValue(pending.Entry.Side,out var old)&&old.Server==pending.Entry.Server)return;
   var target=Profile(full,pending.Entry.Side);
   entries[pending.Entry.Side]=pending.Entry with{Profile=target.Id.ToString()??""};full.ExtensionData??=[];full.ExtensionData[Key]=entries;
   await saves.SaveProfileAsync(session,CancellationToken.None);
  }catch(Exception error){Console.Error.WriteLine("[LocalGearMail] Failed to persist latest raid experience: "+error);}
  finally{gate.Release();}
 }
 static PmcData Profile(SptProfile full,string side)=>(side=="Scav"?full.CharacterData?.ScavData:full.CharacterData?.PmcData)??throw new ArgumentException("目标角色不存在。");
 static string Revision(Entry entry,PmcData p)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{entry,total=p.Info?.Experience,profile=p.Id}))));
 internal static async ValueTask<string> Handle(CharacterDataRequest request,MongoId session,SptProfile full,HttpResponseUtil http,CancellationToken ct){
  if(request.Id is not ("PMC" or "Scav"))throw new ArgumentException("请选择 PMC 或 Scav。");
  string side=request.Id;var p=Profile(full,side);var entries=Entries(full);entries.TryGetValue(side,out var entry);
  if(request.Action=="raidExperienceSave"){
   if(full.InraidData?.Location is {Length:>0} location&&location is not ("none" or "hideout"))throw new ArgumentException("请先完成战局结算。");
   if(entry==null||entry.Profile!=p.Id.ToString())throw new ArgumentException("本次结算角色已改变，请刷新。");
   if(request.Revision!=Revision(entry,p))throw new ArgumentException("结算经验或角色经验已改变，请刷新后再保存。");
   int earned=RaidExperienceRules.Read(request.Value);int total=RaidExperienceRules.Total(p.Info!.Experience??0,entry.Earned,earned);
   int oldTotal=p.Info.Experience??0,oldLevel=p.Info.Level??1;
   int level=RaidExperienceRules.Level(total,entry.LevelCosts);
   var updated=entry with{Earned=earned};entries[side]=updated;
   p.Info.Experience=total;p.Info.Level=level;full.ExtensionData![Key]=entries;
   try{await saves.SaveProfileAsync(session,ct);}catch{p.Info.Experience=oldTotal;p.Info.Level=oldLevel;entries[side]=entry;full.ExtensionData[Key]=entries;throw;}
   entry=updated;
  }
  return http.GetBody(new{ok=true,side,available=entry!=null&&entry.Profile==p.Id.ToString(),entry,total=p.Info?.Experience??0,level=p.Info?.Level??1,revision=entry==null?"":Revision(entry,p)});
 }
}
