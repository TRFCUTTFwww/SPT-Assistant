using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Airdrop;
using EFT.SynchronizableObjects;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class AirdropControl {
 sealed class Flight {internal ServerPlane Plane=null!;internal int Id;internal string Key="";internal double? Departed;internal bool Released;}
 static readonly List<Flight> flights=new();static readonly AirdropLedger ledger=new();static bool infoPage=true;static float nextInformation,nextEspRecovery;static Vector2 infoScroll;static string information="进入战局后显示投放计划。";static readonly HashSet<string> fastBefore=new();static bool flightPending,fastPending;static Vector3 requestedTarget;static float fastUntil;
 static double? Elapsed=>RaidClock.Timer?.PastTime.TotalSeconds;
 static string Key(SynchronizableObject drop)=>drop.ObjectId+"@"+drop.Pointer.ToInt64();
 static ServerAirdropManager? Manager()=>Singleton<GameWorld>.Instance?.SynchronizableObjectLogicProcessor?.AirdropManager?.TryCast<ServerAirdropManager>()??Singleton<GameWorld>.Instance?.SynchronizableObjectLogicProcessor?.TryCast<ClientSynchronizableObjectLogicProcessor>()?.ServerAirdropManager;
 static void InitializeInformation(Plugin plugin){InitializeSuppression(plugin);InitializeAirdropNotifications(plugin);try{plugin.Patches.Patch(AccessTools.Method(typeof(ServerPlane),"Init"),postfix:new HarmonyMethod(typeof(AirdropControl),nameof(FlightStarted)));plugin.Patches.Patch(AccessTools.Method(typeof(ServerPlane),"AirdropReached"),postfix:new HarmonyMethod(typeof(AirdropControl),nameof(Released)));if(AccessTools.Method(typeof(ServerPlane),"ProcessFlyToAirdrop") is {} flyMethod)plugin.Patches.Patch(flyMethod,prefix:new HarmonyMethod(typeof(AirdropControl),nameof(BeforeProcessFly)),postfix:new HarmonyMethod(typeof(AirdropControl),nameof(AfterProcessFly)));plugin.Log.LogInfo("Airdrop information ready: native flight/drop events and next-attempt timer");}catch(Exception e){plugin.Log.LogError("Airdrop information hooks: "+e);}}
 static void BeforeProcessFly(ServerPlane __instance,out bool __state)=>__state=__instance!=null&&__instance._flyToAirdrop;
 static void AfterProcessFly(ServerPlane __instance,bool __state){if(__state&&__instance!=null&&!__instance._flyToAirdrop)Released(__instance);}
 static void ResetInformation(){lastCrate="";nextReceipt=0;raidObservedUtc=DateTime.UtcNow;CancelDirect();flights.Clear();ledger.Clear();nextInformation=nextEspRecovery=nextAirdropNoticeScan=0;ClearFlightRequest();information="进入战局后显示投放计划。";}
 static void EnsureInformation(){var current=Singleton<GameWorld>.Instance;if(!RaidClock.Active||current==null)return;if(world!=current.Pointer){Reset();world=current.Pointer;}}
 static void FlightStarted(ServerPlane __instance,int __0){try{EnsureInformation();if(world==IntPtr.Zero||__instance==null)return;flights.RemoveAll(f=>f.Plane.Pointer==__instance.Pointer);var flight=new Flight{Plane=__instance,Id=__0,Key=__0+"@"+__instance.Pointer.ToInt64(),Departed=Elapsed};flights.Add(flight);if(__instance._syncObject is {} plane)PublishPlaneNotice(plane);}catch(Exception e){Plugin.Self.Log.LogWarning("Airdrop flight event: "+e.Message);}}
 static void Released(ServerPlane __instance){try{if(__instance._flyToAirdrop)return;EnsureInformation();var flight=flights.FirstOrDefault(f=>f.Plane.Pointer==__instance.Pointer);if(flight!=null)flight.Released=true;var drop=__instance._airdrop;if(drop!=null){PublishDropNotice(drop);}}catch(Exception e){Plugin.Self.Log.LogWarning("Airdrop release event: "+e.Message);}}
 static bool Active(AirdropSynchronizableObject drop)=>drop!=null&&drop.IsActive&&drop.IsInited&&drop.gameObject.activeInHierarchy&&!flights.Any(f=>Flying(f)&&f.Plane._airdrop?.Pointer==drop.Pointer);
 static bool Flying(Flight flight)=>flight.Plane!=null&&flight.Plane._syncObject!=null&&flight.Plane._syncObject.IsActive&&flight.Plane._syncObject.ObjectId==flight.Id&&flight.Plane._flyToAirdrop;
 static string DropState(AirdropSynchronizableObject drop){var client=drop.Logic?.TryCast<ClientAirDrop>();var server=drop.Logic?.TryCast<ServerAirDrop>()??client?.OfflineServerLogic;var stage=server?._fallingStage??client?._fallingStage;return stage is EAirdropFallingStage.Landed or EAirdropFallingStage.Contact?"已落地":stage.HasValue?"正在降落":"状态读取中";}
 static float informationError;
 internal static CornerGameData.Airdrop? ReadSnapshot(){
  var manager=Manager();
  if(manager?.IsInited!=true)return null;
  bool enabled=manager._airdropsEnabled;
  float count=manager._currentAirdropsCount,max=manager._planeAirdropMax;
  var timer=manager._spawnAirdropTimer;
  double? remaining=enabled&&timer?.IsStarted==true&&count<max&&timer.Time<=manager.PlaneAirdropEnd
   ?AirdropLedger.Remaining(manager._nextSpawnAirdropTime,timer.Time):null;
  return new(enabled,remaining is double seconds?Math.Round(seconds,2):null,
   float.IsFinite(count)?(int)count:null,float.IsFinite(max)?(int)max:null,manager._projectileSuccessPositions?.Count??0);
 }
 static void TickInformationSafe(GameWorld current){try{TickDirect();TickAirdropNotifications(current);TickInformation(current);}catch(Exception e){information="空投信息暂时不可用，请稍后刷新。";if(Time.unscaledTime>=informationError){informationError=Time.unscaledTime+20;Plugin.Self.Log.LogWarning("Airdrop information: "+e.Message);}}}
 static string lastCrate="";
 static float nextReceipt;
 static DateTime raidObservedUtc;
 static void ReadLastCrate(){
  if(Time.unscaledTime<nextReceipt)return;
  nextReceipt=Time.unscaledTime+1;
  try{
   string path=System.IO.Path.Combine(NextRaidLoot.Home,"last-airdrop.json");
   if(!System.IO.File.Exists(path))return;
   using var json=System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(path));
   var data=json.RootElement;
   var utc=data.GetProperty("utc").GetDateTime();
   if(utc<raidObservedUtc || !ServerProcessStatus.Running(data.GetProperty("serverPid").GetInt32(),utc))return;
   string icon=data.GetProperty("icon").GetString()??"";
   int count=data.GetProperty("count").GetInt32();
   int valuable=data.GetProperty("highValue").GetInt32();
   double price=data.GetProperty("threshold").GetDouble();
   lastCrate=I18n.Text("最近生成")+" "+utc.ToLocalTime().ToString("HH:mm:ss")+" · "+icon+" · "+
    I18n.Text("物品数量")+" "+count+" · ≥ ₽"+price.ToString("N0")+" × "+valuable;
  }catch(System.IO.IOException){ /* The next refresh retries the atomic file replacement. */ }
  catch(Exception error){lastCrate="";Plugin.Self.Log.LogWarning("Airdrop receipt: "+error.Message);nextReceipt=Time.unscaledTime+15;}
 }
 static void ClearFlightRequest(){
  flightPending=fastPending=false;
  pendingPosition=null;
  fastBefore.Clear();
 }
 static void CheckRequestedFlight(){
  if(!flightPending)return;
  if(Disabled||Time.unscaledTime>fastUntil){
   ClearFlightRequest();
   notice=Disabled?"已停止等待空投。":"未确认目标位置的飞机，请检查本局空投状态。";
   FeatureToasts.Show(notice);
   return;
  }
  foreach(var flight in flights){
   if(fastBefore.Contains(flight.Key)||!Flying(flight)||flight.Plane._airdrop==null)continue;
   var offset=flight.Plane._airdropPosition-requestedTarget;
   if(!AirdropLedger.AtTarget(offset.x,offset.z))continue;
   bool release=fastPending;
   ClearFlightRequest();
   if(release)Action(()=>DropNow(flight));
   else notice="已确认飞机正在前往投放点。";
   return;
  }
 }
 static void TickInformation(GameWorld current){
  CheckRequestedFlight();
  bool page=InterfaceMenu.AirdropPage;bool recover=(flightPending||markers.Value||planeMarkers.Value)&&Time.unscaledTime>=nextEspRecovery;if(!page&&!recover)return;if(page&&Time.unscaledTime<nextInformation&&!recover)return;nextInformation=Time.unscaledTime+.5f;nextEspRecovery=Time.unscaledTime+(flightPending ? .5f : 3f);flights.RemoveAll(f=>f.Plane==null||f.Plane._syncObject==null||!f.Plane._syncObject.IsActive||f.Plane._syncObject.ObjectId!=f.Id);
  var processor=current.SynchronizableObjectLogicProcessor;var objects=processor?.GetSynchronizableObjects();if(objects!=null)foreach(var item in objects){if(item==null||!item.IsActive)continue;var drop=item.TryCast<AirdropSynchronizableObject>();if(drop!=null){Track(drop);ledger.Observe(Key(drop),Active(drop));}var airplane=item.TryCast<AirplaneSynchronizableObject>();var plane=airplane?.Logic?.TryCast<ServerPlane>()??airplane?.Logic?.TryCast<ClientAirPlane>()?.OfflineServerLogic;if(plane!=null&&!flights.Any(f=>f.Plane.Pointer==plane.Pointer&&f.Id==item.ObjectId))flights.Add(new(){Plane=plane,Id=item.ObjectId,Key=item.ObjectId+"@"+plane.Pointer.ToInt64()});}
  foreach(var entry in ledger.Entries)entry.Present=drops.Any(d=>d!=null&&Key(d)==entry.Key&&Active(d));
  if(!page)return;ReadLastCrate();var manager=Manager();if(manager?.IsInited!=true){information="自然空投计划尚未就绪。";return;}if(!manager._airdropsEnabled){information=Disabled?"空投已关闭":"本局自然空投已关闭；仍可手动召唤。";return;}var timer=manager._spawnAirdropTimer;if(timer?.IsStarted!=true){information="自然空投计时尚未启动。";return;}float elapsed=timer.Time;float count=manager._currentAirdropsCount,max=manager._planeAirdropMax;double? remaining=AirdropLedger.Remaining(manager._nextSpawnAirdropTime,elapsed);string next=count>=max?"自然空投次数已用完":elapsed>manager.PlaneAirdropEnd?"已超过自然投放时段":remaining.HasValue?"下一次自然投放尝试："+RaidRules.Clock(remaining.Value)+" 后":"下一次尝试时间未同步";
  information=next+"\n自然投放已触发 "+count.ToString("0")+"／"+max.ToString("0")+" · 每次概率 "+(manager.PlaneAirdropChance*100).ToString("0.#")+"%";if(remaining.HasValue&&Elapsed is double raidElapsed&&count<max&&elapsed<=manager.PlaneAirdropEnd)information+=" · 预计战局进行至 "+RaidRules.Clock(raidElapsed+remaining.Value);if(manager._projectileSuccessPositions?.Count>0&&AirdropLedger.Remaining(manager._nextAirdropTimeByFlare,elapsed) is double flare)information+="\n信号弹待投 "+manager._projectileSuccessPositions.Count+" 处 · "+RaidRules.Clock(flare)+" 后尝试";
 }
 static void Immediate()=>RequestFlight(true);
 static void DropNow(Flight flight){var current=Singleton<GameWorld>.Instance;if(!RaidClock.Active||current?.Pointer!=world||!Flying(flight)||flight.Plane._airdrop==null)throw new ArgumentException("该架飞机已离开、投放或尚未准备好。");var plane=flight.Plane;var target=plane._airdropPosition;var transform=plane.SyncObjectTransform??throw new ArgumentException("飞机位置尚未就绪。");float height=Math.Max(transform.position.y,target.y+30);var position=new Vector3(target.x,height,target.z);if(!float.IsFinite(position.x)||!float.IsFinite(position.y)||!float.IsFinite(position.z))throw new ArgumentException("空投目标位置无效。");transform.position=position;plane._prevPosition=position;plane.AirdropReached();if(plane._flyToAirdrop)throw new InvalidOperationException("投放状态尚未确认，请刷新检查。");notice="空投已投下，箱体正在降落。";FeatureToasts.Show(notice);}
 static void DrawInformation(Rect rect){var present=drops.Where(Active).ToArray();var airborne=flights.Where(Flying).ToArray();float height=435+(lastCrate.Length>0?48:0)+(notice.Length>0?48:0)+airborne.Length*94+present.Length*102;infoScroll=GUI.BeginScrollView(rect,infoScroll,new Rect(0,0,rect.width-20,Math.Max(rect.height-1,height)));float x=8,y=8,w=rect.width-38;InterfaceMenu.Label(new Rect(x,y,w,34),"当前箱体 "+present.Length+" · 在途 "+airborne.Length+" · 本局已记录投下 "+ledger.ReleasedCount,InterfaceMenu.Accent,17);y+=48;InterfaceMenu.Paragraph(new Rect(x,y,w,92),RaidClock.Active?information:"进入战局后显示空投数量与投放时间。",null,13);y+=106;
  InterfaceMenu.Label(new Rect(x,y,w,32),Disabled?I18n.Text("空投已关闭"):Selection,InterfaceMenu.Accent,14);
  y+=40;
  if(lastCrate.Length>0){
   InterfaceMenu.Paragraph(new Rect(x,y,w,44),lastCrate,null,13);
   y+=48;
  }
  bool enabled=GUI.enabled;GUI.enabled=enabled&&RaidClock.Active&&!Disabled&&direct==null&&!flightPending;float half=(w-12)/2;if(InterfaceMenu.Button(new Rect(x,y,half,38),"立即投放 · 玩家位置"))Action(Immediate);if(InterfaceMenu.Button(new Rect(x+half+12,y,half,38),"正常呼叫 · 玩家位置"))Action(Summon);GUI.enabled=enabled;y+=52;GUI.enabled=enabled&&RaidClock.Active&&!Disabled&&direct==null&&!flightPending;if(InterfaceMenu.Button(new Rect(x,y,w,38),"原地生成空投箱（无需飞机）"))Action(SpawnDirect);GUI.enabled=enabled;y+=50;if(notice.Length>0){InterfaceMenu.Paragraph(new Rect(x,y,w,40),notice,InterfaceMenu.Accent,12);y+=48;}
  foreach(var flight in airborne){InterfaceMenu.Label(new Rect(x,y,w-182,30),"在途空投 · "+(flight.Departed.HasValue?"战局 "+RaidRules.Clock(flight.Departed.Value)+" 起飞":"起飞时间未记录"),null,14);bool old=GUI.enabled;GUI.enabled=old&&flight.Plane._airdrop!=null;if(InterfaceMenu.Button(new Rect(x+w-174,y,174,34),"立即在目标处投下"))Action(()=>DropNow(flight));GUI.enabled=old;InterfaceMenu.Label(new Rect(x,y+38,w,28),"目标 "+flight.Plane._airdropPosition.ToString("F1"),null,12);y+=94;}
  var player=Singleton<GameWorld>.Instance?.MainPlayer;foreach(var drop in present){var entry=ledger.Observe(Key(drop),true);InterfaceMenu.Label(new Rect(x,y,w-202,28),"空投 #"+drop.ObjectId+" · "+drop.AirdropType+" · "+DropState(drop),null,14);if(InterfaceMenu.Button(new Rect(x+w-188,y,188,30),"传送到空投附近"))TeleportControl.ToAirdrop(Key(drop));InterfaceMenu.Label(new Rect(x,y+32,w,26),entry.ReleasedAt is double released?"投放于战局 "+RaidRules.Clock(released):"投放时间未记录（已存在）",null,12);InterfaceMenu.Label(new Rect(x,y+60,w,26),(player==null?"":Vector3.Distance(player.Position,drop.transform.position).ToString("F0")+" 米 · ")+drop.transform.position.ToString("F1"),null,12);y+=102;}if(present.Length==0&&airborne.Length==0)InterfaceMenu.Label(new Rect(x,y,w,32),"当前没有箱体或在途飞机。",null,13);GUI.EndScrollView();}
}
