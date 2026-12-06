using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
namespace LocalSpt5Esp;

internal sealed class AutoLootCondition {
 public string Property {get;set;}="Damage";
 public string Comparison {get;set;}=">=";
 public string Value {get;set;}="0";
}
internal sealed class AutoLootRule {
 public bool Enabled {get;set;}=true;
 public bool Blacklist {get;set;}
 public string Category {get;set;}="ammo";
 public string Template {get;set;}="";
 public List<AutoLootCondition> Conditions {get;set;}=new(){new()};
}
internal enum AutoLootItemList { None,Whitelist,Blacklist }
internal static class AutoLootPolicy {
 // Selecting a list replaces only this template's explicit membership.
 internal static void SetItemList(ISet<string> white,ISet<string> black,string template,AutoLootItemList list){
  if(string.IsNullOrWhiteSpace(template))throw new ArgumentException("物品类型尚未就绪。");
  switch(list){
   case AutoLootItemList.Whitelist:white.Add(template);black.Remove(template);break;
   case AutoLootItemList.Blacklist:black.Add(template);white.Remove(template);break;
   case AutoLootItemList.None:white.Remove(template);black.Remove(template);break;
   default:throw new ArgumentOutOfRangeException(nameof(list));
  }
 }
 internal sealed record Category(string Key,string Name,params string[] Roots);
 internal static readonly Category[] Categories={
  new("all","全部物品"),new("dogtags","狗牌","6aa0113024680d57d406b661","59f32bb586f774757e1e8442","59f32c3b86f77472a31742f0"),new("keys","钥匙","543be5e94bdc2df1348b4568"),
  new("meds","药品","543be5664bdc2dd4348b4569"),new("weapons","枪械","5422acb9af1c889c16000029"),
  new("mods","配件","5448fe124bdc2da5018b4567"),new("food","食品","5448e8d04bdc2ddf718b4569"),
  new("drinks","饮品","5448e8d64bdc2dce718b4568"),new("ammo","子弹与弹药盒","5485a8684bdc2da71d8b4567","543be5cb4bdc2deb348b4568"),
  new("armor","护甲与防弹板","57bef4c42459772e8d35a53b"),new("barter","杂物与材料","5448eb774bdc2d0a728b4567"),
  new("bags","背包与容器","566168634bdc2d144c8b456c","5795f317245977243854e041"),
  new("grenades","投掷物","543be6564bdc2df4348b4568"),new("money","货币","543be5dd4bdc2deb348b4569")
 };
 internal sealed record Property(string Key,string Name,params string[] Categories);
 internal static readonly Property[] Properties={
  new("$dogtagLevel","狗牌等级","dogtags"),new("$dogtagSide","狗牌阵营","dogtags"),
  new("$caliber","口径","ammo","weapons","mods"),new("Damage","单弹丸伤害","ammo"),new("PenetrationPower","穿透力","ammo"),new("ArmorDamage","护甲伤害 (%)","ammo"),new("InitialSpeed","初速 (m/s)","ammo"),
  new("armorClass","防护等级","armor"),new("$durability","当前耐久","armor","weapons"),new("$maxDurability","当前最大耐久","armor","weapons"),new("$durabilityPercent","耐久比例 (%)","armor","weapons"),
  new("$medical","药品剩余量","meds"),new("MaxHpResource","药品最大资源","meds"),new("$food","食品或饮品剩余量","food","drinks"),new("MaxResource","食品或饮品最大资源","food","drinks"),
  new("$keyUses","钥匙剩余次数","keys"),new("MaximumNumberOfUsage","钥匙模板使用次数","keys"),new("Ergonomics","人体工学","weapons","mods"),
  new("RecoilForceUp","垂直后坐力","weapons"),new("RecoilForceBack","水平后坐力","weapons"),new("bFirerate","射速","weapons"),
  new("Weight","模板重量 (kg)"),new("$value","整件估值 (卢布)"),new("$stack","当前堆叠数量"),new("$carriedCount","已拾取数量（当前随身）"),
  new("StackMaxSize","最大堆叠"),new("Width","占用宽度"),new("Height","占用高度"),new("$capacity","容纳格数","bags","armor")
 };
 internal static bool Applies(Property property,string category)=>property.Categories.Length==0||property.Categories.Contains(category,StringComparer.Ordinal);
 internal static bool Applies(string key,string category)=>Properties.FirstOrDefault(p=>p.Key==key) is not {} property||Applies(property,category);
 internal static Property[] PropertiesFor(string category)=>Properties.Where(p=>Applies(p,category)).ToArray();
 internal static string PropertyName(string key)=>Properties.FirstOrDefault(p=>p.Key==key)?.Name??key;
 internal static bool InCategory(string id,string category,Func<string,string?> parent){
  if(category=="all")return true;
  Category? definition=null;
  for(int i=0;i<Categories.Length;i++)if(Categories[i].Key==category){definition=Categories[i];break;}
  if(definition==null)return false;
  var roots=definition.Roots;
  // Tarkov template trees are 2-6 levels deep; use zero-allocation Floyd cycle guard before allocating a set.
  HashSet<string>? seen=null;
  int steps=0;
  while(!string.IsNullOrEmpty(id)){
   if(steps>=16){seen??=new HashSet<string>(StringComparer.Ordinal);if(!seen.Add(id))return false;}
   for(int i=0;i<roots.Length;i++)if(string.Equals(roots[i],id,StringComparison.Ordinal))return true;
   string? next=parent(id);
   if(string.IsNullOrEmpty(next)||string.Equals(next,id,StringComparison.Ordinal))return false;
   id=next;steps++;
  }
  return false;
 }
 internal static bool InCategories(string id,IReadOnlySet<string> categories,Func<string,string?> parent)=>categories.Any(key=>InCategory(id,key,parent));
 internal static bool Compare(double? actual,AutoLootCondition condition){
  if(!actual.HasValue||!double.IsFinite(actual.Value)||!double.TryParse(condition.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var limit)||!double.IsFinite(limit))return false;
  return condition.Comparison switch{">"=>actual.Value>limit,">="=>actual.Value>=limit,"<"=>actual.Value<limit,"<="=>actual.Value<=limit,"="=>actual.Value==limit,"!="=>actual.Value!=limit,_=>false};
 }
 internal static bool IsText(string property)=>property is "$caliber" or "$dogtagSide";
 internal static bool CompareCount(long actual,AutoLootCondition condition){
  if(decimal.TryParse(condition.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var limit))return condition.Comparison switch{
   ">"=>actual>limit,">="=>actual>=limit,"<"=>actual<limit,"<="=>actual<=limit,"="=>actual==limit,"!="=>actual!=limit,_=>false};
  return Compare(actual,condition);
 }
 static readonly string[] numericComparisons={">",">=","<","<=","=","!="},textComparisons={"=","!=","contains","!contains"},sideComparisons={"=","!="};
 internal static string[] ComparisonsFor(string property)=>property=="$dogtagSide"?sideComparisons:IsText(property)?textComparisons:numericComparisons;
 internal static string ComparisonName(string comparison)=>comparison switch{">"=>"大于",">="=>"大于等于","<"=>"小于","<="=>"小于等于","="=>"等于","!="=>"不等于","contains"=>"包含","!contains"=>"不包含",_=>comparison};
 internal static readonly string[] DogtagSides={"USEC","BEAR","SCAV"};
 internal static string DogtagSide(string value)=>value.Trim().ToUpperInvariant() is "SAVAGE" or "SCAV"?"SCAV":value.Trim().ToUpperInvariant();
 internal static bool CompareDogtagSide(string? actual,AutoLootCondition condition){
  if(string.IsNullOrWhiteSpace(actual)||string.IsNullOrWhiteSpace(condition.Value)||!DogtagSides.Contains(DogtagSide(actual),StringComparer.Ordinal)||!DogtagSides.Contains(DogtagSide(condition.Value),StringComparer.Ordinal))return false;
  bool same=DogtagSide(actual)==DogtagSide(condition.Value);return condition.Comparison switch{"="=>same,"!="=>!same,_=>false};
 }
 internal static string CaliberLabel(string value)=>value.StartsWith("Caliber",StringComparison.OrdinalIgnoreCase)?value[7..]:value;
 static string CaliberKey(string value){
  string key=CaliberLabel(value).ToLowerInvariant().Replace("nato","").Replace("para","").Replace("mm","");
  key=new string(key.Where(c=>char.IsLetterOrDigit(c)||c is 'x' or '×' or '*').Select(c=>c is '×' or '*'?'x':c).ToArray());
  return key switch{"45acp" or "1143x23acp"=>"1143x23",_=>key};
 }
 internal static bool CompareCaliber(string? actual,AutoLootCondition condition){
  if(string.IsNullOrWhiteSpace(actual)||string.IsNullOrWhiteSpace(condition.Value))return false;
  string value=CaliberKey(actual),expected=CaliberKey(condition.Value);if(expected.Length==0)return false;
  return condition.Comparison switch{"="=>value==expected,"!="=>value!=expected,"contains"=>value.Contains(expected,StringComparison.Ordinal),"!contains"=>!value.Contains(expected,StringComparison.Ordinal),_=>false};
 }
 internal static void Validate(IEnumerable<AutoLootRule> rules){
  foreach(var rule in rules){
   if(!Categories.Any(c=>c.Key==rule.Category))throw new ArgumentException("请选择有效的物品类别。");
   if(rule.Conditions==null||rule.Conditions.Count==0)throw new ArgumentException("每条属性规则至少需要一个条件。");
   foreach(var c in rule.Conditions){
    if(c==null||string.IsNullOrWhiteSpace(c.Property))throw new ArgumentException("请选择属性。");
    if(c.Property=="$dogtagSide"){if(!ComparisonsFor(c.Property).Contains(c.Comparison,StringComparer.Ordinal)||string.IsNullOrWhiteSpace(c.Value)||!DogtagSides.Contains(DogtagSide(c.Value),StringComparer.Ordinal))throw new ArgumentException("请选择有效的狗牌阵营（USEC / BEAR / SCAV）。");}
    else if(c.Property=="$caliber"){if(!ComparisonsFor(c.Property).Contains(c.Comparison,StringComparer.Ordinal)||string.IsNullOrWhiteSpace(c.Value)||CaliberKey(c.Value).Length==0)throw new ArgumentException("请选择口径和有效的口径比较符。");}
    else if(!ComparisonsFor(c.Property).Contains(c.Comparison,StringComparer.Ordinal)||!double.TryParse(c.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)||!double.IsFinite(value))throw new ArgumentException("请填写有效比较符和有限数值。");
   }
  }
 }
 internal static List<AutoLootRule> Read(string json){
  var rules=JsonSerializer.Deserialize<List<AutoLootRule>>(json)??throw new ArgumentException("属性规则必须是列表。");
  if(rules.Any(r=>r==null))throw new ArgumentException("属性规则不能为空。");
  Validate(rules);return rules;
 }
 internal static bool RuleMatches(AutoLootRule rule,string template,Func<string,string?> parent,Func<string,double?> value,Func<string,string?>? text=null,Func<long>? carried=null)=>
  rule.Enabled&&(string.IsNullOrEmpty(rule.Template)||rule.Template==template)&&InCategory(template,rule.Category,parent)&&rule.Conditions.Count>0&&rule.Conditions.All(c=>c.Property switch{"$caliber"=>CompareCaliber(text?.Invoke(c.Property),c),"$dogtagSide"=>CompareDogtagSide(text?.Invoke(c.Property),c),"$carriedCount" when carried!=null=>CompareCount(carried(),c),_=>Compare(value(c.Property),c)});
 internal static bool Matches(string template,bool questItem,bool byValue,int minimum,IReadOnlySet<string> white,IReadOnlySet<string> black,IReadOnlySet<string> whiteCategories,IReadOnlySet<string> blackCategories,IReadOnlyList<AutoLootRule> rules,Func<string,string?> parent,Func<string,double?> value,Func<string,string?>? text=null,Func<long>? carried=null){
  if(questItem||black.Contains(template)||InCategories(template,blackCategories,parent))return false;
  if(rules.Any(r=>r.Blacklist&&RuleMatches(r,template,parent,value,text,carried)))return false;
  return white.Contains(template)||InCategories(template,whiteCategories,parent)||rules.Any(r=>!r.Blacklist&&RuleMatches(r,template,parent,value,text,carried))||
   byValue&&minimum>=0&&value("$value") is double amount&&double.IsFinite(amount)&&amount>=minimum;
 }
}
