using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 static Vector2 containerTypesScroll;
 static void LootField(string name,ref string value,float width,ref float y,string? control=null){
  float label=Math.Min(310,width*.62f);InterfaceMenu.Label(new(0,y,label,30),name,null,13);
  GUI.SetNextControlName("ContainerRecipe_"+(control??name));value=InterfaceMenu.Field(new(label+8,y,width-label-8,30),value);y+=40;
 }
 static void LootToggle(string name,ref bool value,float width,ref float y){if(ContainerLootButton(new(0,y,width,32),(value?"✓ ":"○ ")+I18n.Text(name),true,value))value=!value;y+=42;}
 static void DrawContainerLootRules(Rect rect){
  float w=rect.width-24,y=0;containerRulesScroll=GUI.BeginScrollView(rect,containerRulesScroll,new Rect(0,0,w,550));
  try{
   LootField("随机抽取次数",ref containerLootDraft.Rolls,w,ref y);
   LootField("随机部分为空的概率（%）",ref containerLootDraft.EmptyPercent,w,ref y);
   LootToggle("新生成物品标记为战局中找到",ref containerLootDraft.FoundInRaid,w,ref y);
   LootToggle("保留全部原物品，只补充空位",ref containerLootDraft.Supplement,w,ref y);
   LootToggle("保护玩家主动放回的物品",ref containerLootDraft.ProtectReturned,w,ref y);
   InterfaceMenu.Paragraph(new(0,y,w,112),"必出项先生成，随机项随后填入。数量范围按件数计算，自动按原生堆叠拆分。补充模式保留原物品的位置、状态和身份；保护放回物品时连同所在储物物品保留。容量或兼容性不足会在预览中显示。",null,13);y+=120;
   InterfaceMenu.Paragraph(new(0,y,w,72),"重刷后可使用编辑器撤销。若生成的物品已改变、被拿走或被转移，会拒绝恢复，避免重复物品。",null,13);
  }finally{GUI.EndScrollView();}
 }
 static void DrawContainerRandomTypes(Rect rect){
  float w=rect.width-24,y=0;containerTypesScroll=GUI.BeginScrollView(rect,containerTypesScroll,new Rect(0,0,w,550+containerLootDraft.Types.Count*74));
  try{
   LootToggle("使用随机类型物资池",ref containerLootDraft.RandomTypes,w,ref y);
   LootField("高级／稀有概率（%）",ref containerLootDraft.RarePercent,w,ref y);
   LootField("随机类型每次最少件数",ref containerLootDraft.Minimum,w,ref y);
   LootField("随机类型每次最多件数",ref containerLootDraft.Maximum,w,ref y);
   InterfaceMenu.Paragraph(new(0,y,w,126),"先按类型权重抽取类型，再按高级概率选择档位。高级为数据库 RarityPvE 的 Rare 与 Superrare；0% 只选普通，100% 只选高级。某类型缺少一个档位时使用实际存在的档位。类型权重 0 表示不参与；必出物品仍使用物品池中的配置。",null,13);y+=134;
   var weights=containerLootDraft.Types.ToDictionary(p=>p.Key,p=>double.TryParse(p.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double value)&&double.IsFinite(value)&&value>0?value:0);
   double scale=weights.Values.DefaultIfEmpty(1).Max();if(scale==0)scale=1;double total=weights.Values.Sum(v=>v/scale);
   foreach(string type in ContainerLootRecipe.DefaultTypes){
    string value=containerLootDraft.Types.GetValueOrDefault(type,"0");string label=I18n.Text(type)+(total>0?$" · {100*(weights.GetValueOrDefault(type)/scale)/total:0.##}%":"");
    LootField(label,ref value,w,ref y,type);containerLootDraft.Types[type]=value;
    if(containerRandomCatalog!=null){int common=containerRandomCatalog.Count(c=>c.Type==type&&!c.Rare),rare=containerRandomCatalog.Count(c=>c.Type==type&&c.Rare);
     InterfaceMenu.Label(new(0,y,w,28),$"普通候选 {common} · 高级候选 {rare}",null,12);
    }else InterfaceMenu.Label(new(0,y,w,28),"首次预览后显示该类型各档候选数量。",null,12);
    y+=34;
   }
   InterfaceMenu.Paragraph(new(0,y,w,62),"关闭随机类型后，随机部分只从已选物品中按权重抽取。所有模式均使用游戏原生容量和兼容性检查。",null,13);
  }finally{GUI.EndScrollView();}
 }
}
