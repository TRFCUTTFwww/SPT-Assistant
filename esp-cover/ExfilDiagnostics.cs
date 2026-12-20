using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using CommonAssets.Scripts.Game;
using EFT;
using EFT.Interactive;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class ExfilDisplay {
 internal static object CheckDeception(){
  var player=Singleton<GameWorld>.Instance?.MainPlayer??throw new InvalidOperationException("No local player");
  var controller=ExfiltrationController.Instance??throw new InvalidOperationException("No exit controller");
  if(!DeceptionActive)throw new InvalidOperationException("Deception is disabled");
  var points=controller.ScavExfiltrationPoints?.Where(p=>p!=null&&CanDeceive(p,player)).ToArray()??Array.Empty<ScavExfiltrationPoint>();
  if(points.Any(p=>EnteredLocally(p)||InsideExitTrigger(p,player)))throw new InvalidOperationException("Run the lifecycle check outside Scav extraction triggers");
  var profile=player.ProfileId;var side=player.Profile.Side;var observations=new List<object>();
  var before=points.ToDictionary(p=>p.Pointer,p=>(p.Status,HasId:p.EligibleIds?.Contains(profile)==true));
  var released=new Dictionary<IntPtr,(EExfiltrationStatus Status,bool HasId)>();
  try{
   RestoreDeception();
   foreach(var point in points)released[point.Pointer]=(point.Status,point.EligibleIds?.Contains(profile)==true);
  }finally{foreach(var point in points)PrepareDeception(point,player);}
  foreach(var point in points){
   var initial=before[point.Pointer];var restored=released[point.Pointer];
   observations.Add(new{name=point.Settings?.Name,before=initial.Status.ToString(),beforeId=initial.HasId,released=restored.Status.ToString(),releasedId=restored.HasId,
    reapplied=point.Status.ToString(),reappliedId=point.EligibleIds?.Contains(profile)==true,extractionSubscribed=point.OnStartExtraction!=null});
  }
  return new{executed=true,outsideTriggers=true,identityUnchanged=player.ProfileId==profile&&player.Profile.Side==side,points=observations};
 }
 internal static object Diagnostics(){
  var player=Singleton<GameWorld>.Instance?.MainPlayer;
  var controller=ExfiltrationController.Instance;
  var points=new Dictionary<IntPtr,ExfiltrationPoint>();
  if(controller?.ExfiltrationPoints is {} pmc)foreach(var point in pmc)if(point!=null)points[point.Pointer]=point;
  if(controller?.ScavExfiltrationPoints is {} scav)foreach(var point in scav)if(point!=null)points[point.Pointer]=point;
  var exits=new List<object>();
  foreach(var point in points.Values){
   try{
    var scavPoint=point.TryCast<ScavExfiltrationPoint>();
    var collider=point._collider??point.ExtendedCollider;
    exits.Add(new{
     name=point.Settings?.Name,objectName=point.name,scav=scavPoint!=null,shared=point.TryCast<SharedExfiltrationPoint>()!=null,
     status=point.Status.ToString(),chance=point.Settings?.Chance,minTime=point.Settings?.MinTime,maxTime=point.Settings?.MaxTime,
     active=point.gameObject.activeInHierarchy,enabled=point.enabled,collider=collider!=null,colliderEnabled=collider?.enabled,colliderActive=collider?.gameObject.activeInHierarchy,
     eligibleIds=scavPoint?.EligibleIds?.ToArray(),deception=player!=null&&CanDeceive(point,player),match=player!=null&&point.InfiltrationMatch(player),
     entered=EnteredLocally(point),met=player!=null&&point._playersMetAllRequirements?.Contains(player.ProfileId)==true,
     extractionSubscribed=point.OnStartExtraction!=null,cancelSubscribed=point.OnCancelExtraction!=null,ownedGrant=deceptionGrants.ContainsKey(point.Pointer),
     inside=player!=null&&InsideExitTrigger(point,player),distance=player!=null&&collider!=null?(float?)Vector3.Distance(player.Position,collider.bounds.center):null,
     requirements=point.Requirements?.Select(r=>r?.Requirement.ToString()).ToArray()
    });
   }catch(Exception error){exits.Add(new{name=point.name,error=error.ToString()});}
  }
  return new{deception=MiscPanel.Options.Deception,hooksReady,active=RaidClock.Active,game=Singleton<AbstractGame>.Instance?.Status.ToString(),
   side=player?.Profile?.Side.ToString(),profileId=player?.ProfileId,alive=player?.HealthController?.IsAlive,banned=player!=null&&controller?.BannedPlayers?.Contains(player.RaidId)==true,exits};
 }
}
