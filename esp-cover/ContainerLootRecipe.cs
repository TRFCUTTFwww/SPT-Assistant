using System;
using System.Collections.Generic;
using System.Linq;

namespace LocalSpt5Esp;

internal sealed class ContainerLootEntry {
 public string Template{get;set;}="";
 public double Weight{get;set;}=1;
 public bool Fixed{get;set;}
 public int Minimum{get;set;}=1;
 public int Maximum{get;set;}=1;
}
internal sealed class ContainerLootRecipe {
 public int Rolls{get;set;}=6;
 public bool FoundInRaid{get;set;}=true;
 public bool RandomTypes{get;set;}
 public bool Supplement{get;set;}
 public bool ProtectReturned{get;set;}=true;
 public double RarePercent{get;set;}=20;
 public double EmptyPercent{get;set;}
 public int Minimum{get;set;}=1;
 public int Maximum{get;set;}=1;
 public List<ContainerLootEntry> Entries{get;set;}=new();
 public Dictionary<string,double> Types{get;set;}=DefaultTypes.ToDictionary(t=>t,_=>1d,StringComparer.Ordinal);
 internal static readonly string[] DefaultTypes={"武器","弹药","配件","防具装备","医疗","食物饮料","钥匙","交易材料","其他"};
 public void Validate(){
  if(Rolls<0||Minimum<1||Maximum<Minimum||Entries==null||Types==null)throw new ArgumentException("抽取次数须非负，数量范围须为有效正整数。");
  if(!double.IsFinite(RarePercent)||RarePercent<0||RarePercent>100||!double.IsFinite(EmptyPercent)||EmptyPercent<0||EmptyPercent>100)throw new ArgumentException("概率须为 0～100 的有限数值。");
  foreach(var e in Entries)if(e==null||e.Template==null||e.Template.Length!=24||!e.Template.All(Uri.IsHexDigit)||!double.IsFinite(e.Weight)||e.Weight<=0||e.Minimum<1||e.Maximum<e.Minimum)throw new ArgumentException("请检查物品、权重和数量范围。");
  if(Entries.Select(e=>e.Template).Distinct().Count()!=Entries.Count)throw new ArgumentException("候选物品不能重复。");
  if(Types.Any(p=>!DefaultTypes.Contains(p.Key)||!double.IsFinite(p.Value)||p.Value<0))throw new ArgumentException("类型权重须为非负有限数值。");
  if(Rolls>0&&EmptyPercent<100&&(RandomTypes?!Types.Any(p=>p.Value>0):!Entries.Any(e=>!e.Fixed)))throw new ArgumentException(RandomTypes?"请至少启用一种随机物品类型。":"请先添加随机候选物品，或将抽取次数设为 0。");
 }
}
internal sealed record ContainerLootCandidate(string Template,string Type,bool Rare);
internal static class ContainerLootSampling {
 internal static T Pick<T>(IReadOnlyList<T> items,Func<T,double> weight,Random random){
  if(items.Count==0)throw new ArgumentException("没有可用的随机候选物品。");
  double scale=items.Max(weight),total=items.Sum(i=>weight(i)/scale),at=random.NextDouble()*total;
  foreach(var item in items){double w=weight(item)/scale;if(w>0){at-=w;if(at<0)return item;}}
  return items.Last(i=>weight(i)>0);
 }
 internal static int Amount(int minimum,int maximum,Random random)=>(int)random.NextInt64(minimum,(long)maximum+1);
 internal static IEnumerable<(string Template,int Count,bool Fixed)> Draw(ContainerLootRecipe recipe,IReadOnlyList<ContainerLootCandidate> catalog,Random random){
  recipe.Validate();
  foreach(var e in recipe.Entries.Where(e=>e.Fixed))yield return(e.Template,Amount(e.Minimum,e.Maximum,random),true);
  if(recipe.Rolls==0||recipe.EmptyPercent>=100||random.NextDouble()*100<recipe.EmptyPercent)yield break;
  var entries=recipe.Entries.Where(e=>!e.Fixed).ToArray();
  var groups=catalog.GroupBy(c=>c.Type).Where(g=>recipe.Types.GetValueOrDefault(g.Key)>0).Select(g=>new{Type=g.Key,Common=g.Where(c=>!c.Rare).ToArray(),Rare=g.Where(c=>c.Rare).ToArray()}).ToArray();
  if(recipe.RandomTypes&&groups.Length==0)throw new ArgumentException("所选类型没有可用的物品，请调整类型配置。");
  for(int i=0;i<recipe.Rolls;i++){
   if(!recipe.RandomTypes){var e=Pick(entries,e=>e.Weight,random);yield return(e.Template,Amount(e.Minimum,e.Maximum,random),false);}
   else{
    var group=Pick(groups,g=>recipe.Types[g.Type],random);
    bool rare=group.Common.Length==0||group.Rare.Length>0&&random.NextDouble()*100<recipe.RarePercent;
    var pool=rare?group.Rare:group.Common;var chosen=pool[random.Next(pool.Length)];
    yield return(chosen.Template,Amount(recipe.Minimum,recipe.Maximum,random),false);
   }
  }
 }
}
