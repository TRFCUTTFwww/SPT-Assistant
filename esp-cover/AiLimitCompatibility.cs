using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class AiLimitCompatibility {
 static ConfigEntry<bool> keepBosses=null!;static FieldInfo? botList,mapping,disabled,botDistance;static float nextCheck,nextError;static int repaired;
 static readonly Dictionary<Type,PropertyInfo?> idProperties=new(),playerProperties=new(),eligibleProperties=new();
 static readonly Dictionary<object,Player?> exemptions=new();static int cachedFrame=-1;static Player? local;static float radiusSquared;
 sealed class Removed {internal IList? List;internal readonly List<object> Items=new();}
 internal static void Initialize(Plugin plugin){ReloadLimiterConfig(plugin);keepBosses=FeatureConfig.Bind("34. AI 测试","Keep bosses active","附近／交战 BOSS 保持活动",true,"附近或交战中的 BOSS、随从及黑色军团绕过 AILimit 数量限流。");try{var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("AILimit.AILimitComponent")).FirstOrDefault(t=>t!=null);if(type==null)return;botList=AccessTools.Field(type,"botList");mapping=AccessTools.Field(type,"playerInfoMapping");disabled=AccessTools.Field(type,"disabledBotsLastFrame");botDistance=AccessTools.Field(type,"botDistance");plugin.Patches.Patch(AccessTools.Method(type,"UpdateBots"),prefix:new HarmonyMethod(typeof(AiLimitCompatibility),nameof(BeforeLimit)),finalizer:new HarmonyMethod(typeof(AiLimitCompatibility),nameof(AfterLimit)));plugin.Patches.Patch(AccessTools.Method(type,"UpdateBotsWithDisabledList"),prefix:new HarmonyMethod(typeof(AiLimitCompatibility),nameof(BeforeDisable)));plugin.Log.LogInfo("AILimit compatibility ready: nearby or visible-engaged bosses only; distant boss standby preserved");}catch(Exception e){plugin.Log.LogWarning("AILimit compatibility unavailable: "+e.Message);}}
 internal static void ReloadLimiterConfig(Plugin plugin){try{var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("AIlimit.AILimitPlugin")).FirstOrDefault(t=>t!=null);if(type!=null&&AccessTools.Field(type,"PluginEnabled")?.GetValue(null) is ConfigEntry<bool> entry){entry.ConfigFile.Reload();plugin.Log.LogInfo("AILimit configuration synchronized: enabled="+entry.Value);}}catch(Exception e){plugin.Log.LogWarning("AILimit configuration reload: "+e.Message);}}
 static object? Property(object value,string name,Dictionary<Type,PropertyInfo?> cache){var type=value.GetType();if(!cache.TryGetValue(type,out var info)){info=type.GetProperty(name);cache[type]=info;}return info?.GetValue(value);}
 static Player? PlayerFor(object item){var id=Property(item,"Id",idProperties);var dict=mapping?.GetValue(null) as IDictionary;if(id==null||dict==null||!dict.Contains(id))return null;var info=dict[id];return info==null?null:Property(info,"Player",playerProperties) as Player;}
 static void Prepare(){
  if(cachedFrame==Time.frameCount)return;
  cachedFrame=Time.frameCount;
  exemptions.Clear();
  local=Singleton<GameWorld>.Instance?.MainPlayer;
  float radius=botDistance?.GetValue(null) is float value&&float.IsFinite(value)&&value>0?value:0;
  radiusSquared=radius*radius;
 }
 static Player? Exempt(object item){
  Prepare();
  if(exemptions.TryGetValue(item,out var cached))return cached;
  var actor=PlayerFor(item);
  Player? result=null;
  if(actor?.HealthController?.IsAlive==true){
   if(AiActorControl.ForcedCombatActive(actor))result=actor;
   else if(keepBosses.Value&&local?.HealthController?.IsAlive==true&&Property(item,"eligibleNow",eligibleProperties) is true&&AiBehaviorRules.BossFamily(actor.Profile?.Info?.Settings?.Role.ToString()??"")){
    bool nearby=radiusSquared>0&&(actor.Position-local.Position).sqrMagnitude<=radiusSquared;
    var enemy=nearby?null:actor.AIData?.BotOwner?.Memory?.GoalEnemy;
    bool engaged=enemy?.Person is {} person&&person.ProfileId==local.ProfileId&&(enemy.IsVisible||enemy.CanShoot);
    if(nearby||engaged)result=actor;
   }
  }
  exemptions[item]=result;
  return result;
 }
 static void BeforeLimit(out Removed? __state){__state=null;try{if(botList?.GetValue(null) is not IList list)return;for(int i=list.Count-1;i>=0;i--)if(list[i] is object item&&Exempt(item) is Player p){__state??=new Removed{List=list};__state.Items.Add(item);list.RemoveAt(i);Wake(p);}}catch(Exception e){Warn(e);}}
 static void AfterLimit(Removed? __state){if(__state?.List==null)return;foreach(var item in __state.Items)if(!__state.List.Contains(item))__state.List.Add(item);}
 static void BeforeDisable(object __instance){try{if(disabled?.GetValue(__instance) is not IList list)return;for(int i=list.Count-1;i>=0;i--)if(list[i] is object item&&Exempt(item) is Player p){list.RemoveAt(i);Wake(p);}}catch(Exception e){Warn(e);}}
 internal static void Wake(Player p){if(p.HealthController?.IsAlive!=true)return;var owner=p.AIData?.BotOwner;if(owner?.StandBy==null||owner.BotState is EBotState.Disposed or EBotState.ActiveFail or EBotState.PreActive)return;if(!p.gameObject.activeSelf||owner.StandBy.StandByType==BotStandByType.paused||owner.BotState==EBotState.NonActive){owner.StandBy.Activate();owner.StandBy._nextCheckTime=Time.time+10;p.gameObject.SetActive(true);owner.BotState=EBotState.Active;}}
 internal static void Tick(GameWorld? world){
  if(world==null)return;
  try{
   if(Time.unscaledTime<nextCheck)return;
   nextCheck=Time.unscaledTime+2;
   var controller=Singleton<AbstractGame>.Instance?.TryCast<IBotGame>()?.BotsController;var covers=controller?.CoversData;if(covers?.VoxelesArray==null)return;var all=world.AllAlivePlayersList;if(all==null)return;for(int i=0;i<all.Count;i++){var p=all[i];var owner=p?.AIData?.BotOwner;var voxel=owner?.VoxelesPersonalData;if(owner==null||voxel==null||owner.BotState!=EBotState.Active)continue;if((voxel._data==null||voxel._data.VoxelesArray==null)&&covers.GetVoxelSafe(p!.Position,false)!=null){voxel.Activate(covers);repaired++;Plugin.Self.Log.LogInfo("AI navigation personal data restored; total="+repaired);}}
  }catch(Exception e){Warn(e);}
 }
 internal static bool HasNavigation(AICoversData? data,Vector3 position){try{return data?.VoxelesArray!=null&&data.GetVoxelSafe(position,false)!=null;}catch{return false;}}
 internal static void Draw(Rect rect){if(InterfaceMenu.Button(rect,keepBosses.Value?"附近／交战 BOSS 保持活动：开":"附近／交战 BOSS 保持活动：关"))keepBosses.Value=!keepBosses.Value;}
 static void Warn(Exception e){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+20;Plugin.Self.Log.LogWarning("AI compatibility: "+e.Message);}
}
