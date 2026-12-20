using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using CommonAssets.Scripts.Game;
using Comfort.Common;
using EFT;
using EFT.MovingPlatforms;
using EFT.UI.BattleTimer;
using HarmonyLib;
using UnityEngine;
using Shortcut=BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut;
namespace LocalSpt5Esp;

internal static class WorldPause {
 static ConfigEntry<bool> requested=null!;
 static ConfigEntry<Shortcut> shortcut=null!;
 static GameWorld? owner;
 static GameTimer? timer;
 static long timerAt;
 static double heldElapsed;
 static float nextError;
 static readonly Dictionary<IntPtr,(TimerPanel Panel,long At)> panels=new();
 static readonly Dictionary<IntPtr,(Locomotive Train,long At)> trains=new();
 static Locomotive? heldTrain;
 static GameWorld? trainWorld;
 static GameTimer? trainTimer;
 internal static bool TrainHeld(Locomotive train) =>
  heldTrain is not null && heldTrain!=null && heldTrain.Pointer==train.Pointer && trainWorld?.Pointer==Singleton<GameWorld>.Instance?.Pointer;

 internal static void SetTrainHeld(Locomotive train,bool hold){
  if(hold==TrainHeld(train))return;
  if(hold){
   if(heldTrain!=null)ReleaseTrain();
   trainWorld=Singleton<GameWorld>.Instance;
   trainTimer=Singleton<AbstractGame>.Instance?.GameTimer;
   heldTrain=train;
   CompensateTrain(train,EFT.DateTimeExtensions.UtcNow.Ticks);
  }else ReleaseTrain();
 }

