using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using CommonAssets.Scripts.Game;
using EFT;
using EFT.Interactive;
using EFT.Interactive.SecretExfiltrations;
using EFT.MovingPlatforms;
using HarmonyLib;
using UnityEngine;
using NVector=System.Numerics.Vector3;
namespace LocalSpt5Esp;
internal enum ExfilPanelMode { Off, Hold, Always }
internal enum ExfilMarkerMode { Off, Nearest, All }
internal static partial class ExfilDisplay {
 internal static ConfigEntry<bool> Enabled=null!,ShowSpecial=null!,ShowLeverMarkers=null!,Force=null!,IgnoreRequirements=null!;
 static ConfigEntry<ExfilPanelMode> PanelMode=null!;
 static ConfigEntry<ExfilMarkerMode> MarkerMode=null!;
 static ConfigEntry<KeyCode> ForceKey=null!,IgnoreKey=null!,PanelKey=null!;static ConfigEntry<BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut> nextPageKey=null!,previousPageKey=null!;
 static ConfigEntry<int> Lines=null!,PanelWidth=null!;
 static readonly List<Row> rows=new();
 static readonly List<ControlRow> controlRows=new();
 static readonly Dictionary<IntPtr,Original> originals=new();
 static readonly Dictionary<IntPtr,Original> retainedExits=new();
 static readonly Dictionary<IntPtr,(ExfiltrationPoint Point,EExfiltrationStatus Status)> conditionStatuses=new();
 static readonly Dictionary<IntPtr,(ExfiltrationPoint Point,int RaidId)> queuedCars=new();
 static readonly HashSet<IntPtr> seenPresent=new();
 static readonly List<LeverMarker> leverMarkers=new();
 static readonly Dictionary<IntPtr,List<Switch>> linkedSwitches=new();
 static float nextScan,nextError;
 static float nextSwitchScan;
 static IntPtr worldPointer;
 static bool lastForce,lastIgnore,lastSoloCoop,hooksReady,conditionsReady,loggedDuplicateScan;
 static readonly HashSet<IntPtr> permissionOverrides=new();
 static string notice="";
 static bool layoutDirty=true;
 static GUIStyle? panelStyle;
 static int layoutWidth,layoutHeight,layoutFont,pageIndex,layoutLimit;
 static string nearestCaption="";
 static readonly List<(string Text,Color Color)> headers=new(),captions=new();
 static readonly List<float> headerHeights=new(),captionHeights=new();
 static List<PanelPages.Page> pages=new();
 static float headerHeight;
 static int transitRevision=-1,btrRevision=-1;
 sealed record Original(ExfiltrationPoint Point,bool AddedScavId,string ProfileId);
 internal sealed record NavigationExit(string Id,string Name,string State,bool Available,float Distance,Vector3 Position);
 internal sealed record ControlRow(ExfiltrationPoint Point,string Name,string Kind,string State,bool Available,float Distance,Vector3 Position,bool Forced,bool SingleForced,bool Secret,bool SecretUnlocked,bool Money,bool Lever,bool Train,bool Coop,bool Entered,Switch[] Switches,ExfilFaction Faction);
 internal static IReadOnlyList<ControlRow> ControlRows=>controlRows;
 internal static void RequestImmediateScan(){nextScan=0;layoutDirty=true;}
 static NavigationExit RouteExit(Row row,Vector3 origin){var collider=row.Point._collider??row.Point.ExtendedCollider;var position=collider!=null?collider.ClosestPoint(origin):row.Position;return new(row.Point.Pointer.ToInt64().ToString(),row.Name,row.State,row.Available,Vector3.Distance(origin,position),position);}
 internal static IReadOnlyList<NavigationExit> NavigationRows {get{var origin=Singleton<GameWorld>.Instance?.MainPlayer?.Position??Vector3.zero;return rows.Select(r=>RouteExit(r,origin)).ToArray();}}
 internal static bool TryNavigationExit(string id,out NavigationExit? exit){exit=null;var row=rows.FirstOrDefault(r=>r.Point.Pointer.ToInt64().ToString()==id);var player=Singleton<GameWorld>.Instance?.MainPlayer;if(row==null||player==null)return false;exit=RouteExit(row,player.Position);return true;}
 sealed record Row(ExfiltrationPoint Point,string Name,string Kind,string State,bool Available,float Distance,Vector3 Position,bool Forced,bool InPanel,string TrainMarker,ExfilFaction Faction);
 sealed record LeverMarker(Switch Switch,string ExitName,Vector3 Position,float Distance,bool Open);
 static NVector N(Vector3 v)=>new(v.x,v.y,v.z);
 internal static void DrawQuickActions(Rect rect){float width=(rect.width-16)/3;
  if(InterfaceMenu.Button(new Rect(rect.x,rect.y,width,40),"显示全部撤离点",Enabled.Value&&MarkerMode.Value==ExfilMarkerMode.All)){Enabled.Value=true;MarkerMode.Value=ExfilMarkerMode.All;}
  if(InterfaceMenu.Button(new Rect(rect.x+width+8,rect.y,width,40),"标记最近可用撤离点",Enabled.Value&&MarkerMode.Value==ExfilMarkerMode.Nearest)){Enabled.Value=true;MarkerMode.Value=ExfilMarkerMode.Nearest;}
  if(InterfaceMenu.Button(new Rect(rect.x+2*(width+8),rect.y,width,40),"关闭空间标记",MarkerMode.Value==ExfilMarkerMode.Off))MarkerMode.Value=ExfilMarkerMode.Off;
 }
 internal static void Initialize(Plugin p){nextPageKey=FeatureConfig.Bind("14. Exfiltration","Next page shortcut","撤离面板下一页热键",new BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut(KeyCode.PageDown,KeyCode.LeftControl),"仅在撤离面板可见时生效，支持组合键。");previousPageKey=FeatureConfig.Bind("14. Exfiltration","Previous page shortcut","撤离面板上一页热键",new BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut(KeyCode.PageUp,KeyCode.LeftControl),"仅在撤离面板可见时生效，支持组合键。");
  Enabled=CnConfig.Bind(p.Config,"14. Exfiltration","Enabled",true);
  PanelMode=CnConfig.Bind(p.Config,"14. Exfiltration","Panel mode",ExfilPanelMode.Hold);
  PanelKey=CnConfig.Bind(p.Config,"14. Exfiltration","Panel hold key",KeyCode.Plus);
  PanelWidth=CnConfig.Bind(p.Config,"14. Exfiltration","Panel width",440,new ConfigDescription("",new AcceptableValueRange<int>(300,600)));
  MarkerMode=CnConfig.Bind(p.Config,"14. Exfiltration","Exit marker mode",ExfilMarkerMode.All);
  ShowLeverMarkers=CnConfig.Bind(p.Config,"14. Exfiltration","Show lever markers",true);
  ShowSpecial=CnConfig.Bind(p.Config,"14. Exfiltration","Show conditional exits",true);
  Lines=CnConfig.Bind(p.Config,"14. Exfiltration","Maximum exits",8,new ConfigDescription("",new AcceptableValueRange<int>(3,20)));
  Force=CnConfig.Bind(p.Config,"14. Exfiltration","Force unassigned exits",false);
  ForceKey=CnConfig.Bind(p.Config,"14. Exfiltration","Force toggle key",KeyCode.F10);
  IgnoreRequirements=CnConfig.Bind(p.Config,"14. Exfiltration","Ignore exit requirements",false);
  IgnoreKey=CnConfig.Bind(p.Config,"14. Exfiltration","Ignore requirements toggle key",KeyCode.I);
  ExfilControl.Initialize();
  ExfilDepartureAlert.Initialize();
  try{
   foreach(var type in new[]{typeof(ExfiltrationPoint),typeof(ScavExfiltrationPoint),typeof(SharedExfiltrationPoint)}){
    var method=type.GetMethods().Single(m=>m.DeclaringType==type&&m.Name=="InfiltrationMatch");p.Patches.Patch(method,prefix:new HarmonyMethod(typeof(ExfilDisplay),nameof(BeforeInfiltrationMatch)));
   }
   // Leave game-owned EligiblePoints(Profile/string) unpatched: its reverse-P/Invoke
   // trampoline has crashed at raid start on 48982. Force permissions are
   // granted by the local InfiltrationMatch prefix and owned HUD rows. Never
   // replace EligibleEntryPoints, which SessionRun reads through native LINQ.
   hooksReady=true;p.Log.LogInfo("Exfiltration permissions ready: same-faction unassigned-exit hooks");
  }catch(Exception e){hooksReady=false;p.Log.LogError("Exfiltration permission hooks unavailable: "+e);}
  try{
   InitializeRequirementHooks(p);
   conditionsReady=true;p.Log.LogInfo("Exit requirement hooks ready: local unmet queries and native trigger/proceed");
  }catch(Exception e){conditionsReady=false;p.Log.LogError("Exit requirement hooks unavailable: "+e);}
 }
 internal static void Keys(){if(Hotkeys.Pressed(ForceKey.Value)){Force.Value=!Force.Value;nextScan=0;}if(Hotkeys.Pressed(IgnoreKey.Value)){IgnoreRequirements.Value=!IgnoreRequirements.Value;nextScan=0;}}
 internal static void Reset(){RestoreDeception(true);ExfilControl.Reset();ExfilDepartureAlert.Reset();RestoreConditions();retainedExits.Clear();foreach(var original in originals.Values){try{var point=original.Point;if(point!=null&&original.AddedScavId){var scav=point.TryCast<ScavExfiltrationPoint>();if(scav!=null&&scav.EligibleIds!=null)scav.EligibleIds.Remove(original.ProfileId);}}catch{}}RestoreActivations();ForceClearNativeExfilTimers();activations.Clear();rows.Clear();controlRows.Clear();leverMarkers.Clear();linkedSwitches.Clear();originals.Clear();seenPresent.Clear();permissionOverrides.Clear();nextScan=nextSwitchScan=0;worldPointer=IntPtr.Zero;notice="";lastForce=lastIgnore=lastSoloCoop=false;layoutDirty=true;pageIndex=0;}
 static bool ConditionsActive=>conditionsReady&&IgnoreRequirements.Value;
 internal static bool DeceptionActive=>hooksReady&&MiscPanel.Options.Deception;
 static bool CanDeceive(ExfiltrationPoint point,Player player)=>DeceptionActive&&RaidClock.Active&&Singleton<GameWorld>.Instance?.MainPlayer?.Pointer==player.Pointer
  &&ExfiltrationController.Instance?.BannedPlayers?.Contains(player.RaidId)!=true
  &&ExfilPolicy.CrossFaction(DeceptionActive,player.IsYourPlayer,player.HealthController?.IsAlive==true,player.Profile?.Side==EPlayerSide.Savage,
   point.TryCast<ScavExfiltrationPoint>()!=null,point.TryCast<SharedExfiltrationPoint>()!=null,point.Settings?.Chance??0,point.TryCast<SecretExfiltrationPoint>()!=null);

