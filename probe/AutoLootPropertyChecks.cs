using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LocalSpt5Esp;
using Mono.Cecil;

internal static class AutoLootPropertyChecks {
 internal static void Run(string sourceRoot){
  int count=0;
  void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;Console.WriteLine("PASS "+text);}
  HashSet<string> Fields(string category)=>AutoLootPolicy.PropertiesFor(category).Select(p=>p.Key).ToHashSet(StringComparer.Ordinal);
  bool Has(string category,params string[] fields)=>fields.All(Fields(category).Contains);
  bool Omits(string category,params string[] fields)=>!fields.Any(Fields(category).Contains);
  Check(Has("ammo","Damage","PenetrationPower","ArmorDamage","InitialSpeed","$caliber")&&Omits("ammo","$medical","$food","$durability","Ergonomics","$capacity"),"ammo offers ballistics and caliber without medical, food, durability or container fields");
  Check(Has("meds","$medical","MaxHpResource")&&Omits("meds","Damage","$caliber","$food","armorClass","$capacity","Ergonomics"),"medicine offers medical resources without unrelated category conditions");
  Check(Has("keys","$keyUses","MaximumNumberOfUsage")&&Omits("keys","$durability","$caliber","$food","Damage"),"keys offer use counts without bullet or repair conditions");
  Check(Has("food","$food","MaxResource")&&Has("drinks","$food","MaxResource")&&Fields("food").SetEquals(Fields("drinks")),"food and drinks share their resource fields");
  Check(Has("weapons","$durability","$maxDurability","$durabilityPercent","$caliber","Ergonomics","bFirerate","RecoilForceUp","RecoilForceBack")&&Omits("weapons","Damage","PenetrationPower","$food","$medical","$capacity"),"weapons offer condition, caliber and handling without ammo damage or resource conditions");
  Check(Has("mods","Ergonomics","$caliber")&&Omits("mods","$food","$medical","$capacity","bFirerate","Damage"),"attachments offer handling and compatible caliber without weapon firing or consumable fields");
  Check(Has("armor","armorClass","$durability","$maxDurability","$durabilityPercent","$capacity")&&Omits("armor","$food","$caliber","$medical","Ergonomics"),"armor offers protection, condition and armored-rig capacity");
  Check(Has("bags","$capacity")&&Omits("bags","Damage","$caliber","$durability","$food"),"bags and containers offer storage capacity without unrelated conditions");
  var common=new[]{"Weight","$value","$stack","$carriedCount","StackMaxSize","Width","Height"};
  Check(Fields("all").SetEquals(common)&&AutoLootPolicy.Categories.All(c=>common.All(Fields(c.Key).Contains)),"all-item rules list only shared fields and every category retains them");
  Check(AutoLootPolicy.Categories.All(c=>Fields(c.Key).Contains(AutoLootRuleDrafts.NewCondition(c.Key).Property)),"new AND conditions use an appropriate default for every category");
  var numeric=AutoLootPolicy.ComparisonsFor("Damage");var caliber=AutoLootPolicy.ComparisonsFor("$caliber");var faction=AutoLootPolicy.ComparisonsFor("$dogtagSide");
  Check(numeric.SequenceEqual(new[]{">",">=","<","<=","=","!="})&&caliber.SequenceEqual(new[]{"=","!=","contains","!contains"})&&faction.SequenceEqual(new[]{"=","!="}),"comparison lists expose all and only the valid choices for numeric, caliber and faction conditions");
  foreach(string property in new[]{"Damage","$caliber","$dogtagSide"})foreach(string comparison in AutoLootPolicy.ComparisonsFor(property))AutoLootPolicy.Validate(new[]{new AutoLootRule{Category=property=="$dogtagSide"?"dogtags":"ammo",Conditions=new(){new(){Property=property,Comparison=comparison,Value=property=="$dogtagSide"?"USEC":property=="$caliber"?"5.56x45":"80"}}}});
  Check(numeric.Concat(caliber).Concat(faction).All(op=>AutoLootPolicy.ComparisonName(op)!=op),"every directly selectable comparison has a readable label and passes saved-rule validation");
  var original=new AutoLootRule{Blacklist=true,Conditions=new(){new(){Property="Damage",Comparison=">",Value="80"},new(){Property="PenetrationPower",Comparison=">=",Value="42"},new(){Property="$caliber",Comparison="=",Value="5.56x45"}}};
  string saved=JsonSerializer.Serialize(new[]{original});var rule=AutoLootPolicy.Read(saved)[0];var drafts=new AutoLootRuleDrafts();
  Check(drafts.SelectCategory(rule,"meds")&&rule.Conditions.Count==1&&rule.Conditions[0].Property=="$medical"&&rule.Blacklist,"changing ammo to medicine selects a medical condition while keeping blacklist mode");
  Check(JsonSerializer.Serialize(new[]{original})==saved,"editing a draft never mutates the saved policy");
  rule.Conditions[0].Value="150";drafts.SelectCategory(rule,"ammo");
  Check(JsonSerializer.Serialize(new[]{rule})==saved,"switching back restores every ammo operator, threshold and caliber");
  rule.Conditions[0].Value="99";drafts.SelectCategory(rule,"meds");
  Check(rule.Conditions[0].Property=="$medical"&&rule.Conditions[0].Value=="150","category drafts retain their independent thresholds");
  drafts.SelectCategory(rule,"ammo");Check(rule.Conditions[0].Value=="99","restored drafts do not alias later edits in another category");
  var commonRule=new AutoLootRule{Conditions=new(){new(){Property="$value",Value="100000"},new(){Property="Damage",Value="50"}}};
  drafts.SelectCategory(commonRule,"bags");
  Check(commonRule.Conditions.Count==1&&commonRule.Conditions[0].Property=="$value"&&commonRule.Conditions[0].Value=="100000","first visit to another category retains compatible shared conditions");
  var advanced=new AutoLootRule{Conditions=new(){new(){Property="ModSpecificNumber",Value="12345"}}};drafts.SelectCategory(advanced,"meds");
  Check(advanced.Conditions.Single().Property=="ModSpecificNumber"&&AutoLootPolicy.Applies("ModSpecificNumber","meds"),"explicit custom numeric properties remain available for mod templates");
  var many=new AutoLootRule{Conditions=Enumerable.Range(0,1000).Select(i=>new AutoLootCondition{Property="Damage",Value=i.ToString()}).ToList()};
  drafts.SelectCategory(many,"keys");drafts.SelectCategory(many,"ammo");
  Check(many.Conditions.Count==1000&&many.Conditions[^1].Value=="999","category drafts preserve complete condition collections without truncation");
  var legacy=AutoLootPolicy.Read("""[{"Category":"meds","Conditions":[{"Property":"Damage","Value":"88"}]}]""");
  Check(legacy[0].Conditions.Single().Property=="Damage"&&!AutoLootPolicy.Applies("Damage","meds"),"legacy mismatched conditions remain visible for deliberate editing without rewriting saved rules");
  drafts.Clear();drafts.SelectCategory(rule,"meds");
  Check(rule.Conditions.Single().Property=="$medical"&&rule.Conditions[0].Value=="0","discarding draft memory cannot resurrect abandoned category edits");
  using(var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"))){
   var editor=core.MainModule.Types.Single(t=>t.Name=="ContainerAutoLoot");
   var calls=editor.Methods.Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions).Select(i=>i.Operand).OfType<MethodReference>().ToArray();
   Check(calls.Any(m=>m.Name=="PropertiesFor")&&calls.Any(m=>m.Name=="SelectCategory")&&calls.Any(m=>m.Name=="NewCondition"),"compiled rule UI uses category choices, category drafts and category defaults");
   var draw=editor.Methods.Single(m=>m.Name=="DrawRules");var comparisonCalls=draw.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray();
   Check(comparisonCalls.Any(m=>m.Name=="ComparisonsFor")&&comparisonCalls.Any(m=>m.Name=="ComparisonName")&&!comparisonCalls.Any(m=>m.DeclaringType.FullName=="System.Array"&&m.Name=="IndexOf"),"compiled comparison buttons open labeled choices without cycling the current operator");
  }
  Console.WriteLine($"PASS {count} pickup property editor checks");
 }
}