 internal static void ReleaseTrain(){
  var train=heldTrain;
  try{
   if(train!=null && TrainHeld(train))CompensateTrain(train,EFT.DateTimeExtensions.UtcNow.Ticks);
  }finally{
   if(train is not null && !Active)trains.Remove(train.Pointer);
   heldTrain=null;
   trainWorld=null;
   trainTimer=null;
  }
 }
 static readonly Dictionary<IntPtr,(Player Actor,List<(Animator Animator,float Speed)> Animators)> pausedActors=new();
 internal static bool Active=>owner!=null&&Singleton<GameWorld>.Instance?.Pointer==owner.Pointer;
 internal static bool IsLocalPlayer(Player? actor)=>actor!=null&&(actor.IsYourPlayer||Singleton<GameWorld>.Instance?.MainPlayer?.Pointer==actor.Pointer);
 internal static void Initialize(Plugin plugin){
  requested=FeatureConfig.Bind("26. 战局时间","Global pause","全局暂停",false);
  shortcut=FeatureConfig.Bind("26. 战局时间","Global pause shortcut","全局暂停热键",new Shortcut(KeyCode.Pause));
  plugin.Patches.Patch(AccessTools.Method(typeof(EndByExitTrigerScenario),"Update"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(AllowSimulation)));
  plugin.Patches.Patch(AccessTools.Method(typeof(BotsController),"UpdateByUnity"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(AllowSimulation)));
  plugin.Patches.Patch(AccessTools.Method(typeof(GameTimer),"GetPastTime"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(BeforePastTime)));
  plugin.Patches.Patch(AccessTools.Method(typeof(TimerPanel),"UpdateTimer"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(BeforeTimer)));
  plugin.Patches.Patch(AccessTools.Method(typeof(Carriage),"Move"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(BeforeCarriage)));
  plugin.Patches.Patch(AccessTools.Method(typeof(Locomotive),"Move"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(BeforeTrain)));
  plugin.Patches.Patch(AccessTools.Method(typeof(Locomotive),"LateUpdate"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(BeforeTrain)));
  plugin.Patches.Patch(AccessTools.Method(typeof(Locomotive),"UpdateTravelState"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(BeforeTrain)));
  plugin.Patches.Patch(AccessTools.Method(typeof(Player),"ManualUpdate"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(AllowPlayer)));
  plugin.Patches.Patch(AccessTools.Method(typeof(Player),"ComplexLateUpdate"),prefix:new HarmonyMethod(typeof(WorldPause),nameof(AllowPlayer)));
 }
 static bool AllowSimulation()=>!Active;
 static bool AllowPlayer(Player __instance)=>IsLocalPlayer(__instance)||(!Active&&!BtrControl.BlocksActor(__instance));
 internal static double? Elapsed(GameTimer clock)=>Active&&timer?.Pointer==clock.Pointer?heldElapsed:null;
 static bool BeforePastTime(GameTimer __instance,ref Il2CppSystem.TimeSpan __result){
  if(Elapsed(__instance) is not double elapsed)return true;
  if(__instance.SessionTime.HasValue)elapsed=Math.Min(elapsed,__instance.SessionTime.Value.TotalSeconds);
  __result=Il2CppSystem.TimeSpan.FromSeconds(Math.Max(0,elapsed));return false;
 }
 internal static void Toggle(){requested.Value=!requested.Value;Tick();}
 internal static void Tick(){try{Update();}catch(Exception error){try{BeforeStop();}catch(Exception restoreError){Plugin.Self.Log.LogError("Global pause restore: "+restoreError);}if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+10;Plugin.Self.Log.LogError("Global pause: "+error);}}}
 static void Update(){
  var current=Singleton<GameWorld>.Instance;var game=Singleton<AbstractGame>.Instance;
  bool live=RaidClock.Active&&current?.MainPlayer?.HealthController?.IsAlive==true&&game?.TryCast<LocalGame>()!=null&&game.Status==GameStatus.Started&&!RaidEnd.ManualEnding;
  if(heldTrain is not null){
   if(!live || heldTrain==null || trainWorld?.Pointer!=current?.Pointer || trainTimer?.Pointer!=game?.GameTimer?.Pointer ||
      trainTimer?.Status!=GameTimer.EGameTimerStatus.Started || trainTimer._stop.HasValue)ReleaseTrain();
   else CompensateTrain(heldTrain,EFT.DateTimeExtensions.UtcNow.Ticks);
  }
  if(owner!=null&&(!live||current?.Pointer!=owner.Pointer||game?.GameTimer?.Pointer!=timer?.Pointer||timer?.Status!=GameTimer.EGameTimerStatus.Started||timer._stop.HasValue)){Release();requested.Value=false;}
  if(!live){if(requested.Value)requested.Value=false;return;}
  if(!InterfaceMenu.InputBlocked&&!RaidChat.InputBlocked&&!FloatingStatus.Capturing&&Application.isFocused&&ShortcutBindings.Take(shortcut))requested.Value=!requested.Value;
  if(!requested.Value){Release();return;}
  if(owner==null){
   var clock=game!.GameTimer;
   if(clock==null||clock.Status!=GameTimer.EGameTimerStatus.Started||!clock.StartDateTime.HasValue||clock._stop.HasValue){requested.Value=false;return;}
   var now=EFT.DateTimeExtensions.UtcNow;
   heldElapsed=Math.Max(0,now.Subtract(clock.StartDateTime.Value).TotalSeconds);
   owner=current;timer=clock;timerAt=now.Ticks;
   foreach(var panel in UnityEngine.Object.FindObjectsByType<TimerPanel>(FindObjectsInactive.Include,FindObjectsSortMode.None))panels[panel.Pointer]=(panel,timerAt);
   foreach(var train in UnityEngine.Object.FindObjectsByType<Locomotive>(FindObjectsInactive.Include,FindObjectsSortMode.None))trains[train.Pointer]=(train,timerAt);
  }
  FreezeActors(current!);CompensateClocks();
  RaidEnvironment.Tick();
 }
 static void FreezeActors(GameWorld current){
  if(pausedActors.Count>0){
   foreach(var key in new List<IntPtr>(pausedActors.Keys)){
    var entry=pausedActors[key];
    if(entry.Actor==null||entry.Actor.HealthController?.IsAlive!=true||IsLocalPlayer(entry.Actor)||BtrControl.BlocksActor(entry.Actor)){
     RestoreActor(entry.Animators);pausedActors.Remove(key);continue;
    }
    foreach(var saved in entry.Animators)if(saved.Animator!=null)saved.Animator.speed=0;
   }
  }
  var all=current.AllAlivePlayersList;
  if(all==null)return;
  for(int i=0;i<all.Count;i++){
   var actor=all[i];
   if(actor==null||IsLocalPlayer(actor)||BtrControl.BlocksActor(actor)||actor.HealthController?.IsAlive!=true||pausedActors.ContainsKey(actor.Pointer))continue;
   try{actor.HandsController?.TryCast<Player.FirearmController>()?.SetTriggerPressed(false);}catch{}
   var animators=new List<(Animator Animator,float Speed)>();
   if(actor.gameObject is {} root){
    foreach(var animator in root.GetComponentsInChildren<Animator>(true)){
     if(animator==null)continue;
     animators.Add((animator,animator.speed));
     animator.speed=0;
    }
   }
   pausedActors[actor.Pointer]=(actor,animators);
  }
 }
 static void RestoreActor(List<(Animator Animator,float Speed)> animators){
  foreach(var saved in animators)try{if(saved.Animator!=null&&saved.Animator.speed==0)saved.Animator.speed=saved.Speed;}catch{}
 }
 static void RestoreActors(){
  foreach(var entry in pausedActors.Values)RestoreActor(entry.Animators);
  pausedActors.Clear();
 }
 static void BeforeTimer(TimerPanel __instance){if(!Active)return;CompensatePanel(__instance,EFT.DateTimeExtensions.UtcNow.Ticks);}
 static bool BeforeCarriage(Carriage __instance){
  if(!Active && heldTrain is null)return true;
  var train=__instance.Locomotive;
  return train==null || BeforeTrain(train);
 }
 static bool BeforeTrain(Locomotive __instance){if(!Active && !TrainHeld(__instance))return true;CompensateTrain(__instance,EFT.DateTimeExtensions.UtcNow.Ticks);return false;}
 static void CompensatePanel(TimerPanel panel,long now){
  if(panels.TryGetValue(panel.Pointer,out var saved))panel._dateTime=panel._dateTime.AddTicks(now-saved.At);
  panels[panel.Pointer]=(panel,now);
 }
 static void CompensateTrain(Locomotive train,long now){
  if(trains.TryGetValue(train.Pointer,out var saved) && now!=saved.At){
   long ticks=now-saved.At;
   train._depart=train._depart.AddTicks(ticks);
   if(train.Carriage is {} cars)
    foreach(var car in cars)
     if(car!=null)car._depart=car._depart.AddTicks(ticks);
  }
  trains[train.Pointer]=(train,now);
 }
 static void CompensateClocks(){
  long now=EFT.DateTimeExtensions.UtcNow.Ticks;
  // _stop is a terminal state used by raid settlement. Rebase live deadlines
  // instead, so pausing never looks like an ended raid to native code.
  if(timer!=null&&timer.Status==GameTimer.EGameTimerStatus.Started&&!timer._stop.HasValue){
   long ticks=now-timerAt;
   if(timer._start.HasValue)timer._start=new Il2CppSystem.Nullable<Il2CppSystem.DateTime>(timer._start.Value.AddTicks(ticks));
   if(timer._escape.HasValue)timer._escape=new Il2CppSystem.Nullable<Il2CppSystem.DateTime>(timer._escape.Value.AddTicks(ticks));
  }
  timerAt=now;
  foreach(var saved in new List<(TimerPanel Panel,long At)>(panels.Values))if(saved.Panel!=null)CompensatePanel(saved.Panel,now);
  foreach(var saved in new List<(Locomotive Train,long At)>(trains.Values))if(saved.Train!=null)CompensateTrain(saved.Train,now);
 }
 internal static void Release(){
  if(owner==null)return;
  try{
   if(Singleton<GameWorld>.Instance?.Pointer==owner.Pointer)CompensateClocks();
  }finally{
   RestoreActors();
   owner=null;timer=null;panels.Clear();trains.Clear();
   if(heldTrain!=null && TrainHeld(heldTrain))trains[heldTrain.Pointer]=(heldTrain,timerAt);
   RaidClock.InvalidateDisplayTime();
   RaidEnvironment.Tick();
  }
 }
 internal static void BeforeStop(){ReleaseTrain();Release();if(requested!=null)requested.Value=false;}
 internal static void Draw(Rect rect){
  float half=(rect.width-8)/2;
  if(InterfaceMenu.Button(new(rect.x,rect.y,half,32),Active?"恢复全局":"全局暂停",Active))Toggle();
  if(InterfaceMenu.Button(new(rect.x+half+8,rect.y,half,32),BtrControl.PauseRequested?"恢复 BTR":"暂停 BTR",BtrControl.PauseRequested))BtrControl.TogglePause();
 }
}
