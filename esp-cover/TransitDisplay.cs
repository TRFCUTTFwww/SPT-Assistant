using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class TransitDisplay {
 internal static ConfigEntry<bool> Enabled=null!,BypassRequirements=null!;
 static ConfigEntry<float> Range=null!;
 internal readonly record struct Row(Vector3 Position,string Destination,string State,float Distance,bool Available);
 internal sealed record NavigationTransit(string Id,string Destination,string State,bool Available,float Distance,Vector3 Position,TransitPoint Point);
 internal static readonly List<Row> Rows=new();
 static readonly List<NavigationTransit> navRows=new();
 static readonly Dictionary<IntPtr,(TransitPoint Point,bool Enabled,bool Active,int ActivateAfter)> activatedOriginals=new();
 internal static int Revision;
 static float nextScan,nextError;
 static bool lastBypass;
 static Vector2 scroll;
 static string notice="";

 internal static IReadOnlyList<NavigationTransit> NavigationRows {
  get {
   var origin=Singleton<GameWorld>.Instance?.MainPlayer?.Position??Vector3.zero;
   return navRows.Select(r=>RouteTransit(r,origin)).ToArray();
  }
 }

 static NavigationTransit RouteTransit(NavigationTransit item,Vector3 origin){
  var collider=item.Point!=null?item.Point.GetComponent<Collider>():null;
  var pos=collider!=null?collider.ClosestPoint(origin):item.Position;
  return item with{Distance=Vector3.Distance(origin,pos),Position=pos};
 }

 internal static bool TryNavigationTransit(string id,out NavigationTransit? transit){
  transit=null;
  var item=navRows.FirstOrDefault(r=>r.Id==id);
  var player=Singleton<GameWorld>.Instance?.MainPlayer;
  if(item==null||item.Point==null||player==null)return false;
  transit=RouteTransit(item,player.Position);
  return true;
 }

 internal static bool IsPlayerInsideAny(Player player){
  if(player==null)return false;
  foreach(var item in navRows){
   var pt=item.Point;if(pt==null)continue;
   try{
    if(pt._playerGroups!=null&&pt._playerGroups.ContainsKey(player.ProfileId))return true;
    if(pt._playerEnterBuffer!=null&&pt._playerEnterBuffer.Contains(player))return true;
   }catch{}
  }
  return false;
 }

 internal static void Initialize(Plugin p){
  Enabled=CnConfig.Bind(p.Config,"15. Transit points","Enabled",true);
  Range=CnConfig.Bind(p.Config,"15. Transit points","Maximum distance",2000f,new ConfigDescription("",new AcceptableValueRange<float>(50,5000)));
  BypassRequirements=FeatureConfig.Bind("15. Transit points","Bypass transit requirements","过图免条件与人数限制",false,
   "仅对本地玩家跳过过图点的前置任务、钥匙物品与组队人数检查。");
  try{
   foreach(string method in new[]{"CheckInitialRequirements","CheckAlivePartySizeRequirement"}){
    var target=AccessTools.Method(typeof(TransitPoint),method,new[]{typeof(Player)});
    if(target!=null)p.Patches.Patch(target,prefix:new HarmonyMethod(typeof(TransitDisplay),nameof(AllowLocalTransit)));
   }
  }catch(Exception e){p.Log.LogWarning("Transit requirement hooks unavailable: "+e.Message);}
 }

 static bool AllowLocalTransit(Player __0,ref bool __result){
  if(!BypassRequirements.Value||!RaidClock.Active||__0==null||!__0.IsYourPlayer||Singleton<GameWorld>.Instance?.MainPlayer?.Pointer!=__0.Pointer)return true;
  __result=true;return false;
 }

 static void RestoreActivations(){
  foreach(var entry in activatedOriginals.Values){
   try{
    if(entry.Point==null)continue;
    entry.Point.Enabled=entry.Enabled;
    entry.Point.IsActive=entry.Active;
    if(entry.Point.parameters!=null)entry.Point.parameters.activateAfterSec=entry.ActivateAfter;
   }catch{}
  }
  activatedOriginals.Clear();
 }

 internal static void Reset(){
  RestoreActivations();
  Rows.Clear();
  navRows.Clear();
  nextScan=0;
  lastBypass=false;
  notice="";
  Revision++;
 }

 internal static void RequestImmediateScan(){nextScan=0;}

 internal static void Tick(GameWorld? world,Player? player){
  if(world==null||player==null){if(Rows.Count>0||navRows.Count>0||activatedOriginals.Count>0)Reset();return;}
  bool bypass=BypassRequirements.Value;
  if(Time.unscaledTime<nextScan&&lastBypass==bypass)return;
  nextScan=Time.unscaledTime+1;
  lastBypass=bypass;
  Rows.Clear();
  navRows.Clear();
  Revision++;
  bool wantsData=Enabled.Value||InterfaceMenu.Open||GroundNavigation.WantsTransitData||TeleportControl.WantsExitData||ExfilDepartureAlert.Enabled;
  if(!wantsData)return;
  try{
   var controller=world.TransitController;var points=controller?.pointsById;if(points==null)return;
   double elapsed=RaidClock.CaptureTime()?.ElapsedSeconds??0;
   foreach(var point in points.Values){
    if(point==null)continue;
    try{
     var parameters=point.parameters;if(parameters==null)continue;
     var collider=point.GetComponent<Collider>();var position=collider!=null&&collider.bounds.size.sqrMagnitude>0.000001f?collider.bounds.center:point.transform.position;
     float distance=Vector3.Distance(player.Position,position);
     string target=parameters.target??"",name=TransitDestinationRules.KnownMapName(parameters.location)??TransitDestinationRules.KnownMapName(target)??"";
     var client=controller!.TryCast<ClientTransitController>();
     if(name.Length==0&&client!=null&&client.TryGetLocation(target,out var location)&&location!=null)name=TransitDestinationRules.KnownMapName(location.Id)??LocalizationExtensions.Localized(location.Name,EStringCase.None);
     if(string.IsNullOrWhiteSpace(name)||name.Length==24)name=LocalizationExtensions.Localized(parameters.description??parameters.name,EStringCase.None);
     if(string.IsNullOrWhiteSpace(name))name="转移点";
     bool met=true;var tips=new List<string>();
     if(!bypass&&point.Requirements!=null)foreach(var requirement in point.Requirements){if(requirement==null||requirement.Met(player))continue;met=false;var tip=requirement.GetLocalizedTip();if(!string.IsNullOrWhiteSpace(tip))tips.Add(tip.Replace('\n',' '));}
     bool active=controller.settings!=null&&controller.settings.active&&point.Enabled&&point.IsActive;
     int waitSec=ExfilControlRules.ResolveRemainingTransitActivateSeconds(parameters.activateAfterSec,elapsed);
     string state=!point.Enabled?"未启用":!active?(waitSec>0?$"等待开启 · 倒计时 {ExfilDisplay.Clock(waitSec)}":"未开启"):!met?"条件未满足":"可用";
     if(bypass&&active)state+=" · 免条件";
     if(tips.Count>0)state+=" · "+string.Join(" / ",tips.Take(2));
     string id=point.Pointer.ToInt64().ToString();
     navRows.Add(new(id,name,state,active&&met,distance,position,point));
     if(Enabled.Value&&distance<=Range.Value)
      Rows.Add(new(position,name,state,distance,active&&met));
    }catch(Exception e){Warn(e);}
   }
   Rows.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
   navRows.Sort((a,b)=>(a.Available?0:1).CompareTo(b.Available?0:1)!=0?(a.Available?0:1).CompareTo(b.Available?0:1):a.Distance.CompareTo(b.Distance));
  }catch(Exception e){Warn(e);}
 }

 static void ActivatePoint(TransitPoint point,TransitController? controller){
  if(controller?.settings!=null)controller.settings.active=true;
  var parameters=point.parameters;
  if(!activatedOriginals.ContainsKey(point.Pointer))
   activatedOriginals[point.Pointer]=(point,point.Enabled,point.IsActive,parameters?.activateAfterSec??0);
  if(parameters!=null){parameters.active=true;parameters.activateAfterSec=0;}
  point.Enabled=true;
  point.IsActive=true;
 }

 static void RunAction(Action work){
  try{work();}
  catch(Exception e){notice=e.Message;FeatureToasts.Show(notice);Warn(e);}
 }

 static void ActivateSingle(NavigationTransit row){
  var world=Singleton<GameWorld>.Instance;
  if(!RaidClock.Active||world==null||row.Point==null)throw new ArgumentException("请先进入战局。");
  ActivatePoint(row.Point,world.TransitController);
  RequestImmediateScan();
  notice=$"已立即开启过图点：前往 {row.Destination}";
  FeatureToasts.Show(notice);
 }

 static void ActivateAll(){
  var world=Singleton<GameWorld>.Instance;
  if(!RaidClock.Active||world?.TransitController?.pointsById is not {} points)throw new ArgumentException("当前战局暂无过图控制器。");
  int count=0;
  foreach(var pt in points.Values){
   if(pt==null)continue;
   ActivatePoint(pt,world.TransitController);
   count++;
  }
  RequestImmediateScan();
  notice=count>0?$"已一键开启全图过图点 ×{count}":"当前地图没有过图点。";
  FeatureToasts.Show(notice);
 }

 internal static void DrawPage(Rect rect){
  float x=rect.x,y=rect.y,w=rect.width;
  InterfaceMenu.Label(new Rect(x,y,w-140,28),"地图过图与交互",InterfaceMenu.Accent,19);
  if(InterfaceMenu.Button(new Rect(rect.xMax-132,y,132,28),"刷新过图点"))RunAction(RequestImmediateScan);
  y+=36;
  var entries=InterfaceMenu.EntriesForPage("传送与导航","地图过图");
  int cols=w>=640?2:1;
  float cardW=(w-24-12*(cols-1))/cols;
  float configH=MathF.Ceiling(entries.Length/(float)cols)*96+8;
  var rows=navRows.ToArray();
  float listH=rows.Length*96+90;
  var view=new Rect(x,y,w,Math.Max(120,rect.yMax-y-48));
  scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,w-20,Math.Max(view.height-1,configH+listH)));
  try{
   float cy=0;
   for(int i=0;i<entries.Length;i++)
    InterfaceMenu.DrawEntry(entries[i],new Rect(4+i%cols*(cardW+12),cy+i/cols*96,cardW,88));
   cy+=configH;
   bool inRaid=RaidClock.Active;
   bool old=GUI.enabled;GUI.enabled=old&&inRaid;
   float half=(w-34)/2;
   if(InterfaceMenu.Button(new Rect(4,cy,half,34),"一键激活全图过图点"))RunAction(ActivateAll);
   GUI.enabled=old&&activatedOriginals.Count>0;
   if(InterfaceMenu.Button(new Rect(12+half,cy,half,34),"恢复过图原始开启状态"))RunAction(()=>{RestoreActivations();RequestImmediateScan();notice="已恢复过图点原始开启状态。";FeatureToasts.Show(notice);});
   GUI.enabled=old;
   cy+=46;
   if(!inRaid){
    InterfaceMenu.Paragraph(new Rect(4,cy,w-28,44),"进入战局后显示当前地图全部过图转移点、开启倒计时，支持立即开启、路面导航与安全传送。",null,13);
   }else if(rows.Length==0){
    InterfaceMenu.Paragraph(new Rect(4,cy,w-28,44),"当前地图没有过图转移点，或过图数据仍在初始化。",null,13);
   }else{
    for(int i=0;i<rows.Length;i++){
     var row=rows[i];float ry=cy+i*96,rw=w-26;
     InterfaceMenu.Surface(new Rect(4,ry,rw,88),Color.Lerp(InterfaceMenu.Background,InterfaceMenu.Text,.04f),9);
     InterfaceMenu.Label(new Rect(16,ry+6,rw-24,24),$"转移 → {row.Destination} · {row.Distance:F0} 米",row.Available?Color.cyan:InterfaceMenu.Accent,14);
     InterfaceMenu.Paragraph(new Rect(16,ry+30,rw-24,22),row.State,null,11);
     float bx=16,by=ry+54;
     if(InterfaceMenu.Button(new Rect(bx,by,88,26),"路面导航",GroundNavigation.IsTransitTarget(row.Id)))
      RunAction(()=>GroundNavigation.ToTransit(row.Id,row.Destination));
     bx+=94;
     if(InterfaceMenu.Button(new Rect(bx,by,88,26),"传送附近"))
      RunAction(()=>TeleportControl.ToTransit(row.Id));
     bx+=94;
     bool activeNow=row.Point!=null&&row.Point.Enabled&&row.Point.IsActive;
     if(InterfaceMenu.Button(new Rect(bx,by,96,26),activeNow?"已开启":"立即开启",activeNow))
      RunAction(()=>ActivateSingle(row));
    }
   }
  }finally{GUI.EndScrollView();}
  InterfaceMenu.Paragraph(new Rect(x,rect.yMax-42,w,40),notice.Length>0?notice:"过图免条件仅作用于本地玩家，也可单点提前取消过图等待倒计时。",InterfaceMenu.Accent,12);
 }

 internal static void Draw(Camera camera,GUIStyle style){
  if(!Enabled.Value)return;
  foreach(var row in Rows){
   var point=OverlayProjection.ScreenPoint(camera,row.Position);if(!OverlayProjection.InView(camera,point))continue;
   var old=GUI.color;
   try{GUI.color=row.Available?Color.cyan:Color.gray;GUI.Label(new Rect(point.x-200,Screen.height-point.y-24,400,48),I18n.Text($"转移 → {row.Destination} [{row.Distance:F0}米]\n{row.State}"),style);}finally{GUI.color=old;}
  }
 }
 static void Warn(Exception e){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+10;Plugin.Self.Error(e);}
}
