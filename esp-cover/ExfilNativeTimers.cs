using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using CommonAssets.Scripts.Game;
using EFT;
using EFT.Interactive;
using EFT.UI;
using EFT.UI.BattleTimer;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class ExfilDisplay {
 sealed record Activation(ExfiltrationPoint Point,EExfiltrationStatus Before,EExfiltrationStatus Applied);
 sealed record OwnedTimer(ExtractionTimersPanel Owner,string Name,ExitTimerPanel Timer,ExfiltrationPoint Point);
 static readonly Dictionary<IntPtr,Activation> activations=new();
 static readonly List<OwnedTimer> ownedTimers=new();
 static void RememberActivation(ExfiltrationPoint point){
  if(!activations.ContainsKey(point.Pointer))activations[point.Pointer]=new(point,point.Status,point.Status);
 }
 static void FinishActivation(ExfiltrationPoint point){
  if(activations.TryGetValue(point.Pointer,out var saved))activations[point.Pointer]=saved with{Applied=point.Status};
 }
 static bool EnteredLocally(ExfiltrationPoint point)=>point.Entered?.Any(p=>p!=null&&p.IsYourPlayer)==true;
 static void RestoreActivations(){
  foreach(var saved in activations.Values){
   try{
    // Leave a native extraction already in progress intact. Do not overwrite
    // status changes made by the game (vehicle departure, countdown, switches).
    if(saved.Point!=null&&saved.Point.Status==saved.Applied&&saved.Before!=saved.Applied&&!EnteredLocally(saved.Point))
     saved.Point.SetStatusLogged(saved.Before,"SPT5 restore forced exit activation");
   }catch(Exception error){Warn(error);}
  }
  activations.Clear();
 }
 static void ResetNativeExfilTimers(){
  foreach(var item in ownedTimers)RemoveNativeTimer(item);
  ownedTimers.Clear();
 }
 static void RemoveNativeTimer(OwnedTimer item){
  try{
   if(item.Owner!=null&&item.Owner._timers!=null&&item.Owner._timers.TryGetValue(item.Name,out var current)&&current?.Pointer==item.Timer.Pointer)
    item.Owner._timers.Remove(item.Name);
   if(item.Timer!=null){item.Timer.Close();UnityEngine.Object.Destroy(item.Timer.gameObject);}
  }catch(Exception error){Warn(error);}
 }
 static void SyncNativeExfilTimers(Player player){
  var owner=Singleton<AbstractGame>.Instance?.GameUi?.TimerPanel;
  var controller=ExfiltrationController.Instance;
  var eligible=Force.Value&&controller!=null?EligibleForPlayer(controller,player):Array.Empty<ExfiltrationPoint>();
  var assigned=new HashSet<IntPtr>(eligible.Select(point=>point.Pointer));
  for(int i=ownedTimers.Count-1;i>=0;i--){
   var item=ownedTimers[i];
   if(!Force.Value||owner==null||item.Owner.Pointer!=owner.Pointer||!assigned.Contains(item.Point.Pointer)){
    RemoveNativeTimer(item);ownedTimers.RemoveAt(i);
   }
  }
  if(!Force.Value||owner==null||owner.ProfileId!=player.ProfileId||owner._timers==null||owner._timers.Count==0||owner._timerPanelTemplate==null||owner._container==null)return;
  foreach(var point in eligible){
   string? name=point?.Settings?.Name;
   if(point==null||string.IsNullOrWhiteSpace(name)||!assigned.Contains(point.Pointer)||owner._timers.ContainsKey(name))continue;
   ExitTimerPanel? timer=null;OwnedTimer? owned=null;
   try{
    // Extend the live native list without re-running SetTime, replacing game
    // arrays, or registering a native result-array detour.
    timer=UnityEngine.Object.Instantiate(owner._timerPanelTemplate,owner._container);
    int index=owner._timers.Values.Select(p=>p._index).DefaultIfEmpty(0).Max()+1;
    timer.Show(EFT.DateTimeExtensions.UtcNow.AddSeconds(point.Settings.MaxTime*60),player.Profile.Side,index,owner._stringBuilder,player.ProfileId,player.RaidId,point,false);
    owner._timers.Add(name,timer);
    owned=new(owner,name,timer,point);ownedTimers.Add(owned);
    owner.UpdateExfiltrationTimers(point,false,EnteredLocally(point),true,0,point.Status);
    Plugin.Self.Log.LogInfo("Native O-key exit added: "+name);
   }catch(Exception error){if(owned!=null){RemoveNativeTimer(owned);ownedTimers.Remove(owned);}else if(timer!=null){timer.Close();UnityEngine.Object.Destroy(timer.gameObject);}Warn(error);}
  }
 }
}
