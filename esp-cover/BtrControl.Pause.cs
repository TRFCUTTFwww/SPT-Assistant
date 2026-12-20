using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Vehicle;
using HarmonyLib;
using UnityEngine;
using Shortcut=BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut;
namespace LocalSpt5Esp;
internal static partial class BtrControl {
 static ConfigEntry<bool> pauseBtr=null!;
 static ConfigEntry<Shortcut> pauseKey=null!;
 static readonly Dictionary<IntPtr,(Animator Animator,float Speed)> pausedAnimators=new();
 static readonly HashSet<IntPtr> pausedRoots=new();
 internal static bool PauseRequested=>pauseBtr?.Value==true;
 internal static bool Paused=>(WorldPause.Active||PauseRequested)&&RaidClock.Active;
 static void InitializePause(Plugin plugin){
  pauseBtr=FeatureConfig.Bind("18. BTR","Pause BTR","暂停 BTR",false);
  pauseKey=FeatureConfig.Bind("18. BTR","Pause BTR shortcut","BTR 暂停热键",new Shortcut(KeyCode.None));
  void Patch(Type type,string method,string prefix)=>plugin.Patches.Patch(AccessTools.Method(type,method),prefix:new HarmonyMethod(typeof(BtrControl),prefix));
  Patch(typeof(VehicleBase),"FixedUpdate",nameof(AllowVehicle));
  Patch(typeof(BTRVehicle),"Update",nameof(AllowVehicle));
  Patch(typeof(BTRView),"Update",nameof(AllowView));
  Patch(typeof(BTRView),"FixedUpdate",nameof(AllowView));
  Patch(typeof(BTRTurretServer),"FixedUpdate",nameof(AllowTurret));
 }
 internal static bool BlocksActor(Player? actor){
  if(!Paused||actor==null)return false;
  var shooter=Singleton<GameWorld>.Instance?.BtrController?.BotShooterBtr?.GetPlayer;
  return shooter?.Pointer==actor.Pointer||actor.Profile?.Info?.Settings?.Role==WildSpawnType.shooterBTR;
 }
 static bool AllowVehicle(VehicleBase __instance)=>!Paused||Singleton<GameWorld>.Instance?.BtrController?.BtrVehicle?.Pointer!=__instance.Pointer;
 static bool AllowView(BTRView __instance)=>!Paused||Singleton<GameWorld>.Instance?.BtrController?.BtrView?.Pointer!=__instance.Pointer;
 static bool AllowTurret(BTRTurretServer __instance)=>!Paused||Singleton<GameWorld>.Instance?.BtrController?.BtrVehicle?.BTRTurret?.Pointer!=__instance.Pointer;
 internal static void TogglePause(){pauseBtr.Value=!pauseBtr.Value;TickPause(Singleton<GameWorld>.Instance);}
 static void TickPause(GameWorld? current){
  if(!RaidClock.Active){pauseBtr.Value=false;RestorePause();return;}
  if(!InterfaceMenu.InputBlocked&&!RaidChat.InputBlocked&&!FloatingStatus.Capturing&&Application.isFocused&&ShortcutBindings.Take(pauseKey))pauseBtr.Value=!pauseBtr.Value;
  if(!Paused||Disabled){RestorePause();return;}
  var controller=current?.BtrController;
  foreach(var root in new[]{controller?.BtrVehicle?.gameObject,controller?.BtrView?.gameObject,controller?.BotShooterBtr?.GetPlayer?.gameObject}){
   if(root==null||!pausedRoots.Add(root.Pointer))continue;
   foreach(var animator in root.GetComponentsInChildren<Animator>(true)){
    if(!pausedAnimators.ContainsKey(animator.Pointer))pausedAnimators[animator.Pointer]=(animator,animator.speed);
    animator.speed=0;
   }
  }
  foreach(var saved in pausedAnimators.Values)if(saved.Animator!=null)saved.Animator.speed=0;
 }
 static void RestorePause(){
  foreach(var saved in pausedAnimators.Values)try{if(saved.Animator!=null&&saved.Animator.speed==0)saved.Animator.speed=saved.Speed;}catch{}
  pausedAnimators.Clear();pausedRoots.Clear();
 }
}
