using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace LocalSpt5Esp;

internal static partial class ContainerAutoLoot {
 static ConfigEntry<bool> enabled=null!,byValue=null!,autoPlace=null!;
 internal static bool AutoPlace=>autoPlace.Value;
 static ConfigEntry<int> minimum=null!;
 static ConfigEntry<string> custom=null!;
 static HashSet<string> templates=new(StringComparer.Ordinal);
 static string templateSnapshot="",query="",searchSnapshot="",status="打开容器或尸体后，自动拾取符合规则的可见物品；包内物品等待搜索完成。";
 static readonly Dictionary<string,string> names=new(StringComparer.Ordinal);
 static (string Id,string Name)[] results=Array.Empty<(string,string)>();
 static string[] selectedTemplates=Array.Empty<string>();
 static Vector2 searchScroll;
 static readonly Vector2[] chosenScroll=new Vector2[2];
 static float searchRefresh,next;
 static Component? target;
 static bool corpse;
 static readonly HashSet<string> attempted=new(StringComparer.Ordinal);
 static InventoryScreen? screen;
 static IntPtr world,actor,controller,root,displayRoot;
 static string rootId="";
 static bool stopped;

 internal static void Initialize(Plugin plugin){
  const string section="77. 容器自动拾取";
  enabled=FeatureConfig.Bind(section,"Auto pickup opened containers","打开容器或尸体自动拾取",true,"拾取当前打开的容器或尸体；包内物品等待原生搜索完成，关闭界面即停止后续队列。");
  byValue=FeatureConfig.Bind(section,"Pick up by value","按价值拾取",true,"达到阈值或列入自定义清单的物品都会拾取；关闭后仅拾取清单中的物品。");
  autoPlace=FeatureConfig.Bind(section,"Auto place in carried cases","自动分类放入随身收纳包",true,"按原生容器规则放置：安全箱内收纳包 → 背包内收纳包 → 背包空位 → 弹挂和口袋。关闭后使用原来的拾取放置方式。");
  minimum=FeatureConfig.Bind(section,"Auto pickup minimum value","价值阈值（卢布）",50000,"按整件物品估值，计入堆叠数量及随附内容；0 表示拾取全部普通物品。",new AcceptableValueRange<int>(0,1000000));
  custom=FeatureConfig.Bind(section,"Custom pickup templates","自定义拾取物品 ID", "","逗号分隔的物品模板 ID；白名单内物品不受价值阈值限制，黑名单优先，数量不限。");
  InitializePolicy(section);
  InitializeItemRules(section);
  InitializeReturns(plugin);
  plugin.Patches.Patch(typeof(InventoryScreen).GetMethods().Single(m=>m.Name=="Show"&&m.GetParameters().Length==10),postfix:new HarmonyMethod(typeof(ContainerAutoLoot),nameof(Opened)));
  plugin.Patches.Patch(AccessTools.Method(typeof(InventoryScreen),"Close"),postfix:new HarmonyMethod(typeof(ContainerAutoLoot),nameof(Closed)));
 }
 static void RefreshTemplates(){if(templateSnapshot==custom.Value)return;templateSnapshot=custom.Value;templates=ContainerAutoLootRules.Templates(templateSnapshot);selectedTemplates=templates.OrderBy(id=>id,StringComparer.Ordinal).ToArray();}
 // Keep storage shells at the source; their contents must pass policy individually.
 internal static bool Pickable(Item item)=>item.TryCast<CompoundItem>()?.Grids is not {Length:>0};
 internal static bool Matches(Item item){
  if(!Pickable(item))return false;
  if(!WarehouseTargets.Allows(item.StringTemplateId,item.SpawnedInSession))return false;
  return MatchesPolicy(item,null);
 }
 static bool MatchesPolicy(Item item,long? carried){
  RefreshTemplates();RefreshPolicy();RefreshItemRules();
  if(policyError.Length>0||itemRuleError.Length>0)return false;
  var values=new Dictionary<string,double?>(StringComparer.Ordinal);
  double? Value(string property){if(!values.TryGetValue(property,out var result))values[property]=result=RuleNumber(item,property);return result;}
  var white=templates;if(WarehouseTargets.Whitelist(item.StringTemplateId,item.SpawnedInSession)&&!white.Contains(item.StringTemplateId))white=new HashSet<string>(templates,StringComparer.Ordinal){item.StringTemplateId};
  long Current(){if(!carried.HasValue)carried=WarehouseTargets.Carried(item.StringTemplateId);return carried.Value;}
  return ItemPickupRules.Matches(
   item.StringTemplateId,item.QuestItem,item.SpawnedInSession,byValue.Value,minimum.Value,
   white,blockedTemplates,whiteCategories,blackCategories,activeRules,activeItemRuleMap,
   ItemSpawner.ParentTemplate,Value,
   property=>property=="$dogtagSide"?item.GetItemComponent<DogtagComponent>()?.Side.ToString():ItemSpawner.TemplateCaliber(item.StringTemplateId),
   Current);
 }
 internal static long QuantityAllowance(Item item,long carried){
  RefreshPolicy();RefreshItemRules();
  activeItemRuleMap.TryGetValue(ItemPickupRules.NormalizeTemplate(item.StringTemplateId),out var itemRule);
  var conditions=ItemPickupRules.CountConditions(item.StringTemplateId,itemRule,activeRules,ItemSpawner.ParentTemplate).ToArray();
  return conditions.Length==0?long.MaxValue:PickupCountRules.Allowance(carried,conditions,count=>MatchesPolicy(item,count));
 }
 static void Opened(InventoryScreen __instance,InventoryController __1,CompoundItem __5){try{
  Closed();
  var current=Singleton<GameWorld>.Instance;var local=current?.MainPlayer;
  if(!enabled.Value||!RaidClock.Active||current==null||local?.IsYourPlayer!=true||local.HealthController?.IsAlive!=true||__1==null||__1.Pointer!=local.InventoryController?.Pointer||__5==null)return;
  // Bind only the exact world source shown in the native loot panel.
  target=UnityEngine.Object.FindObjectsOfType<LootableContainer>().FirstOrDefault(box=>box!=null&&box.IsInitialized&&box.ItemOwner?.RootItem?.Pointer==__5.Pointer);
  target??=CorpseReference.Read(current).FirstOrDefault(body=>!body.UnlootableCorpseOnDeath&&body.ItemOwner?.RootItem?.Pointer==__5.Pointer);
  if(target==null)return;corpse=target.TryCast<Corpse>()!=null;
  screen=__instance;world=current.Pointer;actor=local.Pointer;controller=__1.Pointer;root=__5.Pointer;rootId=__5.Id;displayRoot=__instance._lootItem?.Pointer??IntPtr.Zero;
  next=Time.unscaledTime+.15f;stopped=false;status=corpse?"等待尸体可见物品；包内物品搜索完成后继续拾取…":"等待当前容器搜索完成…";
 }catch(Exception error){Closed();Plugin.Self.Error(error);}}
 static void Closed(){ForceLoot.CancelAutomatic();Reset();}
 internal static bool IsCurrent(GameWorld? current,Player? local)=>
  enabled.Value&&RaidClock.Active&&current!=null&&local!=null&&current.Pointer==world&&local.Pointer==actor&&local.IsYourPlayer&&local.HealthController?.IsAlive==true&&local.InventoryController?.Pointer==controller&&
  SourceCurrent()&&
  screen!=null&&screen.gameObject.activeInHierarchy&&screen._inventoryController?.Pointer==controller&&screen._lootItem?.Pointer==displayRoot&&displayRoot!=IntPtr.Zero;
 static bool SourceCurrent(){
  if(target==null||!target.gameObject.activeInHierarchy||target.TryCast<Corpse>()?.UnlootableCorpseOnDeath==true)return false;
  var item=ForceLoot.Root(target);return item?.Pointer==root&&item.Id.ToString()==rootId;
 }
 internal static bool IsSource(Component anchor,IntPtr expectedRoot)=>target!=null&&anchor.Pointer==target.Pointer&&root==expectedRoot;
 // SearchableItem.IsSearched reflects backing item info, not this player's live discovery.
 // Wait for all immediate contents; nested searchable storage is checked independently.
 internal static bool SearchComplete(Player local,Item item){
  var searchable=item.TryCast<SearchableItem>();if(searchable==null)return true;
  var search=local.InventoryController?.TryCast<Player.PlayerInventoryController>()?.PlayerSearchController;
  return local.IsYourPlayer&&search!=null&&search.ProfileId.ToString()==local.ProfileId&&search.IsSearched(searchable)&&!search.ContainsUnknownItems(searchable);
 }
 internal static bool CanAttempt(Item item)=>!attempted.Contains(item.Id.ToString())&&!WasReturned(item);
 internal static void RecordAttempt(string id,IntPtr expectedRoot){if(root==expectedRoot)attempted.Add(id); }
 internal static void Tick(GameWorld? current,Player? local){try{
  RefreshReturnContext(current,local);
  if(target==null)return;
  if(!IsCurrent(current,local)){Closed();return;}
  if(stopped||Time.unscaledTime<next)return;next=Time.unscaledTime+.5f;
  if(!corpse&&ForceLoot.Root(target) is {} source&&!SearchComplete(local!,source))return;
  if(local!.InventoryController.HasActiveEvents)return;
  if(ForceLoot.TryStartOpened(current!,local,target))status="正在逐件筛选并拾取可见内容物…";
 }catch(Exception error){Closed();status="容器自动拾取："+error.Message;Plugin.Self.Error(error);}}
 internal static void Report(string value,IntPtr expectedRoot){if(root==expectedRoot)status=value;}
 internal static void Reset(){target=null;screen=null;corpse=false;attempted.Clear();world=actor=controller=root=displayRoot=IntPtr.Zero;rootId="";stopped=false;next=0;}

