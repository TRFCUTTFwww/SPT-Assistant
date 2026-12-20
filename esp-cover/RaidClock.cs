using System;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class RaidClock {
 internal static ConfigEntry<bool> PreventTimeout=null!,ShowClock=null!,PauseRemaining=null!;
 static ConfigEntry<int> hudWidth=null!,hudHeight=null!,hudFont=null!;

 static string minutes="60",hoursPart="1",minutesPart="0",secondsPart="0",notice="";static bool useHms=true;
 static bool scenarioHook,stopHook;
 static float nextError,nextPauseSync;static readonly RaidPauseState pause=new();static readonly RaidDeadlineState deadline=new();
 internal static void Reset(){pause.Reset();deadline.Reset();nextPauseSync=0;InvalidateDisplayTime();}
 // GameTimer.PastTime is capped at SessionTime in EFT 48558. Use the same
 // native clock and stop timestamp to retain elapsed play time after zero.
 static double Elapsed(GameTimer timer)=>WorldPause.Elapsed(timer)??(timer.StartDateTime.HasValue?Math.Max(0,(timer._stop.HasValue?timer._stop.Value:EFT.DateTimeExtensions.UtcNow).Subtract(timer.StartDateTime.Value).TotalSeconds):timer.PastTime.TotalSeconds);
 internal static double? DisplayDuration {get{var timer=Timer;return timer?.SessionTime.HasValue==true?deadline.Duration(timer.Pointer.ToInt64(),timer.SessionTime.Value.TotalSeconds):null;}}
 internal static void Tick(){try{
  var timer=Timer;if(timer==null||!timer.SessionTime.HasValue){Reset();return;}
  double native=timer.SessionTime.Value.TotalSeconds,elapsed=Elapsed(timer),duration=deadline.Duration(timer.Pointer.ToInt64(),native);
  duration=pause.Update(timer.Pointer.ToInt64(),PauseRemaining.Value,elapsed,duration);
  double protectedDuration=deadline.Update(timer.Pointer.ToInt64(),PreventTimeout.Value||PauseRemaining.Value,elapsed,duration);
  if(Math.Abs(protectedDuration-native)>.001){WriteDuration(timer,protectedDuration);if(Time.unscaledTime>=nextPauseSync){nextPauseSync=Time.unscaledTime+.25f;NativeRaidTimer.Changed(timer,protectedDuration);}}
 }catch(Exception e){Warn(e);}}
 static void WriteDuration(GameTimer timer,double duration){timer._SessionTime_k__BackingField=new Il2CppSystem.Nullable<Il2CppSystem.TimeSpan>(Il2CppSystem.TimeSpan.FromSeconds(duration));if(timer.StartDateTime.HasValue)timer._escape=new Il2CppSystem.Nullable<Il2CppSystem.DateTime>(timer.StartDateTime.Value.AddSeconds(duration));}
 internal static bool Active {get{try{return ItemSpawner.InRaid()&&Singleton<GameWorld>.Instance?.MainPlayer?.IsYourPlayer==true;}catch{return false;}}}
 internal static GameTimer? Timer=>Active?Singleton<AbstractGame>.Instance?.GameTimer:null;
 internal static void Initialize(Plugin plugin){
  PreventTimeout=FeatureConfig.Bind("26. 战局时间","Prevent timeout","时间结束后不迷失（继续战局）",true,"到零后继续游玩，仍可正常撤离；关闭后恢复超时结算。");
  PauseRemaining=FeatureConfig.Bind("26. 战局时间","Pause remaining time","暂停战局剩余时间",false);
  ShowClock=FeatureConfig.Bind("26. 战局时间","Show clock","常驻显示现实、游戏与剩余时间",true);
  hudWidth=FeatureConfig.Bind("26. 战局时间","Clock width","时间悬浮窗宽度",260,"",new AcceptableValueRange<int>(180,720));hudHeight=FeatureConfig.Bind("26. 战局时间","Clock height","时间悬浮窗高度",84,"",new AcceptableValueRange<int>(70,160));hudFont=FeatureConfig.Bind("26. 战局时间","Clock font size","时间悬浮窗字号",13,"",new AcceptableValueRange<int>(10,24));
  RestoreTimeoutAfterReload();
  NativeRaidTimer.Initialize(plugin);
  try{plugin.Patches.Patch(AccessTools.Method(typeof(EndByTimerScenario),"Update"),prefix:new HarmonyMethod(typeof(RaidClock),nameof(BeforeTimeout)));scenarioHook=true;}catch(Exception e){plugin.Log.LogError("Raid timeout hook failed: "+e);}
  try{plugin.Patches.Patch(typeof(LocalGame).GetMethod("Stop",new[]{typeof(string),typeof(ExitStatus),typeof(string),typeof(float)}),prefix:new HarmonyMethod(typeof(RaidClock),nameof(BeforeStop)));stopHook=true;}catch(Exception e){plugin.Log.LogError("Raid stop guard failed: "+e);}
  try{plugin.Patches.Patch(AccessTools.DeclaredMethod(typeof(BaseLocalGame<EftGamePlayerOwner>),"Stop",new[]{typeof(string),typeof(ExitStatus),typeof(string),typeof(float)}),prefix:new HarmonyMethod(typeof(RaidClock),nameof(BeforeStop)));}catch(Exception e){plugin.Log.LogError("Raid base stop guard failed: "+e);stopHook=false;}
 }
 internal static double? Remaining {get{var timer=Timer;if(timer==null||!timer.SessionTime.HasValue)return null;return deadline.Duration(timer.Pointer.ToInt64(),timer.SessionTime.Value.TotalSeconds)-Elapsed(timer);}}
 // The O-key panel and the assistant UI render the same sample at a second boundary.
 internal readonly record struct DisplaySample(double Duration,double Remaining,long Second);
 static int displayFrame=-1;
 static IntPtr displayTimer;
 static DisplaySample? displaySample;
 internal static void InvalidateDisplayTime()=>displayFrame=-1;
 internal static DisplaySample? SampleDisplayTime(GameTimer timer){
  int frame=Time.frameCount;
  if(displayFrame==frame&&displayTimer==timer.Pointer)return displaySample;
  displayFrame=frame;displayTimer=timer.Pointer;displaySample=null;
  var session=timer.SessionTime;
  if(!session.HasValue)return null;
  double duration=deadline.Duration(timer.Pointer.ToInt64(),session.Value.TotalSeconds);
  double remaining=duration-Elapsed(timer);
  if(double.IsFinite(remaining))displaySample=new(duration,remaining,RaidRules.DisplaySeconds(remaining));
  return displaySample;
 }
 static DisplaySample? DisplayTime=>Timer is GameTimer timer?SampleDisplayTime(timer):null;

 internal sealed record TimeSnapshot(double DurationSeconds,double ElapsedSeconds,double RemainingSeconds);
 internal static TimeSnapshot? CaptureTime(){
  var timer=Timer;
  if(timer?.SessionTime.HasValue!=true)return null;
  double elapsed=Elapsed(timer),duration=deadline.Duration(timer.Pointer.ToInt64(),timer.SessionTime.Value.TotalSeconds);
  return double.IsFinite(elapsed)&&double.IsFinite(duration)?new(Math.Round(duration,2),Math.Round(elapsed,2),Math.Round(duration-elapsed,2)):null;
 }
 static Color RemainingColor(DisplaySample? time)=>RaidRules.TimeTone(time?.Remaining,time?.Duration) switch{RaidTimeTone.Green=>Color.green,RaidTimeTone.Yellow=>Color.yellow,RaidTimeTone.Red=>new Color(1,.42f,.38f,1),_=>InterfaceMenu.Accent};
 internal static string RemainingText=>DisplayTime is { } time?RaidRules.WholeClock(time.Second)+(PauseRemaining.Value||WorldPause.Active?" · 已暂停":"")+(time.Remaining<=0&&PreventTimeout.Value?" · 超时保护中":""):"未进入战局 / 计时未同步";
 internal static string GameTime {get{try{return Active?Singleton<GameWorld>.Instance.GameDateTime?.Calculate().ToString("HH:mm:ss")??"未同步":"未进入战局";}catch{return "未同步";}}}
 internal static void SetRemaining(double seconds){var timer=Timer??throw new ArgumentException("请进入战局后修改时间。");double duration=RaidRules.Duration(Elapsed(timer),seconds);var span=Il2CppSystem.TimeSpan.FromSeconds(duration);if(timer.StartDateTime.HasValue)timer.StartDateTime.Value.AddSeconds(duration);timer.ChangeSessionTime(span);deadline.Reset();if(Remaining is not double actual||Math.Abs(actual-seconds)>2)throw new InvalidOperationException("计时回读不一致，请重新检查。");pause.SetRemaining(seconds);Tick();bool synced=NativeRaidTimer.Changed(timer,timer.SessionTime.Value.TotalSeconds);notice="剩余时间已设置为 "+RaidRules.Clock(seconds);Plugin.Self.Log.LogInfo($"Raid remaining seconds changed to {seconds}; duration={duration}; native UI synchronized={synced}");}
 static void Action(Action action){try{action();}catch(Exception e){notice=e.Message;Warn(e);}}
 internal static Rect DefaultBounds(){float width=Math.Min(hudWidth.Value,Math.Max(120,Screen.width-24)),height=Math.Min(hudHeight.Value,Math.Max(40,Screen.height-24));return new Rect(Math.Max(12,(Screen.width-width)/2),Math.Max(12,Screen.height-height-25),width,height);}
 internal static void Resize(float width,float height){var size=RaidRules.HudSize(width,height);hudWidth.Value=size.Width;hudHeight.Value=size.Height;}
 internal static void DrawHud(){
  if(!ShowClock.Value||!Active)return;
  using var windowOpacity=InterfaceMenu.BeginWindow("raidclock");var rect=InterfaceMenu.Place("raidclock",DefaultBounds());InterfaceMenu.Panel(rect);
  float row=(rect.height-10)/3;int font=Math.Clamp(Math.Min(hudFont.Value,(int)row-3),10,24);
  InterfaceMenu.Label(new Rect(rect.x+10,rect.y+4,rect.width-20,row),"现实  "+DateTime.Now.ToString("HH:mm:ss"),InterfaceMenu.Text,font);
  InterfaceMenu.Label(new Rect(rect.x+10,rect.y+4+row,rect.width-20,row),"游戏  "+GameTime+(RaidEnvironment.TimePaused?"  暂停":""),InterfaceMenu.Text,font);
  var displayed=DisplayTime;
  string remaining=displayed is { } time?RaidRules.WholeClock(time.Second):"未同步";bool overtime=displayed?.Remaining is <=0&&PreventTimeout.Value;
  InterfaceMenu.Label(new Rect(rect.x+10,rect.y+4+2*row,rect.width-20,row),"剩余  "+remaining+(PauseRemaining.Value||WorldPause.Active?"  暂停":"")+(overtime?"  保护中":""),RemainingColor(displayed),font,outline:true);
 }
 static void Warn(Exception e){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+20;Plugin.Self.Error(e);}
 internal static object Diagnostics()=>new{active=Active,preventTimeout=PreventTimeout.Value,paused=PauseRemaining.Value,scenarioHook,stopHook,remaining=Remaining,displayDuration=DisplayDuration,nativeDuration=Timer?.SessionTime is {} span&&span.HasValue?(double?)span.Value.TotalSeconds:null};
}
