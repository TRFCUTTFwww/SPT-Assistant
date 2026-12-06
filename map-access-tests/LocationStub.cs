using System.Text.Json;
namespace JsonType;
public class LocationSettings {
 public class Location {
  public string Id {get;set;}="";
  public bool Enabled {get;set;}
  public bool Locked {get;set;}
  public bool LockedByQuest {get;set;}
  public bool HiddenWhenLockedByQuest {get;set;}
  public bool DisabledForScav {get;set;}
  public int RequiredPlayerLevelMin {get;set;}
  public int RequiredPlayerLevelMax {get;set;}
  public bool ForceOnlineRaidInPVE {get;set;}
  public bool ForceOfflineRaidInPVE {get;set;}
  public bool SavageForceOnlineRaidInPVE {get;set;}
  public bool SavageForceOfflineRaidInPVE {get;set;}
  public AccessRequirementsByUsage? access {get;set;}
  public class AccessRequirementsByUsage {
   public Dictionary<string,JsonElement>? menu_PVP {get;set;}
   public Dictionary<string,JsonElement>? menu_PVE {get;set;}
   public Dictionary<string,JsonElement>? transit_PVP {get;set;}
   public Dictionary<string,JsonElement>? transit_PVE {get;set;}
  }
 }
}
