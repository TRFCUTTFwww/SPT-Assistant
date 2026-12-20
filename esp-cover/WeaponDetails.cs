using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class WeaponDetails {
 static string Mode(Weapon.EFireMode mode)=>mode switch{
  Weapon.EFireMode.fullauto=>"全自动",Weapon.EFireMode.single=>"单发",Weapon.EFireMode.semiauto=>"半自动",
  Weapon.EFireMode.doubleaction=>"双动",Weapon.EFireMode.doublet=>"双发齐射",Weapon.EFireMode.burst=>"点射",_=>mode.ToString()
 };
 static WeaponRound Round(Ammo ammo,float velocity){
  var template=ammo.AmmoTemplate;
  return new(ammo.StringTemplateId,LootDisplay.ItemName(ammo,false),Math.Max(1,ammo.StackObjectsCount),ammo.Damage,ammo.PenetrationPower,
   template.ArmorDamage,template.InitialSpeed*(1+velocity),Math.Max(1,Math.Max(template.ProjectileCount,template.buckshotBullets)),ammo.IsUsed);
 }
 internal static WeaponFacts Read(Weapon gun){
  var magazine=gun.GetCurrentMagazine();var cylinder=magazine?.TryCast<CylinderMagazine>();
  var rounds=new List<WeaponRound>();var chambers=new List<WeaponChamber>();var seen=new HashSet<IntPtr>();float velocity=gun.VelocityDelta;
  if(cylinder?.Camoras is {} camoras){
   foreach(var slot in camoras)if(slot?.ContainedItem?.TryCast<Ammo>() is {} ammo&&seen.Add(ammo.Pointer))rounds.Add(Round(ammo,velocity));
  }else if(magazine?.Cartridges?.Items is {} cartridges){
   foreach(var item in cartridges)if(item?.TryCast<Ammo>() is {} ammo&&seen.Add(ammo.Pointer))rounds.Add(Round(ammo,velocity));
  }
  if(gun.Chambers is {} slots)for(int i=0;i<slots.Length;i++){
   var ammo=slots[i]?.ContainedItem?.TryCast<Ammo>();chambers.Add(new(i,ammo==null?null:Round(ammo,velocity)));
  }
  if(cylinder!=null){var active=cylinder.GetActiveCamoraSlot(false)?.ContainedItem?.TryCast<Ammo>();chambers.Add(new(cylinder.CurrentCamoraIndex,active==null?null:Round(active,velocity)));}
  string caliber=EFT.LocalizationExtensions.Localized(gun.AmmoCaliber,EFT.EStringCase.None);
  if(string.IsNullOrWhiteSpace(caliber)||caliber==gun.AmmoCaliber)caliber=ItemCatalog.FormatCaliber(gun.AmmoCaliber);
  return new(gun.StringTemplateId,LootDisplay.ItemName(gun,false),caliber,gun.Repairable?.Durability,gun.Repairable?.MaxDurability,gun.Template.MaxDurability,
   gun.FireRate,gun.SingleFireRate,gun.GetSightingRange(),Mode(gun.SelectedFireMode),gun.WeapFireType.Select(Mode).ToArray(),gun.TotalWeight,gun.ErgonomicsTotal,gun.RecoilTotal,gun.TotalVelocity,
   magazine!=null,cylinder!=null,magazine==null?"":LootDisplay.ItemName(magazine,false),magazine?.Count??0,magazine?.MaxCount??0,WeaponReadoutRules.Group(rounds),chambers.ToArray());
 }
}
