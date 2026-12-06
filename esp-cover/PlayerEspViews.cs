using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using System.Reflection;
namespace LocalSpt5Esp;
internal static class PlayerEspViews {
 internal sealed class ViewModes(ConfigEntry<bool> direct,ConfigEntry<bool> aiming) {
  internal bool Direct {get=>direct.Value;set=>direct.Value=value;}
  internal bool Aiming {get=>aiming.Value;set=>aiming.Value=value;}
  internal bool Allows(Player? player)=>player?.ProceduralWeaponAnimation?.IsAiming==true?Aiming:Direct;
 }
 static ConfigEntry<bool> boxes=null!;
 internal static ConfigEntry<bool> BoxEnabled=>boxes;
 internal static ViewModes BoxModes=null!,SkeletonModes=null!,TintModes=null!;
 internal static void Initialize(){
  bool direct=FeatureConfig.Bind("1. ESP","Player ESP direct view","旧人物 ESP 直视",true).Value;
  bool aiming=FeatureConfig.Bind("1. ESP","Player ESP aiming view","旧人物 ESP 开镜",true).Value;
  bool tintScope=FeatureConfig.Bind("7. Character colors","Only inside optical scope","旧人物上色瞄具限制",false).Value;
  boxes=FeatureConfig.Bind("1. ESP","Player ESP boxes","人物 ESP（方框 / 骨骼 / 上色 / 直视 / 开镜）",true,"方框、骨骼、上色各自拥有独立开关及直视 / 开镜按钮。每行可同时选择两种视角；开镜包含机瞄、红点和光学瞄具。");
  ViewModes Bind(string id,string label,bool normal,bool ads)=>new(
   FeatureConfig.Bind("1. ESP","Player ESP "+id+" direct view",label+" · 直视",normal,"仅控制"+label+"在未开镜时的显示，不影响其他行。"),
   FeatureConfig.Bind("1. ESP","Player ESP "+id+" aiming view",label+" · 开镜",ads,"仅控制"+label+"在开镜时的显示，不影响其他行。"));
  BoxModes=Bind("boxes","方框",direct,aiming);
  SkeletonModes=Bind("skeleton","骨骼",direct,aiming);
  TintModes=Bind("tint","上色",direct&&!tintScope,aiming);
  // New pairs keep existing values on reload; old shared gates are migration inputs only.
  var config=Plugin.Self.Config;
  var orphans=typeof(ConfigFile).GetProperty("OrphanedEntries",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(config) as Dictionary<ConfigDefinition,string>;
  foreach(var key in new[]{new ConfigDefinition("1. ESP","Player ESP direct view"),new ConfigDefinition("1. ESP","Player ESP aiming view"),new ConfigDefinition("1. ESP","Optical scope boxes"),new ConfigDefinition("7. Character colors","Only inside optical scope")}){config.Remove(key);orphans?.Remove(key);}
  config.Save();
 }
 internal static bool Boxes {get=>boxes.Value;set=>boxes.Value=value;}
 internal static bool BoxesCurrent(Player? player)=>Boxes&&BoxModes.Allows(player);
 internal static bool TintCurrent=>TintModes.Allows(Singleton<GameWorld>.Instance?.MainPlayer);
}
