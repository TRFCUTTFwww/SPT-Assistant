using System;
using System.Linq;
using BepInEx.Configuration;
using EFT;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class ExfilDepartureAlert {
 static ConfigEntry<bool> enabled=null!;
 static string[] warnings=Array.Empty<string>();
 static bool insideZone,wasInsideZone;
 static float nextCheck;
 static GUIStyle? bannerStyle;

 internal static bool Enabled=>enabled?.Value==true;
 internal static bool WantsQuestData=>Enabled&&RaidClock.Active;
 internal static bool WantsLootData=>Enabled&&RaidClock.Active&&TaskNeeds.Needs.Count>0;
 internal static string ActiveSummary=>!Enabled||warnings.Length==0?"":"撤离前提醒："+string.Join("；",warnings);

 internal static void Initialize(){
  enabled=FeatureConfig.Bind("14. Exfiltration","Pre-exfil task reminder","撤离前任务与物资漏检提醒",true,
   "进入撤离区或过图区时，若当前地图仍有未完成任务地点、已扫描需求物资或高亮目标物品未拿，自动弹出醒目提示。");
  enabled.SettingChanged+=OnEnabledChanged;
 }

 static void OnEnabledChanged(object? sender,EventArgs e)=>Reset();
 internal static void Shutdown(){if(enabled!=null)enabled.SettingChanged-=OnEnabledChanged;Reset();}

 internal static void Reset(){
  warnings=Array.Empty<string>();
  insideZone=wasInsideZone=false;
  nextCheck=0;
 }

 internal static void Tick(GameWorld? world,Player? player){
  if(!Enabled||!RaidClock.Active||world==null||player?.HealthController?.IsAlive!=true){
   Reset();return;
  }
  if(Time.unscaledTime<nextCheck)return;
  nextCheck=Time.unscaledTime+0.5f;
  try{
   int questCount=QuestLocations.UnfinishedCount;
   int needLootCount=0;
   if(TaskNeeds.Needs.Count>0){
    foreach(var entry in RaidLoot.TeleportEntries){
     if(entry==null)continue;
     var need=TaskNeeds.Needs.FirstOrDefault(n=>n.Remaining>0&&(!n.Fir||entry.Fir)&&n.Targets.Any(t=>ItemCatalog.IsChildOf(entry.Template,t)));
     if(need!=null)needLootCount++;
    }
   }
   string? trackedName=RaidLoot.NavigationSelection?.Name;
   warnings=ExfilDepartureAlertRules.BuildWarnings(questCount,needLootCount,trackedName);
   insideZone=ExfilDisplay.ControlRows.Any(r=>r.Entered)||TransitDisplay.IsPlayerInsideAny(player);
   if(ExfilDepartureAlertRules.ShouldToastOnEnter(Enabled,insideZone,wasInsideZone,warnings.Length))
    FeatureToasts.Show("撤离漏检提醒 · "+warnings[0]);
   wasInsideZone=insideZone;
  }catch{
   warnings=Array.Empty<string>();
   insideZone=false;
  }
 }

 internal static void DrawHud(GUIStyle baseStyle){
  if(!Enabled||!insideZone||warnings.Length==0||DirectorStage.HudHidden)return;
  if(bannerStyle==null){
   bannerStyle=new GUIStyle(baseStyle){alignment=TextAnchor.MiddleCenter,wordWrap=true,richText=false};
  }
  bannerStyle.fontSize=Math.Max(13,baseStyle.fontSize);
  float width=Math.Min(560,Screen.width-40);
  float height=30+warnings.Length*22;
  var rect=new Rect((Screen.width-width)*.5f,74,width,height);
  InterfaceMenu.Surface(rect,new Color(.16f,.1f,.02f,.88f),8);
  var old=GUI.color;
  try{
   GUI.color=new Color(1f,.78f,.25f);
   GUI.Label(new Rect(rect.x+10,rect.y+4,rect.width-20,22),I18n.Text("⚠ 撤离／过图前漏检提醒"),bannerStyle);
   GUI.color=new Color(1f,.93f,.76f);
   for(int i=0;i<warnings.Length;i++)
    GUI.Label(new Rect(rect.x+12,rect.y+26+i*20,rect.width-24,20),I18n.Text(warnings[i]),bannerStyle);
  }finally{GUI.color=old;}
 }
}
