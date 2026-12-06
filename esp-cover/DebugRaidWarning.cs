using UnityEngine;
namespace LocalSpt5Esp;

internal static class DebugRaidWarning {
 internal static void Draw(){
  if(!MiscPanel.Options.DebugRaid||Event.current.type!=EventType.Repaint)return;
  float width=Math.Min(382,Math.Max(1,Screen.width-24));
  const string message="结算时还原入局物品，不带出战局内物品。\n本局不计入历史战局。";
  float textHeight=InterfaceMenu.ParagraphHeight(message,width-28,12);
  var rect=new Rect(Math.Max(0,(Screen.width-width)/2),12,width,45+textHeight);
  int oldDepth=GUI.depth;var oldColor=GUI.color;
  try{
   GUI.depth=-10000;GUI.color=Color.white;
   InterfaceMenu.Surface(rect,new Color(.77f,.12f,.16f,.98f),9);
   InterfaceMenu.Surface(new Rect(rect.x+1,rect.y+1,rect.width-2,rect.height-2),new Color(.17f,.025f,.04f,.98f),8);
   InterfaceMenu.Label(new Rect(rect.x+14,rect.y+7,rect.width-28,25),"调试模式已启用",new Color(1,.38f,.40f),16);
   InterfaceMenu.Paragraph(new Rect(rect.x+14,rect.y+35,rect.width-28,textHeight),message,new Color(1,.84f,.84f),12);
  }finally{GUI.depth=oldDepth;GUI.color=oldColor;}
 }
}
