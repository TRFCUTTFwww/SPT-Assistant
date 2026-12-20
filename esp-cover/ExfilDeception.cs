using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using CommonAssets.Scripts.Game;
using EFT;
using EFT.Interactive;
namespace LocalSpt5Esp;

internal static partial class ExfilDisplay {
 sealed record DeceptionGrant(ScavExfiltrationPoint Point,string ProfileId,bool AddedId,EExfiltrationStatus Before,EExfiltrationStatus Applied);
 static readonly Dictionary<IntPtr,DeceptionGrant> deceptionGrants=new();
 const string DeceptionSnapshotKey="LocalSpt5Esp.Deception.EnteredGrants";
 static void ResumeDeception(GameWorld world,Player player,IEnumerable<ExfiltrationPoint> points){
  if(AppDomain.CurrentDomain.GetData(DeceptionSnapshotKey) is not object[][] saved)return;
  AppDomain.CurrentDomain.SetData(DeceptionSnapshotKey,null);
  var byPointer=points.ToDictionary(p=>p.Pointer.ToInt64());
  foreach(var row in saved){
   if(row.Length!=7||row[0] is not long worldId||worldId!=world.Pointer.ToInt64()||row[1] is not long pointId||
    row[2] is not string profile||profile!=player.ProfileId||row[3] is not bool added||row[4] is not int before||row[5] is not int applied||row[6] is not bool entered||!entered||
    !byPointer.TryGetValue(pointId,out var point)||point.TryCast<ScavExfiltrationPoint>() is not {} scav)continue;
   deceptionGrants[point.Pointer]=new(scav,profile,added,(EExfiltrationStatus)before,(EExfiltrationStatus)applied);
  }
 }
 static bool RetainsDeception(ExfiltrationPoint point,Player player)=>
  player.IsYourPlayer&&Singleton<GameWorld>.Instance?.MainPlayer?.Pointer==player.Pointer&&
  deceptionGrants.TryGetValue(point.Pointer,out var grant)&&grant.ProfileId==player.ProfileId&&EnteredLocally(point);

 static void PrepareDeception(ExfiltrationPoint point,Player player){
  if(!CanDeceive(point,player)||point.TryCast<ScavExfiltrationPoint>() is not {} scav||point.TryCast<SharedExfiltrationPoint>()!=null)return;
  var ids=scav.EligibleIds;var settings=point.Settings;
  if(ids==null||settings==null)return;
  bool hasId=ids.Contains(player.ProfileId);
  var action=ExfilPolicy.ScavGrant(true,hasId,point.Status.ToString(),settings.MinTime,settings.MaxTime,Lever(point)||Train(point)||Money(point)||Coop(point));
  if(action==ScavGrantAction.None)return;
  if(!deceptionGrants.ContainsKey(point.Pointer))deceptionGrants[point.Pointer]=new(scav,player.ProfileId,!hasId,point.Status,point.Status);
  try{
   if(action==ScavGrantAction.NativeAssign)ExfiltrationController.Instance.AssignScavIdToPoint(scav,player.ProfileId);
   else ids.Add(player.ProfileId);
  }finally{
   var grant=deceptionGrants[point.Pointer];deceptionGrants[point.Pointer]=grant with{Applied=point.Status};
  }
  Plugin.Self.Log.LogInfo("Deception Scav exit assigned through native eligibility: "+settings.Name+" / "+point.Status);
 }
 static void RestoreDeception(bool reset=false){
  if(deceptionGrants.Count==0)return;
  var retained=new List<object[]>();
  foreach(var pair in deceptionGrants.ToArray()){
   var grant=pair.Value;var point=grant.Point;
   try{
    // Preserve the native extraction and exit callback while the local actor
    // remains inside. Normal toggles release the grant after OnPlayerExit.
    if(point!=null&&EnteredLocally(point)){
     // Only primitive runtime types cross the collectible module boundary.
     if(reset)retained.Add(new object[]{worldPointer.ToInt64(),point.Pointer.ToInt64(),grant.ProfileId,grant.AddedId,(int)grant.Before,(int)grant.Applied,true});
     continue;
    }
    if(point!=null){
     if(grant.AddedId)point.EligibleIds?.Remove(grant.ProfileId);
     if(ExfilPolicy.RestoreScavStatus(grant.Before.ToString(),grant.Applied.ToString(),point.Status.ToString(),false,point.EligibleIds?.Count??0))
      point.SetStatusLogged(grant.Before,"SPT5 restore Deception Scav activation");
    }
    deceptionGrants.Remove(pair.Key);
   }catch(Exception error){Warn(error);}
  }
  if(reset){if(retained.Count>0)AppDomain.CurrentDomain.SetData(DeceptionSnapshotKey,retained.ToArray());deceptionGrants.Clear();}
 }
}
