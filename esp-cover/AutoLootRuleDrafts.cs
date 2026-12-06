using System;
using System.Collections.Generic;
using System.Linq;
namespace LocalSpt5Esp;

// Editor-only state. Saved pickup rules are changed only by the Save action.
internal sealed class AutoLootRuleDrafts {
 readonly Dictionary<AutoLootRule,Dictionary<string,List<AutoLootCondition>>> categories=new();
 static AutoLootCondition Copy(AutoLootCondition condition)=>new(){Property=condition.Property,Comparison=condition.Comparison,Value=condition.Value};
 internal static AutoLootCondition NewCondition(string category)=>new(){Property=category switch{
  "dogtags"=>"$dogtagLevel","ammo"=>"Damage","keys"=>"$keyUses","meds"=>"$medical","food" or "drinks"=>"$food",
  "armor"=>"armorClass","weapons"=>"$durability","mods"=>"Ergonomics","bags"=>"$capacity",_=>"$value"
 }};
 internal bool SelectCategory(AutoLootRule rule,string category){
  if(!AutoLootPolicy.Categories.Any(c=>c.Key==category))throw new ArgumentException("请选择有效的物品类别。");
  if(rule.Category==category)return false;
  if(!categories.TryGetValue(rule,out var remembered))categories[rule]=remembered=new(StringComparer.Ordinal);
  remembered[rule.Category]=rule.Conditions.Select(Copy).ToList();
  var next=remembered.TryGetValue(category,out var previous)?previous.Select(Copy).ToList():
   rule.Conditions.Where(c=>AutoLootPolicy.Applies(c.Property,category)).Select(Copy).ToList();
  if(next.Count==0)next.Add(NewCondition(category));
  rule.Category=category;rule.Conditions=next;return true;
 }
 internal void Remove(AutoLootRule rule)=>categories.Remove(rule);
 internal void Clear()=>categories.Clear();
}
