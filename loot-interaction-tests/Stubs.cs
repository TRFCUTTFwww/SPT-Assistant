using System.Reflection;
namespace Il2CppSystem {
 public class Object {
  static long sequence;public IntPtr Pointer {get;set;}=new(Interlocked.Increment(ref sequence));
  public T? TryCast<T>() where T:class=>this as T;
 }
}
namespace Comfort.Common {public static class Singleton<T> {public static T? Instance;}}
namespace UnityEngine {public static class Time {public static float unscaledTime;}}
namespace BepInEx.Configuration {public class ConfigEntry<T>(T value){public T Value=value;}}
namespace HarmonyLib {
 public sealed class HarmonyMethod(Type type,string name){public Type Type=type;public string Name=name;}
 public static class AccessTools {
  public static MethodInfo? DeclaredMethod(Type type,string name)=>type.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly);
  public static MethodInfo? Method(Type type,string name)=>type.GetMethod(name);
 }
 public sealed class Patcher {
  public readonly List<MethodInfo> Hooks=new();
  public void Patch(MethodInfo? method,HarmonyMethod? prefix=null,HarmonyMethod? postfix=null){if(method==null)throw new Exception("Missing patch target");Hooks.Add(method);}
 }
}
namespace EFT.InventoryLogic {
 public enum CommandStatus {Begin,Succeed,Failed}
 public interface IItemOwner {IntPtr Pointer {get;}}
 public class ItemController:Il2CppSystem.Object,IItemOwner {}
 public class Container {public Item? ParentItem;}
 public class ItemAddress(IItemOwner? owner,Item? parent=null){public IItemOwner? Owner=owner;public Container Container=new(){ParentItem=parent};}
 public static class ContainerExtensions {public static IItemOwner? GetOwnerOrNull(ItemAddress address)=>address.Owner;}
 public class Item(string id):Il2CppSystem.Object {
  public string Id=id,StringTemplateId=id,Name=id;public int StackObjectsCount=1;public ItemAddress? CurrentAddress;public Il2CppSystem.Object? Template;
  public IEnumerable<Item> GetAllItems()=>new[]{this};
 }
 public sealed class StackSlot {public List<Item?> Items=new();}
 public sealed class AmmoBox(string id):Item(id){public StackSlot? Cartridges=new();}
 public sealed class AmmoTemplate:Il2CppSystem.Object {
  public string Caliber="Caliber545x39";public int Damage=45,PenetrationPower=40,ArmorDamage=55,buckshotBullets=1,ProjectileCount=1;public float InitialSpeed=880;
 }
 public interface IItemOperationResult {ItemAddress? From {get;}Item? ResultItem {get;}}
 public interface ITransferOrMergeResult {Item? TargetItem {get;}}
 public class Operation(ItemAddress? from,Item? result):Il2CppSystem.Object,IItemOperationResult {public ItemAddress? From {get;}=from;public Item? ResultItem {get;}=result;}
 public sealed class MoveResult(ItemAddress? from,Item? result):Operation(from,result){public void RaiseEvents(IItemOwner owner,CommandStatus status){}}
 public sealed class SplitResult(ItemAddress? from,Item? result):Operation(from,result){public void RaiseEvents(IItemOwner owner,CommandStatus status){}}
 public sealed class RemoveResult(ItemAddress? from,Item? result):Operation(from,result){public void RaiseEvents(IItemOwner owner,CommandStatus status){}}
 public sealed class TransferResult(ItemAddress? from,Item? source,Item? target):Operation(from,source),ITransferOrMergeResult {public Item? TargetItem {get;}=target;public void RaiseEvents(IItemOwner owner,CommandStatus status){}}
 public sealed class MergeResult(ItemAddress? from,Item? source,Item? target):Operation(from,source),ITransferOrMergeResult {public Item? TargetItem {get;}=target;public void RaiseEvents(IItemOwner owner,CommandStatus status){}}
}
namespace EFT {
 public sealed class HealthController {public bool IsAlive=true;}
 public sealed class Player:Il2CppSystem.Object {public bool IsYourPlayer=true;public HealthController? HealthController=new();public InventoryLogic.ItemController? InventoryController=new();}
 public sealed class GameWorld:Il2CppSystem.Object {public Player? MainPlayer=new();}
 public enum EStringCase {None}
 public static class LocalizationExtensions {public static string Localized(string text,EStringCase casing)=>text;}
}
namespace EFT.UI {
 public sealed class Text {public string text="Original description";}
 public sealed class ItemInfoWindowLabels {public Text? _description=new();public int Writes;public void SetDescriptionText(string value){_description!.text=value;Writes++;}}
 public sealed class ItemSpecificationPanel:Il2CppSystem.Object {
  public InventoryLogic.Item? _item;public ItemInfoWindowLabels? _itemLabels=new();public bool Examined=true;
  public void UpdateInfoWindowParameters(){}public void Update(){}public void Close(){}
 }
}
namespace LocalSpt5Esp {
 internal sealed class Plugin {internal static readonly Plugin Self=new();internal readonly HarmonyLib.Patcher Patches=new();internal readonly List<Exception> Errors=new();internal void Error(Exception error)=>Errors.Add(error);}
 internal static class FeatureConfig {
  internal static BepInEx.Configuration.ConfigEntry<bool>? AmmoSwitch;
  internal static BepInEx.Configuration.ConfigEntry<T> Bind<T>(string section,string key,string name,T value,string help=""){
   var result=new BepInEx.Configuration.ConfigEntry<T>(value);if(result is BepInEx.Configuration.ConfigEntry<bool> toggle)AmmoSwitch=toggle;return result;
  }
 }
 internal static class RaidClock {internal static bool Active=true;}
 internal static class WarehouseTargets {internal static void InventoryChanged(){}}
 internal static class I18n {internal static bool English;internal static string Text(string value)=>English&&value=="内含子弹"?"Contained ammunition":value;}
 internal static class LootDisplay {internal static string ItemName(EFT.InventoryLogic.Item item,bool shortName)=>item.Name;}
 internal static class ItemCatalog {internal static string FormatCaliber(string value)=>value=="Caliber545x39"?"5.45×39 mm":value;}
 internal static partial class ContainerAutoLoot {
  internal static void InitTest()=>InitializeReturns(Plugin.Self);
  internal static bool TrackTest(EFT.GameWorld? world)=>RefreshReturnContext(world,world?.MainPlayer);
  internal static void ReturnTest(EFT.InventoryLogic.Operation operation,EFT.InventoryLogic.IItemOwner owner,EFT.InventoryLogic.CommandStatus status=EFT.InventoryLogic.CommandStatus.Succeed)=>Returned(operation,owner,status);
  internal static bool ExcludedTest(EFT.InventoryLogic.Item item)=>WasReturned(item);
 }
}
