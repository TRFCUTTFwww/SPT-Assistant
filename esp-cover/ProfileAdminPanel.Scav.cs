using System;
using System.Collections.Generic;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class ProfileAdminPanel {
 static readonly (string Title,string[] Slots)[] scavGroups={
  ("武器",new[]{"FirstPrimaryWeapon","SecondPrimaryWeapon","Holster","Scabbard"}),
  ("防护与穿戴",new[]{"Headwear","Earpiece","FaceCover","Eyewear","ArmorVest"}),
  ("携行容器",new[]{"TacticalVest","Backpack","Pockets"})
 };
 sealed record ScavCard(string Slot,string Item,bool Changed,bool Container,string Contents,float ContentWidth,float Height);
 static void Overview(Rect rect){
  var layout=ScavEquipmentRules.Layout(rect.width,rect.height);
  float x=rect.x,y=rect.y,w=rect.width,half=(w-8)/2;
  if(InterfaceMenu.Button(new(x,y,half,36),"当前 Scav 装备",source=="scav"))SelectSource("scav");
  bool enabled=GUI.enabled;
  GUI.enabled=enabled&&data.TryGetProperty("scavRandomize",out var randomize)&&randomize.ValueKind==System.Text.Json.JsonValueKind.True;
  if(InterfaceMenu.Button(new(x+half+8,y,half,36),"重新分配随机装备"))Begin(new(){{"action","scav-reroll"},{"revision",data.GetProperty("scavRevision").GetString()}});
  GUI.enabled=enabled;
  if(InterfaceMenu.Button(new(x,y+44,half,34),"复制 PMC 装备",source=="pmc"))SelectSource("pmc");
  GUI.enabled=enabled&&data.TryGetProperty("scavNativeBuildImport",out var import)&&import.ValueKind==System.Text.Json.JsonValueKind.True;
  if(InterfaceMenu.Button(new(x+half+8,y+44,half,34),"导入原生套装",source=="build")){nativeBuildPicker=true;nativeBuildScroll=Vector2.zero;}
  GUI.enabled=enabled;
  string origin=I18n.Text(source=="pmc"?"PMC 装备草稿":source=="build"?"原生套装草稿":"当前 Scav 装备");
  int changedCount=0;foreach(string slot in slotNames.Keys)if(changes.ContainsKey(slot)||contents.ContainsKey(slot))changedCount++;
  InterfaceMenu.Label(new(x,y+84,w,24),string.Format(I18n.Text("{0} · 已编辑 {1} 个槽位"),origin,changedCount),InterfaceMenu.Accent,13);

  float cardWidth=(w-26-(layout.Columns-1)*10)/layout.Columns;
  var groups=new List<(string Title,List<ScavCard> Cards)>();float total=0;
  foreach(var group in scavGroups){
   var cards=new List<ScavCard>();
   foreach(string slot in group.Slots){
    bool changed=changes.TryGetValue(slot,out var selected),container=slot is "Backpack" or "TacticalVest";
    string item=changed?selected!:SourceItem(slot);
    string label=container?string.Format(I18n.Text("内容物 ({0})"),ReadContents(slot).Count):"";
    float contentWidth=container?Math.Max(76,InterfaceMenu.TextWidth(label,12)+18):0;
    float nameWidth=Math.Max(1,cardWidth-88-(container?contentWidth+6:0));
    float height=Math.Max(66,InterfaceMenu.ParagraphHeight(EquipmentName(item),nameWidth,13)+30);
    cards.Add(new(slot,item,changed,container,label,contentWidth,height));
   }
   total+=28;
   for(int i=0;i<cards.Count;i+=layout.Columns){float height=0;for(int c=i;c<Math.Min(cards.Count,i+layout.Columns);c++)height=Math.Max(height,cards[c].Height);total+=height+6;}
   total+=8;groups.Add((group.Title,cards));
  }
  var list=new Rect(x,y+layout.Header,w,layout.ViewHeight);
  scroll=GUI.BeginScrollView(list,scroll,new Rect(0,0,w-18,total));float top=0;
  try{
   foreach(var group in groups){
    InterfaceMenu.Label(new(2,top,w-28,22),group.Title,InterfaceMenu.Accent,13);top+=28;
    for(int i=0;i<group.Cards.Count;i+=layout.Columns){
     float height=0;for(int c=i;c<Math.Min(group.Cards.Count,i+layout.Columns);c++)height=Math.Max(height,group.Cards[c].Height);
     for(int c=0;c<layout.Columns&&i+c<group.Cards.Count;c++){
      var card=group.Cards[i+c];float left=c*(cardWidth+10),right=left+cardWidth-8;
      float nameWidth=cardWidth-88-(card.Container?card.ContentWidth+6:0),buttonY=top+(height-32)/2;
      InterfaceMenu.Surface(new(left,top,cardWidth,height),new Color(1,1,1,.035f),5);
      InterfaceMenu.Label(new(left+8,top+4,nameWidth,19),I18n.Text(slotNames[card.Slot])+(card.Changed?" •":""),card.Changed?InterfaceMenu.Accent:null,12);
      InterfaceMenu.Paragraph(new(left+8,top+24,nameWidth,height-28),EquipmentName(card.Item),null,13);
      if(InterfaceMenu.Button(new(right-64-(card.Container?card.ContentWidth+6:0),buttonY,64,32),"更换")){
       activeSlot=card.Slot;picker=true;search=cacheKey="";itemScroll=compactScroll=Vector2.zero;
      }
      if(card.Container){
       bool old=GUI.enabled;GUI.enabled=old&&CanEditContents&&card.Item.Length>0;
       if(InterfaceMenu.Button(new(right-card.ContentWidth,buttonY,card.ContentWidth,32),card.Contents+(contents.ContainsKey(card.Slot)?" •":""))){
        activeSlot=card.Slot;contentsEditor=true;addingContent=false;itemScroll=compactScroll=Vector2.zero;
       }
       GUI.enabled=old;
      }
     }
     top+=height+6;
    }
    top+=8;
   }
  }finally{GUI.EndScrollView();}
  y=rect.yMax-layout.Footer;
  string saved=data.GetProperty("scavMode").GetString()??"off";
  string savedText=I18n.Text(saved=="always"?"以后每次套用":saved=="once"?"仅下一次出击":"未启用");
  InterfaceMenu.Label(new(x,y,w,22),string.Format(I18n.Text("自动套用：{0}"),savedText),null,12);
  if(InterfaceMenu.Button(new(x,y+26,half,32),"仅下一次 Scav 出击",mode=="once"))mode="once";
  if(InterfaceMenu.Button(new(x+half+8,y+26,half,32),"以后每次 Scav 出击",mode=="always"))mode="always";
  if(InterfaceMenu.Button(new(x,y+66,half,40),"保存并应用",true)){
   if(!CanEditContents)status="请重启服务端以启用新版 Scav 装备编辑。";
   else Begin(new(){{"action","scav-save"},{"source",source},{"mode",mode},{"equipment",new Dictionary<string,string>(changes)}});
  }
  GUI.enabled=enabled&&saved!="off";
  if(InterfaceMenu.Button(new(x+half+8,y+66,half,40),"停止自动套用"))Begin(new(){{"action","scav-clear"}});
  GUI.enabled=enabled;
 }
}
