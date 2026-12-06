using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.AI;
using NVector=System.Numerics.Vector3;
namespace LocalSpt5Esp;
internal static partial class GroundNavigation {
 enum Destination { None,Loot,Exit,Transit,Quest,Chat }
 static ConfigEntry<bool> enabled=null!,showHud=null!;
 static ConfigEntry<float> horizon=null!,spacing=null!,width=null!;
 static ConfigEntry<KeyCode> toggleKey=null!;
 static Destination kind;
 static string targetKey="",targetName="",message="请选择物品、撤离点或任务地点。",problem="";
 static IntPtr worldPointer;
 static Vector3 plannedOrigin,plannedGoal;
 static float nextPlan,nextVisual,nextError,remaining,distanceFromPath;
 static bool partial,arrived,forcePlan=true;
 static float lastPlannedAt;
 static NVector[] route=Array.Empty<NVector>();
 static NavMeshPath? nativePath;
 static readonly GroundRouteVisual groundRoute=new("Local.Spt5.GroundNavigation");
 internal static float Horizon=>horizon.Value;
 internal static float ArrowSpacing=>spacing.Value;
 internal static float LineWidth=>width.Value;
 static Vector2 scroll;
 internal static bool WantsExitData=>enabled!=null&&enabled.Value&&RaidClock.Active;
 internal static bool WantsTransitData=>enabled!=null&&enabled.Value&&RaidClock.Active&&(kind==Destination.Transit||InterfaceMenu.Open);
 internal static bool WantsQuestData=>kind==Destination.Quest&&RaidClock.Active;
 internal static bool IsQuestTarget(string key)=>kind==Destination.Quest&&targetKey==key&&RaidClock.Active&&worldPointer==Singleton<GameWorld>.Instance?.Pointer;
 internal static bool IsExitTarget(string key)=>kind==Destination.Exit&&targetKey==key&&RaidClock.Active&&worldPointer==Singleton<GameWorld>.Instance?.Pointer;
 internal static bool IsTransitTarget(string key)=>kind==Destination.Transit&&targetKey==key&&RaidClock.Active&&worldPointer==Singleton<GameWorld>.Instance?.Pointer;
 internal static void ToQuest(string key){
  if(!QuestLocations.TryNavigationTarget(key,out _,out var name)){message="该任务地点已完成或不在当前战局，请刷新任务地点。";return;}
  Clear();kind=Destination.Quest;targetKey=key;targetName=name;worldPointer=Singleton<GameWorld>.Instance.Pointer;enabled.Value=true;message="正在寻找任务地点路线…";
 }
 static NVector N(Vector3 p)=>new(p.x,p.y,p.z);
 static Vector3 U(NVector p)=>new(p.X,p.Y,p.Z);
 internal static void Initialize(){enabled=FeatureConfig.Bind("33. 路面导航","Enabled","启用路面导航",true);showHud=FeatureConfig.Bind("33. 路面导航","Show navigation HUD","显示导航信息窗",true);horizon=FeatureConfig.Bind("33. 路面导航","Draw distance","前方路线显示长度（米）",80f,"",new AcceptableValueRange<float>(15,200));spacing=FeatureConfig.Bind("33. 路面导航","Arrow spacing","路面箭头间距（米）",3f,"",new AcceptableValueRange<float>(1,8));width=FeatureConfig.Bind("33. 路面导航","Line width","路线宽度（米）",.12f,"",new AcceptableValueRange<float>(.04f,.35f));toggleKey=FeatureConfig.Bind("33. 路面导航","Toggle key","导航暂停／继续（Ctrl + 按键）",KeyCode.G);}
 internal static void ToLoot(string key,string name){if(!RaidClock.Active){message="请进入战局后选择目标。";return;}Clear();kind=Destination.Loot;targetKey=key;targetName=name;worldPointer=Singleton<GameWorld>.Instance.Pointer;enabled.Value=true;RaidLoot.SelectNavigationTarget(key);message="正在寻找可行走路线…";}
 static void ToExit(string key,string name){if(!RaidClock.Active){message="请进入战局后选择目标。";return;}Clear();kind=Destination.Exit;targetKey=key;targetName=name;worldPointer=Singleton<GameWorld>.Instance.Pointer;enabled.Value=true;message="正在寻找撤离路线…";}
 internal static void ToExitFromControl(string key,string name)=>ToExit(key,name);
 internal static void ToTransit(string key,string name){if(!RaidClock.Active){message="请进入战局后选择目标。";return;}Clear();kind=Destination.Transit;targetKey=key;targetName="过图 → "+name;worldPointer=Singleton<GameWorld>.Instance.Pointer;enabled.Value=true;message="正在寻找过图点路线…";}
 internal static void Clear(){kind=Destination.None;targetKey=targetName="";route=Array.Empty<NVector>();nextPlan=nextVisual=0;remaining=distanceFromPath=0;forcePlan=true;arrived=partial=false;problem="";message="导航已停止。";Hide();}
 static void Hide(){groundRoute.Hide();}
 static bool Target(out Vector3 position,out string state){position=default;state="";if(kind==Destination.Chat){position=chatGoal;return true;}if(kind==Destination.Quest)return QuestLocations.TryNavigationTarget(targetKey,out position,out _);if(kind==Destination.Loot)return RaidLoot.TryNavigationTarget(targetKey,out position,out _);if(kind==Destination.Exit){if(ExfilDisplay.TryNavigationExit(targetKey,out var exit)&&exit!=null){position=exit.Position;state=exit.Available?"":exit.State;return true;}}if(kind==Destination.Transit){if(TransitDisplay.TryNavigationTransit(targetKey,out var transit)&&transit!=null){position=transit.Position;state=transit.Available?"":transit.State;return true;}}return false;}
 internal static void Tick(GameWorld? world,Player? player){try{
  if(!RaidClock.Active||world==null||player==null){if(worldPointer!=IntPtr.Zero||kind!=Destination.None){Clear();worldPointer=IntPtr.Zero;groundRoute.DestroyVisual();}return;}
  if(worldPointer!=IntPtr.Zero&&worldPointer!=world.Pointer){Clear();worldPointer=IntPtr.Zero;groundRoute.DestroyVisual();return;}
  if(Hotkeys.Pressed(toggleKey.Value))enabled.Value=!enabled.Value;
  if(kind==Destination.None||!enabled.Value){Hide();return;}
  if(!Target(out var goal,out var state)){bool quest=kind==Destination.Quest;Clear();message=quest?"任务地点已完成、任务已结束或已离开当前地图，导航已停止。":"目标已被取走、撤离点已移除或场景已改变。";return;}
  float direct=Vector3.Distance(player.Position,goal);
  if(new Vector2(player.Position.x-goal.x,player.Position.z-goal.z).magnitude<=1.8f&&Math.Abs(player.Position.y-goal.y)<=2f){arrived=true;route=Array.Empty<NVector>();Hide();message="已到达目标附近"+(state.Length>0?" · "+state:kind==Destination.Exit?"，请确认撤离条件。":kind==Destination.Quest?"，请按任务要求完成目标。":"，请交互拾取。");return;}
  if(arrived){arrived=false;nextPlan=0;}
  if(Time.unscaledTime>=nextPlan){nextPlan=Time.unscaledTime+2;if(forcePlan||Time.unscaledTime-lastPlannedAt>=8||route.Length<2||Vector3.Distance(player.Position,plannedOrigin)>2.5f||Vector3.Distance(goal,plannedGoal)>1.5f||distanceFromPath>2)Plan(player.Position,goal);}
  if(route.Length<2){Hide();return;}
  var progress=RouteGeometry.Project(route,N(player.Position));distanceFromPath=progress.Distance;remaining=Math.Max(0,RouteGeometry.Length(route)-progress.Along);
  if(remaining<1.2f){Hide();message=(partial?"已到可寻路区域末端":"已到目标附近的道路末端")+" · 目标距离 "+direct.ToString("F0")+" 米，请检查入口或目标高度。";return;}
  message=(partial?"部分路线":"路线已规划")+" · 路程 "+remaining.ToString("F0")+" 米"+(distanceFromPath>3?" · 偏离路线，正在重算":"")+(state.Length>0?" · "+state:"");
  if(Time.unscaledTime>=nextVisual){nextVisual=Time.unscaledTime+.18f;var points=RouteGeometry.Slice(route,progress,horizon.Value);CheckObstacle(player.Position,progress);if(!groundRoute.Render(points,width.Value,spacing.Value,partial?new Color(1,.76f,.2f,.9f):new Color(.22f,1,.74f,.9f)))problem="路面材质不可用，保留导航信息。";}
 }catch(Exception e){route=Array.Empty<NVector>();Hide();message="寻路暂不可用："+e.Message;Warn(e);}}
 static void Plan(Vector3 origin,Vector3 goal){
  forcePlan=false;lastPlannedAt=Time.unscaledTime;plannedOrigin=origin;plannedGoal=goal;route=Array.Empty<NVector>();partial=false;problem="";
  nativePath??=new NavMeshPath();
  float bestGap=float.PositiveInfinity;bool sourceFound=false,targetFound=false;
  if(AiNavigation.TrySample(origin,out var from,2.5f,1.8f)){
   sourceFound=true;
   foreach(float radius in new[]{1.5f,3.5f}){
    if(!AiNavigation.TrySample(goal,out var to,radius,2.8f))continue;
    targetFound=true;
    nativePath.ClearCorners();
    if(!NavMesh.CalculatePath(from.position,to.position,NavMesh.AllAreas,nativePath))continue;
    var corners=RouteGeometry.Clean(nativePath.corners.Select(N));if(corners.Length<2||nativePath.status==NavMeshPathStatus.PathInvalid)continue;
    bool complete=nativePath.status==NavMeshPathStatus.PathComplete;float gap=Vector3.Distance(U(corners[^1]),goal);int special=-1;for(int j=0;j<corners.Length-1;j++)if(RouteGeometry.SpecialConnection(corners[j],corners[j+1])){special=j;break;}
    if(special>=0){corners=corners.Take(special+1).ToArray();complete=false;if(corners.Length<2)continue;gap=Vector3.Distance(U(corners[^1]),goal);}
    if(!complete&&gap>=bestGap)continue;route=corners;partial=!complete;bestGap=gap;if(special>=0)problem="路线在特殊连接前停止，请手动通过。";if(complete){message="路线已规划";Plugin.Self.Log.LogInfo($"Navigation path: target={targetName}, agent=0, corners={route.Length}, length={RouteGeometry.Length(route):F1}, endpoint gap={gap:F1}");return;}
   }
  }
  if(route.Length>=2){message="只能找到部分路线，末端需自行寻找通道。";return;}message=!sourceFound?"当前位置没有可用道路网格，请走回地面后重试。":!targetFound?"目标附近没有可用道路网格，可尝试靠近后重算。":"当前寻路网格没有连接到目标，无法生成路线。";
 }
 static void CheckObstacle(Vector3 origin,RouteGeometry.Projection progress){problem=partial?"末端可能需要门、楼梯或特殊通道。":"";int next=Math.Min(route.Length-1,progress.Segment+1);var destination=U(route[next]);var delta=destination-origin;float length=delta.magnitude;if(length<.2f)return;if(Physics.Raycast(origin+Vector3.up*.85f,delta.normalized,out var hit,Math.Min(3,length),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){var door=hit.collider?.GetComponentInParent<Door>();if(door!=null)problem=door.DoorState==EDoorState.Locked?"前方是锁门，请先解锁或寻找其他入口。":"前方有门，请手动开门通过。";}}
 static string Instruction(Camera? camera,Player player){if(route.Length<2)return "";var p=RouteGeometry.Project(route,N(player.Position));int next=Math.Min(route.Length-1,p.Segment+1);var delta=U(route[next])-player.Position;if(Math.Abs(delta.y)>1&&new Vector2(delta.x,delta.z).magnitude<8)return delta.y>0?"沿箭头上楼／上坡":"沿箭头下楼／下坡";var forward=camera?.transform.forward??player.transform.forward;forward.y=0;delta.y=0;if(delta.sqrMagnitude<.1f)return "沿路面箭头前进";float angle=Vector3.SignedAngle(forward,delta,Vector3.up);return Math.Abs(angle)>130?"转身跟随路线":angle>35?"向右跟随路线":angle< -35?"向左跟随路线":"沿路面箭头前进";}
 internal static void DrawHud(Camera? camera,Player? player){if(!showHud.Value||!enabled.Value||kind==Destination.None||player==null||!RaidClock.Active)return;using var windowOpacity=InterfaceMenu.BeginWindow("navigation");var rect=InterfaceMenu.Place("navigation",new Rect(Math.Max(12,Screen.width/2-190),Math.Max(12,Screen.height-172),380,72));InterfaceMenu.Panel(rect);InterfaceMenu.Label(new Rect(rect.x+10,rect.y+5,rect.width-20,24),"导航 · "+targetName,InterfaceMenu.Accent,13);InterfaceMenu.Label(new Rect(rect.x+10,rect.y+28,rect.width-20,20),message,null,11);InterfaceMenu.Label(new Rect(rect.x+10,rect.y+49,rect.width-20,20),problem.Length>0?problem:Instruction(camera,player),partial?Color.yellow:InterfaceMenu.Text,11);}
 internal static void Draw(Rect rect){
  InterfaceMenu.Label(new Rect(rect.x,rect.y,rect.width,28),"路面导航",InterfaceMenu.Accent,18);InterfaceMenu.Paragraph(new Rect(rect.x,rect.y+38,rect.width,49),"跟随路面箭头前进，黄色路段表示路线尚未完整。",null,12);
  float col=(rect.width-24)/3;if(InterfaceMenu.Button(new Rect(rect.x,rect.y+98,col,33),"导航到选中物品")){var selected=RaidLoot.NavigationSelection;if(selected!=null)ToLoot(selected.Key,selected.Name);else message="请先在「本局物品」选中高亮物品。";}
  if(InterfaceMenu.Button(new Rect(rect.x+col+12,rect.y+98,col,33),enabled.Value?"暂停导航 · Ctrl+"+toggleKey.Value:"继续导航 · Ctrl+"+toggleKey.Value,enabled.Value))enabled.Value=!enabled.Value;
  if(InterfaceMenu.Button(new Rect(rect.x+(col+12)*2,rect.y+98,col,33),"停止并清除目标"))Clear();
  InterfaceMenu.Paragraph(new Rect(rect.x,rect.y+148,rect.width,67),(targetName.Length>0?"目标："+targetName+"\n":"")+message+(problem.Length>0?"\n"+problem:""),partial?Color.yellow:InterfaceMenu.Text,13);
  if(InterfaceMenu.Button(new Rect(rect.x,rect.y+226,155,30),"立即重新规划")){nextPlan=0;forcePlan=true;}InterfaceMenu.Label(new Rect(rect.x+172,rect.y+226,rect.width-172,30),"偏离路线、目标移动或道路变化时自动重算",null,12);
  InterfaceMenu.Label(new Rect(rect.x,rect.y+276,rect.width-172,26),"选择撤离点",InterfaceMenu.Accent,15);
  if(InterfaceMenu.Button(new Rect(rect.xMax-160,rect.y+272,160,32),"选择任务地点"))InterfaceMenu.Navigate("传送与导航","任务定位");
  var exits=ExfilDisplay.NavigationRows.OrderBy(e=>e.Available?0:1).ThenBy(e=>e.Distance).ToList();var transits=TransitDisplay.NavigationRows.OrderBy(t=>t.Available?0:1).ThenBy(t=>t.Distance).ToList();int totalRows=exits.Count+transits.Count;var view=new Rect(rect.x,rect.y+316,rect.width,Math.Max(50,rect.height-328));scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,view.width-18,Math.Max(50,totalRows*73)));for(int i=0;i<exits.Count;i++){var exit=exits[i];float y=i*73;InterfaceMenu.Paragraph(new Rect(0,y,view.width-160,65),exit.Name+" · "+exit.Distance.ToString("F0")+" 米\n"+exit.State,exit.Available?InterfaceMenu.Text:Color.gray,12);if(InterfaceMenu.Button(new Rect(view.width-145,y+10,117,33),targetKey==exit.Id&&kind==Destination.Exit?"当前目标":"导航到这里",targetKey==exit.Id&&kind==Destination.Exit))ToExit(exit.Id,exit.Name);}for(int j=0;j<transits.Count;j++){var transit=transits[j];float y=(exits.Count+j)*73;InterfaceMenu.Paragraph(new Rect(0,y,view.width-160,65),"[过图] → "+transit.Destination+" · "+transit.Distance.ToString("F0")+" 米\n"+transit.State,transit.Available?Color.cyan:Color.gray,12);if(InterfaceMenu.Button(new Rect(view.width-145,y+10,117,33),targetKey==transit.Id&&kind==Destination.Transit?"当前目标":"导航到这里",targetKey==transit.Id&&kind==Destination.Transit))ToTransit(transit.Id,transit.Destination);}if(totalRows==0)InterfaceMenu.Label(new Rect(0,0,view.width-24,40),RaidClock.Active?"撤离点正在加载；可先选择物品或任务地点导航。":"进入战局后读取撤离点。",null,12);GUI.EndScrollView();
 }
 internal static void Shutdown(){Clear();worldPointer=IntPtr.Zero;groundRoute.DestroyVisual();nativePath?.ClearCorners();nativePath=null;}
 static void Warn(Exception e){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+20;Plugin.Self.Error(e);}
}
