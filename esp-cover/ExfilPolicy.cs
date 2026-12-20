using System;
using System.Collections.Generic;
using NVector=System.Numerics.Vector3;
namespace LocalSpt5Esp;
[Flags]
internal enum ExfilFaction { Unknown=0, Pmc=1, Scav=2, Both=Pmc|Scav }
internal enum ScavGrantAction { None, RegisterId, NativeAssign }
internal static class ExfilPolicy {
 internal static bool EntryAssigned(IEnumerable<string>? assigned,string? entry,float chance){
  if(!(chance>0)||string.IsNullOrEmpty(entry)||assigned==null)return false;
  string key=entry.ToLowerInvariant();foreach(var value in assigned)if(string.Equals(value,key,StringComparison.Ordinal))return true;return false;
 }
 internal static bool SecretAssigned(bool playerScav,bool eligibleForPmc,bool eligibleForScav)=>playerScav?eligibleForScav:eligibleForPmc;
 internal static ExfilFaction Faction(bool scav,bool shared)=>shared?ExfilFaction.Both:scav?ExfilFaction.Scav:ExfilFaction.Pmc;
 internal static ExfilFaction MergeFactions(IEnumerable<ExfilFaction> factions){var result=ExfilFaction.Unknown;foreach(var faction in factions)result|=faction;return result;}
 internal static string FactionLabel(ExfilFaction faction)=>faction switch{ExfilFaction.Pmc=>"PMC",ExfilFaction.Scav=>"Scav",ExfilFaction.Both=>"PMC／Scav",_=>"阵营未知"};
 internal static bool SameFaction(bool playerScav,bool scavExit)=>playerScav==scavExit;
 internal static bool MatchingExitFaction(bool playerScav,bool scavSubType,bool sharedSubType)=>sharedSubType||SameFaction(playerScav,scavSubType);
 internal static bool CrossFaction(bool enabled,bool local,bool alive,bool playerScav,bool scavExit,bool shared,float chance,bool secret)=>
  enabled&&local&&alive&&!shared&&!secret&&!SameFaction(playerScav,scavExit)&&float.IsFinite(chance)&&chance>0;
 // Pure Scav exits wait in Pending until AssignScavIdToPoint grants a profile.
 // That native method also sets RegularMode, so never run it over a live
 // countdown, a scheduled opening or a native requirement-controlled state.
 internal static ScavGrantAction ScavGrant(bool eligible,bool hasId,string status,float minTime,float maxTime,bool controlled){
  if(!eligible)return ScavGrantAction.None;
  if(status=="Pending"&&minTime==0&&maxTime==0&&!controlled)return ScavGrantAction.NativeAssign;
  if(hasId)return ScavGrantAction.None;
  return status=="RegularMode"?ScavGrantAction.NativeAssign:ScavGrantAction.RegisterId;
 }
 internal static bool RestoreScavStatus(string before,string applied,string current,bool entered,int remainingIds)=>
  !entered&&remainingIds==0&&before!=applied&&current==applied;
 // Chance zero denotes an exit disabled by the map, rather than a missed roll.
 internal static bool CanForce(bool playerScav,bool scavExit,float chance,bool secret,bool money,bool train)=>
  SameFaction(playerScav,scavExit)&&float.IsFinite(chance)&&chance>0&&!secret&&!money&&!train;
 internal static bool CanForceExit(bool playerScav,bool scavSubType,bool sharedSubType,bool coopRequirement,float chance,bool secret,bool money,bool train)=>
  !coopRequirement&&MatchingExitFaction(playerScav,scavSubType,sharedSubType)&&float.IsFinite(chance)&&chance>0&&!secret&&!money&&!train;
 internal static bool CanReactivate(string status,float minTime,float maxTime,bool lever)=>
  status=="NotPresent"&&!lever&&minTime==0&&maxTime==0;
 internal static bool ShouldDisplay(float chance,string status)=>!(chance<=0&&status=="NotPresent");
 internal static string EnsureExitName(string? settingsName,string? objectName,string fallbackId){
  if(!string.IsNullOrWhiteSpace(settingsName))return settingsName;
  if(!string.IsNullOrWhiteSpace(objectName))return objectName.Trim();
  return string.IsNullOrWhiteSpace(fallbackId)?"exit_unnamed":fallbackId;
 }
 internal static long ResolveTimerStartTicks(long panelStartTicks,long utcNowTicks)=>panelStartTicks>0?panelStartTicks:utcNowTicks;
 internal static bool ShouldActivateNewTimer(int existingNonSecretCount,int activeNonSecretCount,bool enteredLocally)=>
  enteredLocally||existingNonSecretCount==0||activeNonSecretCount>1||(existingNonSecretCount==1&&activeNonSecretCount==1);
 internal static bool SameLogicalTrigger(string leftName,NVector leftPos,string rightName,NVector rightPos,float maxDistance=45f)=>
  string.Equals(leftName.Trim(),rightName.Trim(),StringComparison.OrdinalIgnoreCase)&&NVector.DistanceSquared(leftPos,rightPos)<=maxDistance*maxDistance;
 internal static bool TryStackMarkerY(float initialY,float height,float minY,float maxY,IReadOnlyList<(float X,float Y,float W,float H)> occupied,float x,float width,out float resolvedY){
  float[] offsets={0,-1,1,-2,2,-3,3,-4,4};
  float step=height+2;
  foreach(float factor in offsets){
   float candidate=initialY+factor*step;
   if(candidate<minY||candidate+height>maxY)continue;
   bool clash=false;
   for(int i=0;i<occupied.Count;i++){
    var o=occupied[i];
    if(x<o.X+o.W&&x+width>o.X&&candidate<o.Y+o.H&&candidate+height>o.Y){clash=true;break;}
   }
   if(!clash){resolvedY=candidate;return true;}
  }
  resolvedY=initialY;return false;
 }
 internal readonly record struct State(bool Available,string Text);
 internal static bool CanIgnoreStatus(string status,bool eligible,bool banned)=>eligible&&!banned&&status is ("UncompleteRequirements" or "AwaitsManualActivation" or "Pending");
 internal static State Evaluate(string status,bool eligible,bool requirementsMet,bool banned,bool car,bool queued){
  if(banned)return new(false,"本局禁止撤离");
  if(!eligible)return new(false,"未分配给你");
  if(status=="NotPresent")return new(false,"未出现／已关闭");
  if(status=="Hidden")return new(false,"尚未发现");
  if(status=="AwaitsManualActivation")return new(false,"等待手动开启");
  if(status=="Pending")return new(false,"等待启动");
  if(!requirementsMet)return new(false,"条件未满足");
  if(status=="UncompleteRequirements")return new(false,"等待条件生效");
  if(status=="Countdown")return car&&!queued?new(false,"车辆倒计时／未登记"):new(true,"撤离倒计时");
  return status=="RegularMode"?new(true,"可用"):new(false,"状态未知");
 }
 internal static string Kind(string name,bool money,bool lever,bool coop=false){
  if(coop)return "合作";
  if(money)return "黑车";
  if(lever)return "拉闸";
  string lower=name.ToLowerInvariant();
  if(lower.Contains("old gas")||lower.Contains("zb-016")||lower.Contains("zb-014")||lower.Contains("zb-012")||lower.Contains("zb-1012")||lower.Contains("rock passage")||name.Contains("老加油站")||name.Contains("岩石通道"))return "绿烟";
  return "普通";
 }
}
