using System.Globalization;
using System.Text.Json;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class ContainerAutoLoot {
 static ConfigEntry<string> blocked=null!,whiteCategoryConfig=null!,blackCategoryConfig=null!,ruleConfig=null!;
 static HashSet<string> blockedTemplates=new(StringComparer.Ordinal),whiteCategories=new(StringComparer.Ordinal),blackCategories=new(StringComparer.Ordinal);
 static List<AutoLootRule> activeRules=new(),draftRules=new();
 static readonly AutoLootRuleDrafts categoryDrafts=new();
 static (string,string,string,string)? policySnapshot;
 static string draftSource="",policyError="";
 static bool draftReady,draftDirty,showBlocked,customProperty;
 static IEnumerable<AutoLootRule> VisibleRules()=>draftRules;
 internal static void EditRules(string template){
  if(string.IsNullOrWhiteSpace(template))throw new ArgumentException("物品类型尚未就绪。");
  ShowItemRulesPage(template);
 }
 static string ScopeTitle(AutoLootRule rule)=>string.IsNullOrEmpty(rule.Template)?"":string.Format(I18n.Text("仅此物品 · {0}"),ItemSpawner.TemplateName(rule.Template));
 static float ScopeHeight(AutoLootRule rule,float width)=>string.IsNullOrEmpty(rule.Template)?0:InterfaceMenu.ParagraphHeight(ScopeTitle(rule),width,12)+8;
 static AutoLootRule? categoryPicker;
 static AutoLootCondition? propertyPicker,textPicker,comparisonPicker;
 static string[] selectedBlockedTemplates=Array.Empty<string>();
 static string[] calibers=Array.Empty<string>();static int caliberVersion=-1;
 static string[] CaliberOptions(){if(caliberVersion!=ItemSpawner.CatalogVersion){caliberVersion=ItemSpawner.CatalogVersion;calibers=ItemSpawner.Calibers();}return calibers;}
 static string[] TextOptions(AutoLootCondition condition)=>condition.Property=="$dogtagSide"?AutoLootPolicy.DogtagSides:CaliberOptions();
 static string TextLabel(AutoLootCondition condition,string value)=>condition.Property=="$caliber"?AutoLootPolicy.CaliberLabel(value):value;
 static void InitializePolicy(string section){
  blocked=FeatureConfig.Bind(section,"Blocked pickup templates","自动拾取物品黑名单","","逗号分隔的模板 ID；黑名单优先于价值、物品及类别白名单。");
  whiteCategoryConfig=FeatureConfig.Bind(section,"Pickup category whitelist","自动拾取类别白名单","","通过本页快捷按钮选择类别；数量不限。");
  blackCategoryConfig=FeatureConfig.Bind(section,"Pickup category blacklist","自动拾取类别黑名单","","黑名单类别始终跳过。");
  ruleConfig=FeatureConfig.Bind(section,"Pickup property rules","自动拾取属性规则","[]","在本页编辑属性白名单和黑名单；同一规则内条件全部满足，多条规则之间任意命中，黑名单优先。");
 }
 static void RefreshPolicy(){
  var current=(blocked.Value,whiteCategoryConfig.Value,blackCategoryConfig.Value,ruleConfig.Value);
  if(policySnapshot==current)return;policySnapshot=current;
  blockedTemplates=ContainerAutoLootRules.Templates(blocked.Value);selectedBlockedTemplates=blockedTemplates.OrderBy(id=>id,StringComparer.Ordinal).ToArray();whiteCategories=ContainerAutoLootRules.Templates(whiteCategoryConfig.Value);blackCategories=ContainerAutoLootRules.Templates(blackCategoryConfig.Value);
  try{activeRules=AutoLootPolicy.Read(ruleConfig.Value);policyError="";}
  catch(Exception error){policyError="属性规则无效，自动拾取已暂停："+error.Message;}
 }
 static double? RuleNumber(Item item,string property){
  switch(property){
   case "$dogtagLevel":return item.GetItemComponent<DogtagComponent>()?.Level;
   case "$value":return LootDisplay.Value(item);
   case "$stack":return item.StackObjectsCount;
   case "$durability":return item.GetItemComponent<RepairableComponent>()?.Durability;
   case "$maxDurability":return item.GetItemComponent<RepairableComponent>()?.MaxDurability;
   case "$durabilityPercent":var repair=item.GetItemComponent<RepairableComponent>();return repair?.MaxDurability>0?100d*repair.Durability/repair.MaxDurability:null;
   case "$maxDurabilityStandardPercent":var repStd=item.GetItemComponent<RepairableComponent>();return repStd!=null&&ItemSpawner.TemplateNumber(item.StringTemplateId,"MaxDurability") is double std&&std>0?100d*repStd.MaxDurability/std:null;
   case "$medical":return item.GetItemComponent<MedKitComponent>()?.HpResource;
   case "$medicalPercent":var med=item.GetItemComponent<MedKitComponent>();return med?.MaxHpResource>0?100d*med.HpResource/med.MaxHpResource:null;
   case "$food":return item.GetItemComponent<FoodDrinkComponent>()?.HpPercent;
   case "$foodPercent":var food=item.GetItemComponent<FoodDrinkComponent>();return food?.MaxResource>0?100d*food.HpPercent/food.MaxResource:null;
   case "$keyUses":var key=item.GetItemComponent<KeyComponent>();return key?.Template?.MaximumNumberOfUsage>0?Math.Max(0,(long)key.Template.MaximumNumberOfUsage-key.NumberOfUsages):null;
   case "$resource":return item.GetItemComponent<ResourceComponent>()?.Value;
   case "$resourcePercent":var res=item.GetItemComponent<ResourceComponent>();if(res==null)return null;double maxRes=res.MaxResource>0?res.MaxResource:(ItemSpawner.TemplateNumber(item.StringTemplateId,"MaxResource")??0);return maxRes>0?100d*res.Value/maxRes:null;
   case "$repairKit":return item.GetItemComponent<RepairKitComponent>()?.Resource;
   case "$repairKitPercent":var kit=item.GetItemComponent<RepairKitComponent>();if(kit==null)return null;double maxKit=ItemSpawner.TemplateNumber(item.StringTemplateId,"MaxRepairResource")??0;return maxKit>0?100d*kit.Resource/maxKit:null;
   case "$poison":return item.GetItemComponent<SideEffectComponent>()?.Value;
   case "$loadedRounds":if(item.TryCast<Magazine>() is {} mag)return mag.Count;if(item.TryCast<AmmoBox>() is {} box){int sum=0;if(box.Cartridges?.Items is {} rounds)foreach(var r in rounds)if(r!=null)sum+=Math.Max(1,r.StackObjectsCount);return sum;}return null;
   default:return ItemSpawner.TemplateNumber(item.StringTemplateId,property);
  }
 }
 static void EnsureDraft(){
  if(draftReady&&(draftDirty||draftSource==ruleConfig.Value))return;
  draftReady=true;draftSource=ruleConfig.Value;categoryDrafts.Clear();categoryPicker=null;propertyPicker=textPicker=comparisonPicker=null;customProperty=false;
  try{draftRules=AutoLootPolicy.Read(ruleConfig.Value);}catch{draftRules=new();}
 }
 static int Columns(float width)=>width>=620?2:1;
 static int ChoiceColumns(float width)=>width>=620?4:2;
 static AutoLootPolicy.Property[] Choices(AutoLootRule rule)=>AutoLootPolicy.PropertiesFor(rule.Category);
 static float ChoiceHeight(int count,float width)=>MathF.Ceiling(count/(float)ChoiceColumns(width))*38+8;
 static float RuleHeight(AutoLootRule rule,float width)=>92+ScopeHeight(rule,width)+rule.Conditions.Count*(width>=620?42:84)+
  (ReferenceEquals(categoryPicker,rule)?ChoiceHeight(AutoLootPolicy.Categories.Length,width):0)+
  (rule.Conditions.Any(c=>ReferenceEquals(propertyPicker,c))?ChoiceHeight(Choices(rule).Length,width)+44:0)+
  (rule.Conditions.Any(c=>ReferenceEquals(textPicker,c))?ChoiceHeight(TextOptions(textPicker!).Length,width):0)+
  (rule.Conditions.Any(c=>ReferenceEquals(comparisonPicker,c))?ChoiceHeight(AutoLootPolicy.ComparisonsFor(comparisonPicker!.Property).Length,width):0);
 static float CategoryHeight(float width)=>MathF.Ceiling(AutoLootPolicy.Categories.Length/(float)Columns(width))*44;
 static float RulesHeight(float width){EnsureDraft();return VisibleRules().Sum(r=>RuleHeight(r,width));}
 static void ToggleCategory(string key,bool blacklist){
  var chosen=blacklist?blackCategories:whiteCategories;var other=blacklist?whiteCategories:blackCategories;
  if(!chosen.Remove(key)){chosen.Add(key);other.Remove(key);}
  whiteCategoryConfig.Value=string.Join(",",whiteCategories.OrderBy(v=>v,StringComparer.Ordinal));
  blackCategoryConfig.Value=string.Join(",",blackCategories.OrderBy(v=>v,StringComparer.Ordinal));RefreshPolicy();
 }
 static void DrawCategories(Rect rect){
  float x=rect.x,y=rect.y,w=rect.width;
  int columns=Columns(w);float cw=(w-12*(columns-1))/columns;
  for(int i=0;i<AutoLootPolicy.Categories.Length;i++){
   var c=AutoLootPolicy.Categories[i];float cx=x+i%columns*(cw+12),cy=y+i/columns*44;
   InterfaceMenu.Label(new(cx,cy,cw-132,34),c.Name,null,12);
   if(InterfaceMenu.Button(new(cx+cw-128,cy,60,32),"白名单",whiteCategories.Contains(c.Key)))ToggleCategory(c.Key,false);
   if(InterfaceMenu.Button(new(cx+cw-64,cy,64,32),"黑名单",blackCategories.Contains(c.Key)))ToggleCategory(c.Key,true);
  }
 }
 static float RuleActionsHeight(float width)=>width>=620?32:72;
 static void DrawRuleActions(Rect rect){
  EnsureDraft();float x=rect.x,y=rect.y,w=rect.width;bool wide=w>=620;float button=wide?(w-16)/3:(w-8)/2;
  var add=wide?new Rect(x,y,button,32):new Rect(x,y,w,32);
  var save=wide?new Rect(x+button+8,y,button,32):new Rect(x,y+40,button,32);
  var discard=wide?new Rect(x+2*(button+8),y,button,32):new Rect(x+button+8,y+40,button,32);
  if(InterfaceMenu.Button(add,"添加属性规则")){draftRules.Add(new());draftDirty=true;}
  if(InterfaceMenu.Button(save,"保存属性规则")){
   try{AutoLootPolicy.Validate(draftRules);ruleConfig.Value=JsonSerializer.Serialize(draftRules);draftDirty=false;draftSource=ruleConfig.Value;RefreshPolicy();status="属性规则已保存。";}
   catch(Exception error){status=error.Message;}
  }
  if(InterfaceMenu.Button(discard,"放弃未保存修改")){draftReady=draftDirty=false;categoryPicker=null;propertyPicker=null;EnsureDraft();}
 }
 static void DrawRules(Rect rect,float viewportTop,float viewportHeight){
  EnsureDraft();float x=rect.x,y=rect.y,w=rect.width;
  AutoLootRule? remove=null;
  foreach(var rule in VisibleRules().ToArray()){
   float height=RuleHeight(rule,w);
   if(y+height<viewportTop||y>viewportTop+viewportHeight){y+=height;continue;}
   float scopeHeight=ScopeHeight(rule,w);if(scopeHeight>0){InterfaceMenu.Paragraph(new(x,y,w,scopeHeight-8),ScopeTitle(rule),InterfaceMenu.Accent,12);y+=scopeHeight;}
   if(InterfaceMenu.Button(new(x,y,66,32),rule.Enabled?"已启用":"已停用",rule.Enabled)){rule.Enabled=!rule.Enabled;draftDirty=true;}
   if(InterfaceMenu.Button(new(x+72,y,78,32),rule.Blacklist?"黑名单":"白名单",rule.Blacklist)){rule.Blacklist=!rule.Blacklist;draftDirty=true;}
   string name=AutoLootPolicy.Categories.FirstOrDefault(c=>c.Key==rule.Category)?.Name??rule.Category;
   if(InterfaceMenu.Button(new(x+156,y,w-244,32),name+" ▾"))categoryPicker=ReferenceEquals(categoryPicker,rule)?null:rule;
   if(InterfaceMenu.Button(new(x+w-82,y,82,32),"删除规则"))remove=rule;y+=42;
   if(ReferenceEquals(categoryPicker,rule)){
    var choices=AutoLootPolicy.Categories;int n=ChoiceColumns(w);float width=(w-6*(n-1))/n;
    for(int i=0;i<choices.Length;i++)if(InterfaceMenu.Button(new(x+i%n*(width+6),y+i/n*38,width,32),choices[i].Name,rule.Category==choices[i].Key)){if(categoryDrafts.SelectCategory(rule,choices[i].Key)){propertyPicker=textPicker=comparisonPicker=null;customProperty=false;draftDirty=true;}categoryPicker=null;}
    y+=ChoiceHeight(choices.Length,w);
   }
   AutoLootCondition? erase=null;
   foreach(var condition in rule.Conditions.ToArray()){
    bool wide=w>=620,text=AutoLootPolicy.IsText(condition.Property);float inputY=wide?y:y+42,comparisonX=wide?x+w-274:x,comparisonWidth=wide?110:(w-8)/2,valueX=wide?x+w-158:x+comparisonWidth+8,valueWidth=wide?114:w-comparisonWidth-8;
    var propertyRect=new Rect(x,y,wide?w-280:w-44,32);
    if(InterfaceMenu.Button(propertyRect,(AutoLootPolicy.Applies(condition.Property,rule.Category)?"":I18n.Text("原有条件")+" · ")+I18n.Text(AutoLootPolicy.PropertyName(condition.Property))+" ▾")){propertyPicker=ReferenceEquals(propertyPicker,condition)?null:condition;comparisonPicker=null;customProperty=false;}
    if(InterfaceMenu.Button(new(comparisonX,inputY,comparisonWidth,32),I18n.Text(AutoLootPolicy.ComparisonName(condition.Comparison))+" ▾")){comparisonPicker=ReferenceEquals(comparisonPicker,condition)?null:condition;propertyPicker=textPicker=null;}
    string value=InterfaceMenu.Field(new(valueX,inputY,text?valueWidth-36:valueWidth,32),condition.Value);if(value!=condition.Value){condition.Value=value;draftDirty=true;}
    if(text&&InterfaceMenu.Button(new(valueX+valueWidth-32,inputY,32,32),"▾")){textPicker=ReferenceEquals(textPicker,condition)?null:condition;comparisonPicker=null;}
    if(InterfaceMenu.Button(new(x+w-38,y,38,32),"×"))erase=condition;y+=wide?42:84;
    if(ReferenceEquals(comparisonPicker,condition)){
     var choices=AutoLootPolicy.ComparisonsFor(condition.Property);int n=ChoiceColumns(w);float width=(w-6*(n-1))/n;
     for(int i=0;i<choices.Length;i++)if(InterfaceMenu.Button(new(x+i%n*(width+6),y+i/n*38,width,32),AutoLootPolicy.ComparisonName(choices[i]),condition.Comparison==choices[i])){condition.Comparison=choices[i];comparisonPicker=null;draftDirty=true;}
     y+=ChoiceHeight(choices.Length,w);
    }
    if(ReferenceEquals(propertyPicker,condition)){
     var choices=Choices(rule);int n=ChoiceColumns(w);float width=(w-6*(n-1))/n;
     for(int i=0;i<choices.Length;i++)if(InterfaceMenu.Button(new(x+i%n*(width+6),y+i/n*38,width,32),choices[i].Name,condition.Property==choices[i].Key)){
      bool wasText=AutoLootPolicy.IsText(condition.Property);condition.Property=choices[i].Key;
      if(AutoLootPolicy.IsText(condition.Property)){condition.Comparison="=";condition.Value=TextOptions(condition).FirstOrDefault()??"";}
      else if(wasText){condition.Comparison=">=";condition.Value="0";}
      propertyPicker=null;textPicker=null;draftDirty=true;
     }
     y+=ChoiceHeight(choices.Length,w);
     if(InterfaceMenu.Button(new(x,y,136,32),"自定义数值属性"))customProperty=!customProperty;
     if(customProperty){string property=InterfaceMenu.Field(new(x+144,y,w-144,32),condition.Property);if(property!=condition.Property){condition.Property=property;draftDirty=true;}}y+=44;
    }
    if(ReferenceEquals(textPicker,condition)){
     var choices=TextOptions(condition);int n=ChoiceColumns(w);float width=(w-6*(n-1))/n;
     for(int i=0;i<choices.Length;i++)if(InterfaceMenu.Button(new(x+i%n*(width+6),y+i/n*38,width,32),TextLabel(condition,choices[i]),condition.Value==choices[i])){condition.Value=choices[i];textPicker=null;draftDirty=true;}
     y+=ChoiceHeight(choices.Length,w);
    }
   }
   if(erase!=null){rule.Conditions.Remove(erase);if(ReferenceEquals(propertyPicker,erase))propertyPicker=null;if(ReferenceEquals(comparisonPicker,erase))comparisonPicker=null;draftDirty=true;}
   if(InterfaceMenu.Button(new(x,y,w,32),"添加“并且”条件")){rule.Conditions.Add(AutoLootRuleDrafts.NewCondition(rule.Category));draftDirty=true;}y+=50;
  }
  if(remove!=null){draftRules.Remove(remove);categoryDrafts.Remove(remove);if(ReferenceEquals(categoryPicker,remove))categoryPicker=null;draftDirty=true;}
 }
}
