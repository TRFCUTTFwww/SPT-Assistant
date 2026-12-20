using EFT;
using EFT.InventoryLogic;
namespace LocalSpt5Esp;

internal static class WeaponInspection {
 internal static Weapon? Current(Player? player){
  if(!RaidClock.Active||player?.HealthController?.IsAlive!=true||player.HandsController?.TryCast<Player.FirearmController>() is not {} controller)return null;
  var operation=controller.CurrentOperation;
  bool examining=operation?.TryCast<Player.FirearmController.UtilityOperation>()?._utilityOperationType==Player.FirearmController.UtilityOperation.EUtilityType.ExamineWeapon||
   operation?.TryCast<Player.FirearmController.LauncherUtilityOperation>()?._utilityOperationType==Player.FirearmController.UtilityOperation.EUtilityType.ExamineWeapon;
  return examining?controller.Item:null;
 }
}
