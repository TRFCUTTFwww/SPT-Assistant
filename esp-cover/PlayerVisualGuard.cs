using System;
using System.Collections.Generic;
using EFT;
using EFT.CameraControl;
using HarmonyLib;
using BepInEx.Logging;
namespace LocalSpt5Esp;
internal static class PlayerVisualGuard {
 const string OwnerKey="LocalSpt5Esp.VisualLifecycleGuard.Owner";
 static ManualLogSource log=null!;
 static long skipped;
 static readonly Dictionary<IntPtr,string> blocked=new();
 internal static void Initialize(Plugin plugin){
  // Keep this independent of feature unpatching: native players continue their
  // visual pass while the host replaces modules. Install the new guard before
  // releasing the old one, so only one previous module is retained temporarily.
  log=plugin.Log;
  var method=AccessTools.Method(typeof(Player),"VisualPass");
  plugin.Patches.PatchSwapSafe("PlayerVisualGuard",method,new HarmonyMethod(typeof(PlayerVisualGuard),nameof(Ready)){priority=Priority.First});
  plugin.Patches.PatchSwapSafe("PlayerLateUpdateGuard",AccessTools.Method(typeof(Player),"ComplexLateUpdate"),new HarmonyMethod(typeof(PlayerLateUpdateGuard),nameof(PlayerLateUpdateGuard.Ready)){priority=Priority.First});
  if(AccessTools.DeclaredMethod(typeof(ClientPlayer),"ComplexLateUpdate") is {} clientLateUpdate)
   plugin.Patches.PatchSwapSafe("ClientPlayerLateUpdateGuard",clientLateUpdate,new HarmonyMethod(typeof(PlayerLateUpdateGuard),nameof(PlayerLateUpdateGuard.Ready)){priority=Priority.First});
  string? previous=AppDomain.CurrentDomain.GetData(OwnerKey) as string;
  if(previous!=null){
   AppDomain.CurrentDomain.SetData(OwnerKey,null);
   new Harmony(previous).Unpatch(method,HarmonyPatchType.All,previous);
  }
 }
 internal static bool Ready(Player __instance){
  var player=__instance;
  // VisualPass is also used by hideout/menu players. Do not gate it on InRaid
  // or health: corpses and live preview models still need their visual pass.
  string reason;
  if(player==null)reason="destroyed Unity player";
  else if(player.Destroyed)reason="disposed player";
  else if(player.MovementContext==null)reason="movement context unavailable";
  else if(player.PlayerBones==null)reason="visual skeleton unavailable";
  // Destroyed hands are a normal intermediate state of native draw/stow.
  // VisualPass must still advance the body/arms transforms and camera parent;
  // skipping it freezes the outgoing rig while the player keeps moving.
  else if(!RaidClock.Active&&CameraManager.Instance?.Camera==null)reason="menu/hideout camera unloaded";
  else if(player.PointOfView==EPointOfView.ThirdPerson&&CameraManager.Instance==null)reason="third-person camera manager unavailable";
  else{blocked.Remove(player.Pointer);return true;}
  skipped++;
  if(player is not null&&(!blocked.TryGetValue(player.Pointer,out var previous)||previous!=reason)){
   if(blocked.Count>=32)blocked.Clear();blocked[player.Pointer]=reason;
   log.LogWarning($"Visual lifecycle guard: {reason}; player={player.Pointer}; destroyed={player.Destroyed}; movement={player.MovementContext!=null}; bones={player.PlayerBones!=null}; pov={player.PointOfView}; camera={CameraManager.Instance?.Camera!=null}");
  }
  return false;
 }
 internal static object Diagnostics()=>new{skipped,blocked=blocked.Count,reasons=new List<string>(blocked.Values)};
}
