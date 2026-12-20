using System;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.AnimationSequencePlayer;
using EFT.UI;
using HarmonyLib;
using UI.Subtitles;
using UnityEngine;
using NativeLines=Il2CppSystem.Collections.Generic.List<EFT.AnimationSequencePlayer.SubtitleParams>;
namespace LocalSpt5Esp;

internal static class LabBroadcastSubtitles {
 static ConfigEntry<bool> enabled=null!;
 static readonly LabBroadcastTimeline timeline=new();
 static SubtitlesAuthorityController? owner;
 static IntPtr worldPointer;
 static long speaker;
 static bool publishing,lastEnglish;
 static float nextWarning;
 static LabBroadcastTimeline.Caption? active;
 internal static void Initialize(Plugin plugin){
  enabled=FeatureConfig.Bind("13. Raid info","Laboratory broadcast subtitles","实验室广播字幕",true,"使用游戏原生字幕条显示实验室拉闸广播，字幕语言跟随辅助界面的中文或英文设置。");
  plugin.Patches.Patch(AccessTools.Method(typeof(QueuePlayer),nameof(QueuePlayer.ScheduleClip)),postfix:new HarmonyMethod(typeof(LabBroadcastSubtitles),nameof(Scheduled)));
  plugin.Patches.Patch(AccessTools.Method(typeof(QueuePlayer),nameof(QueuePlayer.StopProcessing)),postfix:new HarmonyMethod(typeof(LabBroadcastSubtitles),nameof(Stopped)));
  // A native conversation/cutscene can take the subtitle strip at any time.
  foreach(string method in new[]{nameof(SubtitlesAuthorityController.StartSubtitles),nameof(SubtitlesAuthorityController.StartSubtitlesAsync)})
   plugin.Patches.Patch(AccessTools.Method(typeof(SubtitlesAuthorityController),method),prefix:new HarmonyMethod(typeof(LabBroadcastSubtitles),nameof(StartingNativeSubtitles)));
 }
 static bool InLaboratory(out IntPtr pointer){
  var world=Singleton<GameWorld>.Instance;pointer=world?.Pointer??IntPtr.Zero;
  return enabled.Value&&RaidClock.Active&&LabBroadcastTimeline.IsLaboratory(world?.MainPlayer?.Location);
 }
 static void Scheduled(QueuePlayer __instance,AudioClip __0){try{
  if(__0==null||!LabBroadcastTimeline.Recognizes(__0.name)||!InLaboratory(out var pointer)||__instance._sources==null||__instance._sources.Count==0)return;
  if(worldPointer!=pointer){Reset();worldPointer=pointer;}
  double duration=__0.length;timeline.Schedule(__instance.Pointer.ToInt64(),__0.name,__instance._scheduledEndDspTime-duration,duration);
 }catch(Exception error){Warn(error);}}
 static void Stopped(QueuePlayer __instance){try{long id=__instance.Pointer.ToInt64();timeline.Cancel(id);if(speaker==id)StopOwned();}catch(Exception error){Warn(error);}}
 static void StartingNativeSubtitles(SubtitlesAuthorityController __instance){
  if(!publishing&&owner?.Pointer==__instance.Pointer){owner=null;active=null;speaker=0;}
 }
 static void Show(LabBroadcastTimeline.Caption caption,double now){
  var controller=ItemUiContext.Instance?._subtitlesAuthorityController;
  if(controller==null||controller.CurrentAuthority is not (ESubtitlesSource.None or ESubtitlesSource.Common))return;
  // LocalizedValue preserves literal text when it is not a locale key. This
  // uses the same native line, timer, layout and font as the game's subtitles.
  var lines=new NativeLines();lines.Add(new SubtitleParams{Start=0,End=(float)(caption.Until-now),Key=I18n.English?caption.English:caption.Chinese});
  publishing=true;
  try{controller.StartSubtitles(ESubtitlesSource.Common,lines.Cast<Il2CppSystem.Collections.Generic.IEnumerable<SubtitleParams>>(),null);owner=controller;active=caption;speaker=caption.Speaker;lastEnglish=I18n.English;}
  finally{publishing=false;}
 }
 static void StopOwned(){
  var controller=owner;owner=null;active=null;speaker=0;
  if(controller!=null&&controller.CurrentAuthority==ESubtitlesSource.Common)controller.StopSubtitles(ESubtitlesSource.Common);
 }
 internal static void Tick(){try{
  if(!InLaboratory(out var pointer)||worldPointer!=IntPtr.Zero&&worldPointer!=pointer){if(worldPointer!=IntPtr.Zero)Reset();return;}
  double now=AudioSettings.dspTime;
  if(timeline.TryRead(now,out var caption))Show(caption,now);
  else if(active is {} current){if(now>=current.Until)StopOwned();else if(lastEnglish!=I18n.English)Show(current,now);}
 }catch(Exception error){Reset();Warn(error);}}
 internal static void Reset(){try{StopOwned();}catch(Exception error){Warn(error);}finally{timeline.Clear();worldPointer=IntPtr.Zero;}}
 static void Warn(Exception error){if(Time.unscaledTime<nextWarning)return;nextWarning=Time.unscaledTime+20;Plugin.Self.Log.LogWarning("Laboratory broadcast subtitles: "+error.Message);}
 internal static void DrawOption(Rect rect){if(InterfaceMenu.Button(rect,"实验室广播字幕",enabled.Value)){enabled.Value=!enabled.Value;if(!enabled.Value)Reset();}}
}
