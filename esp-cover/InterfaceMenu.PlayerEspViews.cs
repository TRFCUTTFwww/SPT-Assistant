using BepInEx.Configuration;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class InterfaceMenu {
 static bool PlayerEspPrimary(ConfigEntryBase entry)=>entry.Definition.Section=="1. ESP"&&entry.Definition.Key=="Player ESP boxes";
 static bool PlayerEspSecondary(ConfigEntryBase entry)=>
  entry.Definition.Section=="1. ESP"&&(entry.Definition.Key is "People" or "Skeleton ESP" or "Optical scope boxes"||
   entry.Definition.Key.StartsWith("Player ESP ",StringComparison.Ordinal)&&(entry.Definition.Key.EndsWith(" direct view",StringComparison.Ordinal)||entry.Definition.Key.EndsWith(" aiming view",StringComparison.Ordinal)))||
  entry.Definition.Section=="7. Character colors"&&entry.Definition.Key is "Enabled" or "Only inside optical scope";
 static float PlayerEspHeight(float width)=>width>=690?92:296;
 static string EspText(string chinese,string english)=>I18n.English?english:chinese;
 static bool DrawPlayerEspViews(ConfigEntryBase entry,Rect rect){
  if(!PlayerEspPrimary(entry))return false;
  bool wide=rect.width>=690;
  float gap=10,cardWidth=wide?(rect.width-gap*2)/3:rect.width;
  Rect Card(int index)=>new(rect.x+(wide?index*(cardWidth+gap):0),rect.y+(wide?0:index*(92+gap)),cardWidth,92);
  PlayerEspCard(Card(0),EspText("方框","BOX"),"esp-box",PlayerEspViews.BoxEnabled,PlayerEspViews.BoxModes);
  PlayerEspCard(Card(1),EspText("骨骼","SKELETON"),"esp-skeleton",SkeletonEsp.Enabled,PlayerEspViews.SkeletonModes);
  PlayerEspCard(Card(2),EspText("上色","TINT"),"esp-tint",BodyTint.Enabled,PlayerEspViews.TintModes);
  return true;
 }
 static void PlayerEspCard(Rect rect,string title,string icon,ConfigEntry<bool> enabled,PlayerEspViews.ViewModes modes){
  Surface(rect,Color.Lerp(Background,Text,.035f),9);
  MenuIcons.Draw(new Rect(rect.x+12,rect.y+13,22,22),icon,enabled.Value?Accent:Text);
  Label(new Rect(rect.x+42,rect.y+11,rect.width-120,26),title,Text,14);
  if(Button(new Rect(rect.xMax-72,rect.y+11,60,26),EspText(enabled.Value?"开启":"关闭",enabled.Value?"ON":"OFF"),enabled.Value)){
   enabled.Value=!enabled.Value;if(enabled.Value)Plugin.Self.People.Value=true;
  }
  float modeWidth=(rect.width-32)/2;
  if(Button(new Rect(rect.x+12,rect.y+50,modeWidth,30),EspText("直视","NORMAL"),modes.Direct))modes.Direct=!modes.Direct;
  if(Button(new Rect(rect.x+20+modeWidth,rect.y+50,modeWidth,30),EspText("开镜","AIMING"),modes.Aiming))modes.Aiming=!modes.Aiming;
 }
}
