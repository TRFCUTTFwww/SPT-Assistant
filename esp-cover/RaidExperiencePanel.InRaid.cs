using System.Globalization;
using System.Text.Json;
using Comfort.Common;
using EFT;
using EFT.Counters;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class RaidExperiencePanel {
 const string ReloadKey="LocalSpt5Esp.CurrentRaidExperience.48982";
 static readonly RaidExperienceOverride raidExperience=new();
 static string raidDraft="",raidStatus="";
 static float nextRaidTrack;
 static string Session=>SPTushonka.Common.Http.RequestHandler.SessionId??"";
 static RaidExperienceScope Identity(GameWorld world,BaseStatisticsManager manager)=>new(world.Pointer.ToInt64(),manager.Player.Pointer.ToInt64(),manager.Pointer.ToInt64(),manager.Profile.Pointer.ToInt64(),Session,manager.Profile.Id.ToString());
 static BaseStatisticsManager? LocalStatistics(){
  if(!RaidClock.Active)return null;
  var player=Singleton<GameWorld>.Instance?.MainPlayer;
  var manager=player?.StatisticsManager?.TryCast<BaseStatisticsManager>();
  return manager?.Player?.Pointer==player?.Pointer&&manager?.Profile?.Pointer==player?.Profile?.Pointer?manager:null;
 }
 static void InitializeRaidExperience(Plugin plugin){
  if(AppDomain.CurrentDomain.GetData(ReloadKey) is string saved)try{raidExperience.Restore(JsonSerializer.Deserialize<RaidExperienceOverride.Snapshot>(saved)!);raidDraft=raidExperience.Earned?.ToString(CultureInfo.InvariantCulture)??"";}catch(Exception error){raidExperience.Reset();plugin.Log.LogWarning("Restore in-raid XP: "+error.Message);}
  plugin.Patches.Patch(AccessTools.Method(typeof(BaseStatisticsManager),nameof(BaseStatisticsManager.BeginStatisticsSession)),postfix:new HarmonyMethod(typeof(RaidExperiencePanel),nameof(RaidBegan)));
  plugin.Patches.Patch(AccessTools.Method(typeof(BaseStatisticsManager),nameof(BaseStatisticsManager.EndStatisticsSession),[typeof(ExitStatus),typeof(float)]),prefix:new HarmonyMethod(typeof(RaidExperiencePanel),nameof(BeforeExperience)),postfix:new HarmonyMethod(typeof(RaidExperiencePanel),nameof(AfterExperience)));
 }
 static void RaidBegan(BaseStatisticsManager __instance){if(__instance.Player?.IsYourPlayer==true){raidExperience.Reset();raidDraft=raidStatus="";}}
 static void TrackRaidExperience(bool force=false){
  if(!force&&Time.unscaledTime<nextRaidTrack)return;nextRaidTrack=Time.unscaledTime+.5f;
  try{var manager=LocalStatistics();var world=Singleton<GameWorld>.Instance;if(manager==null||world==null)return;
   if(raidExperience.Observe(Identity(world,manager))){raidDraft=raidStatus="";}
  }catch{ /* The native player may be disposing between frames. */ }
 }
 static bool Matches(BaseStatisticsManager manager,RaidExperienceScope scope)=>manager.Pointer.ToInt64()==scope.Manager&&manager.Player?.IsYourPlayer==true&&manager.Player.Pointer.ToInt64()==scope.Player&&manager.Profile?.Pointer.ToInt64()==scope.Profile&&manager.Profile.Id.ToString()==scope.ProfileId&&Session==scope.Session;
 static void BeforeExperience(BaseStatisticsManager __instance,ExitStatus __0,out RaidExperienceAward? __state){
  __state=null;
  try{
   if(raidExperience.Scope is not {} scope||!Matches(__instance,scope))return;
   // A transit changes location without awarding native settlement XP.
   if(__0==ExitStatus.Transit){raidExperience.Cancel(scope);return;}
   __state=raidExperience.Prepare(scope,__instance.Profile.Info.Experience);
  }catch(Exception error){ExperienceFailed(error);}
 }
 static void AfterExperience(BaseStatisticsManager __instance,RaidExperienceAward? __state){
  if(__state==null)return;
  try{
   if(!Matches(__instance,__state.Scope))return;
   var profile=__instance.Profile;var stats=profile.EftStats;
   int previousTotal=profile.Info.Experience,previousEarned=stats.TotalSessionExperience;
   try{
    // Native EndStatisticsSession has already applied all multipliers and granted XP.
    // Replace that grant, retaining the pre-settlement base even if finalization repeats.
    stats.TotalSessionExperience=__state.Earned;profile.Info.Experience=__state.Total;
    raidExperience.Complete(__state);
   }catch{stats.TotalSessionExperience=previousEarned;profile.Info.Experience=previousTotal;throw;}
   Plugin.Self.Log.LogInfo($"In-raid XP applied: native={previousEarned}, earned={__state.Earned}, total={__state.Total}");
  }catch(Exception error){ExperienceFailed(error);}
 }
 static void ExperienceFailed(Exception error){Plugin.Self.Log.LogError("In-raid settlement XP: "+error);raidStatus="本局经验修改失败，请查看日志。";FeatureToasts.Show(raidStatus);}
 static void DrawInRaid(Rect rect){
  TrackRaidExperience(true);var manager=LocalStatistics();
  if(manager==null||raidExperience.Scope is not {} scope){InterfaceMenu.Paragraph(new(rect.x,rect.y+44,rect.width,64),"本局经验统计尚未就绪。",null,14);return;}
  var stats=manager.Profile.EftStats;
  long raw=stats.SessionCounters.GetAllLong(new Il2CppSystem.Object[]{(Il2CppSystem.String)nameof(CounterTag.Exp)});
  InterfaceMenu.Label(new(rect.x,rect.y+44,rect.width,32),I18n.Text("当前累计基础经验：")+raw.ToString("N0"));
  InterfaceMenu.Paragraph(new(rect.x,rect.y+86,rect.width,56),"基础经验来自本局实时统计，最终原生经验还会计算撤离结果与加成。",null,13);
  InterfaceMenu.Label(new(rect.x,rect.y+154,180,32),"本局最终获得经验");
  raidDraft=InterfaceMenu.Field(new(rect.x+184,rect.y+154,Math.Max(40,rect.width-294),32),raidDraft);
  bool enabled=GUI.enabled;GUI.enabled=enabled&&!raidExperience.Finalized;
  if(InterfaceMenu.Button(new(rect.xMax-100,rect.y+154,100,32),"应用本局")){
   try{
    if(!int.TryParse(raidDraft,NumberStyles.Integer,CultureInfo.InvariantCulture,out int earned)||earned<0)throw new ArgumentException("经验必须是游戏可表示的非负整数。");
    raidExperience.Set(scope,earned,manager.Profile.Info.Experience);raidStatus="已设定本局结算经验。";
   }catch(Exception error){raidStatus=error.Message;}
  }
  if(InterfaceMenu.Button(new(rect.x,rect.y+204,160,32),"取消本局修改")){raidExperience.Cancel(scope);raidStatus="已恢复本局原生经验计算。";}
  GUI.enabled=enabled;
  InterfaceMenu.Label(new(rect.x,rect.y+256,rect.width,32),raidExperience.Earned is {} value?I18n.Text("本局结算将获得：")+value.ToString("N0"):I18n.Text("本局使用原生经验计算"),InterfaceMenu.Accent,17);
  InterfaceMenu.Paragraph(new(rect.x,rect.y+304,rect.width,94),"填写本局最终获得的经验总额，支持 0。点击应用后在本局结束时生效，不再叠加原生经验或倍率；结算前可重新应用或取消，下一局自动恢复原生计算。转图不结算，也不沿用本次设定。",null,13);
  InterfaceMenu.Paragraph(new(rect.x,rect.yMax-64,rect.width,64),raidStatus,InterfaceMenu.Accent,13);
 }
 static void PreserveRaidExperience(){AppDomain.CurrentDomain.SetData(ReloadKey,JsonSerializer.Serialize(raidExperience.Capture()));raidExperience.Reset();raidDraft=raidStatus="";nextRaidTrack=0;}
}
