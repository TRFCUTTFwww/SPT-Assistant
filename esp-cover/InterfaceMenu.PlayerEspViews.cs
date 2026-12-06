using BepInEx.Configuration;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class InterfaceMenu {
 static bool PlayerEspSecondary(ConfigEntryBase entry)=>
  entry.Definition.Section=="1. ESP"&&(entry.Definition.Key is "People" or "Skeleton ESP" or "Optical scope boxes"||
   entry.Definition.Key.StartsWith("Player ESP ",StringComparison.Ordinal)&&(entry.Definition.Key.EndsWith(" direct view",StringComparison.Ordinal)||entry.Definition.Key.EndsWith(" aiming view",StringComparison.Ordinal)))||
  entry.Definition.Section=="7. Character colors"&&entry.Definition.Key is "Enabled" or "Only inside optical scope";
 static bool DrawPlayerEspViews(ConfigEntryBase entry,Rect rect){
  if(entry.Definition.Section!="1. ESP"||entry.Definition.Key!="Player ESP boxes")return false;
  Surface(rect,Color.Lerp(Background,Text,.035f),9);
  float x=rect.x+9,y=rect.y+7,width=rect.width-18;
  PlayerEspRow(new Rect(x,y,width,22),"方框",PlayerEspViews.BoxEnabled,PlayerEspViews.BoxModes);
  PlayerEspRow(new Rect(x,y+27,width,22),"骨骼",SkeletonEsp.Enabled,PlayerEspViews.SkeletonModes);
  PlayerEspRow(new Rect(x,y+54,width,22),"上色",BodyTint.Enabled,PlayerEspViews.TintModes);
  return true;
 }
 static void PlayerEspRow(Rect rect,string label,ConfigEntry<bool> enabled,PlayerEspViews.ViewModes modes){
  float featureWidth=rect.width*.34f,modeWidth=(rect.width-featureWidth-12)/2;
  if(Button(new Rect(rect.x,rect.y,featureWidth,rect.height),(enabled.Value?"● ":"○ ")+label,enabled.Value)){enabled.Value=!enabled.Value;if(enabled.Value)Plugin.Self.People.Value=true;}
  if(Button(new Rect(rect.x+featureWidth+6,rect.y,modeWidth,rect.height),"直视",modes.Direct)){modes.Direct=!modes.Direct;if(modes.Direct)Plugin.Self.People.Value=true;}
  if(Button(new Rect(rect.x+featureWidth+modeWidth+12,rect.y,modeWidth,rect.height),"开镜",modes.Aiming)){modes.Aiming=!modes.Aiming;if(modes.Aiming)Plugin.Self.People.Value=true;}
 }
}
