using System.Globalization;
using System.Text;
using BepInEx.Configuration;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace LocalSpt5Esp;

internal static class AmmoBoxInspection {
 sealed class State(ItemSpecificationPanel panel,IntPtr item,string original){
  internal readonly ItemSpecificationPanel Panel=panel;
  internal readonly IntPtr Item=item;
  internal string Original=original,Applied=original;
  internal float Next;
 }
 static ConfigEntry<bool> enabled=null!;
 static readonly Dictionary<IntPtr,State> panels=new();
 internal static void Initialize(Plugin plugin){
  enabled=FeatureConfig.Bind("06. 物品与容器详情","Show ammo box contents in inspect","弹药包详情显示内含子弹",true,
   "在游戏原生弹药包物品详情的说明区域显示实际内含子弹的名称、数量、口径、伤害、穿透力、护甲伤害和初速。可随时关闭。");
  plugin.Patches.Patch(AccessTools.Method(typeof(ItemSpecificationPanel),"UpdateInfoWindowParameters"),postfix:new HarmonyMethod(typeof(AmmoBoxInspection),nameof(Refreshed)));
  plugin.Patches.Patch(AccessTools.Method(typeof(ItemSpecificationPanel),"Update"),postfix:new HarmonyMethod(typeof(AmmoBoxInspection),nameof(Tick)));
  plugin.Patches.Patch(AccessTools.Method(typeof(ItemSpecificationPanel),"Close"),prefix:new HarmonyMethod(typeof(AmmoBoxInspection),nameof(Closed)));
 }
 static void Refreshed(ItemSpecificationPanel __instance)=>Render(__instance,true);
 static void Tick(ItemSpecificationPanel __instance)=>Render(__instance,false);
 static void Restore(State state){
  if(state.Panel==null)return;
  var labels=state.Panel._itemLabels;
  if(labels?._description!=null&&labels._description.text==state.Applied)labels.SetDescriptionText(state.Original);
 }
 static void Closed(ItemSpecificationPanel __instance){if(panels.Remove(__instance.Pointer,out var state))Restore(state);}
 static void Render(ItemSpecificationPanel panel,bool force){try{
  var box=panel._item?.TryCast<AmmoBox>();var labels=panel._itemLabels;
  if(!enabled.Value||box==null||!panel.Examined||labels?._description==null){Closed(panel);return;}
  if(panels.TryGetValue(panel.Pointer,out var state)&&state.Item!=box.Pointer){Restore(state);panels.Remove(panel.Pointer);state=null;}
  if(state==null){state=new(panel,box.Pointer,labels._description.text);panels[panel.Pointer]=state;}
  if(!force&&Time.unscaledTime<state.Next)return;state.Next=Time.unscaledTime+.25f;
  string current=labels._description.text;
  if(current!=state.Applied)state.Original=current;
  string text=state.Original+"\n\n<b>"+I18n.Text("内含子弹")+"</b>\n"+Contents(box);
  if(current!=text)labels.SetDescriptionText(text);
  state.Applied=text;
 }catch(Exception error){Closed(panel);Plugin.Self.Error(error);}}
 static string Number(double value)=>value.ToString("0.##",CultureInfo.InvariantCulture);
 internal static string Contents(AmmoBox box){
  var rounds=new Dictionary<string,(Item Item,long Count)>(StringComparer.Ordinal);var seen=new HashSet<IntPtr>();
  if(box.Cartridges?.Items is {} items)foreach(var item in items){
   if(item==null||item.StackObjectsCount<=0||!seen.Add(item.Pointer))continue;
   string id=item.StringTemplateId;rounds.TryGetValue(id,out var prior);rounds[id]=(item,checked(prior.Count+item.StackObjectsCount));
  }
  if(rounds.Count==0)return I18n.Text("弹药包为空");
  var text=new StringBuilder();
  foreach(var entry in rounds.OrderBy(pair=>pair.Key,StringComparer.Ordinal)){
   if(text.Length>0)text.Append("\n\n");
   var (item,count)=entry.Value;text.Append(LootDisplay.ItemName(item,false)).Append(" ×").Append(count);
   if(item.Template?.TryCast<AmmoTemplate>() is not {} ammo)continue;
   string caliber=LocalizationExtensions.Localized(ammo.Caliber,EStringCase.None);
   if(string.IsNullOrWhiteSpace(caliber)||caliber==ammo.Caliber)caliber=ItemCatalog.FormatCaliber(ammo.Caliber);
   int projectiles=Math.Max(1,Math.Max(ammo.buckshotBullets,ammo.ProjectileCount));
   text.Append('\n').Append(I18n.Text("口径")).Append(" · ").Append(caliber);
   text.Append('\n').Append(I18n.Text("伤害")).Append(' ').Append(Number(ammo.Damage));
   if(projectiles>1)text.Append(" × ").Append(projectiles);
   text.Append("   ·   ").Append(I18n.Text("穿透力")).Append(' ').Append(Number(ammo.PenetrationPower));
   text.Append('\n').Append(I18n.Text("护甲伤害")).Append(' ').Append(Number(ammo.ArmorDamage)).Append('%');
   text.Append("   ·   ").Append(I18n.Text("初速")).Append(' ').Append(Number(ammo.InitialSpeed)).Append(" m/s");
  }
  return text.ToString();
 }
 internal static void Shutdown(){foreach(var state in panels.Values)Restore(state);panels.Clear();}
}
