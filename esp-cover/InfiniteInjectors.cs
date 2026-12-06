using System;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace LocalSpt5Esp;

internal static class InfiniteInjectors {
 internal static ConfigEntry<bool> Enabled=null!,FoodEnabled=null!;
 static float nextError;
 [ThreadStatic] static IntPtr protectingItem;

 sealed class MedState(ActiveHealthController.MedEffect effect,Item item){
  internal readonly ActiveHealthController.MedEffect Effect=effect;
  internal readonly Item Item=item;
  internal readonly float Multiplier=effect._itemResourceUsageMultiplier;
  internal readonly MedKitComponent? MedKit=effect._medKit;
  internal readonly FoodDrinkComponent? FoodDrink=effect._foodDrink;
  internal readonly float OriginalHp=effect._medKit?.HpResource??0f,OriginalFood=effect._foodDrink?.HpPercent??0f;
  internal readonly IntPtr PreviousItem=protectingItem;
  internal bool Restored;
 }

 internal static void Initialize(Plugin plugin){
  const string section="56. 修理与耐久";
  Enabled=FeatureConfig.Bind(section,"Infinite injectors","无限注射器",false,"仅本地玩家使用的注射器不消耗剩余使用量；食品与饮料由独立开关控制。");
  FoodEnabled=FeatureConfig.Bind(section,"Infinite food and drinks","无限食品与饮料",false,"仅本地玩家使用的食品与饮料不消耗剩余使用量；保留正常进食、饮用效果，独立于无限注射器。");
  try{
   var medEffectType=typeof(ActiveHealthController.MedEffect);
   if(AccessTools.Method(medEffectType,"RegularUpdate") is {} regularUpdate)
    plugin.Patches.Patch(regularUpdate,
     prefix:new HarmonyMethod(typeof(InfiniteInjectors),nameof(BeforeRegularUpdate)),
     postfix:new HarmonyMethod(typeof(InfiniteInjectors),nameof(AfterRegularUpdate)),
     finalizer:new HarmonyMethod(typeof(InfiniteInjectors),nameof(FinishRegularUpdate)));
   if(AccessTools.Method(medEffectType,"Residue") is {} residue)
    plugin.Patches.Patch(residue,
     prefix:new HarmonyMethod(typeof(InfiniteInjectors),nameof(BeforeResidue)),
     postfix:new HarmonyMethod(typeof(InfiniteInjectors),nameof(AfterResidue)),
     finalizer:new HarmonyMethod(typeof(InfiniteInjectors),nameof(FinishResidue)));
   if(AccessTools.TypeByName("EFT.HealthSystem.MedEffectHelper") is {} helperType
    &&AccessTools.Method(helperType,"RemoveItem",new[]{typeof(Item)}) is {} removeMethod)
    plugin.Patches.Patch(removeMethod,prefix:new HarmonyMethod(typeof(InfiniteInjectors),nameof(BeforeRemoveMedItem)));
   plugin.Log.LogInfo("Consumable protection ready: independent injector and food/drink switches, scoped native MedEffect resource handling");
  }catch(Exception error){plugin.Log.LogError("Consumable protection patch failed: "+error);}
 }

 static ConsumableKind Kind(Item item){
  bool food=item.GetItemComponent<FoodDrinkComponent>()!=null||item.TryCast<FoodDrink>()!=null;
  bool injector=!food&&(item.TryCast<Stimulator>()!=null||ItemCatalog.IsChildOf(item.StringTemplateId,"5448f3a64bdc2d60728b456a"));
  return ConsumableUseRules.Classify(food,injector);
 }
 static bool ShouldProtect(Item? item){
  if(item==null||!RaidClock.Active||(!Enabled.Value&&!FoodEnabled.Value)||!ConsumableUseRules.Selected(Kind(item),Enabled.Value,FoodEnabled.Value))return false;
  var local=Singleton<GameWorld>.Instance?.MainPlayer;
  if(local?.IsYourPlayer!=true||local.HealthController?.IsAlive!=true)return false;
  var equipment=local.Profile?.Inventory?.Equipment;
  if(equipment!=null&&equipment.TryFindItem(item.Id,out var owned)&&owned?.Pointer==item.Pointer)return true;
  return local.HandsController?.Item?.Pointer==item.Pointer;
 }

 static MedState? BeginUse(ActiveHealthController.MedEffect? effect){
  MedState? state=null;
  try{
   var item=effect?.MedItem;if(item==null||!ShouldProtect(item))return null;
   state=new(effect!,item);protectingItem=item.Pointer;
   // Native code shares this field between food and medicine; never leave it zeroed.
   effect!._itemResourceUsageMultiplier=0f;
  }catch(Exception error){Restore(state);Warn(error);return null;}
  return state;
 }
 static void BeforeRegularUpdate(ActiveHealthController.MedEffect __instance,out MedState? __state)=>__state=BeginUse(__instance);
 static void BeforeResidue(ActiveHealthController.MedEffect __instance,out MedState? __state)=>__state=BeginUse(__instance);
 static void AfterRegularUpdate(MedState? __state)=>Restore(__state);
 static void AfterResidue(MedState? __state)=>Restore(__state);
 static void FinishRegularUpdate(MedState? __state)=>Restore(__state);
 static void FinishResidue(MedState? __state)=>Restore(__state);

 static void Restore(MedState? state){
  if(state==null||state.Restored)return;state.Restored=true;
  try{
   state.Effect._itemResourceUsageMultiplier=state.Multiplier;
   bool changed=false;
   if(state.MedKit is {} med){float current=med.HpResource,value=ConsumableUseRules.PreserveResource(state.OriginalHp,current);if(value!=current){med.HpResource=value;changed=true;}}
   if(state.FoodDrink is {} food){float current=food.HpPercent,value=ConsumableUseRules.PreserveResource(state.OriginalFood,current);if(value!=current){food.HpPercent=value;changed=true;}}
   if(changed)state.Item.RaiseRefreshEvent(false,true);
  }catch(Exception error){Warn(error);}
  finally{protectingItem=state.PreviousItem;}
 }
 static bool BeforeRemoveMedItem(Item __0,ref bool __result){
  try{
   if((protectingItem!=IntPtr.Zero&&__0?.Pointer==protectingItem)||ShouldProtect(__0)){__result=false;return false;}
  }catch(Exception error){Warn(error);}
  return true;
 }
 static void Warn(Exception error){
  if(Time.unscaledTime<nextError)return;nextError=Time.unscaledTime+10;
  Plugin.Self.Log.LogWarning("Consumable protection: "+error.Message);
 }
}
