using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Airdrop;
using EFT.SynchronizableObjects;
using HarmonyLib;
using UnityEngine;
using Object=UnityEngine.Object;
namespace LocalSpt5Esp;
internal static partial class AirdropControl {
 static readonly string[] names={"随机种类","综合物资","武器与护甲","食品与医疗","交易材料"};
 static readonly string[] types={"random","mixed","weaponArmor","foodMedical","barter"};
 static readonly string[] qualities={"原版","精选 · 高价值倾向 ×3","高品质 · 高价值倾向 ×8"};
 static ConfigEntry<bool> markers=null!;static int type,quality;static bool custom,loaded;static double threshold;static string notice="";static float nextScan,pointUntil;static IntPtr world;static Vector2 scroll;
 static ConfigEntry<bool> planeMarkers=null!;
 static readonly List<AirdropSynchronizableObject> drops=new();static readonly List<GameObject> points=new();static Vector3? pendingPosition;
 internal static void Initialize(Plugin plugin){InitializeInformation(plugin);planeMarkers=FeatureConfig.Bind("38. 空投控制","Airdrop plane ESP","空投飞机透视定位",true,"显示在途和离场空投飞机的方框、位置、距离与投放状态。");markers=FeatureConfig.Bind("38. 空投控制","Show airdrops","定位已有空投",true,"显示当前战局已经存在的空投位置和距离。");try{plugin.Patches.Patch(typeof(AirdropManager).GetMethod("TakeAirdropPoint",new[]{typeof(bool),typeof(Vector3)}),prefix:new HarmonyMethod(typeof(AirdropControl),nameof(TakePoint)));plugin.Patches.Patch(AccessTools.Method(typeof(AirdropSynchronizableObject),"ApplyAirdropViewType"),postfix:new HarmonyMethod(typeof(AirdropControl),nameof(Track)));plugin.Log.LogInfo("Airdrop control ready: event-tracked crates with native registry recovery");}catch(Exception e){plugin.Log.LogError("Airdrop point hook: "+e);}}
 static bool TakePoint(bool __0,Vector3 __1,ref GameObject __result){if(pendingPosition is not Vector3 position||!RaidClock.Active||Singleton<GameWorld>.Instance?.Pointer!=world||Time.unscaledTime>pointUntil||Vector3.Distance(position,__1)>.5f)return true;var point=new GameObject("Local requested airdrop position");point.transform.position=position;point.AddComponent<AirdropPoint>();points.Add(point);__result=point;pendingPosition=null;return false;}
 static void Track(AirdropSynchronizableObject __instance){if(world==IntPtr.Zero||__instance==null)return;for(int i=0;i<drops.Count;i++)if(drops[i]!=null&&drops[i].Pointer==__instance.Pointer)return;drops.Add(__instance);}
 internal static void Tick(GameWorld? current){if(current==null){if(world!=IntPtr.Zero)Reset();return;}if(world!=current.Pointer){Reset();world=current.Pointer;}if((markers.Value||InterfaceMenu.AirdropPage)&&Time.unscaledTime>=nextScan){nextScan=Time.unscaledTime+15;drops.RemoveAll(d=>d==null||!d.gameObject.activeInHierarchy);var sync=current.SynchronizableObjectLogicProcessor?.GetSynchronizableObjects();if(sync!=null)foreach(var item in sync){var drop=item?.TryCast<AirdropSynchronizableObject>();if(drop!=null&&drop.gameObject.activeInHierarchy)Track(drop);}}if(Time.unscaledTime>pointUntil)pendingPosition=null;TickSuppression();TickInformationSafe(current);}
 internal static void Reset(){RestorePlanes();ResetInformation();drops.Clear();loaded=false;notice="";pendingPosition=null;world=IntPtr.Zero;nextScan=0;foreach(var point in points)if(point!=null)Object.Destroy(point);points.Clear();}
 static void Load(){var settings=NextRaidLoot.Read();custom=settings.AirdropEnabled;type=Math.Max(0,Array.IndexOf(types,settings.AirdropType));quality=settings.AirdropQuality;threshold=settings.ValueThreshold;loaded=true;}
 static string Selection=>custom?I18n.Text(names[type])+" · "+I18n.Text(qualities[quality]):I18n.Text("原版随机空投");

 static void ApplySelection(bool enabled,int nextType,int nextQuality){
  Action(()=>{
   var settings=NextRaidLoot.Read();
   settings.AirdropEnabled=enabled;
   settings.AirdropType=types[nextType];
   settings.AirdropQuality=nextQuality;
   NextRaidLoot.Save(settings);
   custom=enabled;
   type=nextType;
   quality=nextQuality;
   threshold=settings.ValueThreshold;
   loaded=true;
   notice="已保存，作用于随后生成的空投。";
  });
 }

 static void PrepareRequest(){
  EnsureInformation();
  if(Disabled)throw new ArgumentException("请先关闭“关闭空投”开关。");
  if(!RaidClock.Active)throw new ArgumentException("请进入战局后召唤空投。");
  if(direct!=null||flightPending)throw new ArgumentException("正在准备空投，请稍候。");
  Load();
  if(custom&&!NextRaidLoot.ServerStatus.StartsWith("服务端模块已就绪",StringComparison.Ordinal))
   throw new ArgumentException("自定义空投需要服务端模块就绪。");
 }

