using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.Matchmaker;
using EFT.UI.Screens;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class GearReadiness {
 const string Marker="LocalSpt5Esp.GearReadiness.Selection";
 sealed record Row(string Id,string Name,GearReadinessRules.Advice Advice);
 static ConfigEntry<bool> enabled=null!;
 static ConfigEntry<float> warning=null!,replacement=null!;
 static readonly List<Row> rows=[];
 static Profile? profile;static TarkovApplication? application;static string sessionId="";static bool preparing;
 static float nextRead,nextWarning;
 static GUIStyle? lineStyle;static int displayed;static string displayedKey="";static double displayUntil,lineStarted;
 static Rect DefaultBounds(int width){float w=Math.Min(1000,Math.Max(60,width-32));return new Rect((width-w)/2f,12,w,28);}
 internal static void Initialize(){
  const string section="56. 修理与耐久";
  enabled=FeatureConfig.Bind(section,"Pre-raid equipment condition reminder","入场前装备耐久提醒",true,"从选图开始至战局正式开始，检查已装备头盔、面罩、防弹衣、插板及武器。超过模板标准耐久的修改物品不提醒。");
  warning=FeatureConfig.Bind(section,"Equipment condition warning percent","低耐久提醒阈值 %",70f,"当前耐久低于标准耐久或自身最大耐久的此比例时，建议修复。",new AcceptableValueRange<float>(0,100));
  replacement=FeatureConfig.Bind(section,"Equipment replacement percent","建议更换的最大耐久阈值 %",70f,"最大耐久低于模板标准耐久的此比例时，建议更换；已经修满的装备也会检查。",new AcceptableValueRange<float>(0,100));
  InterfaceMenu.AddSlot("gear-readiness","入场前装备耐久",DefaultBounds(UiScale.LogicalWidth));
  preparing=Restore(SPTushonka.Common.Http.RequestHandler.SessionId);
 }
 static bool Restore(string? session)=>!string.IsNullOrEmpty(session)&&AppDomain.CurrentDomain.GetData(Marker) as string==session;
 internal static void Tick(){try{
  string session=SPTushonka.Common.Http.RequestHandler.SessionId??"";
  if(sessionId!=session){sessionId=session;profile=null;rows.Clear();nextRead=0;preparing=Restore(session);}
  var game=Singleton<AbstractGame>.Instance;
  bool started=RaidClock.Active&&(game?.GameTimer?.Status==GameTimer.EGameTimerStatus.Started||game?.Status==GameStatus.Started);
  string phase=(EftScreenManager.Instance?.CurrentScreenController?.ScreenType??EEftScreenType.None).ToString();
  preparing=GearReadinessRules.Active(preparing,phase,started);
  if(!preparing){AppDomain.CurrentDomain.SetData(Marker,null);profile=null;rows.Clear();nextRead=0;return;}
  AppDomain.CurrentDomain.SetData(Marker,session);
  if(!enabled.Value){rows.Clear();return;}
  if(Time.unscaledTime<nextRead)return;nextRead=Time.unscaledTime+.5f;
  if(phase==nameof(EEftScreenType.SelectLocation)){
   var selection=UnityEngine.Object.FindObjectOfType<MatchMakerSelectionLocationScreen>();
   var backend=selection?._session?.TryCast<ClientBackendSession>();
   if(backend!=null)profile=selection!._chosenSideType==ESideType.Savage?backend.ProfileOfPet:backend.Profile;
  }
  if(profile==null){
   application??=UnityEngine.Object.FindObjectOfType<TarkovApplication>();
   profile=application?.GetProfileForLocalGame();
  }
  var local=Singleton<GameWorld>.Instance?.MainPlayer;
  var current=local?.IsYourPlayer==true&&local.ProfileId==profile?.Id?local.Profile:profile;
  rows.Clear();if(current?.Inventory?.Equipment is not {} equipment)return;
  var seen=new HashSet<string>(StringComparer.Ordinal);
  foreach(var slot in new[]{EquipmentSlot.ArmorVest,EquipmentSlot.TacticalVest,EquipmentSlot.Headwear,EquipmentSlot.FaceCover,EquipmentSlot.FirstPrimaryWeapon,EquipmentSlot.SecondPrimaryWeapon,EquipmentSlot.Holster}){
   var root=equipment.GetSlot(slot)?.ContainedItem;if(root==null)continue;
   bool weapon=slot is EquipmentSlot.FirstPrimaryWeapon or EquipmentSlot.SecondPrimaryWeapon or EquipmentSlot.Holster;
   var pending=new Stack<Item>();pending.Push(root);var condition=GearReadinessRules.Advice.None;
   while(pending.TryPop(out var item)){
    if(!seen.Add(item.Id))continue;
    var repair=weapon?item.TryCast<Weapon>()?.Repairable:item.GetItemComponent<ArmorComponent>()?.Repairable;
    if(repair!=null&&ItemSpawner.TemplateNumber(item.StringTemplateId,"MaxDurability") is double standard){
     var advice=GearReadinessRules.Evaluate(repair.Durability,repair.MaxDurability,standard,warning.Value,replacement.Value);
     condition=GearReadinessRules.Merge(condition,advice);
    }
    // Only fitted protection counts: spare plates in grids stay out of the check.
    if(!weapon&&item.TryCast<CompoundItem>()?.Slots is {} slots)foreach(var childSlot in slots)if(childSlot?.ContainedItem is {} child)pending.Push(child);
   }
   if(condition!=GearReadinessRules.Advice.None)rows.Add(new(root.Id,ItemSpawner.TemplateName(root.StringTemplateId),condition));
  }
 }catch(Exception error){rows.Clear();if(Time.unscaledTime>=nextWarning){nextWarning=Time.unscaledTime+15;Plugin.Self.Log.LogWarning("Equipment condition: "+error.Message);}}}
 internal static void Draw(){
  if(Event.current.type!=EventType.Repaint||!enabled.Value||!preparing||rows.Count==0||InterfaceMenu.Editing)return;
  using var opacity=InterfaceMenu.BeginWindow("gear-readiness");
  lineStyle??=new GUIStyle(GUI.skin.label){fontSize=16,alignment=TextAnchor.MiddleLeft,wordWrap=false,richText=false,clipping=TextClipping.Clip};
  double now=Time.unscaledTimeAsDouble;displayed%=rows.Count;
  if(displayedKey.Length>0&&now>=displayUntil){displayed=(displayed+1)%rows.Count;displayedKey="";}
  var row=rows[displayed];string sentence=I18n.Text(row.Advice==GearReadinessRules.Advice.Replace?$"{row.Name} 耐久损耗较大，建议更换。":$"{row.Name} 耐久偏低，建议修复。");
  var bounds=InterfaceMenu.Place("gear-readiness",DefaultBounds(Screen.width));bounds.height=28;
  float textWidth=lineStyle.CalcSize(new GUIContent(sentence)).x,available=Math.Max(1,bounds.width-26),overflow=Math.Max(0,textWidth-available);
  string key=row.Id+":"+row.Advice;if(key!=displayedKey){displayedKey=key;lineStarted=now;displayUntil=now+Math.Max(6,overflow/32+4);}
  float left=Math.Max(0,(bounds.width-textWidth-26)/2),offset=(float)Math.Min(overflow,Math.Max(0,now-lineStarted-2)*32);
  GUI.BeginGroup(new Rect(bounds.x+left,bounds.y,Math.Max(1,bounds.width-left),28));
  try{
   InterfaceMenu.Label(new Rect(0,0,22,28),"!",new Color(1,.2f,.2f),21,true,false);
   GUI.BeginGroup(new Rect(26,0,available,28));
   try{lineStyle.normal.textColor=new Color(0,0,0,.8f);GUI.Label(new Rect(1-offset,1,textWidth+2,28),sentence,lineStyle);lineStyle.normal.textColor=new Color(1,.82f,.48f);GUI.Label(new Rect(-offset,0,textWidth+2,28),sentence,lineStyle);}finally{GUI.EndGroup();}
  }finally{GUI.EndGroup();}
 }
 internal static void DrawSettings(Rect rect){float y=rect.y;foreach(var entry in new ConfigEntryBase[]{enabled,warning,replacement}){InterfaceMenu.DrawEntry(entry,new(rect.x,y,rect.width,84));y+=98;}}
 internal static void Reset(){rows.Clear();profile=null;application=null;preparing=false;sessionId="";nextRead=0;lineStyle=null;displayed=0;displayedKey="";displayUntil=lineStarted=0;}
}
