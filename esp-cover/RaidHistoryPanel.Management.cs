using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class RaidHistoryPanel {
 static readonly HashSet<string> selectedHistory=new(StringComparer.Ordinal);
 static bool managing,retentionAuto;static string retentionMode="all",retentionValue="30",cleanupToken="",cleanupNotice="";
 static int cleanupCount;static double cleanupRecordBytes;static JsonElement historyStorage;
 static Vector2 managementScroll;
 static void ResetManagement(){selectedHistory.Clear();managing=retentionAuto=false;retentionMode="all";retentionValue="30";cleanupToken=cleanupNotice="";cleanupCount=0;historyStorage=default;managementScroll=Vector2.zero;}
 static string Size(double value)=>(value/1048576d).ToString("N2",CultureInfo.InvariantCulture)+" MiB";
 static void ManageHistory(string action){
  if(request!=null||folderPick!=null||owner.Length==0)return;
  int value=30;if(retentionMode!="all"&&action is ("raidHistoryRetentionSave" or "raidHistoryRetentionPreview")){
   if(!int.TryParse(retentionValue,NumberStyles.Integer,CultureInfo.InvariantCulture,out value)||value<1){notice="保留范围无效，请填写正整数。";return;}
  }
  operation=action;notice="处理中…";
  // Compaction may take longer than an ordinary read. Keep the request pending to avoid ambiguous retries.
  request=CharacterDataPanel.Call("/local/gear/data","characterData",new(){
   {"action",action},{"categories",selectedHistory.ToArray()},{"revision",cleanupToken},
   {"settings",new Dictionary<string,object>{{"mode",retentionMode},{"value",value},{"auto",retentionAuto}}}
  });
 }
 static bool ReadManagement(JsonElement data){
  if(data.TryGetProperty("management",out var m)){
   var policy=m.GetProperty("policy");retentionMode=Text(policy,"Mode");retentionValue=Integer(policy,"Value").ToString(CultureInfo.InvariantCulture);retentionAuto=Flag(policy,"Auto");historyStorage=m.GetProperty("storage").Clone();cleanupToken="";notice=operation=="raidHistoryRetentionSave"?"已保存保留范围；可预览并清理现有记录。":"";return true;
  }
  if(data.TryGetProperty("cleanupPreview",out var p)){cleanupToken=Text(p,"token");cleanupCount=Integer(p,"count");cleanupRecordBytes=Number(p,"recordBytes");if(p.TryGetProperty("storage",out var storage))historyStorage=storage.Clone();if(p.TryGetProperty("policy",out var policy)){retentionMode=Text(policy,"Mode");retentionValue=Integer(policy,"Value").ToString(CultureInfo.InvariantCulture);retentionAuto=Flag(policy,"Auto");}notice=cleanupCount>0?"请确认下面的删除范围。":"没有需要删除的记录。";return true;}
  if(!data.TryGetProperty("cleanupResult",out var result))return false;
  historyStorage=result.GetProperty("Storage").Clone();int deleted=Integer(result,"Deleted");
  cleanupNotice=string.Format(I18n.Text("已删除 {0} 场战局记录。"),deleted)+I18n.Text(Flag(result,"Compacted")?"数据库已压缩。":Text(result,"Warning"));
  if(operation=="raidHistoryDelete"){selectedHistory.Clear();detail=default;picked="";page=0;listScroll=Vector2.zero;cleanupToken="";cleanupCount=0;Begin("raidHistoryList");}
  notice=cleanupNotice;return true;
 }
 static void DrawHistoryManagement(Rect rect,bool busy){
  float x=rect.x,y=rect.y,w=rect.width;bool old=GUI.enabled;
  if(InterfaceMenu.Button(new(x,y,110,32),"返回列表")){managing=false;cleanupToken="";Begin("raidHistoryList");return;}
  InterfaceMenu.Label(new(x+126,y,w-126,32),"保留与清理",InterfaceMenu.Accent,20);y+=48;
  var view=new Rect(x,y,w,Math.Max(40,rect.yMax-y));managementScroll=GUI.BeginScrollView(view,managementScroll,new(0,0,w-20,56+44+(retentionMode=="all"?0:42)+44+48+(historyStorage.ValueKind==JsonValueKind.Object?78:0)+(cleanupToken.Length>0?120:0)),false,true);
  try{x=0;y=0;w-=28;
  InterfaceMenu.Paragraph(new(x,y,w,46),"保留设置仅作用于当前角色的已结算战局；未结算记录可在列表中手动选择删除。",null,13);y+=56;
  var modes=new[]{"all","count","days"};var labels=new[]{"保留全部","保留最近场数","保留最近天数"};
  for(int i=0;i<modes.Length;i++)if(InterfaceMenu.Button(new(x+i*w/3,y,w/3-8,32),labels[i],retentionMode==modes[i])){retentionMode=modes[i];cleanupToken="";}
  y+=44;
  if(retentionMode!="all"){
   InterfaceMenu.Label(new(x,y,160,30),retentionMode=="count"?"保留场数":"保留天数",null,14);
   string before=retentionValue;retentionValue=InterfaceMenu.Field(new(x+168,y,w-168,30),retentionValue);if(before!=retentionValue)cleanupToken="";y+=42;
  }
  if(InterfaceMenu.Button(new(x,y,w,32),retentionAuto?"结算后自动清理：开启":"结算后自动清理：关闭",retentionAuto)){retentionAuto=!retentionAuto;cleanupToken="";}y+=44;
  if(InterfaceMenu.Button(new(x,y,w/3-8,32),"保存保留范围"))ManageHistory("raidHistoryRetentionSave");
  if(InterfaceMenu.Button(new(x+w/3,y,w/3-8,32),"预览范围清理"))ManageHistory("raidHistoryRetentionPreview");
  if(InterfaceMenu.Button(new(x+2*w/3,y,w/3-8,32),"仅压缩数据库"))ManageHistory("raidHistoryCompact");y+=48;
  if(historyStorage.ValueKind==JsonValueKind.Object){
   InterfaceMenu.Paragraph(new(x,y,w,70),string.Format(I18n.Text("所有角色共用数据库：{0} · WAL：{1} · 可回收页：{2}"),Size(Number(historyStorage,"DatabaseBytes")),Size(Number(historyStorage,"WalBytes")),Size(Number(historyStorage,"ReclaimableBytes"))),null,13);y+=78;
  }
  if(cleanupToken.Length>0){
   InterfaceMenu.Paragraph(new(x,y,w,64),string.Format(I18n.Text("待删除 {0} 场记录，记录内容约 {1}。确认后删除并压缩数据库，实际释放空间以压缩结果为准。"),cleanupCount,Size(cleanupRecordBytes)),Color.yellow,14);y+=76;
   GUI.enabled=old&&!busy&&cleanupCount>0;if(InterfaceMenu.Button(new(x,y,w/2-8,34),"确认删除并压缩"))ManageHistory("raidHistoryDelete");GUI.enabled=old&&!busy;
   if(InterfaceMenu.Button(new(x+w/2,y,w/2-8,34),"取消删除")){cleanupToken="";notice="已取消删除。";}
  }
  }finally{GUI.EndScrollView();GUI.enabled=old;}
 }
 static void DrawHistorySelection(Rect rect,bool busy){
  float y=rect.y+38;bool old=GUI.enabled;GUI.enabled=old&&!busy;
  if(InterfaceMenu.Button(new(rect.x,y,100,30),"本页全选"))foreach(var row in rows)selectedHistory.Add(Text(row,"Id"));
  if(InterfaceMenu.Button(new(rect.x+108,y,100,30),"清空选择"))selectedHistory.Clear();
  GUI.enabled=old&&!busy&&selectedHistory.Count>0;if(InterfaceMenu.Button(new(rect.x+216,y,108,30),"删除所选")){managing=true;cleanupToken="";ManageHistory("raidHistoryDeletePreview");}
  GUI.enabled=old&&!busy;if(InterfaceMenu.Button(new(rect.xMax-140,y,140,30),"保留与清理")){managing=true;ManageHistory("raidHistoryManagement");}
  GUI.enabled=old;InterfaceMenu.Label(new(rect.x+336,y,Math.Max(0,rect.width-490),30),string.Format(I18n.Text("跨页已选 {0} 场"),selectedHistory.Count),null,12,translate:false);
 }
}