 static bool Button(Rect rect,string label,bool available){bool previous=GUI.enabled;GUI.enabled=previous&&available;try{return InterfaceMenu.Button(rect,label);}finally{GUI.enabled=previous;}}
 internal static (bool White,bool Black) TemplateLists(string template){
  RefreshTemplates();RefreshPolicy();return(templates.Contains(template),blockedTemplates.Contains(template));
 }
 internal static void SetTemplateList(string template,AutoLootItemList list){
  RefreshTemplates();RefreshPolicy();AutoLootPolicy.SetItemList(templates,blockedTemplates,template,list);SaveTemplates();SaveBlocked();
 }
 static void SaveBlocked(){blocked.Value=string.Join(",",blockedTemplates.OrderBy(id=>id,StringComparer.Ordinal));RefreshPolicy();}
 static void SaveTemplates(){selectedTemplates=templates.OrderBy(id=>id,StringComparer.Ordinal).ToArray();custom.Value=templateSnapshot=string.Join(",",selectedTemplates);}
 static string Name(string id){if(!names.TryGetValue(id,out var name))names[id]=name=ItemSpawner.TemplateName(id);return name;}
 static void DrawSearch(Rect rect){
  InterfaceMenu.Surface(rect,new(1,1,1,.025f),8);float x=rect.x+10,y=rect.y+8,w=rect.width-20;
  InterfaceMenu.Label(new(x,y,w,26),"搜索物品 · 名称 / ID",InterfaceMenu.Accent,15);y+=32;
  GUI.SetNextControlName("AutoLootSearch");query=InterfaceMenu.Field(new(x,y,w-64,32),query);
  if(Button(new(x+w-58,y,58,32),"清除",query.Length>0))query="";y+=40;
  if(searchSnapshot!=query||Time.realtimeSinceStartup>=searchRefresh){if(searchSnapshot!=query)searchScroll=Vector2.zero;searchSnapshot=query;searchRefresh=Time.realtimeSinceStartup+2;results=ItemSpawner.FindTemplates(query).ToArray();}
  int count=results.Length;var view=new Rect(x,y,w,rect.yMax-y-30);searchScroll=GUI.BeginScrollView(view,searchScroll,new(0,0,w-20,count*92f));
  var visible=VisibleListRows.At(searchScroll.y,view.height,92,count);
  try{for(int i=visible.First;i<visible.End;i++){
   var item=results[i];float cy=i*92,cw=w-24;bool added=templates.Contains(item.Id),denied=blockedTemplates.Contains(item.Id);
   InterfaceMenu.Paragraph(new(0,cy,cw,48),item.Name,null,13);
   if(Button(new(0,cy+52,(cw-6)/2,32),added?"移出白名单":"加入白名单",true)){if(!templates.Remove(item.Id)){templates.Add(item.Id);blockedTemplates.Remove(item.Id);}names[item.Id]=item.Name;SaveTemplates();SaveBlocked();}
   if(Button(new((cw+6)/2,cy+52,(cw-6)/2,32),denied?"移出黑名单":"加入黑名单",true)){if(!blockedTemplates.Remove(item.Id)){blockedTemplates.Add(item.Id);templates.Remove(item.Id);}names[item.Id]=item.Name;SaveTemplates();SaveBlocked();}
  }}finally{GUI.EndScrollView();}
  InterfaceMenu.Label(new(x,rect.yMax-26,w,24),count==0?"没有找到物品，请换个名称或输入物品 ID。":$"找到 {count} 项 · 点击添加",null,12);
 }
 static void DrawChosen(Rect rect){
  InterfaceMenu.Surface(rect,new(1,1,1,.025f),8);float x=rect.x+10,y=rect.y+8,w=rect.width-20;
  float half=(w-6)/2;
  if(InterfaceMenu.Button(new(x,y,half,30),$"物品白名单 · {templates.Count}",!showBlocked))showBlocked=false;
  if(InterfaceMenu.Button(new(x+half+6,y,half,30),$"物品黑名单 · {blockedTemplates.Count}",showBlocked))showBlocked=true;y+=38;
  var chosen=showBlocked?blockedTemplates:templates;
  if(Button(new(x,y,w,28),"移除当前清单全部物品",chosen.Count>0)){chosen.Clear();SaveTemplates();SaveBlocked();}y+=36;
  var selected=showBlocked?selectedBlockedTemplates:selectedTemplates;var view=new Rect(x,y,w,rect.yMax-y-10);
  int list=showBlocked?1:0;chosenScroll[list]=GUI.BeginScrollView(view,chosenScroll[list],new(0,0,w-20,Math.Max(56,selected.Length*64f)));
  var visible=VisibleListRows.At(chosenScroll[list].y,view.height,64,selected.Length);
  try{
   if(selected.Length==0)InterfaceMenu.Paragraph(new(0,0,w-28,50),"在搜索结果中添加白名单或黑名单物品。",null,13);
   for(int i=visible.First;i<visible.End;i++){
    string id=selected[i];float cy=i*64,cw=w-24;InterfaceMenu.Paragraph(new(0,cy,cw-74,38),Name(id),null,13);InterfaceMenu.Label(new(0,cy+38,cw-74,22),id,null,10);
    if(Button(new(cw-68,cy+8,68,32),"移除",true)){chosen.Remove(id);SaveTemplates();SaveBlocked();}
   }
  }finally{GUI.EndScrollView();}
 }
}
