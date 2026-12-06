using Location=JsonType.LocationSettings.Location;
namespace LocalSpt5Esp;

internal sealed class MapAccessLocation(Location location) {
 internal readonly Location Location=location;
 internal readonly bool Enabled=location.Enabled;
 readonly bool locked=location.Locked,quest=location.LockedByQuest,hidden=location.HiddenWhenLockedByQuest,scav=location.DisabledForScav;
 readonly int minimum=location.RequiredPlayerLevelMin,maximum=location.RequiredPlayerLevelMax;
 readonly bool online=location.ForceOnlineRaidInPVE,offline=location.ForceOfflineRaidInPVE,scavOnline=location.SavageForceOnlineRaidInPVE,scavOffline=location.SavageForceOfflineRaidInPVE;
 readonly Location.AccessRequirementsByUsage? access=location.access;
 internal bool Labyrinth=>string.Equals(Location.Id,"labyrinth",StringComparison.OrdinalIgnoreCase);
 internal void Apply(bool unrestricted,bool directLabyrinth){
  Restore();
  if(directLabyrinth&&Labyrinth){
   Location.Enabled=true;Location.Locked=Location.LockedByQuest=Location.HiddenWhenLockedByQuest=false;
   Location.ForceOnlineRaidInPVE=Location.SavageForceOnlineRaidInPVE=false;
   Location.ForceOfflineRaidInPVE=Location.SavageForceOfflineRaidInPVE=true;
  }
  if(!unrestricted||!Location.Enabled)return;
  Location.Locked=Location.LockedByQuest=Location.HiddenWhenLockedByQuest=Location.DisabledForScav=false;
  Location.RequiredPlayerLevelMin=0;Location.RequiredPlayerLevelMax=int.MaxValue;
  // Native callers inline GetAccessRequirements. Clearing the source covers all
  // four menu/transit and PvE/PvP requirements, including item consumption.
  Location.access=null;
 }
 internal void Restore(){
  Location.Enabled=Enabled;Location.Locked=locked;Location.LockedByQuest=quest;Location.HiddenWhenLockedByQuest=hidden;Location.DisabledForScav=scav;
  Location.RequiredPlayerLevelMin=minimum;Location.RequiredPlayerLevelMax=maximum;Location.access=access;
  Location.ForceOnlineRaidInPVE=online;Location.ForceOfflineRaidInPVE=offline;Location.SavageForceOnlineRaidInPVE=scavOnline;Location.SavageForceOfflineRaidInPVE=scavOffline;
 }
}
