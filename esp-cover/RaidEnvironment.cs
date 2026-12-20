using System;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Weather;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class RaidEnvironment {
 static ConfigEntry<bool> overrideWeather=null!,overrideSpeed=null!,freeze=null!,syncSystem=null!;
 static ConfigEntry<float> rain=null!,fog=null!,clouds=null!,speed=null!;
 sealed record WeatherSnapshot(bool Enabled,float Rain,float Fog,float Clouds);
 static WeatherSnapshot? originalWeather;
 static IWeatherController? weatherOwner;
 static GameDateTime? clockOwner;
 static float originalFactor,originalMod,nextError,nextSystemSync;
 static bool originalLocked;
 static string hour="12",minute="0",second="0",status="",speedText="1";
 internal static void Initialize(){
  overrideWeather=FeatureConfig.Bind("31. 环境控制","Override weather","自定义天气",false);
  rain=FeatureConfig.Bind("31. 环境控制","Rain","降雨强度",0f,"",new AcceptableValueRange<float>(0,1));fog=FeatureConfig.Bind("31. 环境控制","Fog","雾浓度",0f,"",new AcceptableValueRange<float>(0,1));clouds=FeatureConfig.Bind("31. 环境控制","Clouds","云层密度",0f,"",new AcceptableValueRange<float>(-1,1));
  syncSystem=FeatureConfig.Bind("31. 环境控制","Sync system time","游戏时刻同步系统时间",false,"使用电脑本地时间，按真实一秒一秒推进。");
  overrideSpeed=FeatureConfig.Bind("31. 环境控制","Override time speed","自定义游戏时间流速",false);speed=FeatureConfig.Bind("31. 环境控制","Time multiplier","相对原始时间流速倍数",1f,"",new AcceptableValueRange<float>(.1f,20));freeze=FeatureConfig.Bind("31. 环境控制","Freeze time","暂停游戏时间（昼夜）",false,"固定当前游戏时刻，优先于系统时钟同步和自定义流速；不暂停战局倒计时。恢复后继续使用之前的时间设置。");
 }
 internal static bool TimePaused=>freeze.Value||WorldPause.Active;
 internal static void ToggleTimePause(){freeze.Value=!freeze.Value;nextSystemSync=0;}
 internal static void Tick(){try{
  if(!RaidClock.Active){Reset();return;}
  var current=Singleton<GameWorld>.Instance.GameDateTime;
  if((syncSystem.Value||overrideSpeed.Value||TimePaused)&&current!=null){
   if(clockOwner==null||clockOwner.Pointer!=current.Pointer){RestoreClock();clockOwner=current;originalFactor=current.TimeFactor;originalMod=current.TimeFactorMod;originalLocked=current.Locked;nextSystemSync=0;}
   // Pause owns the clock even while system synchronization is enabled.
   // Preserve both settings so resuming returns to the selected clock mode.
   if(TimePaused){SetClockRate(current,0,originalMod,true);nextSystemSync=0;}
   else if(syncSystem.Value&&!RaidStartClock.SessionOverride){SetClockRate(current,1,1,false);if(Time.unscaledTime>=nextSystemSync){nextSystemSync=Time.unscaledTime+1;var systemNow=Il2CppSystem.DateTime.Now;if(Math.Abs((current.Calculate()-systemNow).TotalSeconds)>.5)current.ResetForce(systemNow);}}
   else{float factor=originalFactor*(overrideSpeed.Value?speed.Value:1);if(float.IsFinite(factor))SetClockRate(current,factor,originalMod,originalLocked);}
  }else RestoreClock();
  var owner=WeatherController.Instance;
  if(overrideWeather.Value&&owner?.WeatherDebug!=null){if(weatherOwner==null||weatherOwner.Pointer!=owner.Pointer){RestoreWeather();weatherOwner=owner;originalWeather=new(owner.WeatherDebug.Enabled,owner.WeatherDebug.Rain,owner.WeatherDebug.Fog,owner.WeatherDebug.CloudDensity);}var debug=owner.WeatherDebug;debug.Enabled=true;debug.Rain=rain.Value;debug.Fog=fog.Value;debug.CloudDensity=clouds.Value;}
  else RestoreWeather();
 }catch(Exception e){if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+20;Plugin.Self.Error(e);}}}
 static void SetClockRate(GameDateTime clock,float factor,float mod,bool locked){
  // Native Lock only guards resets; Calculate still multiplies elapsed real
  // time by both factors. A zero factor is required to actually pause daylight.
  // Rebase at every rate transition, otherwise changing a factor scales the
  // entire interval since the previous reset and causes a time-of-day jump.
  if(clock.TimeFactor!=factor||clock.TimeFactorMod!=mod){var now=clock.Calculate();clock.TimeFactor=factor;clock.TimeFactorMod=mod;clock.ResetForce(now);}
  if(locked){if(!clock.Locked)clock.Lock();}else if(clock.Locked)clock.Unlock();
 }
 static void RestoreClock(){if(clockOwner!=null){try{SetClockRate(clockOwner,originalFactor,originalMod,originalLocked);}finally{clockOwner=null;}}}
 static void RestoreWeather(){if(weatherOwner!=null&&originalWeather!=null)try{weatherOwner.WeatherDebug.Rain=originalWeather.Rain;weatherOwner.WeatherDebug.Fog=originalWeather.Fog;weatherOwner.WeatherDebug.CloudDensity=originalWeather.Clouds;weatherOwner.WeatherDebug.Enabled=originalWeather.Enabled;}finally{weatherOwner=null;originalWeather=null;}}
 internal static void Reset(){try{RestoreClock();}catch(Exception e){Plugin.Self.Error(e);}try{RestoreWeather();}catch(Exception e){Plugin.Self.Error(e);}try{SkyTint.Reset();}catch(Exception e){Plugin.Self.Error(e);}}
 internal static void DrawClock(Rect rect){
  InterfaceMenu.Label(new Rect(rect.x,rect.y,rect.width,26),"游戏时刻",InterfaceMenu.Accent,17);
  if(InterfaceMenu.Button(new Rect(rect.x,rect.y+36,rect.width,32),syncSystem.Value?"同步系统时钟 · 开启":"同步系统时钟 · 关闭",syncSystem.Value)){syncSystem.Value=!syncSystem.Value;RaidStartClock.AllowSystemSync();nextSystemSync=0;}
  float applyWidth=64,cell=(rect.width-applyWidth-8)/3,half=(rect.width-8)/2;
  string Part(float x,string value,string label){InterfaceMenu.Label(new Rect(x,rect.y+80,18,32),label,null,12);return InterfaceMenu.Field(new Rect(x+19,rect.y+80,cell-23,32),value);}
  hour=Part(rect.x,hour,"时");minute=Part(rect.x+cell,minute,"分");second=Part(rect.x+cell*2,second,"秒");
  if(InterfaceMenu.Button(new Rect(rect.xMax-applyWidth,rect.y+80,applyWidth,32),"应用"))try{SetTime(hour,minute,second);}catch(Exception e){status=e.Message;}
  if(InterfaceMenu.Button(new Rect(rect.x,rect.y+124,half,32),freeze.Value?"恢复游戏时间":"暂停游戏时间",freeze.Value))ToggleTimePause();
  if(InterfaceMenu.Button(new Rect(rect.x+half+8,rect.y+124,half,32),overrideSpeed.Value?"自定义流速 · 开启":"自定义流速 · 关闭",overrideSpeed.Value))overrideSpeed.Value=!overrideSpeed.Value;
  float labelWidth=Math.Min(120,rect.width*.34f);
  InterfaceMenu.Label(new Rect(rect.x,rect.y+168,labelWidth,30),"流速 "+speed.Value.ToString("G5"));
  string nextSpeed=InterfaceMenu.Field(new Rect(rect.x+labelWidth,rect.y+168,rect.width-labelWidth,30),speedText);
  if(nextSpeed!=speedText){speedText=nextSpeed;if(float.TryParse(speedText,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var parsed)&&float.IsFinite(parsed)&&parsed>=.1f){speed.Value=parsed;status="";}}
  float chosen=GUI.HorizontalSlider(new Rect(rect.x,rect.y+210,rect.width,20),Math.Clamp(speed.Value,.1f,20),.1f,20);if(Math.Abs(chosen-Math.Clamp(speed.Value,.1f,20))>.0001f){speed.Value=chosen;speedText=chosen.ToString("G5");}
  if(status.Length>0)InterfaceMenu.Label(new Rect(rect.x,rect.y+242,rect.width,28),status,null,12);
 }
 internal static void DrawWeather(Rect rect){
  InterfaceMenu.Label(new Rect(rect.x,rect.y,rect.width,26),"天气",InterfaceMenu.Accent,17);
  if(InterfaceMenu.Button(new Rect(rect.x,rect.y+36,rect.width,32),overrideWeather.Value?"自定义天气 · 开启":"自定义天气 · 关闭",overrideWeather.Value))overrideWeather.Value=!overrideWeather.Value;
  void Slider(float y,string label,ConfigEntry<float> setting,float min,float max,string format){InterfaceMenu.Label(new Rect(rect.x,rect.y+y,rect.width,22),label+"  "+setting.Value.ToString(format),null,12);setting.Value=GUI.HorizontalSlider(new Rect(rect.x,rect.y+y+24,rect.width,18),setting.Value,min,max);}
  Slider(80,"降雨强度",rain,0,1,"P0");Slider(124,"雾浓度",fog,0,1,"P0");Slider(168,"云层密度",clouds,-1,1,"0.00");
 }
 internal static void SetTime(string hours,string minutes,string seconds){
  int time=RaidRules.TimeOfDay(hours,minutes,seconds);
  if(!RaidClock.Active)throw new ArgumentException("请先进入战局。");
  if(syncSystem.Value)throw new ArgumentException("先关闭系统时间同步，再手动设置时刻。");
  var date=Singleton<GameWorld>.Instance.GameDateTime??throw new ArgumentException("时间未同步。");
  date.ResetForce(date.Calculate().Date.AddSeconds(time));
  status="游戏时间已更新为 "+TimeSpan.FromSeconds(time).ToString("hh\\:mm\\:ss");
 }
}
