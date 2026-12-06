using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LocalSpt.WorldEditing;

namespace LocalSpt5Esp;

// Keep raw input per compartment, including incomplete edits when switching tabs.
internal sealed class ContainerLootDraft {
 internal string Rolls="6";
 internal bool FoundInRaid=true;
 internal readonly List<ContainerLootChoice> Items=new();
 internal readonly Dictionary<string,string> Weights=new(StringComparer.Ordinal);
 internal sealed class AmountDraft {internal bool Fixed;internal string Minimum="1",Maximum="1";}
 internal readonly Dictionary<string,AmountDraft> Amounts=new(StringComparer.Ordinal);
 internal readonly Dictionary<string,string> Types=ContainerLootRecipe.DefaultTypes.ToDictionary(t=>t,_=>"1",StringComparer.Ordinal);
 internal bool RandomTypes,Supplement,ProtectReturned=true;
 internal string RarePercent="20",EmptyPercent="0",Minimum="1",Maximum="1";

 internal static bool TryWeight(string text,out double weight)=>
  double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out weight)&&double.IsFinite(weight)&&weight>0;

 internal string Error(out int rolls){
  if(!int.TryParse(Rolls,NumberStyles.Integer,CultureInfo.InvariantCulture,out rolls)||rolls<0)return "抽取次数须为非负整数。";
  if(Items.Any(c=>!TryWeight(WeightText(c),out _)))return "请检查概率设置：权重须为有效正数。";
  try{Recipe().Validate();return "";}catch(ArgumentException error){return error.Message;}
 }

 string WeightText(ContainerLootChoice choice)=>Weights.GetValueOrDefault(choice.Template,choice.Weight.ToString(CultureInfo.InvariantCulture));

 internal ContainerLootOptions Options(string mode){
  if(mode=="custom"){string error=Error(out _);if(error.Length>0)throw new ArgumentException(error);}
  if(!int.TryParse(Rolls,NumberStyles.Integer,CultureInfo.InvariantCulture,out int rolls)||rolls<0)throw new ArgumentException("抽取次数须为非负整数。");
  var options=new ContainerLootOptions{Mode=mode=="custom"&&Items.Count==0&&!RandomTypes&&(rolls==0||Number(EmptyPercent)>=100)?"empty":mode,Rolls=rolls,FoundInRaid=FoundInRaid,RandomTypes=RandomTypes,
   Items=Items.Select(c=>new ContainerLootChoice{Template=c.Template,Weight=mode=="custom"&&TryWeight(WeightText(c),out double weight)?weight:c.Weight}).ToList()};
  options.Validate();return options;
 }

 internal void CopyFrom(ContainerLootDraft source){
  if(ReferenceEquals(this,source))return;
  Rolls=source.Rolls;FoundInRaid=source.FoundInRaid;
  Items.Clear();Items.AddRange(source.Items.Select(c=>new ContainerLootChoice{Template=c.Template,Weight=c.Weight}));
  Weights.Clear();foreach(var pair in source.Weights)Weights.Add(pair.Key,pair.Value);
  Amounts.Clear();foreach(var pair in source.Amounts)Amounts.Add(pair.Key,new(){Fixed=pair.Value.Fixed,Minimum=pair.Value.Minimum,Maximum=pair.Value.Maximum});
  Types.Clear();foreach(var pair in source.Types)Types.Add(pair.Key,pair.Value);
  RandomTypes=source.RandomTypes;Supplement=source.Supplement;ProtectReturned=source.ProtectReturned;
  RarePercent=source.RarePercent;EmptyPercent=source.EmptyPercent;Minimum=source.Minimum;Maximum=source.Maximum;
 }
 internal AmountDraft Amount(string template){if(!Amounts.TryGetValue(template,out var value))Amounts[template]=value=new();return value;}
 static int Integer(string text,bool zero=false){if(!int.TryParse(text,NumberStyles.Integer,CultureInfo.InvariantCulture,out int value)||value<(zero?0:1))throw new ArgumentException("请填写有效的抽取次数和数量范围。");return value;}
 static double Number(string text){if(!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out double value)||!double.IsFinite(value))throw new ArgumentException("请填写有效的概率或权重。");return value;}
 internal ContainerLootRecipe Recipe(){
  var recipe=new ContainerLootRecipe{Rolls=Integer(Rolls,true),FoundInRaid=FoundInRaid,RandomTypes=RandomTypes,Supplement=Supplement,ProtectReturned=ProtectReturned,
   RarePercent=Number(RarePercent),EmptyPercent=Number(EmptyPercent),Minimum=Integer(Minimum),Maximum=Integer(Maximum),Types=Types.ToDictionary(p=>p.Key,p=>Number(p.Value),StringComparer.Ordinal),
   Entries=Items.Select(c=>{var a=Amount(c.Template);return new ContainerLootEntry{Template=c.Template,Weight=Number(WeightText(c)),Fixed=a.Fixed,Minimum=Integer(a.Minimum),Maximum=Integer(a.Maximum)};}).ToList()};
  recipe.Validate();return recipe;
 }
 internal void Restore(ContainerLootRecipe recipe){
  recipe.Validate();Rolls=recipe.Rolls.ToString(CultureInfo.InvariantCulture);FoundInRaid=recipe.FoundInRaid;RandomTypes=recipe.RandomTypes;Supplement=recipe.Supplement;ProtectReturned=recipe.ProtectReturned;
  RarePercent=recipe.RarePercent.ToString(CultureInfo.InvariantCulture);EmptyPercent=recipe.EmptyPercent.ToString(CultureInfo.InvariantCulture);Minimum=recipe.Minimum.ToString(CultureInfo.InvariantCulture);Maximum=recipe.Maximum.ToString(CultureInfo.InvariantCulture);
  Items.Clear();Weights.Clear();Amounts.Clear();Types.Clear();
  foreach(var e in recipe.Entries){Items.Add(new(){Template=e.Template,Weight=e.Weight});Weights[e.Template]=e.Weight.ToString(CultureInfo.InvariantCulture);Amounts[e.Template]=new(){Fixed=e.Fixed,Minimum=e.Minimum.ToString(CultureInfo.InvariantCulture),Maximum=e.Maximum.ToString(CultureInfo.InvariantCulture)};}
  foreach(string t in ContainerLootRecipe.DefaultTypes)Types[t]=recipe.Types.GetValueOrDefault(t).ToString(CultureInfo.InvariantCulture);
 }
 internal ContainerLootDraft Clone(){var copy=new ContainerLootDraft();copy.CopyFrom(this);return copy;}
}
