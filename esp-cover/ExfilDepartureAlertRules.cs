using System;
using System.Collections.Generic;
namespace LocalSpt5Esp;

internal static class ExfilDepartureAlertRules {
 internal static string[] BuildWarnings(int unfinishedQuestLocations,int unlootedNeedMatches,string? activeTrackedTargetName){
  var list=new List<string>(3);
  if(unfinishedQuestLocations>0)
   list.Add($"本图仍有 {unfinishedQuestLocations} 处未完成的任务地点／安放目标");
  if(unlootedNeedMatches>0)
   list.Add($"地图内已扫描到 {unlootedNeedMatches} 件未拾取的任务／藏身处需求物资");
  if(!string.IsNullOrWhiteSpace(activeTrackedTargetName))
   list.Add($"追踪中的目标物品「{activeTrackedTargetName!.Trim()}」尚未拾取");
  return list.ToArray();
 }
 internal static bool ShouldToastOnEnter(bool alertEnabled,bool currentlyInside,bool wasInside,int warningCount)=>
  alertEnabled&&currentlyInside&&!wasInside&&warningCount>0;
}
