using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class WeaponDetailsHud {
 internal const string Slot="weapon-details";
 internal static ConfigEntry<bool> Enabled=null!;
 static IntPtr target;static float nextRead;static bool english;static int page;static GUIStyle? label,heading;
 static Vector2 automaticSize;
 static List<WeaponDetailRow> rows=new();
 sealed record Layout(float[] Heights,float Content,float Header,float Footer,float Available,int Pages);
 internal static void Initialize()=>Enabled=FeatureConfig.Bind("06. 物品与容器详情","Show weapon details","显示枪械详情",true);
 internal static void Reset(){target=IntPtr.Zero;nextRead=0;page=0;rows.Clear();label=heading=null;}
 internal static void Shutdown(){Reset();automaticSize=Vector2.zero;CircleFlags.Shutdown();}
 internal static Rect DefaultBounds(){
  float height=UiScale.LogicalHeight,y=Math.Max(110,height*.25f);
  float width=automaticSize.x>0?automaticSize.x:580,preferredHeight=automaticSize.y>0?automaticSize.y:height-y-20;
  return new(12,y,Math.Min(width,Math.Max(60,UiScale.LogicalWidth-24)),Math.Min(preferredHeight,Math.Max(24,height-24)));
 }
 internal static void Queue(Weapon gun,GUIStyle source,float opacity){
  if(Enabled.Value&&opacity>0&&Event.current.type==EventType.Repaint)InterfaceMenu.QueueWindow(Slot,()=>Draw(gun,source,opacity));
 }
 static float TextHeight(GUIStyle style,string value,float width)=>Math.Max(style.lineHeight+style.padding.vertical,style.CalcHeight(new GUIContent(value),Math.Max(1,width)))+4;
 static Layout Measure(GUIStyle style,GUIStyle heading,IReadOnlyList<WeaponDetailRow> values,float width,float height,float iconSize,string title,string footer){
  float textWidth=Math.Max(1,width-16),content=0;var heights=new float[values.Count];
  for(int i=0;i<values.Count;i++){
   float icons=(values[i].Flags?.Length??0)*(iconSize+4);
   heights[i]=Math.Max(iconSize,style.CalcHeight(new GUIContent(values[i].Text),Math.Max(1,textWidth-icons)))+3;
   content+=heights[i];
  }
  float header=TextHeight(heading,title+"  1/1",textWidth),footerHeight=TextHeight(heading,footer,textWidth),available;
  int pages=1;
  while(true){
   header=Math.Max(header,TextHeight(heading,title+$"  {pages}/{pages}",textWidth));
   float reservedFooter=content+header+12>height?footerHeight+4:0;
   available=Math.Max(1,height-header-reservedFooter-12);
   int next=WeaponReadoutRules.Pages(content,available);
   if(next==pages)return new(heights,content,header,next>1?footerHeight:0,available,next);
   pages=next;
  }
 }
 static void Draw(Weapon gun,GUIStyle source,float opacity){
  if(!Enabled.Value||opacity<=0)return;
  if(target!=gun.Pointer){Reset();target=gun.Pointer;}
  if(Time.unscaledTime>=nextRead||english!=I18n.English){
   nextRead=Time.unscaledTime+.25f;english=I18n.English;
   rows=WeaponReadoutRules.Rows(WeaponDetails.Read(gun),WeaponOriginCatalog.Find(gun.StringTemplateId),I18n.Text);
  }
  label??=new GUIStyle(source){alignment=TextAnchor.UpperLeft,wordWrap=true,richText=false,clipping=TextClipping.Clip};label.fontSize=source.fontSize;
  heading??=new GUIStyle(label){padding=new RectOffset(0,0,4,4),fixedHeight=0,fixedWidth=0};heading.fontSize=source.fontSize;
  string title=I18n.Text("枪械详情"),footer=ShortcutBindings.Label(Hotkeys.DetailPrevious)+"  /  "+ShortcutBindings.Label(Hotkeys.DetailNext);
  float iconSize=source.fontSize+6,widest=Math.Max(heading.CalcSize(new GUIContent(title+"  1/1")).x,heading.CalcSize(new GUIContent(footer)).x);
  foreach(var row in rows)widest=Math.Max(widest,label.CalcSize(new GUIContent(row.Text)).x+(row.Flags?.Length??0)*(iconSize+4));
  var initial=DefaultBounds();initial.width=Math.Min(widest+16,Math.Max(60,Screen.width-24));
  float maximumHeight=Math.Max(24,Screen.height-24);
  var natural=Measure(label,heading,rows,initial.width,maximumHeight,iconSize,title,footer);
  initial.height=Math.Min(maximumHeight,natural.Content+natural.Header+12);automaticSize=initial.size;
  using var windowOpacity=InterfaceMenu.BeginWindow(Slot);
  var panel=InterfaceMenu.Place(Slot,initial);
  var layout=Measure(label,heading,rows,panel.width,panel.height,iconSize,title,footer);
  if(Hotkeys.Pressed(Hotkeys.DetailNext))page++;
  if(Hotkeys.Pressed(Hotkeys.DetailPrevious))page--;
  page=Math.Clamp(page,0,layout.Pages-1);
  float view=Math.Min(layout.Available,layout.Content-page*layout.Available),textWidth=Math.Max(1,panel.width-16);
  var old=GUI.color;
  try{
   GUI.color=InterfaceMenu.WindowTint(new Color(0,0,0,.8f*opacity));GUI.DrawTexture(panel,Texture2D.whiteTexture);
   GUI.color=InterfaceMenu.WindowTint(new Color(.3f,.9f,1,opacity));GUI.DrawTexture(new Rect(panel.x,panel.y,2,panel.height),Texture2D.whiteTexture);
   GUI.BeginGroup(panel);
   try{
    GUI.color=new Color(.3f,.9f,1,opacity);
    GUI.Label(new Rect(8,4,textWidth,layout.Header),title+$"  {page+1}/{layout.Pages}",heading);
    GUI.BeginGroup(new Rect(8,layout.Header+6,textWidth,view));
    try{
     float top=-page*layout.Available;
     for(int i=0;i<rows.Count;i++){
      float rowHeight=layout.Heights[i];
      if(top+rowHeight>0&&top<view){
       var row=rows[i];float indent=0;
       if(row.Flags is {} flags)foreach(string code in flags){
        if(CircleFlags.Get(code) is {} flag){GUI.color=new Color(1,1,1,opacity);GUI.DrawTexture(new Rect(indent,top,iconSize,iconSize),flag);}
        indent+=iconSize+4;
       }
       GUI.color=new Color(1,1,1,opacity);GUI.Label(new Rect(indent,top,Math.Max(1,textWidth-indent),rowHeight),row.Text,label);
      }
      top+=rowHeight;
     }
    }finally{GUI.EndGroup();}
    if(layout.Pages>1){GUI.color=new Color(1,1,1,opacity);GUI.Label(new Rect(8,panel.height-layout.Footer-4,textWidth,layout.Footer),footer,heading);}
   }finally{GUI.EndGroup();}
  }finally{GUI.color=old;}
 }
}
