using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class BulletTrajectories {
 sealed record Meshes(TrajectoryTube.Geometry Core,TrajectoryTube.Geometry Glow,int Revision,float Diameter,float GlowScale);
 sealed class Trace {
  internal Shot? Shot;internal int Fire,Seed,Fragment;internal IntPtr Pointer;internal Vector3 Origin;internal float Finished,Next;
  internal readonly TrajectoryPath Path=new();internal Task<Meshes>? Build;internal BulletTrailVisual? Visual;
  internal int BuiltRevision=-1;internal float BuiltDiameter,BuiltGlow;
 }
 static ConfigEntry<bool> enabled=null!;
 static ConfigEntry<float> lifetime=null!,diameter=null!,glow=null!;
 static ConfigEntry<string> color=null!;
 static readonly List<Trace> traces=new();static readonly Dictionary<IntPtr,Trace> active=new();
 static IntPtr world;static float nextError;
 internal static void Initialize(Plugin plugin){
  const string section="40. 弹道与伤害预览";
  enabled=FeatureConfig.Bind(section,"Bullet trails","显示玩家子弹轨迹",true,"记录玩家真实子弹路径，使用有深度遮挡的三维亮芯与光晕。");
  lifetime=FeatureConfig.Bind(section,"Trail lifetime","弹道保留秒数",2.5f,"命中后保留的时间；负数表示保留至本局结束。",new AcceptableValueRange<float>(0,15));
  diameter=FeatureConfig.Bind(section,"Trail diameter meters","三维弹道直径（米）",.025f,"世界尺寸；远处自然变细，正数。",new AcceptableValueRange<float>(.002f,.1f));
  glow=FeatureConfig.Bind(section,"Trail glow scale","弹道外层光晕倍数",2.4f,"相对亮芯直径；0 可关闭外层光晕。",new AcceptableValueRange<float>(0,6));
  color=FeatureConfig.Bind(section,"Trail color","弹道颜色（十六进制）","#FFCB6B");
  try{
   foreach(var method in typeof(BallisticsCalculator).GetMethods().Where(m=>m.Name=="Shoot"&&m.DeclaringType==typeof(BallisticsCalculator)))plugin.Patches.Patch(method,prefix:new HarmonyMethod(typeof(BulletTrajectories),nameof(Started)));
   if(AccessTools.Method(typeof(BallisticsCalculator),"CreateShot") is {} createShot)plugin.Patches.Patch(createShot,postfix:new HarmonyMethod(typeof(BulletTrajectories),nameof(CreatedShot)));
   plugin.Patches.Patch(AccessTools.Method(typeof(Shot),"ReturnShotToPool"),prefix:new HarmonyMethod(typeof(BulletTrajectories),nameof(Returning)));
   plugin.Log.LogInfo("Bullet trajectories ready: complete native shot history, world-space tubes, depth-tested glow");
  }catch(Exception error){plugin.Log.LogError("Bullet trajectory hooks: "+error);}
 }
 internal static void Reset(){
  foreach(var trace in traces)trace.Visual?.Dispose();
  traces.Clear();active.Clear();BulletTrailVisual.DisposeMaterials();world=IntPtr.Zero;
 }
 static bool Same(Trace trace,Shot shot)=>shot.Pointer==trace.Pointer&&shot.FireIndex==trace.Fire&&shot.RandomSeed==trace.Seed&&shot.FragmentIndex==trace.Fragment;
 static void CreatedShot(Shot __result){if(__result!=null)Started(__result);}
 static void Started(Shot __0){
  CombatAssist.OnPlayerShot(__0);if(!enabled.Value||!RaidClock.Active||__0==null)return;
  try{
   var current=Singleton<GameWorld>.Instance;var player=current?.MainPlayer;if(player==null||__0.PlayerRaidId!=player.RaidId)return;
   if(world!=current!.Pointer){Reset();world=current.Pointer;}
   if(active.TryGetValue(__0.Pointer,out var prior)){if(Same(prior,__0))return;Finish(prior);}
   var trace=new Trace{Shot=__0,Pointer=__0.Pointer,Fire=__0.FireIndex,Seed=__0.RandomSeed,Fragment=__0.FragmentIndex,Origin=__0.MasterOrigin};
   traces.Add(trace);active[trace.Pointer]=trace;Append(trace,trace.Origin);Append(trace,__0.CurrentPosition);
  }catch(Exception error){Warn(error);}
 }
 static void Append(Trace trace,Vector3 point)=>trace.Path.Add(new(point.x,point.y,point.z));
 static void Capture(Trace trace,Shot shot,bool final){
  if(final){
   var history=shot.PositionHistory;
   if(history!=null&&history.Count>=2){trace.Path.Clear();Append(trace,trace.Origin);for(int i=0;i<history.Count;i++)Append(trace,history[i]);}
  }
  Append(trace,shot.CurrentPosition);
 }
 static void Finish(Trace trace){trace.Shot=null;trace.Finished=Time.unscaledTime;active.Remove(trace.Pointer);}
 static void Returning(Shot __0){
  if(!enabled.Value||__0==null||!active.TryGetValue(__0.Pointer,out var trace))return;
  try{if(Same(trace,__0))Capture(trace,__0,true);Finish(trace);}catch(Exception error){Finish(trace);Warn(error);}
 }
 static Meshes BuildMeshes(System.Numerics.Vector3[] points,int revision,float diameter,float glow)=>
  new(TrajectoryTube.Build(points,diameter*.5f),TrajectoryTube.Build(points,diameter*.5f*glow),revision,diameter,glow);
 static void Render(Trace trace,Color tint,float now){
  float width=diameter.Value,halo=glow.Value;
  if(trace.Build?.IsCompleted==true){
   var task=trace.Build;trace.Build=null;
   try{
    var data=task.GetAwaiter().GetResult();trace.BuiltRevision=data.Revision;trace.BuiltDiameter=data.Diameter;trace.BuiltGlow=data.GlowScale;
    trace.Visual??=new();trace.Visual.Update(data.Core,data.Glow);
   }catch(Exception error){trace.BuiltRevision=trace.Path.Revision;trace.BuiltDiameter=width;trace.BuiltGlow=halo;Warn(error);}
  }
  bool valid=float.IsFinite(width)&&width>0&&float.IsFinite(halo)&&halo>=0;
  if(valid&&trace.Build==null&&trace.Path.Points.Count>=2&&(trace.BuiltRevision!=trace.Path.Revision||trace.BuiltDiameter!=width||trace.BuiltGlow!=halo)){
   var points=trace.Path.Points.ToArray();int revision=trace.Path.Revision;
   trace.Build=Task.Run(()=>BuildMeshes(points,revision,width,halo));
  }
  float life=ExpiryRules.Lifetime(lifetime.Value),fade=trace.Shot!=null?1:Math.Clamp(1-(now-trace.Finished)/Math.Max(.001f,life),0,1);
  trace.Visual?.Style(tint,fade,valid&&!DirectorStage.HudHidden);
 }
 internal static void Tick(GameWorld? current){
  if(!enabled.Value||current==null||!RaidClock.Active){if(traces.Count>0)Reset();return;}
  if(world!=IntPtr.Zero&&world!=current.Pointer){Reset();return;}
  float now=Time.unscaledTime;
  foreach(var trace in traces){
   if(trace.Shot==null||now<trace.Next)continue;trace.Next=now+.025f;
   try{var shot=trace.Shot;if(!Same(trace,shot)){Finish(trace);continue;}Capture(trace,shot,false);if(shot.IsShotFinished){Capture(trace,shot,true);Finish(trace);}}
   catch(Exception error){Finish(trace);Warn(error);}
  }
  for(int i=traces.Count-1;i>=0;i--){var trace=traces[i];if(trace.Shot==null&&now-trace.Finished>ExpiryRules.Lifetime(lifetime.Value)){trace.Visual?.Dispose();traces.RemoveAt(i);}}
  var tint=ColorUtility.TryParseHtmlString(color.Value,out var chosen)?chosen:new Color(1,.8f,.42f);
  foreach(var trace in traces)try{Render(trace,tint,now);}catch(Exception error){Warn(error);}
 }
 static void Warn(Exception error){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+20;Plugin.Self.Log.LogWarning("Bullet trajectories: "+error.Message);}
}