 static void Summon()=>RequestFlight(false);
 static void RequestFlight(bool immediate){
  PrepareRequest();
  var current=Singleton<GameWorld>.Instance;
  var player=current?.MainPlayer;
  if(current==null||player?.HealthController?.IsAlive!=true)throw new ArgumentException("需要存活的本地角色。");
  if(Manager()?.IsInited!=true)throw new ArgumentException("空投系统尚未就绪。");
  var position=player.Position;
  if(Physics.Raycast(position+Vector3.up*2,Vector3.down,out var hit,8,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
   position=hit.point;
  fastBefore.Clear();
  foreach(var flight in flights)fastBefore.Add(flight.Key);
  pendingPosition=position;
  requestedTarget=position;
  pointUntil=Time.unscaledTime+5;
  flightPending=true;
  fastPending=immediate;
  fastUntil=Time.unscaledTime+45;
  try{
   current.InitAirdrop(null,true,position);
   notice="请求已提交，正在等待目标位置的飞机。";
  }catch{
   ClearFlightRequest();
   throw;
  }
 }
 static void Action(Action action){try{action();}catch(Exception e){notice=e.Message;Plugin.Self.Log.LogWarning("Airdrop control: "+e.Message);}}
 internal static void Draw(Rect rect){if(!loaded)Action(Load);float x=rect.x,y=rect.y,w=rect.width;InterfaceMenu.Label(new Rect(x,y,w,30),"空投",InterfaceMenu.Accent,21);y+=44;InterfaceMenu.DrawEntry(disabled,new Rect(x,y,(w-12)/2,80));InterfaceMenu.DrawEntry(disabledKey,new Rect(x+(w+12)/2,y,(w-12)/2,80));y+=92;if(InterfaceMenu.Button(new Rect(x,y,(w-12)/2,34),"空投箱 ESP",markers.Value))markers.Value=!markers.Value;if(InterfaceMenu.Button(new Rect(x+(w+12)/2,y,(w-12)/2,34),"空投飞机 ESP",planeMarkers.Value))planeMarkers.Value=!planeMarkers.Value;y+=46;float half=(w-12)/2;if(InterfaceMenu.Button(new Rect(x,y,half,36),"本局空投信息",infoPage))infoPage=true;if(InterfaceMenu.Button(new Rect(x+half+12,y,half,36),"种类与品质",!infoPage))infoPage=false;y+=52;var body=new Rect(x,y,w,rect.yMax-y);if(infoPage){DrawInformation(body);return;}scroll=GUI.BeginScrollView(body,scroll,new Rect(0,0,w-20,Math.Max(body.height-1,550)));w-=38;x=8;y=8;
  try{
   if(InterfaceMenu.Button(new Rect(x,y,w,36),custom?"自定义空投 · 开启":"自定义空投 · 关闭",custom))
    ApplySelection(!custom,type,quality);
   y+=50;
   float cell=(w-16)/3;
   for(int i=0;i<names.Length;i++)
    if(InterfaceMenu.Button(new Rect(x+i%3*(cell+8),y+i/3*42,cell,34),names[i],custom&&type==i))
     ApplySelection(true,i,quality);
   y+=98;
   for(int i=0;i<qualities.Length;i++)
    if(InterfaceMenu.Button(new Rect(x,y+i*42,w,34),qualities[i],custom&&quality==i))
     ApplySelection(true,type,i);
   y+=140;
   InterfaceMenu.Label(new Rect(x,y,w,30),I18n.Text("高价值门槛")+"  ₽"+threshold.ToString("N0"),null,14);
   y+=35;
   InterfaceMenu.Paragraph(new Rect(x,y,w,58),"选择后自动保存。倍率影响各类物资的抽取权重，单物品设置优先。",null,13);
   y+=66;
   if(InterfaceMenu.Button(new Rect(x,y,w,34),"重新读取"))Action(()=>{Load();notice="已读取保存值。";});
   y+=46;
   InterfaceMenu.Paragraph(new Rect(x,y,w,100),notice+"\n"+NextRaidLoot.ServerStatus,InterfaceMenu.Accent,12);
  }finally{GUI.EndScrollView();}
 }
 internal static void DrawMarkers(Camera camera,Player player){
  foreach(var marker in Markers(player))VehicleEsp.Draw(camera,marker);
 }
 internal static bool MarkersEnabled=>markers.Value||planeMarkers.Value;
 internal static IEnumerable<VehicleEsp.Marker> Markers(Player player){
  if(markers.Value)foreach(var drop in drops){if(!Active(drop))continue;Vector3 position=drop.transform.position;yield return new(position+Vector3.up*.8f,new Vector3(2,1.6f,2),I18n.Text("空投箱")+" · "+Vector3.Distance(player.Position,position).ToString("F0")+" m",drop.AirdropType+" · "+I18n.Text(DropState(drop)),new Color(.45f,1,.72f));}
  if(planeMarkers.Value)foreach(var flight in flights){var plane=flight.Plane;if(plane==null||plane._syncObject==null||!plane._syncObject.IsActive||plane._syncObject.ObjectId!=flight.Id||plane.SyncObjectTransform==null)continue;Vector3 position=plane.SyncObjectTransform.position;
   yield return new(position,new Vector3(24,6,24),I18n.Text("空投飞机")+" · "+Vector3.Distance(player.Position,position).ToString("F0")+" m",I18n.Text(plane._flyToAirdrop?"前往投放":"已投放，正在离场"),new Color(1,.8f,.3f));
  }
 }
}