 static bool CanBypass(ExfiltrationPoint point)=>ExfilRequirementRules.CanBypass(point.Status.ToString(),point.TryCast<SecretExfiltrationPoint>()!=null,Lever(point),Train(point),Coop(point),ExfilControl.SoloCoopActive);
 static bool BeforeInfiltrationMatch(ExfiltrationPoint __instance,Player __0,ref bool __result){
  if(__0!=null&&(CanDeceive(__instance,__0)||RetainsDeception(__instance,__0))){__result=true;return false;}
  bool overrideActive=Force.Value||ExfilControl.IsSingleForced(__instance.Pointer)||retainedExits.ContainsKey(__instance.Pointer);
  if(!hooksReady||!overrideActive||__0==null||!__0.IsYourPlayer||!permissionOverrides.Contains(__instance.Pointer)||Singleton<GameWorld>.Instance?.MainPlayer?.Pointer!=__0.Pointer)return true;
  __result=true;return false;
 }
 // Snapshot reads must not invoke the native Profile overload: a 48982 crash
 // reached il2cpp_runtime_invoke from CornerGameSnapshot.ReadExits. Enumerate the
 // already assigned points without running the native query's naming side effects.
 internal static ExfiltrationPoint[] EligibleForPlayer(ExfiltrationController controller,Player player){
  var list=new List<ExfiltrationPoint>();
  bool scav=player.Profile?.Side==EPlayerSide.Savage;
  string entry=(player.Profile?.Info?.EntryPoint??"").ToLowerInvariant();
  if(scav){
   var points=controller.ScavExfiltrationPoints;
   if(points!=null)foreach(var point in points){
    if(point==null)continue;
    if(point.EligibleIds?.Contains(player.ProfileId)==true){list.Add(point);continue;}
    if(point.TryCast<SharedExfiltrationPoint>()!=null&&(point.Settings?.Chance??0)>0&&point.Status!=EExfiltrationStatus.NotPresent)list.Add(point);
   }
  }else{
   var points=controller.ExfiltrationPoints;
   if(entry.Length>0&&points!=null)foreach(var point in points)
    if(point!=null&&ExfilPolicy.EntryAssigned(point.EligibleEntryPoints,entry,point.Settings?.Chance??0))list.Add(point);
  }
  if((DeceptionActive||deceptionGrants.Count>0)&&player.IsYourPlayer){
   void AddOpposite(ExfiltrationPoint point){if(point!=null&&(CanDeceive(point,player)||RetainsDeception(point,player))&&!list.Any(p=>p.Pointer==point.Pointer))list.Add(point);}
   if(scav){if(controller.ExfiltrationPoints is {} opposite)foreach(var point in opposite)AddOpposite(point);}
   else if(controller.ScavExfiltrationPoints is {} opposite)foreach(var point in opposite)AddOpposite(point);
  }
  var result=list.ToArray();
  if(player.IsYourPlayer)MergeEligible(ref result);
  return result;
 }
 internal static ExfiltrationPoint[] SecretEligible(ExfiltrationController controller,Player? player=null){
  var points=controller.SecretExfiltrationPoints;
  if(points==null)return Array.Empty<ExfiltrationPoint>();
  bool scav=(player??Singleton<GameWorld>.Instance?.MainPlayer)?.Profile?.Side==EPlayerSide.Savage;
  return points.Where(point=>point!=null&&(ExfilPolicy.SecretAssigned(scav,point.EligibleForPmc,point.EligibleForScav)||ExfilControl.IsSecretUnlocked(point))).Cast<ExfiltrationPoint>().ToArray();
 }
 static void MergeEligible(ref ExfiltrationPoint[] result){
  if(!hooksReady||(!Force.Value&&!ExfilControl.HasSingleForced))return;
  var list=new List<ExfiltrationPoint>();var seen=new HashSet<IntPtr>();
  if(result!=null)foreach(var p in result)if(p!=null&&seen.Add(p.Pointer))list.Add(p);
  foreach(var original in originals.Values)if(original.Point!=null&&permissionOverrides.Contains(original.Point.Pointer)&&(Force.Value||ExfilControl.IsSingleForced(original.Point.Pointer))&&seen.Add(original.Point.Pointer))list.Add(original.Point);
  result=list.ToArray();
 }
 internal static bool Money(ExfiltrationPoint point){
  var requirement=point.TransferItemRequirement;if(requirement==null)return false;
  return FreeVehicleExit.IsCurrencyId(requirement.Id);
 }
 internal static bool Train(ExfiltrationPoint point){var reqs=point.Requirements;if(reqs!=null)foreach(var r in reqs)if(r!=null&&r.Requirement==ERequirementState.Train)return true;return false;}
 internal static bool Coop(ExfiltrationPoint point){var reqs=point.Requirements;if(reqs!=null)foreach(var r in reqs)if(r!=null&&r.Requirement==ERequirementState.ScavCooperation)return true;return false;}
 static (string Panel,string Marker) TrainSchedule(ExfiltrationPoint point){
  try{
   TrainRequirement? requirement=null;
   var requirements=point.Requirements;
   if(requirements!=null)foreach(var item in requirements){
    if(item==null||item.Requirement!=ERequirementState.Train)continue;
    requirement=item.TryCast<TrainRequirement>();break;
   }
   var locomotive=requirement?.Locomotive??UnityEngine.Object.FindObjectOfType<Locomotive>();
   if(locomotive==null)return("列车时间未同步","时间未同步");
   var timing=locomotive._travelStateTiming;
   int arrival=(int)Locomotive.ETravelState.Arrived,departure=(int)Locomotive.ETravelState.Departing;
   if(timing==null||timing.Length<=departure||!float.IsFinite(timing[arrival])||!float.IsFinite(timing[departure])||timing[departure]<=timing[arrival])return("列车时间未同步","时间未同步");
   long start=locomotive._depart.Ticks,now=EFT.DateTimeExtensions.UtcNow.Ticks;
   if(start<=0)return("列车时间未同步","时间未同步");
   double elapsed=(now-start)/(double)TimeSpan.TicksPerSecond;
   double untilArrival=timing[arrival]-elapsed,untilDeparture=timing[departure]-elapsed;
   if(untilDeparture<=0)return("已发车","已发车");
   if(untilArrival<=0)return($"已到站 · 发车倒计时 {Clock(untilDeparture)}",$"发车 {Clock(untilDeparture)}");
   return($"到站倒计时 {Clock(untilArrival)} · 发车倒计时 {Clock(untilDeparture)}",$"到站 {Clock(untilArrival)} / 发车 {Clock(untilDeparture)}");
  }catch{return("列车时间未同步","时间未同步");}
 }
 internal static string Clock(double seconds){var left=TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0,seconds)));return $"{(int)left.TotalMinutes:00}:{left.Seconds:00}";}
 internal static bool Lever(ExfiltrationPoint point){
  if(point.Switch!=null)return true;
  var reqs=point.Requirements;if(reqs!=null)foreach(var r in reqs)if(r!=null&&(r.Requirement==ERequirementState.WorldEvent||r.Requirement==ERequirementState.Reference))return true;
  return false;
 }
 static void FlushRetainedExits(){
  if(retainedExits.Count==0)return;
  foreach(var pair in retainedExits.ToArray()){
   var original=pair.Value;var point=original.Point;
   if(point!=null&&EnteredLocally(point))continue;
   retainedExits.Remove(pair.Key);
   if(Force.Value||ExfilControl.IsSingleForced(pair.Key))continue;
   try{
    if(point!=null&&original.AddedScavId){var scav=point.TryCast<ScavExfiltrationPoint>();if(scav!=null&&scav.EligibleIds!=null)scav.EligibleIds.Remove(original.ProfileId);}
   }catch(Exception e){Warn(e);}
   RestoreActivationFor(pair.Key);
   permissionOverrides.Remove(pair.Key);
  }
 }
 internal static void ReleaseSingleForced(IntPtr pointer){
  if(Force.Value||!originals.TryGetValue(pointer,out var original))return;
  originals.Remove(pointer);
  var point=original.Point;
  if(point!=null&&EnteredLocally(point)){retainedExits[pointer]=original;return;}
  try{
   if(point!=null&&original.AddedScavId){var scav=point.TryCast<ScavExfiltrationPoint>();if(scav!=null&&scav.EligibleIds!=null)scav.EligibleIds.Remove(original.ProfileId);}
  }catch(Exception e){Warn(e);}
  RestoreActivationFor(pointer);
  permissionOverrides.Remove(pointer);
  nextScan=0;
 }
 static void Restore(){
  foreach(var original in originals.Values.ToArray()){
   var point=original.Point;
   if(point!=null&&ExfilControl.IsSingleForced(point.Pointer))continue;
   if(point!=null)originals.Remove(point.Pointer);
   if(point!=null&&EnteredLocally(point)){retainedExits[point.Pointer]=original;continue;}
   try{
    if(point!=null&&original.AddedScavId){var scav=point.TryCast<ScavExfiltrationPoint>();if(scav!=null&&scav.EligibleIds!=null)scav.EligibleIds.Remove(original.ProfileId);}
   }catch(Exception e){Warn(e);}
   if(point!=null)permissionOverrides.Remove(point.Pointer);
  }
  if(!ExfilControl.HasSingleForced){
   foreach(var key in originals.Keys.ToArray())originals.Remove(key);
  }
  RestoreActivations();ResetNativeExfilTimers();
 }
 static void RestoreConditions(){
  foreach(var entry in queuedCars.Values){
   try{if(entry.Point!=null&&entry.Point.Status==EExfiltrationStatus.RegularMode)entry.Point.QueuedPlayers?.Remove(entry.RaidId);}catch(Exception e){Warn(e);}
  }
  queuedCars.Clear();
  foreach(var entry in conditionStatuses.Values){
   try{if(entry.Point!=null&&entry.Point.Status==EExfiltrationStatus.RegularMode)entry.Point.ExternalSetStatus(entry.Status,"SPT5 restore exit requirements");}catch(Exception e){Warn(e);}
  }
  conditionStatuses.Clear();
 }
 internal static void Shutdown(){ExfilControl.Reset();ExfilDepartureAlert.Shutdown();RestoreConditions();retainedExits.Clear();Restore();Reset();}
 internal static bool InsideExitTrigger(ExfiltrationPoint point,Player player){
  var collider=point._collider??point.ExtendedCollider;
  if(collider==null||!collider.enabled||!collider.gameObject.activeInHierarchy)return false;
  var probe=player.Position+Vector3.up*.6f;
  if(collider.TryCast<BoxCollider>() is {} box){
   var local=box.transform.InverseTransformPoint(probe)-box.center;
   var half=box.size*.5f;
   return Math.Abs(local.x)<=half.x&&Math.Abs(local.y)<=half.y&&Math.Abs(local.z)<=half.z;
  }
  return (collider.ClosestPoint(probe)-probe).sqrMagnitude<=.0025f;
 }
 internal static void TryEnterIfInside(ExfiltrationPoint point,Player player,bool banned){
  if(banned||point==null||EnteredLocally(point)||player._btrState==EPlayerBtrState.Inside||!InsideExitTrigger(point,player))return;
  if(!point.InfiltrationMatch(player))return;
  point.Entered?.Add(player);
  point.Proceed(player,false);
 }
 static void UnlockPoint(ExfiltrationPoint point,Player player,bool assigned){
  bool manualForce=ExfilControl.IsSingleForced(point.Pointer);
  if(!hooksReady||(!Force.Value&&!manualForce)||point.TryCast<SecretExfiltrationPoint>()!=null)return;
  var scav=point.TryCast<ScavExfiltrationPoint>();var shared=point.TryCast<SharedExfiltrationPoint>();
  bool playerScav=player.Profile?.Side==EPlayerSide.Savage;
  var settings=point.Settings;if(settings==null)return;
  if(string.IsNullOrWhiteSpace(settings.Name))settings.Name=ExfilPolicy.EnsureExitName(settings.Name,point.name,$"exit_{point.Pointer.ToInt64():x}");
  if(!ExfilPolicy.CanForceExit(playerScav,scav!=null,shared!=null,Coop(point)&&!manualForce&&!ExfilControl.SoloCoopActive,settings.Chance,false,Money(point)&&!manualForce,Train(point)&&!manualForce))return;
  bool reactivate=ExfilPolicy.CanReactivate(point.Status.ToString(),settings.MinTime,settings.MaxTime,Lever(point));
  if(point.Status==EExfiltrationStatus.NotPresent&&!reactivate&&!manualForce)return;
  if(assigned&&point.Status!=EExfiltrationStatus.NotPresent&&!manualForce)return;
  retainedExits.Remove(point.Pointer);
  if(originals.ContainsKey(point.Pointer))return;
  bool addScav=playerScav&&scav!=null&&shared==null&&scav.EligibleIds!=null&&!scav.EligibleIds.Contains(player.ProfileId);
  originals[point.Pointer]=new(point,addScav,player.ProfileId);permissionOverrides.Add(point.Pointer);
  if(addScav){RememberActivation(point);try{ExfiltrationController.Instance.AssignScavIdToPoint(scav!,player.ProfileId);}finally{FinishActivation(point);}}
  if(reactivate){
   RememberActivation(point);try{point.SetInitialStatus();}finally{FinishActivation(point);}
   Plugin.Self.Log.LogInfo("Forced exit activated through native initial status: "+settings.Name+" / "+point.Status);
  }
 }
 static Switch[] SwitchesFor(ExfiltrationPoint point){
  var result=new List<Switch>();var seen=new HashSet<IntPtr>();
  void Collect(Switch? sw){
   int guard=0;
   while(sw!=null&&guard++<8){
    if(seen.Add(sw.Pointer))result.Add(sw);
    sw=sw.PreviousSwitch;
   }
  }
  Collect(point.Switch);
  var chained=point._switches;if(chained!=null)foreach(var linked in chained)Collect(linked);
  if(linkedSwitches.TryGetValue(point.Pointer,out var associated))foreach(var candidate in associated)Collect(candidate);
  return result.ToArray();
 }
 static void RefreshLinkedSwitches(bool force=false){
  if(!force&&Time.unscaledTime<nextSwitchScan)return;
  var scenes=LocationScene.LoadedScenes;if(scenes==null)return;
  nextSwitchScan=Time.unscaledTime+20f;linkedSwitches.Clear();
  var seen=new HashSet<IntPtr>();
  foreach(var scene in scenes){
   var objects=scene?.WorldInteractiveObjects;if(objects==null)continue;
   foreach(var value in objects){
    try{
     var candidate=value?.TryCast<Switch>();
     if(candidate==null||!candidate.gameObject.activeInHierarchy||!seen.Add(candidate.Pointer))continue;
     var point=candidate.ExfiltrationPoint;if(point==null)continue;
     if(!linkedSwitches.TryGetValue(point.Pointer,out var list))linkedSwitches[point.Pointer]=list=new List<Switch>();
     list.Add(candidate);
    }catch(Exception error){Warn(error);}
   }
  }
 }
 static void BuildLeverMarkers(Player player){
  leverMarkers.Clear();
  if(!ShowLeverMarkers.Value)return;
  try{
   RefreshLinkedSwitches();
   var seen=new HashSet<IntPtr>();
   foreach(var row in rows){
    try{
     var point=row.Point;if(point==null||!Lever(point))continue;
     foreach(var sw in SwitchesFor(point))Add(sw,row.Name,player,seen);
    }catch(Exception error){Warn(error);}
   }
  }catch(Exception error){Warn(error);}
 }
 static void Add(Switch? lever,string exitName,Player player,HashSet<IntPtr> seen){
  if(lever==null||!seen.Add(lever.Pointer))return;
  try{
   var position=lever.transform.position;
   if(leverMarkers.Any(marker=>marker.ExitName==exitName&&Vector3.Distance(marker.Position,position)<1f))return;
   leverMarkers.Add(new(lever,exitName,position,Vector3.Distance(player.Position,position),lever.DoorState==EDoorState.Open));
  }catch(Exception error){Warn(error);}
 }
 static List<Row> DeduplicateLogicalRows(List<Row> source){
  var clusters=new List<List<Row>>();
  foreach(var item in source){
   List<Row>? match=null;
   for(int i=0;i<clusters.Count;i++){
    var head=clusters[i][0];
    if(ExfilPolicy.SameLogicalTrigger(head.Name,N(head.Position),item.Name,N(item.Position))){match=clusters[i];break;}
   }
   if(match!=null)match.Add(item);
   else clusters.Add(new List<Row>{item});
  }
  var result=new List<Row>(clusters.Count);
  foreach(var group in clusters){
   var best=group.OrderBy(r=>r.Available?0:1).ThenBy(r=>r.Distance).ThenBy(r=>r.Point.Pointer.ToInt64()).First();
   result.Add(best with {Faction=ExfilPolicy.MergeFactions(group.Select(r=>r.Faction))});
  }
  return result;
 }
 internal static void Tick(GameWorld? world,Player? player){
  if(world==null||player==null){if(worldPointer!=IntPtr.Zero)Reset();return;}
  if(worldPointer!=world.Pointer){Reset();worldPointer=world.Pointer;}
  // Started is set after SessionRun has queried eligibility, built the native
  // HUD and registered the extraction scenario for all map exits.
  var game=Singleton<AbstractGame>.Instance;
  if(game?.Status!=GameStatus.Started||game.GameTimer?.StartDateTime.HasValue!=true)return;
  ExfilDepartureAlert.Tick(world,player);
  if(!DeceptionActive)RestoreDeception();
  FlushRetainedExits();
  bool soloCoop=ExfilControl.SoloCoopActive;
  if(Time.unscaledTime<nextScan&&lastForce==Force.Value&&lastIgnore==IgnoreRequirements.Value&&lastSoloCoop==soloCoop)return;nextScan=Time.unscaledTime+1f;
  try{
   if((lastForce!=Force.Value)&&originals.Count>0)Restore();lastForce=Force.Value;
   if((lastIgnore&&!IgnoreRequirements.Value)||(lastSoloCoop&&!soloCoop))RestoreConditions();
   lastIgnore=IgnoreRequirements.Value;lastSoloCoop=soloCoop;
   rows.Clear();controlRows.Clear();leverMarkers.Clear();layoutDirty=true;
   bool wantsControl=InterfaceMenu.Open||ExfilControl.HasActiveOverrides||retainedExits.Count>0||DeceptionActive||deceptionGrants.Count>0;
   if(!Enabled.Value&&!Force.Value&&!IgnoreRequirements.Value&&!soloCoop&&!wantsControl&&!GroundNavigation.WantsExitData&&!TeleportControl.WantsExitData)return;
   var controller=ExfiltrationController.Instance;if(controller==null){notice="撤离点正在加载";return;}
   RefreshLinkedSwitches();
   var assigned=new HashSet<IntPtr>();var eligible=EligibleForPlayer(controller,player);
   if(eligible!=null)foreach(var point in eligible)if(point!=null)assigned.Add(point.Pointer);
   var secretEligible=SecretEligible(controller,player);
   if(secretEligible!=null)foreach(var point in secretEligible)if(point!=null)assigned.Add(point.Pointer);
   var points=new Dictionary<IntPtr,ExfiltrationPoint>();
   var normal=controller.ExfiltrationPoints;if(normal!=null)foreach(var point in normal)if(point!=null)points[point.Pointer]=point;
   var scavPoints=controller.ScavExfiltrationPoints;if(scavPoints!=null)foreach(var point in scavPoints)if(point!=null)points[point.Pointer]=point;
   var secretPoints=controller.SecretExfiltrationPoints;if(secretPoints!=null)foreach(var point in secretPoints)if(point!=null)points[point.Pointer]=point;
   if(eligible!=null)foreach(var point in eligible)if(point!=null)points[point.Pointer]=point;
   if(secretEligible!=null)foreach(var point in secretEligible)if(point!=null)points[point.Pointer]=point;
   ResumeDeception(world,player,points.Values);
   bool banned=controller.BannedPlayers!=null&&controller.BannedPlayers.Contains(player.RaidId);notice="";
   ExfilControl.ApplyFastExfilTimes(points.Values);
   foreach(var point in points.Values){
    try{
     if(!ExfilPolicy.ShouldDisplay(point.Settings?.Chance??0,point.Status.ToString()))continue;
     bool isAssigned=assigned.Contains(point.Pointer);
     bool singleForced=ExfilControl.IsSingleForced(point.Pointer);
     if(Force.Value||singleForced)UnlockPoint(point,player,isAssigned);
     bool forced=originals.ContainsKey(point.Pointer)||retainedExits.ContainsKey(point.Pointer);
     bool secretUnlocked=ExfilControl.IsSecretUnlocked(point);
     bool deception=CanDeceive(point,player);
     if(deception)PrepareDeception(point,player);
     if(forced||secretUnlocked||deception){
      isAssigned=point.InfiltrationMatch(player);
      if(isAssigned&&point.Status is not (EExfiltrationStatus.NotPresent or EExfiltrationStatus.Hidden))TryEnterIfInside(point,player,banned);
     }
     string key=ExfilPolicy.EnsureExitName(point.Settings?.Name,point.name,$"exit_{point.Pointer.ToInt64():x}");
     if(point.Settings!=null&&string.IsNullOrWhiteSpace(point.Settings.Name))point.Settings.Name=key;
     string name=LocalizationExtensions.Localized(key,EStringCase.None);if(string.IsNullOrWhiteSpace(name))name=key;
     bool car=Money(point),lever=Lever(point),train=Train(point),coop=Coop(point),secret=point.TryCast<SecretExfiltrationPoint>()!=null;
     string kind=secret?"暗号":train?"列车":ExfilPolicy.Kind(name+" "+key,car,lever,coop);
     bool inPanel=secret||train||ShowSpecial.Value||isAssigned||kind=="普通";
     bool bypass=LocalBypass(point,player.ProfileId);
     RefreshEnteredRequirements(point,player,bypass,car);
     bool met=true;var unmet=new List<string>();var requirements=point.Requirements;
     if(!bypass&&requirements!=null)foreach(var req in requirements){
      if(req==null||req.Met(player,point))continue;met=false;
      string tip=req.GetLocalizedTip(player.ProfileId);if(!string.IsNullOrWhiteSpace(tip))unmet.Add(tip.Replace('\n',' '));
     }
     bool queued=point.QueuedPlayers!=null&&point.QueuedPlayers.Contains(player.RaidId);
     var state=ExfilPolicy.Evaluate(point.Status.ToString(),isAssigned,met,banned,car,queued);
     string text=ExfilPolicy.Evaluate(point.Status.ToString(),true,met,banned,car,queued).Text;
     if(point.Status!=EExfiltrationStatus.NotPresent&&point.Status!=EExfiltrationStatus.Hidden)seenPresent.Add(point.Pointer);
     if(car&&point.Status==EExfiltrationStatus.NotPresent)text=seenPresent.Contains(point.Pointer)?"已离开":"未出现／已离开";
     if(kind=="绿烟")text=point.Status==EExfiltrationStatus.NotPresent?"未开启":(point.Status==EExfiltrationStatus.RegularMode?"已开启 · ":"")+text;
     if(lever&&point.Switch!=null)text+=" · 开关"+(point.Switch.DoorState==EDoorState.Open?"已开启":"未开启");
     if(unmet.Count>0&&!bypass)text+=" · "+string.Join(" / ",unmet.Take(2));
     if(car&&point.Status!=EExfiltrationStatus.NotPresent&&!met&&!ConditionsActive){
      var payment=point.TransferItemRequirement;int amount;
      if(payment!=null)text+=FreeVehicleExit.EnabledOverride?" · 免费乘车":(payment.CanTransferItems(player,out amount)?" · 可付款":" · 未付款／资金不足");
     }
     string trainMarker="";
     if(train){var schedule=TrainSchedule(point);text+=" · "+schedule.Panel;trainMarker=schedule.Marker;}
     if(forced)text+=singleForced&&!Force.Value?" · 单独激活":" · 强制";
     if(secretUnlocked)text+=" · 已破译";
     if(bypass&&isAssigned)text+=coop&&ExfilControl.SoloCoopActive&&!IgnoreRequirements.Value?" · 单人合作":" · 免条件";
     if(!isAssigned)text+=" · 未分配";
     var position=point.ExtendedCollider!=null?point.ExtendedCollider.bounds.center:point.transform.position;
     float dist=Vector3.Distance(player.Position,position);
     var faction=ExfilPolicy.Faction(point.TryCast<ScavExfiltrationPoint>()!=null,point.TryCast<SharedExfiltrationPoint>()!=null);
     var secretPoint=point.TryCast<SecretExfiltrationPoint>();
     if(secretPoint!=null)faction=(secretPoint.EligibleForPmc?ExfilFaction.Pmc:ExfilFaction.Unknown)|(secretPoint.EligibleForScav?ExfilFaction.Scav:ExfilFaction.Unknown);
     rows.Add(new(point,name,kind,text,state.Available,dist,position,forced,inPanel,trainMarker,faction));
     controlRows.Add(new(point,name,kind,text,state.Available,dist,position,forced,singleForced,secret,secretUnlocked,car,lever,train,coop,EnteredLocally(point),SwitchesFor(point),faction));
    }catch(Exception e){Warn(e);}
   }
   // Merge co-located trigger volumes that represent the same logical exit, while
   // keeping genuinely distant triggers (> 45m) separate even if they share a name.
   var uniqueRows=DeduplicateLogicalRows(rows);
   if(uniqueRows.Count<rows.Count&&!loggedDuplicateScan){loggedDuplicateScan=true;Plugin.Self.Log.LogInfo($"Exfil display merged duplicate triggers: {rows.Count} -> {uniqueRows.Count}");}
   SyncNativeExfilTimers(player);
   rows.Clear();rows.AddRange(uniqueRows);
   rows.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
   controlRows.Sort((a,b)=>(a.Available?0:1).CompareTo(b.Available?0:1)!=0?(a.Available?0:1).CompareTo(b.Available?0:1):a.Distance.CompareTo(b.Distance));
   BuildLeverMarkers(player);

  }catch(Exception e){notice="撤离状态读取失败";Warn(e);}
 }
 internal static void Draw(Camera camera,Player player,GUIStyle style){
  if(Enabled.Value)DrawMarkers(camera,style);
  ExfilDepartureAlert.DrawHud(style);
  if(!InterfaceMenu.Editing&&(PanelMode.Value==ExfilPanelMode.Off||PanelMode.Value==ExfilPanelMode.Hold&&!PanelKeyHeld()))return;
  bool transit=TransitDisplay.Enabled.Value&&TransitDisplay.Rows.Count>0;
  bool btr=BtrDisplay.Status.Length>0;
  if(!Enabled.Value&&!transit&&!btr)return;
  var nearest=Enabled.Value?rows.FirstOrDefault(r=>r.Available):null;
  string heading=!Enabled.Value?"":nearest!=null?$"最近：{nearest.Name} [{ExfilPolicy.FactionLabel(nearest.Faction)}] · {nearest.Distance:F0}米 · {Direction(camera,nearest.Position-player.Position)}":"最近："+(string.IsNullOrEmpty(notice)?"无可用撤离点":notice);
  int width=(int)Math.Min(PanelWidth.Value,Screen.width-24);float line=Math.Max(21,style.fontSize+5);
  if(panelStyle==null){panelStyle=new GUIStyle(style);panelStyle.alignment=TextAnchor.UpperLeft;panelStyle.wordWrap=true;panelStyle.richText=false;}
  if(layoutDirty||transitRevision!=TransitDisplay.Revision||btrRevision!=BtrDisplay.Revision||layoutWidth!=width||layoutHeight!=Screen.height||layoutFont!=style.fontSize||layoutLimit!=Lines.Value||nearestCaption!=heading){
   transitRevision=TransitDisplay.Revision;
   btrRevision=BtrDisplay.Revision;
   layoutDirty=false;layoutWidth=width;layoutHeight=Screen.height;layoutFont=style.fontSize;layoutLimit=Lines.Value;nearestCaption=heading;panelStyle.fontSize=style.fontSize;
   headers.Clear();captions.Clear();headerHeights.Clear();captionHeights.Clear();headerHeight=0;
   if(!string.IsNullOrEmpty(heading))headers.Add((heading,nearest!=null?Color.green:Color.yellow));
   headers.Add(($"强制：{CnConfig.OnOff(Force.Value)} · 免条件：{(IgnoreRequirements.Value?(conditionsReady?"开":"不可用"):"关")}",Color.cyan));
   if(Enabled.Value)foreach(var row in rows.Where(r=>r.InPanel).OrderBy(r=>r.Available?0:r.Kind!="普通"?1:2).ThenBy(r=>r.Distance))captions.Add(($"[{row.Kind} · {ExfilPolicy.FactionLabel(row.Faction)}] {row.Name} {row.Distance:F0}米 · {row.State}",row.Available?Color.green:new Color(1,0.8f,0.3f)));
   if(transit){var closest=TransitDisplay.Rows.FirstOrDefault(r=>r.Available);if(closest.Available)headers.Add(($"转移：{closest.Destination} · {closest.Distance:F0}米 · {Direction(camera,closest.Position-player.Position)}",Color.cyan));foreach(var row in TransitDisplay.Rows)captions.Add(($"[转移] {row.Destination} {row.Distance:F0}米 · {row.State}",row.Available?Color.cyan:Color.gray));}
   if(btr)headers.Add((BtrDisplay.Status,Color.cyan));
   foreach(var text in headers){float height=Math.Max(line,panelStyle.CalcHeight(new GUIContent(I18n.Text(text.Text)),width-16)+4);headerHeights.Add(height);headerHeight+=height;}
   foreach(var text in captions)captionHeights.Add(Math.Max(line,panelStyle.CalcHeight(new GUIContent(I18n.Text(text.Text)),width-16)+4));
   pages=PanelPages.Build(captionHeights,Lines.Value,Math.Max(line,Screen.height-122-headerHeight-line-12));
  }
  if(Hotkeys.Pressed(nextPageKey))pageIndex++;
  if(Hotkeys.Pressed(previousPageKey))pageIndex--;
  pageIndex=Math.Clamp(pageIndex,0,pages.Count-1);var page=pages[pageIndex];
  float panelHeight=headerHeight+line+page.Height+12,x=Screen.width-width-12,y=Math.Max(110,Screen.height-panelHeight-12);
  using var windowOpacity=InterfaceMenu.BeginWindow("exfil");var panel=InterfaceMenu.Place("exfil",new Rect(x,y,width,panelHeight));x=panel.x;y=panel.y;
  var oldColor=GUI.color;
  try{
   InterfaceMenu.Panel(panel);float top=y+6;
   for(int i=0;i<headers.Count;i++){GUI.color=InterfaceMenu.Tint(headers[i].Color);GUI.Label(new Rect(x+8,top,width-16,headerHeights[i]),I18n.Text(headers[i].Text),panelStyle);top+=headerHeights[i];}
   GUI.color=InterfaceMenu.Accent;GUI.Label(new Rect(x+8,top,width-16,line),I18n.Text($"撤离／转移 {pageIndex+1}/{pages.Count}"),panelStyle);top+=line;
   for(int i=page.Start;i<page.Start+page.Count;i++){GUI.color=InterfaceMenu.Tint(captions[i].Color);float height=Math.Min(captionHeights[i],Screen.height-top-18);GUI.Label(new Rect(x+8,top,width-16,height),I18n.Text(captions[i].Text),panelStyle);top+=captionHeights[i];}
  }finally{GUI.color=oldColor;}
 }
 static bool PanelKeyHeld(){
  if(Input.GetKey(PanelKey.Value))return true;
  return PanelKey.Value==KeyCode.Plus&&(Input.GetKey(KeyCode.KeypadPlus)||
   (Input.GetKey(KeyCode.Equals)&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))));
 }
 static void DrawMarkers(Camera camera,GUIStyle style){
  if(rows.Count==0&&leverMarkers.Count==0)return;
  var mode=MarkerMode.Value;
  IEnumerable<Row> candidates=mode switch{
   ExfilMarkerMode.All=>rows.OrderBy(r=>r.Name,StringComparer.Ordinal).ThenBy(r=>r.Point.Pointer.ToInt64()),
   ExfilMarkerMode.Nearest=>rows.Where(r=>r.Available),
   _=>Array.Empty<Row>()
  };
  var occupied=new List<(float X,float Y,float W,float H)>();
  var seenPointers=new HashSet<IntPtr>();
  foreach(var row in candidates){
   var screen=OverlayProjection.ScreenPoint(camera,row.Position);
   if(!OverlayProjection.ShouldDrawMarker(camera,screen))continue;
   if(!seenPointers.Add(row.Point.Pointer))continue;
   float markerWidth=Math.Min(Screen.width-8,row.TrainMarker.Length>0?470:340);
   var (rect,arrow)=PlaceMarker(screen,markerWidth,occupied);
   if(rect.width<=0)continue;
   GUI.color=row.Available?Color.green:row.Forced?Color.cyan:new Color(1f,0.8f,0.3f);
   string label=row.TrainMarker.Length>0?$"{arrow}[列车 · {ExfilPolicy.FactionLabel(row.Faction)}] {row.Distance:F0}米 · {row.TrainMarker}":$"{arrow}[{row.Kind} · {ExfilPolicy.FactionLabel(row.Faction)}] {row.Name} {row.Distance:F0}米";
   GUI.Label(rect,I18n.Text(label),style);
   if(mode==ExfilMarkerMode.Nearest)break;
  }
  if(ShowLeverMarkers.Value)foreach(var lever in leverMarkers){
   var screen=OverlayProjection.ScreenPoint(camera,lever.Position);
   if(!OverlayProjection.InView(camera,screen))continue;
   var (rect,arrow)=PlaceMarker(screen,Math.Min(Screen.width-8,310),occupied);
   if(rect.width<=0)continue;
   GUI.color=lever.Open?Color.green:new Color(1f,0.7f,0.2f);
   GUI.Label(rect,I18n.Text($"{arrow}[拉闸] {lever.ExitName} · {lever.Distance:F0}米 · {(lever.Open?"已开启":"未开启")}"),style);
  }
  GUI.color=Color.white;
 }
 static (Rect Rect,string Arrow) PlaceMarker(Vector3 screen,float width,List<(float X,float Y,float W,float H)> occupied){
  if(screen.z<=0){screen.x=Screen.width-screen.x;screen.y=Screen.height-screen.y;}
  float rawY=Screen.height-screen.y,half=width/2;
  float x=Math.Clamp(screen.x,half,Screen.width-half);
  float y=Math.Clamp(rawY,68,Screen.height-32);
  string arrow=screen.x<half?"◀ ":screen.x>Screen.width-half?"▶ ":rawY<68?"▲ ":rawY>Screen.height-32?"▼ ":"● ";
  float left=x-half,top=y-14;
  if(!ExfilPolicy.TryStackMarkerY(top,28,54,Screen.height-18,occupied,left,width,out float stackedY))
   return(new Rect(0,0,0,0),arrow);
  occupied.Add((left,stackedY,width,28));
  return(new Rect(left,stackedY,width,28),arrow);
 }
 static string Direction(Camera camera,Vector3 delta){
  float angle=Vector3.SignedAngle(new Vector3(camera.transform.forward.x,0,camera.transform.forward.z),new Vector3(delta.x,0,delta.z),Vector3.up);
  if(Math.Abs(angle)<22.5f)return "前方";if(Math.Abs(angle)>157.5f)return "后方";
  if(angle>0)return angle<67.5f?"右前方":angle<112.5f?"右侧":"右后方";
  return angle>-67.5f?"左前方":angle>-112.5f?"左侧":"左后方";
 }
 static void Warn(Exception e){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+10;Plugin.Self.Error(e);}
}
