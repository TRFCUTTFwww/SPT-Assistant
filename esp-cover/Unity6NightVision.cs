using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;
using Effects=RenderStackStructure.Core.ImageEffects;
using NativeNight=RenderStackStructure.ImageEffects.NightVisionStructure.NightVision;
namespace LocalSpt5Esp;
internal static class Unity6NightVision {
 sealed record State(bool Enabled,Color Color,float Intensity,float Noise,float Scale,bool UseNoise);
 sealed class Lease(NativeNight target){
  internal NativeNight Target=>target;
  State original=Read(target);State? applied;
  static State Read(NativeNight n)=>new(n.IsEnabled,n.CurrentColor,n.Intensity,n.NoiseIntensity,n.NoiseScale,n.UseNoise);
  static T Merge<T>(T baseline,T current,T last)=>EqualityComparer<T>.Default.Equals(current,last)?baseline:current;
  void Observe(State current){if(applied is not {} last)return;original=new(Merge(original.Enabled,current.Enabled,last.Enabled),Merge(original.Color,current.Color,last.Color),Merge(original.Intensity,current.Intensity,last.Intensity),Merge(original.Noise,current.Noise,last.Noise),Merge(original.Scale,current.Scale,last.Scale),Merge(original.UseNoise,current.UseNoise,last.UseNoise));}
  void Write(State state){var now=Read(target);if(now==state)return;target.CurrentColor=state.Color;target.Intensity=state.Intensity;target.NoiseIntensity=state.Noise;target.NoiseScale=state.Scale;target.UseNoise=state.UseNoise;if(target.IsEnabled!=state.Enabled)target.IsEnabled=state.Enabled;target.ApplySettings();}
  internal void Apply(){
   var profile=NightVisionAssist.ProfileFor(target._camera,out bool enabled);var current=Read(target);Observe(current);
   if(!enabled){if(applied!=null)Write(original);applied=null;return;}
   var desired=profile==null?original with{Enabled=true}:profile.Clarity?original with{Enabled=false}:new State(true,new Color32(profile.R,profile.G,profile.B,profile.A),profile.Intensity,profile.NoiseIntensity,profile.NoiseScale,profile.NoiseIntensity>0);
   Write(desired);applied=Read(target);
  }
  internal void Restore(){if(applied==null)return;Observe(Read(target));Write(original);applied=null;}
 }
 static readonly Dictionary<IntPtr,Lease> leases=new();static float nextError;
 internal static void Initialize(Plugin plugin)=>plugin.Patches.Patch(AccessTools.Method(typeof(Effects),nameof(Effects.Render)),prefix:new HarmonyMethod(typeof(Unity6NightVision),nameof(BeforeEffects)));
 static void BeforeEffects(Effects __instance){try{
  var list=__instance._imageEffects;if(list==null)return;
  for(int i=0;i<list.Count;i++){
   var effect=list[i];var grade=effect.TryCast<RenderStackStructure.ImageEffects.GradingPostFxStructure.GradingPostFx>();
   if(grade!=null){Nw11Vision.ObserveGrade(__instance.Context.Camera,grade);RenderingControl.ObserveGrade(__instance.Context.Camera,grade);}
   var value=effect.TryCast<NativeNight>();if(value==null)continue;if(!leases.TryGetValue(value.Pointer,out var lease))leases[value.Pointer]=lease=new(value);lease.Apply();
  }
 }catch(Exception e){Warn(e);}}
 internal static void Tick(){foreach(var lease in leases.Values)try{lease.Apply();}catch(Exception e){Warn(e);}}
 static void Warn(Exception e){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+10;Plugin.Self.Log.LogWarning("RenderStack night vision: "+e);}
 internal static void Reset(){foreach(var lease in leases.Values)try{lease.Restore();}catch(Exception e){Warn(e);}leases.Clear();}
 internal static object Diagnostics()=>new{effects=leases.Count};
}
