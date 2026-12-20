using Comfort.Common;
using EFT;
using EFT.UI;
using EFT.UI.Matchmaker;
using HarmonyLib;
using UnityEngine;
using Location=JsonType.LocationSettings.Location;
namespace LocalSpt5Esp;

internal static class MapAccessControl {
 static readonly Dictionary<IntPtr,MapAccessLocation> changed=new();
 static JsonType.LocationSettings? settings;
 static bool unrestricted,direct;
 static float next;
 internal static void Initialize(Plugin plugin){
  plugin.Patches.Patch(AccessTools.Method(typeof(MatchMakerSelectionLocationScreen),nameof(MatchMakerSelectionLocationScreen.RebuildLocationViews)),prefix:new HarmonyMethod(typeof(MapAccessControl),nameof(BeforeRebuild)));
  plugin.Patches.Patch(AccessTools.Method(typeof(MatchMakerSelectionLocationScreen),nameof(MatchMakerSelectionLocationScreen.DisplayLocation)),prefix:new HarmonyMethod(typeof(MapAccessControl),nameof(Display)));
  plugin.Patches.Patch(AccessTools.Method(typeof(MatchMakerSelectionLocationScreen),nameof(MatchMakerSelectionLocationScreen.AvailableForPlayers)),prefix:new HarmonyMethod(typeof(MapAccessControl),nameof(BeforeAvailableForPlayers)));
  plugin.Patches.Patch(AccessTools.Method(typeof(LocationInfoPanel),nameof(LocationInfoPanel.Set)),prefix:new HarmonyMethod(typeof(MapAccessControl),nameof(BeforeLocationInfoSet)));
  plugin.Patches.Patch(AccessTools.Method(typeof(MatchmakerOperation),nameof(MatchmakerOperation.LocationKeyCheck)),prefix:new HarmonyMethod(typeof(MapAccessControl),nameof(KeyCheck)));
 }
 static bool IsUnlockedForLocal(Location? location,IEftSession? session){
  if(location==null)return false;
  if(MiscPanel.Options.UnrestrictedMapEntry)return true;
  if(session?.Profile?.UnlockedLocations is {} unlocked&&!string.IsNullOrEmpty(location.Id)){
   if(unlocked.Contains(location.Id))return true;
   foreach(var id in unlocked)if(string.Equals(id,location.Id,StringComparison.OrdinalIgnoreCase))return true;
  }
  return false;
 }
 static bool BeforeAvailableForPlayers(MatchMakerSelectionLocationScreen __instance,Location __0,ref Il2CppSystem.Collections.Generic.List<GroupPlayer> __result){
  if(!IsUnlockedForLocal(__0,__instance?._session))return true;
  __result=new Il2CppSystem.Collections.Generic.List<GroupPlayer>();
  return false;
 }
 static void BeforeLocationInfoSet(Location __0,ref bool __5,IEftSession __9){
  if(!__5&&IsUnlockedForLocal(__0,__9))__5=true;
 }
 static void BeforeRebuild(JsonType.LocationSettings __0)=>Apply(__0);
 static bool Display(Location __0,ref bool __result){if(!MiscPanel.Options.DirectLabyrinth||!string.Equals(__0?.Id,"labyrinth",StringComparison.OrdinalIgnoreCase))return true;__result=true;return false;}
 static bool KeyCheck(MatchmakerOperation __instance,ref bool __result){
  if(!MiscPanel.Options.UnrestrictedMapEntry)return true;
  // The native method clears KeyId, then combines menu/transit requirements.
  // Preserve the clear when skipping the access screen so an old choice is not consumed.
  if(__instance._raidSettings is {} raid)raid.KeyId=null;
  __result=true;return false;
 }
 static void Apply(JsonType.LocationSettings current){
  var options=MiscPanel.Options;
  if(settings?.Pointer!=current.Pointer){Reset();settings=current;}
  bool update=unrestricted!=options.UnrestrictedMapEntry||direct!=options.DirectLabyrinth;
  unrestricted=options.UnrestrictedMapEntry;direct=options.DirectLabyrinth;
  if(current.locations==null)return;
  foreach(var location in current.locations.Values){
   if(location==null||location.IsHideout||string.IsNullOrEmpty(location.Scene?.path))continue;
   if(changed.TryGetValue(location.Pointer,out var original)){if(update)original.Apply(unrestricted,direct);continue;}
   if(!unrestricted&&!direct)continue;
   if(!location.Enabled&&!string.Equals(location.Id,"labyrinth",StringComparison.OrdinalIgnoreCase))continue;
   var state=new MapAccessLocation(location);changed.Add(location.Pointer,state);state.Apply(unrestricted,direct);
  }
 }
 internal static void Tick(){
  if(Time.unscaledTime<next)return;next=Time.unscaledTime+.5f;
  if(ItemSpawner.InRaid())return;
  if(settings==null&&!MiscPanel.Options.UnrestrictedMapEntry&&!MiscPanel.Options.DirectLabyrinth)return;
  try{
   var app=Singleton<TarkovApplication>.Instance??Singleton<AbstractApplication>.Instance?.TryCast<TarkovApplication>();
   var session=app?.GetClientBackEndSession()?.TryCast<ClientBackendSession>();
   if(session?.LocationSettings is {} current)Apply(current);
   else if(settings!=null)Reset();
  }catch(Exception error){Plugin.Self.Log.LogWarning("Map access refresh: "+error.Message);}
 }
 internal static void Reset(){
  foreach(var original in changed.Values)try{original.Restore();}catch(Exception error){Plugin.Self.Log.LogWarning("Restore map access: "+error.Message);}
  changed.Clear();settings=null;unrestricted=direct=false;next=0;
 }
}
