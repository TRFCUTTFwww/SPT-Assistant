using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace LocalSpt5Esp;

internal static class MagazineDisplay {
 static ConfigEntry<ExfilPanelMode> Mode=null!;
 static ConfigEntry<KeyCode> HoldKey=null!;
 static ConfigEntry<int> Width=null!;
 static readonly List<(string Text,Color Color)> lines=new();
 static readonly List<float> lineHeights=new();
 static GUIStyle? style;
 static readonly GUIContent scratchContent=new();
 static Vector2 scroll;
 static float nextRead,nextError;
 static IntPtr playerPointer;
 static bool heightsValid,lastEnglish,lastOverflow;
 static int lastStyleFont;
 static float lastMeasuredWidth,cachedContentHeight;

 internal static void Initialize(Plugin plugin){
  Mode=CnConfig.Bind(plugin.Config,"21. Magazine","Magazine panel mode",ExfilPanelMode.Hold);
  HoldKey=CnConfig.Bind(plugin.Config,"21. Magazine","Magazine hold key",KeyCode.Plus);
  Width=CnConfig.Bind(plugin.Config,"21. Magazine","Magazine panel width",310,new ConfigDescription("",new AcceptableValueRange<int>(240,450)));
 }
 internal static void Reset(){lines.Clear();lineHeights.Clear();heightsValid=false;nextRead=0;playerPointer=IntPtr.Zero;scroll=Vector2.zero;}
 static bool Visible(){
  if(Mode.Value==ExfilPanelMode.Off)return false;
  if(Mode.Value==ExfilPanelMode.Always)return true;
  if(Input.GetKey(HoldKey.Value))return true;
  return HoldKey.Value==KeyCode.Plus&&(Input.GetKey(KeyCode.KeypadPlus)||
   Input.GetKey(KeyCode.Equals)&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)));
 }
 internal static Ammo? ChamberAmmo(Weapon weapon){
  var cylinder=weapon.GetCurrentMagazine()?.TryCast<CylinderMagazine>();
  if(cylinder!=null){var round=cylinder.GetActiveCamoraSlot(false)?.ContainedItem?.TryCast<Ammo>();return round?.IsUsed==false?round:null;}
  var chambers=weapon.Chambers;
  if(chambers!=null)foreach(var chamber in chambers){var ammo=chamber?.ContainedItem?.TryCast<Ammo>();if(ammo?.IsUsed==false)return ammo;}
  return null;
 }
 internal static Ammo? CurrentAmmo(Player player){
  var weapon=player.HandsController?.TryCast<Player.FirearmController>()?.Item;
  return weapon==null?null:ChamberAmmo(weapon)??weapon.GetCurrentMagazine()?.FirstRealAmmo()?.TryCast<Ammo>();
 }
 static void Read(Player player){
  if(playerPointer!=player.Pointer){Reset();playerPointer=player.Pointer;}
  if(Time.unscaledTime<nextRead)return;
  nextRead=Time.unscaledTime+0.25f;lines.Clear();heightsValid=false;
  try{
   var weapon=player.HandsController?.TryCast<Player.FirearmController>()?.Item;
   if(weapon==null){lines.Add(("当前未持枪",Color.gray));return;}
   lines.Add((LootDisplay.ItemName(weapon),Color.cyan));
   var magazine=weapon.GetCurrentMagazine();
   var chamber=ChamberAmmo(weapon);
   string specification=chamber==null?"空膛":LootDisplay.ItemName(chamber,false);
   lines.Add(($"弹夹 {magazine?.Count??0}/{magazine?.MaxCount??0} · 膛内 {specification}",Color.white));
   var next=CurrentAmmo(player);
   bool modified=next!=null&&AddAmmo("下一发："+LootDisplay.ItemName(next),next,Color.yellow);
   if(magazine==null){lines.Add(("未装弹夹",Color.gray));Legend(modified);return;}
   var grouped=new Dictionary<string,(Ammo Ammo,int Count)>();
   var cartridges=magazine.Cartridges;
   if(cartridges!=null)foreach(var item in cartridges.Items){
    var ammo=item?.TryCast<Ammo>();if(ammo==null)continue;
    var key=ammo.StringTemplateId;
    grouped.TryGetValue(key,out var old);
    grouped[key]=(ammo,old.Count+Math.Max(1,ammo.StackObjectsCount));
   }
   if(grouped.Count==0)lines.Add(("弹夹为空",Color.gray));
   foreach(var entry in grouped.Values.OrderByDescending(x=>x.Count).Take(6))
    modified=AddAmmo($"{LootDisplay.ItemName(entry.Ammo)} ×{entry.Count}",entry.Ammo,Color.white)||modified;
   if(grouped.Count>6)lines.Add(($"另有 {grouped.Count-6} 种弹药",Color.gray));
   Legend(modified);
  }catch(Exception error){lines.Clear();lines.Add(("弹夹数据读取中",Color.gray));Warn(error);}
 }
 static bool AddAmmo(string title,Ammo ammo,Color color){
  var common=BallisticReadout.FromAmmo(ammo);lines.Add((title+" · "+common.CompactStats,common.Modified?Color.red:color));
  bool modified=common.Modified;
  foreach(var audience in new[]{AmmoAudience.Ai,AmmoAudience.Player}){
   var specific=BallisticReadout.FromAmmo(ammo,audience);if(specific==common)continue;
   lines.Add(((audience==AmmoAudience.Ai?"对 AI：":"对玩家：")+specific.CompactStats,specific.Modified?Color.red:Color.yellow));modified|=specific.Modified;
  }
  return modified;
 }
 static void Legend(bool modified){if(modified)lines.Add(("! 子弹数据已修改；AI／玩家指受击目标。",Color.red));}
 internal static void Draw(Player player,GUIStyle source){
  if(!Visible()&&!InterfaceMenu.Editing)return;
  Read(player);
  if(lines.Count==0)return;
  if(style==null)style=new GUIStyle(source){alignment=TextAnchor.MiddleLeft,wordWrap=true,richText=false,clipping=TextClipping.Clip};
  style.fontSize=Math.Min(source.fontSize,14);
  float line=Math.Max(21,style.fontSize+7),width=Math.Min(Width.Value,Screen.width-24);
  float maxPanelH=Math.Max(24,Screen.height-24);
  bool english=I18n.English;
  if(!heightsValid||lastEnglish!=english||lastStyleFont!=style.fontSize||Math.Abs(lastMeasuredWidth-width)>0.5f){
   float contentHeight=0,textWidth=width-16;
   void Measure(){
    lineHeights.Clear();contentHeight=0;
    for(int i=0;i<lines.Count;i++){
     scratchContent.text=I18n.Text(lines[i].Text);
     float rowHeight=Math.Max(line,style!.CalcHeight(scratchContent,textWidth));
     lineHeights.Add(rowHeight);contentHeight+=rowHeight;
    }
   }
   Measure();
   bool over=contentHeight+10>maxPanelH;
   if(over){textWidth-=18;Measure();}
   cachedContentHeight=contentHeight;
   lastOverflow=over;
   lastEnglish=english;lastStyleFont=style.fontSize;lastMeasuredWidth=width;
   heightsValid=true;
  }
  float finalContentHeight=cachedContentHeight;
  bool overflow=lastOverflow;
  float finalTextWidth=overflow?width-34:width-16;
  float height=Math.Min(finalContentHeight+10,maxPanelH);
  float x=12,y=Math.Min(145,Math.Max(8,Screen.height-height-12));
  using var windowOpacity=InterfaceMenu.BeginWindow("magazine");var panel=InterfaceMenu.Place("magazine",new Rect(x,y,width,height));x=panel.x;y=panel.y;
  var old=GUI.color;
  try{
   InterfaceMenu.Panel(panel);
   scroll=GUI.BeginScrollView(new Rect(x+8,y+5,width-16,height-10),overflow?scroll:Vector2.zero,new Rect(0,0,finalTextWidth,finalContentHeight),false,overflow,GUIStyle.none,GUI.skin.verticalScrollbar);
   try{float rowY=0;for(int i=0;i<lines.Count;i++){GUI.color=InterfaceMenu.Tint(lines[i].Color);GUI.Label(new Rect(0,rowY,finalTextWidth,lineHeights[i]),I18n.Text(lines[i].Text),style);rowY+=lineHeights[i];}}finally{GUI.EndScrollView();}
  }finally{GUI.color=old;}
 }
 static void Warn(Exception error){if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+20;Plugin.Self.Error(error);}
}
