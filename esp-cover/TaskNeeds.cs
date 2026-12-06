using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BepInEx.Configuration;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class TaskNeeds {
 internal sealed record Need(string Source,string[] Targets,long Remaining,bool Fir,string Note);
 internal static readonly List<Need> Needs=new();
 static readonly Dictionary<string,Need?> matchCache=new();
 internal static ConfigEntry<bool> MarkNeeds=null!;
 static readonly Dictionary<string,(long All,long Fir)> inventory=new();
 static float nextRead;
 static Vector2 scroll;
 static string status="",search="",owner="";
 internal static bool TargetPage;
 internal static void Initialize(){MarkNeeds=FeatureConfig.Bind("27. 搜刮筛选","Mark task needs","物品标签提示任务与藏身处需求",true);WarehouseTargets.Initialize();}
 static Need? Match(string template){if(!matchCache.TryGetValue(template,out var need)){need=Needs.FirstOrDefault(n=>n.Remaining>0&&n.Targets.Any(t=>ItemCatalog.IsChildOf(template,t)));matchCache[template]=need;}return need;}
 internal static bool Needed(string template)=>Match(template)!=null;
 internal static string Hint(string template,bool fir){if(!MarkNeeds.Value)return "";var need=Match(template);return need==null?"":" · "+need.Source+" 需"+need.Remaining+(need.Fir?(fir?" [战局发现符合]":" [要求战局发现]"):"");}
 internal static void Reset(){matchCache.Clear();Needs.Clear();inventory.Clear();nextRead=0;}
 internal static Dictionary<string,long> InventoryCounts(Profile profile){var result=new Dictionary<string,long>();var seen=new HashSet<IntPtr>();foreach(var item in profile.Inventory.AllRealPlayerItems){if(item==null||!seen.Add(item.Pointer))continue;result.TryGetValue(item.StringTemplateId,out var old);result[item.StringTemplateId]=old+Math.Max(1,item.StackObjectsCount);}return result;}
 internal static void Tick(Player? player){WarehouseTargets.Tick(player);string identity=SPTushonka.Common.Http.RequestHandler.SessionId+":"+player?.ProfileId+":"+RaidClock.Active;if(owner!=identity){owner=identity;nextRead=0;}if(Time.unscaledTime<nextRead)return;nextRead=Time.unscaledTime+5;matchCache.Clear();Needs.Clear();Needs.AddRange(WarehouseTargets.Needs().Where(n=>n.Remaining>0));inventory.Clear();status="藏身处需求按实时配置与仓库数量计算；当前任务在战局中读取。";if(player==null||!RaidClock.Active)return;try{
  var profile=player.Profile;if(profile==null)return;var seen=new HashSet<IntPtr>();
  foreach(var item in profile.Inventory.AllRealPlayerItems){if(item==null||!seen.Add(item.Pointer))continue;inventory.TryGetValue(item.StringTemplateId,out var old);long count=Math.Max(1,item.StackObjectsCount);inventory[item.StringTemplateId]=(old.All+count,old.Fir+(item.SpawnedInSession?count:0));}
  var activeQuests=new List<Quest>();var questSeen=new HashSet<IntPtr>();if(player.QuestController?.Quests!=null)foreach(var quest in player.QuestController.Quests)if(quest!=null&&quest.QuestStatus==EQuestStatus.Started&&questSeen.Add(quest.Pointer))activeQuests.Add(quest);if(profile.QuestsData!=null)foreach(var data in profile.QuestsData)if(data!=null&&data.Status==EQuestStatus.Started&&data.Quest!=null&&questSeen.Add(data.Quest.Pointer))activeQuests.Add(data.Quest);
  foreach(var quest in activeQuests){if(!quest.Conditions.TryGetValue(EQuestStatus.AvailableForFinish,out var conditions))continue;
   var candidates=new List<ConditionItem>();foreach(var condition in conditions){var item=condition?.TryCast<ConditionItem>();if(item!=null&&(condition!.TryCast<ConditionHandoverItem>()!=null||condition.TryCast<ConditionFindItem>()!=null))candidates.Add(item);}
   foreach(var condition in candidates){var targets=condition.target?.ToArray()??Array.Empty<string>();if(targets.Length==0)continue;if(condition.TryCast<ConditionFindItem>()!=null&&candidates.Any(c=>c.TryCast<ConditionHandoverItem>()!=null&&c.target.ToArray().Intersect(targets).Any()))continue;
    if(quest.IsConditionDone(condition))continue;var progress=quest.CalculateConditionProgress(condition);int remaining=Math.Max(0,(int)Math.Ceiling(condition.value-progress.Item1));if(remaining==0)continue;
    string note=condition.minDurability>0?"最低耐久 "+condition.minDurability+"%":"";Needs.Add(new("任务 · "+quest.Name,targets,remaining,condition.onlyFoundInRaid,note));
   }
  }
  status="显示当前已接任务与藏身处下一级建造所需的物品缺口。";
 }catch(Exception e){status="需求读取不完整："+e.Message;Plugin.Self.Log.LogWarning(status);}}
 internal static void Draw(Rect rect){
  float half=(rect.width-10)/2;if(InterfaceMenu.Button(new(rect.x,rect.y,half,30),"任务与藏身处需求",!TargetPage))TargetPage=false;if(InterfaceMenu.Button(new(rect.x+half+10,rect.y,half,30),"仓库目标与悬浮窗",TargetPage))TargetPage=true;
  rect=new Rect(rect.x,rect.y+42,rect.width,Math.Max(40,rect.height-42));if(TargetPage){WarehouseTargets.Draw(rect);return;}
  InterfaceMenu.Label(new Rect(rect.x,rect.y,rect.width,28),"任务与藏身处物资",InterfaceMenu.Accent,18);search=InterfaceMenu.Field(new Rect(rect.x,rect.y+40,rect.width-150,30),search);if(InterfaceMenu.Button(new Rect(rect.xMax-138,rect.y+40,138,30),"定位所有需求",RaidLoot.TrackNeeds))RaidLoot.TrackNeeds=!RaidLoot.TrackNeeds;
  var rows=Needs.Where(n=>RaidRules.Match(n.Source+" "+string.Join(" / ",n.Targets.Select(ItemSpawner.TemplateName)),"",search)).ToList();var view=new Rect(rect.x,rect.y+84,rect.width,Math.Max(60,rect.height-150));scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,view.width-18,Math.Max(60,rows.Count*100)));int first=Math.Max(0,(int)(scroll.y/100)),end=Math.Min(rows.Count,first+(int)(view.height/100)+2);
  for(int i=first;i<end;i++){var n=rows[i];float y=i*100;string label=string.Join(" / ",n.Targets.Select(ItemSpawner.TemplateName));InterfaceMenu.Paragraph(new Rect(0,y,view.width-190,90),n.Source+"\n"+label+" · 剩余 "+n.Remaining+(n.Fir?" · 要求战局发现":"")+"\n"+n.Note,null,13);if(InterfaceMenu.Button(new Rect(view.width-178,y+12,150,32),"高亮此需求"))RaidLoot.TrackTemplates(n.Targets);}
  if(rows.Count==0)InterfaceMenu.Label(new Rect(0,0,view.width-24,40),RaidClock.Active?"没有匹配需求，或当前角色没有已接任务。":"进入战局后读取任务与物资需求。",null,13);GUI.EndScrollView();InterfaceMenu.Paragraph(new Rect(rect.x,rect.yMax-55,rect.width,50),status,null,12);
 }
}
