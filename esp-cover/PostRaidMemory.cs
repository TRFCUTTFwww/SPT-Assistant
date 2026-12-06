using Comfort.Common;
using EFT;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LocalSpt5Esp;

internal static class PostRaidMemory {
 const string Handoff="LocalSpt5Esp.PostRaidMemory.v1";
 static bool pending,armed,sawRaid;
 static int clearedFrame;
 static IntPtr cleanedGame,cleanedWorld;
 static AsyncOperation? unloading;
 static long started;
 static TarkovApplication? application;
 static readonly Action<UnityEngine.SceneManagement.Scene> sceneUnloaded=OnSceneUnloaded;

 internal static void Initialize(Plugin plugin){
  var handoff=AppDomain.CurrentDomain.GetData(Handoff);
  pending=false;application=null;cleanedGame=cleanedWorld=IntPtr.Zero;
  if(handoff is long[] {Length:3} saved){pending=saved[0]!=0;cleanedGame=new(saved[1]);cleanedWorld=new(saved[2]);}
  else if(handoff is true){pending=true;cleanedWorld=Singleton<GameWorld>.Instance?.Pointer??IntPtr.Zero;}
  AppDomain.CurrentDomain.SetData(Handoff,null);
  SceneManager.sceneUnloaded+=sceneUnloaded;
  plugin.Patches.Patch(AccessTools.DeclaredMethod(typeof(LocalGame),nameof(LocalGame.CleanUp),Type.EmptyTypes),
   postfix:new HarmonyMethod(typeof(PostRaidMemory),nameof(AfterCleanup)));
 }
 static void AfterCleanup(LocalGame __instance){
  if(!MiscPanel.Options.PostRaidGC||cleanedGame==__instance.Pointer)return;
  cleanedGame=__instance.Pointer;cleanedWorld=Singleton<GameWorld>.Instance?.Pointer??IntPtr.Zero;pending=true;armed=false;clearedFrame=Time.frameCount;
  Plugin.Self.Log.LogInfo("Post-raid memory collection queued; waiting for world disposal and native scene cleanup.");
 }
 static void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene){if(pending){armed=true;clearedFrame=Time.frameCount;}}
 internal static void Tick(){
  try{TickCore();}
  catch(Exception error){pending=armed=false;unloading=null;Plugin.Self.Log.LogWarning("Post-raid memory collection failed: "+error.Message);}
 }
 static void TickCore(){
  if(RaidClock.Active){if(!sawRaid)cleanedGame=IntPtr.Zero;sawRaid=true;}else sawRaid=false;
  if(!pending)return;
  // CleanUp may precede GameWorld disposal. Never collect while another raid is active.
  var app=Application();
  if(RaidClock.Active||(cleanedWorld!=IntPtr.Zero&&Singleton<GameWorld>.Instance?.Pointer==cleanedWorld)||app?._postRaidResourceCleanupTask is {IsCompleted:false}){armed=false;clearedFrame=Time.frameCount;return;}
  if(!armed){armed=true;clearedFrame=Time.frameCount;return;}
  if(Time.frameCount<=clearedFrame+1)return;
  if(unloading==null){
   if(!MiscPanel.Options.PostRaidGC){pending=false;return;}
   started=System.Diagnostics.Stopwatch.GetTimestamp();
   Plugin.Self.Log.LogInfo("Post-raid memory collection started: collecting managed and IL2CPP heaps.");
   GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);
   CollectGame();
   Plugin.Self.Log.LogInfo("Post-raid memory collection: releasing unused Unity assets.");
   unloading=Resources.UnloadUnusedAssets();return;
  }
  if(!unloading.isDone)return;
  unloading=null;pending=armed=false;
  CollectGame();
  GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);
  Plugin.Self.Log.LogInfo($"Post-raid memory collection completed in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds:F2}s: IL2CPP GC, managed GC and unused Unity assets.");
 }
 static void CollectGame(){
  var previous=UnityEngine.Scripting.GarbageCollector.GCMode;
  try{UnityEngine.Scripting.GarbageCollector.GCMode=UnityEngine.Scripting.GarbageCollector.Mode.Enabled;Il2CppSystem.GC.Collect();}
  finally{UnityEngine.Scripting.GarbageCollector.GCMode=previous;}
 }
 static TarkovApplication? Application(){
  if(application!=null)return application;
  return application=Singleton<TarkovApplication>.Instance??Singleton<AbstractApplication>.Instance?.TryCast<TarkovApplication>()??UnityEngine.Object.FindObjectOfType<TarkovApplication>();
 }
 internal static void Shutdown(){
  SceneManager.sceneUnloaded-=sceneUnloaded;
  AppDomain.CurrentDomain.SetData(Handoff,new long[]{pending?1:0,cleanedGame.ToInt64(),cleanedWorld.ToInt64()});
  unloading=null;application=null;pending=armed=sawRaid=false;
 }
}
