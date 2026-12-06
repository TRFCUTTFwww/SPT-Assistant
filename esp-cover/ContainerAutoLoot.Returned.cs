using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;

namespace LocalSpt5Esp;

internal static partial class ContainerAutoLoot {
 static readonly HashSet<string> returnedItems=new(StringComparer.Ordinal);
 static IntPtr returnedWorld,returnedActor,returnedController;

 static void InitializeReturns(Plugin plugin){
  foreach(var type in new[]{typeof(MoveResult),typeof(SplitResult),typeof(TransferResult),typeof(MergeResult),typeof(RemoveResult)})
   plugin.Patches.Patch(AccessTools.DeclaredMethod(type,"RaiseEvents"),prefix:new HarmonyMethod(typeof(ContainerAutoLoot),nameof(Returned)));
 }
 // This memory belongs to the raid and player, independently of the open loot panel.
 static bool RefreshReturnContext(GameWorld? current,Player? local){
  bool active=RaidClock.Active&&current!=null&&local?.IsYourPlayer==true&&local.HealthController?.IsAlive==true&&local.InventoryController!=null;
  IntPtr nextWorld=active?current!.Pointer:IntPtr.Zero,nextActor=active?local!.Pointer:IntPtr.Zero,nextController=active?local!.InventoryController!.Pointer:IntPtr.Zero;
  if(nextWorld!=returnedWorld||nextActor!=returnedActor||nextController!=returnedController){
   returnedItems.Clear();returnedWorld=nextWorld;returnedActor=nextActor;returnedController=nextController;
  }
  return active;
 }
 static void Returned(Il2CppSystem.Object __instance,IItemOwner __0,CommandStatus __1){try{
  if(__1!=CommandStatus.Succeed)return;
  var current=Singleton<GameWorld>.Instance;var local=current?.MainPlayer;
  if(!RefreshReturnContext(current,local)||__0?.Pointer!=returnedController)return;
  WarehouseTargets.InventoryChanged();
  var operation=__instance.TryCast<IItemOperationResult>();var from=operation?.From;
  if(from==null||ContainerExtensions.GetOwnerOrNull(from)?.Pointer!=returnedController)return;
  // Splitting creates a new item; a merge must protect the destination stack's identity.
  var item=__instance.TryCast<ITransferOrMergeResult>()?.TargetItem??operation!.ResultItem;var address=item?.CurrentAddress;
  if(address==null)return;
  var destination=ContainerExtensions.GetOwnerOrNull(address);
  if(destination==null||destination.Pointer==returnedController)return;
  returnedItems.Add(item!.Id.ToString());
 }catch(Exception error){Plugin.Self.Error(error);}}
 internal static bool ProtectEditorItem(Item item){
  var current=Singleton<GameWorld>.Instance;if(!RefreshReturnContext(current,current?.MainPlayer))return false;
  return item.GetAllItems().Any(WasReturned);
 }
 static bool WasReturned(Item item){
  var seen=new HashSet<IntPtr>();
  for(Item? current=item;current!=null&&seen.Add(current.Pointer);current=current.CurrentAddress?.Container?.ParentItem)
   if(returnedItems.Contains(current.Id.ToString()))return true;
  return false;
 }
}
