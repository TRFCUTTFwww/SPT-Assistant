using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using CommonAssets.Scripts.Game;
using EFT;
using EFT.Interactive;
using EFT.Interactive.SecretExfiltrations;
using EFT.UI;
using EFT.UI.BattleTimer;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class ExfilDisplay {
 sealed record Activation(ExfiltrationPoint Point,EExfiltrationStatus Before,EExfiltrationStatus Applied);
 sealed record OwnedTimer(ExtractionTimersPanel Owner,string Name,ExitTimerPanel Timer,ExfiltrationPoint Point,Il2CppSystem.Action<ExfiltrationPoint,EExfiltrationStatus> StatusChanged);
 static readonly Dictionary<IntPtr,Activation> activations=new();
 static readonly List<OwnedTimer> ownedTimers=new();
 static void RememberActivation(ExfiltrationPoint point){
  if(!activations.ContainsKey(point.Pointer))activations[point.Pointer]=new(point,point.Status,point.Status);
 }
 static void FinishActivation(ExfiltrationPoint point){
  if(activations.TryGetValue(point.Pointer,out var saved))activations[point.Pointer]=saved with{Applied=point.Status};
 }
 internal static bool EnteredLocally(ExfiltrationPoint point)=>point!=null&&point.Entered?.Any(p=>p!=null&&p.IsYourPlayer)==true;
 static void RestoreActivationFor(IntPtr pointer){
  if(!activations.TryGetValue(pointer,out var saved))return;
  activations.Remove(pointer);
  try{
   if(saved.Point!=null&&saved.Point.Status==saved.Applied&&saved.Before!=saved.Applied&&!EnteredLocally(saved.Point))
    saved.Point.SetStatusLogged(saved.Before,"SPT5 restore forced exit activation");
  }catch(Exception error){Warn(error);}
 }
 static void RestoreActivations(){
  foreach(var saved in activations.Values.ToArray()){
   if(saved.Point!=null&&retainedExits.ContainsKey(saved.Point.Pointer))continue;
   try{
    // Leave a native extraction already in progress intact. Do not overwrite
    // status changes made by the game (vehicle departure, countdown, switches).
    if(saved.Point!=null&&saved.Point.Status==saved.Applied&&saved.Before!=saved.Applied&&!EnteredLocally(saved.Point))
     saved.Point.SetStatusLogged(saved.Before,"SPT5 restore forced exit activation");
   }catch(Exception error){Warn(error);}
   if(saved.Point!=null)activations.Remove(saved.Point.Pointer);
  }
  if(retainedExits.Count==0)activations.Clear();
 }
 static void ResetNativeExfilTimers(){
  for(int i=ownedTimers.Count-1;i>=0;i--){
   var item=ownedTimers[i];
   if(item.Point!=null&&retainedExits.ContainsKey(item.Point.Pointer)&&EnteredLocally(item.Point))continue;
   RemoveNativeTimer(item);ownedTimers.RemoveAt(i);
  }
 }
 static void ForceClearNativeExfilTimers(){
  foreach(var item in ownedTimers)RemoveNativeTimer(item);
  ownedTimers.Clear();
 }
 static void RemoveNativeTimer(OwnedTimer item){
  try{if(item.Point!=null)item.Point.remove_OnStatusChanged(item.StatusChanged);}catch(Exception error){Warn(error);}
  try{
   if(item.Owner!=null&&item.Owner._timers!=null&&item.Owner._timers.TryGetValue(item.Name,out var current)&&current?.Pointer==item.Timer.Pointer)
    item.Owner._timers.Remove(item.Name);
   if(item.Timer!=null){item.Timer.Close();UnityEngine.Object.Destroy(item.Timer.gameObject);}
  }catch(Exception error){Warn(error);}
 }
 static void UpdateOwnedTimer(AbstractGame game,OwnedTimer item,bool initial){
  try{
   if(Singleton<AbstractGame>.Instance?.Pointer!=game.Pointer||item.Owner==null||item.Point==null||item.Owner._timers==null||!item.Owner._timers.TryGetValue(item.Name,out var current)||current?.Pointer!=item.Timer.Pointer)return;
   game.UpdateExfiltrationUi(item.Point,EnteredLocally(item.Point),initial);
  }catch(Exception error){Warn(error);}
 }
 static void SyncNativeExfilTimers(Player player){
  var game=Singleton<AbstractGame>.Instance;
  var owner=game?.GameUi?.TimerPanel;
  var controller=ExfiltrationController.Instance;
  bool wantsTimers=Force.Value||ExfilControl.HasForcedOrSecretOverrides||retainedExits.Count>0||DeceptionActive||deceptionGrants.Count>0;
  var candidates=new List<ExfiltrationPoint>();
  if(wantsTimers&&controller!=null){
   if(Force.Value||ExfilControl.HasSingleForced||DeceptionActive||deceptionGrants.Count>0)candidates.AddRange(EligibleForPlayer(controller,player));
   if(ExfilControl.HasUnlockedSecrets)foreach(var s in SecretEligible(controller,player))if(s!=null&&ExfilControl.IsSecretUnlocked(s))candidates.Add(s);
   foreach(var retained in retainedExits.Values)if(retained.Point!=null&&EnteredLocally(retained.Point))candidates.Add(retained.Point);
  }
  var assigned=new HashSet<IntPtr>(candidates.Where(point=>point!=null).Select(point=>point.Pointer));
  for(int i=ownedTimers.Count-1;i>=0;i--){
   var item=ownedTimers[i];
   if(!wantsTimers||owner==null||item.Owner.Pointer!=owner.Pointer||!assigned.Contains(item.Point.Pointer)){
    RemoveNativeTimer(item);ownedTimers.RemoveAt(i);
   }
  }
  if(!wantsTimers||game==null||owner==null||owner.ProfileId!=player.ProfileId||owner._timers==null||owner._timerPanelTemplate==null||owner._container==null)return;
  int existingNonSecret=0,activeNonSecret=0;
  foreach(var kv in owner._timers){
   var panel=kv.Value;if(panel==null)continue;
   existingNonSecret++;if(panel.gameObject.activeSelf)activeNonSecret++;
  }
  long startTicks=ExfilPolicy.ResolveTimerStartTicks(owner._startTime.Ticks,EFT.DateTimeExtensions.UtcNow.Ticks);
  var raidStart=new Il2CppSystem.DateTime(startTicks,Il2CppSystem.DateTimeKind.Utc);
  foreach(var point in candidates){
   if(point?.Settings==null||!assigned.Contains(point.Pointer))continue;
   string name=ExfilPolicy.EnsureExitName(point.Settings.Name,point.name,$"exit_{point.Pointer.ToInt64():x}");
   if(string.IsNullOrWhiteSpace(point.Settings.Name))point.Settings.Name=name;
   if(owner._timers.ContainsKey(name))continue;
   ExitTimerPanel? timer=null;OwnedTimer? owned=null;
   try{
    // Extend the live native list without re-running SetTime, replacing game
    // arrays, or registering a native result-array detour.
    bool isSecret=point.TryCast<SecretExfiltrationPoint>()!=null;
    timer=UnityEngine.Object.Instantiate(owner._timerPanelTemplate,owner._container);
    int index=owner._timers.Values.Select(p=>p._index).DefaultIfEmpty(0).Max()+1;
    timer.Show(raidStart.AddSeconds(point.Settings.MaxTime*60),player.Profile.Side,index,owner._stringBuilder,player.ProfileId,player.RaidId,point,false);
    if(!isSecret&&!owner._dontHideEvacuationPoints&&!ExfilPolicy.ShouldActivateNewTimer(existingNonSecret,activeNonSecret,EnteredLocally(point)))
     timer.gameObject.SetActive(false);
    owner._timers.Add(name,timer);
    var changed=Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ExfiltrationPoint,EExfiltrationStatus>>(new Action<ExfiltrationPoint,EExfiltrationStatus>((_,_)=>{if(owned!=null)UpdateOwnedTimer(game,owned,false);}))??throw new InvalidOperationException("Exit status callback unavailable");
    owned=new(owner,name,timer,point,changed);ownedTimers.Add(owned);
    point.add_OnStatusChanged(changed);
    UpdateOwnedTimer(game,owned,true);
    Plugin.Self.Log.LogInfo("Native O-key exit added: "+name);
   }catch(Exception error){if(owned!=null){RemoveNativeTimer(owned);ownedTimers.Remove(owned);}else if(timer!=null){timer.Close();UnityEngine.Object.Destroy(timer.gameObject);}Warn(error);}
  }
 }
}
