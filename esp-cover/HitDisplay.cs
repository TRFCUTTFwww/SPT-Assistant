using System;
using System.Linq;
using System.Collections.Generic;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.HealthSystem;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class HitDisplay {
 static ConfigEntry<bool> Enabled=null!;
 static ConfigEntry<float> Duration=null!;
 static ConfigEntry<int> Lines=null!,Font=null!;
 static readonly HitFeed feed=new();
 static readonly HashSet<IntPtr> ricochets=new();
 [ThreadStatic] static HitState? active;
 [ThreadStatic] static ShotState? shot;
 static IntPtr worldPointer;
 static float nextError;
 static bool ready;
 static GUIStyle? style;
 sealed class HitState {
  internal IntPtr Controller;
  internal string Victim="",Name="",Part="";
  internal float? Before;
  internal bool Killed;
  internal HitState? Parent;
 }
 sealed class ShotState {
  internal long Started;
  internal double FeedbackMs;
  internal bool Aiming;
  internal string Victim="",Name="",Part="";
  internal IntPtr Controller;
  internal float? Before,NestedLoss;
  internal bool Killed;
  internal ShotState? Parent;
 }
 internal static void Initialize(Plugin p){
  CombatWarmup.Initialize();
  Enabled=CnConfig.Bind(p.Config,"11. Hit display","Enabled",true,"Show your confirmed health damage, hit body part and attributed kills. Armor durability damage is excluded.");
  Duration=CnConfig.Bind(p.Config,"11. Hit display","Duration",4f,new ConfigDescription("Seconds to retain a hit or kill message",new AcceptableValueRange<float>(1,15)));
  Lines=CnConfig.Bind(p.Config,"11. Hit display","Maximum lines",6,new ConfigDescription("Newest messages retained",new AcceptableValueRange<int>(1,12)));
  Font=CnConfig.Bind(p.Config,"11. Hit display","Font size",18,new ConfigDescription("Hit display text size",new AcceptableValueRange<int>(12,28)));
  try{
   var damage=typeof(ActiveHealthController).GetMethods().Single(m=>m.DeclaringType==typeof(ActiveHealthController)&&m.Name=="ApplyDamage");
   var death=typeof(Player).GetMethods().Single(m=>m.DeclaringType==typeof(Player)&&m.Name=="OnBeenKilledByAggressor");
   var impact=typeof(Player).GetMethods().Single(m=>m.DeclaringType==typeof(Player)&&m.Name=="ApplyShot");
   p.Patches.Patch(damage,prefix:new HarmonyMethod(typeof(HitDisplay),nameof(BeforeDamage)),postfix:new HarmonyMethod(typeof(HitDisplay),nameof(AfterDamage)),finalizer:new HarmonyMethod(typeof(HitDisplay),nameof(FinishDamage)));
   p.Patches.Patch(death,postfix:new HarmonyMethod(typeof(HitDisplay),nameof(AfterDeath)));
   p.Patches.Patch(impact,prefix:new HarmonyMethod(typeof(HitDisplay),nameof(BeforeShot)){priority=Priority.First},postfix:new HarmonyMethod(typeof(HitDisplay),nameof(AfterShot)),finalizer:new HarmonyMethod(typeof(HitDisplay),nameof(FinishShot)));
   ready=true;p.Log.LogInfo("Hit display ready: health damage + attributed death + armor-blocked impact hooks");
   try{
    var ricochet=typeof(Shot).GetMethod("IsRicocheted",Type.EmptyTypes)??throw new MissingMethodException("Shot.IsRicocheted");
    p.Patches.Patch(ricochet,postfix:new HarmonyMethod(typeof(HitDisplay),nameof(AfterRicochet)));
    if(typeof(Shot).GetMethod("CreateFragments",Type.EmptyTypes) is {} createFragments)
     p.Patches.Patch(createFragments,postfix:new HarmonyMethod(typeof(HitDisplay),nameof(AfterCreateFragments)));
    p.Log.LogInfo("Hit display ricochet hook ready");
   }catch(Exception error){p.Log.LogWarning("Ricochet hint unavailable: "+error);}
  }catch(Exception e){ready=false;p.Log.LogError("Hit display unavailable: "+e);}
 }
 static bool IsLocal(IPlayer? attacker){
  var world=Singleton<GameWorld>.Instance;var player=world!=null?world.MainPlayer:null;
  return player!=null&&player.IsYourPlayer&&attacker!=null&&attacker.ProfileId==player.ProfileId;
 }
 static string Part(EBodyPart part)=>part switch{
  EBodyPart.Head=>"头部",EBodyPart.Chest=>"胸部",EBodyPart.Stomach=>"腹部",
  EBodyPart.LeftArm=>"左臂",EBodyPart.RightArm=>"右臂",EBodyPart.LeftLeg=>"左腿",EBodyPart.RightLeg=>"右腿",_=>"全身"
 };
 static void BeforeDamage(ActiveHealthController __instance,EBodyPart __0,DamageInfo __2,out HitState? __state){
  __state=null;
  try{
   if(!ready||(!Enabled.Value&&!HitSounds.Enabled.Value&&!ScopeSticker.WantsHits)||__2==null||!IsLocal(__2.Player?.iPlayer))return;
   var victim=__instance.Player;if(victim==null||victim.IsYourPlayer||!__instance.IsAlive)return;
   for(var parent=active;parent!=null;parent=parent.Parent)if(parent.Controller==__instance.Pointer)return;
   __state=new HitState{Controller=__instance.Pointer,Victim=victim.ProfileId,Name=victim.Profile?.Nickname??"目标",Part=Part(__0),Before=ReadHealth(victim,__instance.Pointer),Parent=active};
   active=__state;
  }catch(Exception e){Warn(e);}
 }
 static void AfterDamage(ActiveHealthController __instance,HitState? __state){
  if(__state==null)return;
  try{
   float? damage=DamageReadout.HealthLoss(__state.Before,ReadHealth(__instance.Player,__state.Controller));
   bool killed=__state.Killed||!__instance.IsAlive;
   for(var context=shot;context!=null;context=context.Parent){
    if(context.Controller!=__state.Controller)continue;
    if(damage is float loss)context.NestedLoss=(context.NestedLoss??0)+loss;
    context.Killed|=killed;
    return;
   }
   if(damage>0){HitSounds.Confirmed();ScopeSticker.ConfirmedHit();}
   Record(__state.Victim,__state.Name,__state.Part,damage,killed);
  }catch(Exception e){Warn(e);}
 }
 static void FinishDamage(HitState? __state){if(__state!=null&&ReferenceEquals(active,__state))active=__state.Parent;}
 static void BeforeShot(Player __instance,DamageInfo __0,EBodyPart __1,out ShotState? __state){
  __state=null;
  try{
   if(!ready||(!Enabled.Value&&!HitSounds.Enabled.Value&&!ScopeSticker.WantsHits)||__0==null||!IsLocal(__0.Player?.iPlayer)||__instance.IsYourPlayer||__instance.HealthController==null||!__instance.HealthController.IsAlive)return;
   var health=__instance.HealthController;
   __state=new ShotState{Started=RuntimePerformance.Start(),Aiming=Singleton<GameWorld>.Instance?.MainPlayer?.ProceduralWeaponAnimation?.IsAiming==true,Victim=__instance.ProfileId,Name=__instance.Profile?.Nickname??"目标",Part=Part(__1),Controller=health.Pointer,Before=ReadHealth(__instance,health.Pointer),Parent=shot};
   shot=__state;
  }catch(Exception e){Warn(e);}
 }
 static void AfterShot(Player __instance,ShotState? __state){
  if(__state==null)return;
  long feedback=RuntimePerformance.Start();
  try{
   HitSounds.Confirmed();ScopeSticker.ConfirmedHit();
   bool killed=__state.Killed||(__instance.HealthController!=null&&!__instance.HealthController.IsAlive);
   float? damage=DamageReadout.ShotLoss(__state.Before,ReadHealth(__instance,__state.Controller),__state.NestedLoss);
   Record(__state.Victim,__state.Name,__state.Part,damage,killed);
  }catch(Exception e){Warn(e);}
  finally{__state.FeedbackMs=System.Diagnostics.Stopwatch.GetElapsedTime(feedback).TotalMilliseconds;}
 }
 static float? ReadHealth(Player? player,IntPtr controller){
  try{
   var health=player?.HealthController;
   return health!=null&&health.Pointer==controller
    ?health.GetBodyPartHealth(EBodyPart.Common,false).Current:null;
  }catch(Exception e){Warn(e);return null;}
 }
 static void Record(string victim,string name,string part,float? damage,bool killed){
  float time=Time.unscaledTime;
  feed.Prune(time,ExpiryRules.Lifetime(Duration.Value),Lines.Value);
  DamagePreview.RecordActual(part,damage);
  feed.Add(victim,name,part,damage,killed,time,Lines.Value);
 }
 static void FinishShot(ShotState? __state){if(__state==null)return;if(ReferenceEquals(shot,__state))shot=__state.Parent;PerformanceDiagnostics.Hit(System.Diagnostics.Stopwatch.GetElapsedTime(__state.Started).TotalMilliseconds,__state.FeedbackMs,__state.Aiming);}
 static void AfterDeath(Player __instance,IPlayer __0,DamageInfo __1,EBodyPart __2){
  try{
   CorpseRevival.RecordDeath(__instance);GlobalKillFeed.Record(__instance,__0,__2);KillEffects.Record(__instance,__0,__1,__2);
   if(!ready||!Enabled.Value||__instance.IsYourPlayer||!IsLocal(__0))return;
   if(__instance.HealthController==null||__instance.HealthController.IsAlive)return;
   for(var state=active;state!=null;state=state.Parent)if(state.Victim==__instance.ProfileId){state.Killed=true;return;}
   for(var context=shot;context!=null;context=context.Parent)if(context.Victim==__instance.ProfileId){context.Killed=true;return;}
   feed.Kill(__instance.ProfileId,__instance.Profile?.Nickname??"目标",Part(__2),Time.unscaledTime,ExpiryRules.Lifetime(Duration.Value),Lines.Value);
  }catch(Exception e){Warn(e);}
 }
 static void AfterCreateFragments(Shot __instance){if(__instance?.BulletState==Shot.EBulletState.RicochetHit)AfterRicochet(__instance,true);}
 static void AfterRicochet(Shot __instance,bool __result){
  try{
   if(!ready||!Enabled.Value||!__result||__instance==null||!IsLocal(__instance.Player?.iPlayer))return;
   if(ricochets.Count>2048)ricochets.Clear();
   if(!ricochets.Add(__instance.Pointer))return;
   feed.Prune(Time.unscaledTime,ExpiryRules.Lifetime(Duration.Value),Lines.Value);
   feed.Ricochet(Time.unscaledTime,Lines.Value);
  }catch(Exception e){Warn(e);}
 }
 internal static void Reset(){feed.Clear();ricochets.Clear();worldPointer=IntPtr.Zero;active=null;shot=null;PerformanceDiagnostics.ResetHits();}
 internal static void Tick(GameWorld? world){
  var pointer=world!=null?world.Pointer:IntPtr.Zero;
  if(worldPointer!=pointer){feed.Clear();ricochets.Clear();worldPointer=pointer;PerformanceDiagnostics.ResetHits();}
  if(!Enabled.Value)feed.Clear();
  feed.Prune(Time.unscaledTime,ExpiryRules.Lifetime(Duration.Value),Lines.Value);
 }
 internal static void Draw(){
  if(!ready||!Enabled.Value||feed.Entries.Count==0)return;
  if(style==null){style=new GUIStyle(GUI.skin.label);style.alignment=TextAnchor.MiddleLeft;style.richText=false;style.wordWrap=false;}
  style.fontSize=Font.Value;
  float row=Font.Value+12,width=Math.Min(660,Screen.width-24),x=Screen.width-width-12,y=Math.Max(70,Screen.height*0.26f);
  using var windowOpacity=InterfaceMenu.BeginWindow("hits");var panel=InterfaceMenu.Place("hits",new Rect(x,y,width,Math.Min(feed.Entries.Count,Lines.Value)*row));x=panel.x;y=panel.y;
  var oldColor=GUI.color;
  try{
   for(int i=feed.Entries.Count-1,visible=0;i>=0;i--,visible++){
    var hit=feed.Entries[i];float age=Time.unscaledTime-hit.Time;
    if(age>=ExpiryRules.Lifetime(Duration.Value))continue;
    float alpha=Math.Clamp((ExpiryRules.Lifetime(Duration.Value)-age)/0.6f,0,1);
    var rect=new Rect(x,y+visible*row,width,row-3);
    if(rect.yMax>Screen.height-40)break;
    InterfaceMenu.Panel(rect,alpha);
    GUI.color=hit.Ricochet?new Color(0.5f,0.8f,1f,alpha):hit.Killed?new Color(1,0.3f,0.2f,alpha):new Color(1,0.9f,0.4f,alpha);
    if(hit.Ricochet){GUI.Label(new Rect(rect.x+9,rect.y,rect.width-18,rect.height),I18n.Text("跳弹 · 弹丸被弹开"),style);continue;}
    string damage=hit.Damage is float loss?$"{DamageReadout.Amount(loss)} 伤害":"伤害未记录";
    string name=hit.Name.Replace('\n',' ').Replace('\r',' ');
    if(name.Length>12)name=name[..12]+"…";
    string text=$"{(hit.Killed?"击杀":"命中")} · {name} · {hit.Part} · {damage}";
    GUI.Label(new Rect(rect.x+9,rect.y,rect.width-18,rect.height),I18n.Text(text),style);
   }
  }finally{GUI.color=oldColor;}
 }
 static void Warn(Exception e){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+10;Plugin.Self.Error(e);}
}
