using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class ForceLoot {
 sealed record Source(Item Item,Component Anchor,IntPtr Root,string Id);
 sealed class Pending(Source source,long before,int count) {
  internal readonly string Template=source.Item.StringTemplateId;internal readonly Source Source=source;internal readonly long Before=before;internal readonly int Count=count;
  internal Callback? Callback;internal Il2CppSystem.Threading.Tasks.Task<IResult>? Task;
  internal bool Done,Success;internal string Error="";internal float Completed=-1,Started=Time.unscaledTime;
 }
 static ConfigEntry<bool> enabled=null!,containers=null!,corpses=null!;
 static ConfigEntry<float> radius=null!;static ConfigEntry<KeyCode> key=null!;
 static readonly Queue<Source> queue=new();static readonly List<Source> found=new();
 static readonly List<Pending> retired=new();static IEnumerator<Source?>? scanner;static Pending? pending;
 static IntPtr world,actor,controller,automaticRoot;static string profile="",status="按按钮或绑定快捷键执行一次拾取。";
 static Vector2 scroll;static bool busy,cancelled,automatic;static int taken,skipped,failed;static float next,jobRadius;
 static bool Settled(Pending work)=>work.Task?.IsCompleted??work.Done;
 static bool Available=>!busy&&pending==null&&retired.All(Settled);
 internal static void Initialize(Plugin plugin){const string section="55. 范围拾取";
  enabled=FeatureConfig.Bind(section,"Enable range pickup","启用范围拾取",true);
  radius=FeatureConfig.Bind(section,"Pickup radius","拾取半径（米）",10f,"拾取玩家周围指定半径内的物品。",new AcceptableValueRange<float>(1,200));
  key=FeatureConfig.Bind(section,"Pickup hotkey","范围拾取快捷键",KeyCode.None,"按一下执行一次范围拾取。");
  containers=FeatureConfig.Bind(section,"Include container contents","包含容器内物品",true);
  corpses=FeatureConfig.Bind(section,"Include corpse contents","包含尸体装备与物资",true,"拾取尸体穿戴装备与包内物资（不含安全箱与任务物品）。");
  var method=AccessTools.Method(typeof(Player.PlayerInventoryController),"FindItemById",new[]{typeof(MongoID),typeof(bool),typeof(bool)});
  plugin.Patches.Patch(method,prefix:new HarmonyMethod(typeof(ForceLoot),nameof(FindForPickup)));
  ContainerAutoLoot.Initialize(plugin);
 }
 internal static Item? Root(Component anchor)=>anchor.TryCast<Corpse>()?.ItemOwner?.RootItem??anchor.TryCast<LootableContainer>()?.ItemOwner?.RootItem??anchor.TryCast<LootItem>()?.Item;
 static Vector3 Position(Component anchor)=>anchor.TryCast<Corpse>() is Corpse body?CorpseDisplay.Position(body):anchor.TryCast<LootableContainer>() is LootableContainer box?ContainerAnchor.Position(box):anchor.transform.position;
 static bool Owned(Player local,string id)=>local.Profile?.Inventory?.Equipment?.TryFindItem(id,out var item)==true&&item!=null;
 static bool Same(GameWorld? current,Player? local)=>current!=null&&local!=null&&current.Pointer==world&&local.Pointer==actor&&local.ProfileId==profile&&local.IsYourPlayer&&local.HealthController?.IsAlive==true;
 static bool Valid(Source source,GameWorld current,Player local){
  if(!Same(current,local)||source.Item==null||source.Anchor==null||!source.Anchor.gameObject.activeInHierarchy||source.Item.Id.ToString()!=source.Id||source.Item.QuestItem||Owned(local,source.Id))return false;
  if(automatic){if(!ContainerAutoLoot.IsCurrent(current,local)||!ContainerAutoLoot.IsSource(source.Anchor,source.Root))return false;}
  else if(!ForceLootRules.InRange((Position(source.Anchor)-local.Position).sqrMagnitude,jobRadius))return false;
  var root=Root(source.Anchor);if(root==null||root.Pointer!=source.Root)return false;
  if(root.Pointer==source.Item.Pointer)return true;
  return root.TryCast<ContainerCollection>() is {} collection&&collection.TryFindItem(source.Item.Id,out var item)&&item?.Pointer==source.Item.Pointer;
 }
 // Ignore the normal interaction-distance lookup only for this batch's exact item,
 // controller and raid. Ownership checks and native inventory restrictions stay active.
 static void FindForPickup(Player.PlayerInventoryController __instance,MongoID __0,ref bool __1){
  try{var current=Singleton<GameWorld>.Instance;var local=current?.MainPlayer;
   if(!automatic&&pending!=null&&__instance.Pointer==controller&&__0.ToString()==pending.Source.Id&&current!=null&&local!=null&&Valid(pending.Source,current,local))__1=false;
  }catch{}
 }
 static IEnumerable<Item> CorpseItems(Item root){
  var equipment=root.TryCast<InventoryEquipment>();if(equipment==null)yield break;
  foreach(var slot in new[]{EquipmentSlot.Backpack,EquipmentSlot.TacticalVest,EquipmentSlot.Pockets,EquipmentSlot.FirstPrimaryWeapon,EquipmentSlot.SecondPrimaryWeapon,EquipmentSlot.Holster,EquipmentSlot.Headwear,EquipmentSlot.ArmorVest,EquipmentSlot.FaceCover,EquipmentSlot.Earpiece,EquipmentSlot.Dogtag}){
   var item=equipment.GetSlot(slot)?.ContainedItem;if(item==null)continue;
   if(item.TryCast<CompoundItem>() is {} storage&&storage.Grids!=null)foreach(var grid in storage.Grids)if(grid!=null)foreach(var child in grid.Items)if(child!=null)yield return child;
   if(slot!=EquipmentSlot.Pockets)yield return item;
  }
 }
 static IEnumerable<Source?> Scan(GameWorld current,Player local){
  var seen=new HashSet<string>(StringComparer.Ordinal);var loot=current.LootItems;
  if(loot!=null)for(int i=0;i<loot.Count;i++){
   var anchor=loot.GetByIndex(i);if(anchor==null){yield return null;continue;}
   if(!ForceLootRules.InRange((Position(anchor)-local.Position).sqrMagnitude,jobRadius)){yield return null;continue;}
   var root=Root(anchor);if(root==null){yield return null;continue;}
   if(anchor.TryCast<Corpse>()!=null){if(corpses.Value)foreach(var item in CorpseItems(root)){if(!item.QuestItem&&seen.Add(item.Id))yield return new(item,anchor,root.Pointer,item.Id);else yield return null;}}
   else if(!root.QuestItem&&seen.Add(root.Id))yield return new(root,anchor,root.Pointer,root.Id);
   yield return null;
  }
  if(containers.Value)foreach(var box in UnityEngine.Object.FindObjectsOfType<LootableContainer>()){
   if(box==null||!box.IsInitialized||!ForceLootRules.InRange((Position(box)-local.Position).sqrMagnitude,jobRadius)){yield return null;continue;}
   var root=box.ItemOwner?.RootItem;if(root==null){yield return null;continue;}
   foreach(var item in LootDisplay.Children(root)){if(!item.QuestItem&&seen.Add(item.Id))yield return new(item,box,root.Pointer,item.Id);else yield return null;}
   yield return null;
  }
 }
 static IEnumerable<Item> Tree(Item root)=>OpenedLootRules.VisibleItems(new[]{(Item:root,Pickable:true)},item=>item.Id.ToString(),_=>true,LootDisplay.Children).OfType<Item>();
 static long Count(Player local,string template){var root=local.Profile?.Inventory?.Equipment;return root==null?0:Tree(root).Where(i=>i.StringTemplateId==template).Sum(i=>(long)Math.Max(1,i.StackObjectsCount));}
 static IEnumerable<Item> GridItems(Item item){
  var storage=item.TryCast<CompoundItem>();if(storage?.Grids==null)yield break;
  foreach(var grid in storage.Grids)if(grid!=null)foreach(var child in grid.Items)if(child!=null&&!child.QuestItem)yield return child;
 }
 static IEnumerable<(Item Item,bool Pickable)> CorpseRoots(InventoryEquipment equipment){
  foreach(var slot in OpenedLootRules.CorpseSlots){
   var item=equipment.GetSlot(Enum.Parse<EquipmentSlot>(slot.Name))?.ContainedItem;
   if(item!=null&&!item.QuestItem)yield return(item,slot.Pickable);
  }
 }
 static IEnumerable<Source?> ScanOpened(Component anchor,Player local){
  var root=Root(anchor);if(root==null)yield break;
  IEnumerable<(Item Item,bool Pickable)> roots;
  if(anchor.TryCast<Corpse>()!=null){
   var equipment=root.TryCast<InventoryEquipment>();if(equipment==null)yield break;
   roots=CorpseRoots(equipment);
  }else roots=LootDisplay.Children(root).Where(item=>!item.QuestItem).Select(item=>(Item:item,Pickable:true));
  foreach(var item in OpenedLootRules.VisibleItems(roots,item=>item.Id.ToString(),item=>ContainerAutoLoot.SearchComplete(local,item),GridItems,ContainerAutoLoot.Pickable)){
   if(item!=null&&ContainerAutoLoot.CanAttempt(item)&&ContainerAutoLoot.Matches(item))yield return new(item,anchor,root.Pointer,item.Id);
   else yield return null;
  }
 }
 static void Begin(GameWorld current,Player local,bool auto){
  world=current.Pointer;actor=local.Pointer;profile=local.ProfileId;controller=local.InventoryController?.Pointer??IntPtr.Zero;
  taken=skipped=failed=0;cancelled=false;automatic=auto;busy=true;next=0;found.Clear();queue.Clear();
 }
 internal static bool TryStartOpened(GameWorld current,Player local,Component anchor){
  if(!Available||!ContainerAutoLoot.IsCurrent(current,local))return false;
  var root=Root(anchor);if(root==null||!ContainerAutoLoot.IsSource(anchor,root.Pointer))return false;
  Begin(current,local,true);automaticRoot=root.Pointer;scanner=ScanOpened(anchor,local).GetEnumerator();return true;
 }
 internal static void CancelAutomatic(){if(automatic&&busy)Stop();}
 internal static bool PrepareForReload(){if(busy)Stop();return pending==null&&retired.All(Settled);}
 static void Start(){
  if(!Available){FeatureToasts.Show("范围拾取正在执行，请等待或停止队列。");return;}
  var current=Singleton<GameWorld>.Instance;var local=current?.MainPlayer;
  if(!enabled.Value){status="请先启用范围拾取。";return;}
  if(!RaidClock.Active||current==null||local?.IsYourPlayer!=true||local.HealthController?.IsAlive!=true){status="请进入战局后执行。";FeatureToasts.Show(status);return;}
  if(!float.IsFinite(radius.Value)||radius.Value<=0){status="拾取半径须为有效正数。";return;}
  Begin(current,local,false);jobRadius=radius.Value;scanner=Scan(current,local).GetEnumerator();status="正在扫描范围内物品…";
 }
 static void Stop(){if(!busy)return;scanner?.Dispose();scanner=null;queue.Clear();found.Clear();cancelled=true;if(pending==null)Finish();else status="已停止后续队列，等待当前原生库存事务结束。";}
 static void Finish(){bool auto=automatic;busy=automatic=false;scanner?.Dispose();scanner=null;queue.Clear();found.Clear();if(auto&&taken+skipped+failed==0)return;status=$"{(auto?"容器自动拾取 · ":"")}{(cancelled?"已停止":"拾取完成")}：成功 {taken}，跳过 {skipped}，失败 {failed}。";if(auto)ContainerAutoLoot.Report(status,automaticRoot);if(!auto||taken>0)FeatureToasts.Show(status);RaidLoot.Invalidate();}
 internal static void Tick(GameWorld? current,Player? local){try{
  retired.RemoveAll(Settled);
  if(busy&&(!RaidClock.Active||!Same(current,local))){Reset();return;}
  if(busy&&(automatic?!ContainerAutoLoot.IsCurrent(current,local):!enabled.Value))Stop();
  if(enabled.Value&&!InterfaceMenu.InputBlocked&&key.Value!=KeyCode.None&&Input.GetKeyDown(key.Value))Start();
  if(!busy||current==null||local==null)return;
  if(pending!=null){
   var work=pending;if(work.Task?.IsCompleted==true){work.Done=true;work.Success=!work.Task.IsFaulted&&!work.Task.IsCanceled&&work.Task.Result?.Succeed==true;}
   if(!work.Done||work.Task?.IsCompleted==false){if(Time.unscaledTime-work.Started>30){cancelled=true;queue.Clear();status="库存事务尚未结束；已停止后续队列，等待游戏完成当前操作。";}return;}
   if(work.Completed<0)work.Completed=Time.unscaledTime;
   bool owned=Owned(local,work.Source.Id),present=Valid(work.Source,current,local);long gain=Count(local,work.Template)-work.Before;
   if(ForceLootRules.Confirmed(work.Success,owned,gain,work.Count,present&&work.Source.Item!=null?work.Source.Item.StackObjectsCount:0,present)){
    WarehouseTargets.InventoryChanged();
    taken++;if(present&&work.Source.Item!=null&&work.Source.Item.StackObjectsCount<work.Count)queue.Enqueue(work.Source);
    else if(automatic)ContainerAutoLoot.RecordAttempt(work.Source.Id,work.Source.Root);
   }else if(work.Success&&Time.unscaledTime-work.Completed<.5f)return;else{failed++;if(automatic)ContainerAutoLoot.RecordAttempt(work.Source.Id,work.Source.Root);}
   pending=null;next=Time.unscaledTime+.06f;status=$"正在拾取：成功 {taken}，跳过 {skipped}，失败 {failed}，排队 {queue.Count}。";
  }
  if(cancelled){Finish();return;}
  if(scanner!=null){for(int i=0;i<80;i++){if(scanner.MoveNext()){if(scanner.Current is {} source)found.Add(source);continue;}scanner.Dispose();scanner=null;foreach(var source in found.OrderBy(s=>(Position(s.Anchor)-local.Position).sqrMagnitude))queue.Enqueue(source);found.Clear();status=$"扫描完成，等待拾取 {queue.Count} 项。";break;}return;}
  if(Time.unscaledTime<next)return;
  if(queue.Count==0){Finish();return;}
  var item=queue.Dequeue();if(!Valid(item,current,local)){skipped++;return;}
  if(automatic)WarehouseTargets.InventoryChanged();
  if(automatic&&(!ContainerAutoLoot.CanAttempt(item.Item)||!ContainerAutoLoot.Matches(item.Item))){skipped++;return;}
  var inventory=local.InventoryController?.TryCast<Player.PlayerInventoryController>();if(inventory==null){Stop();return;}
  if(inventory.HasActiveEvents){queue.Enqueue(item);next=Time.unscaledTime+.1f;return;}
  pending=new(item,Count(local,item.Item.StringTemplateId),item.Item.StackObjectsCount);var operation=FindPlacement(item.Item,inventory,local,automatic&&ContainerAutoLoot.AutoPlace);
  if(operation.Succeeded&&automatic){
   long allowed=Math.Min(WarehouseTargets.Allowance(item.Item.StringTemplateId,item.Item.SpawnedInSession),ContainerAutoLoot.QuantityAllowance(item.Item,pending.Before));
   if(allowed<item.Item.StackObjectsCount){
    if(allowed<=0){pending=null;skipped++;return;}
    int amount=checked((int)allowed);
    if(operation.Value.TryCast<MoveResult>() is {} move){
     var split=ItemManipulator.SplitExact(item.Item,amount,move.To,inventory,inventory.Cast<IDatabaseIdGenerator>(),true);
     if(!split.Succeeded){pending=null;skipped++;ContainerAutoLoot.RecordAttempt(item.Id,item.Root);return;}
     operation=new Diz.LanguageExtensions.OperationResult<IItemOperationResult>(split.Value.Cast<IItemOperationResult>());
    }else if(operation.Value.TryCast<TransferResult>() is {} transfer){
     if(transfer.Count>amount){var limited=ItemManipulator.TransferExact(item.Item,amount,transfer.TargetItem,inventory,true);if(!limited.Succeeded){pending=null;skipped++;ContainerAutoLoot.RecordAttempt(item.Id,item.Root);return;}operation=new Diz.LanguageExtensions.OperationResult<IItemOperationResult>(limited.Value.Cast<IItemOperationResult>());}
    }else if(operation.Value.TryCast<MergeResult>() is {} merge){
     var limited=ItemManipulator.TransferExact(item.Item,amount,merge.TargetItem,inventory,true);if(!limited.Succeeded){pending=null;skipped++;ContainerAutoLoot.RecordAttempt(item.Id,item.Root);return;}operation=new Diz.LanguageExtensions.OperationResult<IItemOperationResult>(limited.Value.Cast<IItemOperationResult>());
    }else{pending=null;skipped++;ContainerAutoLoot.RecordAttempt(item.Id,item.Root);return;}
   }
  }
  if(!operation.Succeeded){pending=null;skipped++;if(automatic)ContainerAutoLoot.RecordAttempt(item.Id,item.Root);return;}
  var active=pending;active.Callback=(Action<IResult>)(result=>{active.Success=result.Succeed;active.Error=result.Error??"";active.Done=true;});
  active.Task=inventory.TryRunNetworkTransaction(operation,active.Callback);
 }catch(Exception error){failed++;status="范围拾取："+error.Message;Plugin.Self.Error(error);if(pending!=null){retired.Add(pending);pending=null;}Stop();}}
 static Diz.LanguageExtensions.OperationResult<IItemOperationResult> FindPlacement(Item item,Player.PlayerInventoryController inventory,Player local,bool route){
  CompoundItem? Bag(EquipmentSlot slot)=>local.Profile.Inventory.Equipment.GetSlot(slot)?.ContainedItem?.TryCast<CompoundItem>();
  var targets=new Il2CppSystem.Collections.Generic.List<CompoundItem>();
  if(route){
   var order=ItemManipulator.EMoveItemOrder.TryTransfer|ItemManipulator.EMoveItemOrder.IgnoreItemParent|ItemManipulator.EMoveItemOrder.PrioritizeTargetsOrder;
   var ancestry=new Dictionary<string,int>(StringComparer.Ordinal);string? template=item.StringTemplateId;
   while(!string.IsNullOrEmpty(template)&&!ancestry.ContainsKey(template)){ancestry[template]=ancestry.Count;template=ItemSpawner.ParentTemplate(template);}
   foreach(var bag in AutoPlacementRules.Destinations<Item>(Bag(EquipmentSlot.SecuredContainer),Bag(EquipmentSlot.Backpack),Bag(EquipmentSlot.TacticalVest),Bag(EquipmentSlot.Pockets),GridItems,i=>i.Id.ToString(),i=>i.TryCast<CompoundItem>()?.Grids is {Length:>0},i=>AutoPlacementRules.Specificity(AcceptanceFilters(i),ancestry))){
    if(bag.Pointer==item.Pointer)continue;
    targets.Clear();targets.Add(bag.Cast<CompoundItem>());
    // One simulated destination at a time prevents a merge/equip in a lower
    // priority bag from winning over a free cell in a secure-container case.
    var result=ItemManipulator.QuickFindAppropriatePlace(item,inventory,targets.Cast<Il2CppSystem.Collections.Generic.IEnumerable<CompoundItem>>(),order,true);
    if(result.Succeeded)return result;
   }
   targets.Clear();
  }else foreach(var slot in new[]{EquipmentSlot.Backpack,EquipmentSlot.TacticalVest,EquipmentSlot.Pockets}){var bag=Bag(slot);if(bag?.Grids!=null)targets.Add(bag);}
  return ItemManipulator.QuickFindAppropriatePlace(item,inventory,targets.Cast<Il2CppSystem.Collections.Generic.IEnumerable<CompoundItem>>(),route||targets.Count==0?ItemManipulator.EMoveItemOrder.TryTransfer|ItemManipulator.EMoveItemOrder.IgnoreItemParent:ItemManipulator.EMoveItemOrder.PickUp,true);
 }
 static IEnumerable<IEnumerable<string>> AcceptanceFilters(Item item){
  if(item.TryCast<CompoundItem>()?.Grids is not {} grids)yield break;
  foreach(var grid in grids)if(grid?.Filters is {} filters)foreach(var filter in filters)if(filter?.Filter is {} accepted){var ids=new List<string>();foreach(var id in accepted)ids.Add(id.ToString());yield return ids;}
 }
 internal static void Reset(){ContainerAutoLoot.Reset();scanner?.Dispose();scanner=null;queue.Clear();found.Clear();if(pending!=null){retired.Add(pending);pending=null;}busy=cancelled=automatic=false;world=actor=controller=automaticRoot=IntPtr.Zero;profile="";}
 internal static void Draw(Rect rect){scroll=GUI.BeginScrollView(rect,scroll,new Rect(0,0,rect.width-20,610));DrawBody(new Rect(4,4,rect.width-32,594));GUI.EndScrollView();}
 static void DrawBody(Rect rect){float y=rect.y;InterfaceMenu.Label(new(rect.x,y,rect.width,30),"拾取范围内物品",InterfaceMenu.Accent,20);y+=42;
  float half=(rect.width-12)/2;if(InterfaceMenu.Button(new(rect.x,y,half,34),busy?"正在执行…":"立即拾取"))Start();if(InterfaceMenu.Button(new(rect.x+half+12,y,half,34),"停止后续队列"))Stop();y+=46;
  foreach(var entry in new ConfigEntryBase[]{enabled,radius,key,containers,corpses}){InterfaceMenu.DrawEntry(entry,new(rect.x,y,rect.width,76));y+=84;}
  InterfaceMenu.Paragraph(new(rect.x,y,rect.width,48),status,null,12);
 }
}
