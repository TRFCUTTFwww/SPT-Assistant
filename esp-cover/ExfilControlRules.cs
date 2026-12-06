using System;
namespace LocalSpt5Esp;

internal static class ExfilControlRules {
 internal static float ResolveExfiltrationTime(bool fastEnabled,float configuredSeconds,float originalSeconds){
  if(!fastEnabled)return originalSeconds;
  if(!float.IsFinite(configuredSeconds))return originalSeconds;
  return Math.Clamp(configuredSeconds,0.2f,60f);
 }
 internal static bool OppositeCoopSide(bool playerScav,bool actorScav)=>playerScav!=actorScav;
 internal static int ResolveRemainingTransitActivateSeconds(int activateAfterSec,double elapsedRaidSeconds){
  if(activateAfterSec<=0||!double.IsFinite(elapsedRaidSeconds))return 0;
  double left=activateAfterSec-Math.Max(0,elapsedRaidSeconds);
  return left<=0?0:(int)Math.Ceiling(left);
 }
}
