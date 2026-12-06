using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LocalSpt5Esp;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class ConsumableUseChecks {
 internal static void Run(string sourceRoot,string gameRoot){
  int count=0;
  void Check(bool ok,string message){if(!ok)throw new Exception(message);count++;Console.WriteLine("PASS "+message);}
  Check(ConsumableUseRules.Classify(true,true)==ConsumableKind.FoodDrink,"food identity takes priority even when a mod also reports injector identity");
  Check(ConsumableUseRules.Classify(false,true)==ConsumableKind.Injector&&ConsumableUseRules.Classify(false,false)==ConsumableKind.Other,"injectors and ordinary medical items remain distinct");
  foreach(bool injectors in new[]{false,true})foreach(bool food in new[]{false,true}){
   Check(ConsumableUseRules.Selected(ConsumableKind.Injector,injectors,food)==injectors&&ConsumableUseRules.Selected(ConsumableKind.FoodDrink,injectors,food)==food&&!ConsumableUseRules.Selected(ConsumableKind.Other,injectors,food),$"independent switch matrix: injectors={injectors}, food/drinks={food}");
  }
  Check(ConsumableUseRules.PreserveResource(50,25)==50&&ConsumableUseRules.PreserveResource(1,0)==1&&ConsumableUseRules.PreserveResource(.25f,0)==.25f,"partial, single-use and fractional resources retain their actual positive starting amount");
  Check(ConsumableUseRules.PreserveResource(0,0)==0&&ConsumableUseRules.PreserveResource(-1,0)==0,"empty or invalid resources are never refilled to an invented minimum");
  Check(ConsumableUseRules.PreserveResource(10,20)==20&&ConsumableUseRules.PreserveResource(10,10)==10,"unchanged resources and native increases remain intact");
  Check(float.IsNaN(ConsumableUseRules.PreserveResource(float.NaN,0))==false&&float.IsNaN(ConsumableUseRules.PreserveResource(1,float.NaN))&&ConsumableUseRules.PreserveResource(float.PositiveInfinity,0)==0,"nonfinite resource snapshots never inject invalid values");
  Check(ConsumableUseRules.PreserveResource(float.MaxValue,1)==float.MaxValue,"valid resources have no added artificial ceiling");
  using(var data=JsonDocument.Parse(File.ReadAllText(Path.Combine(gameRoot,"SPT_Runtime/SPT_Data/database/templates/items.json")))){
   var all=data.RootElement;
   bool ChildOf(string id,string parent){var seen=new HashSet<string>(StringComparer.Ordinal);while(seen.Add(id)){if(id==parent)return true;if(!all.TryGetProperty(id,out var item)||!item.TryGetProperty("_parent",out var next))break;id=next.GetString()??"";}return false;}
   var actual=all.EnumerateObject().Where(p=>p.Value.TryGetProperty("_type",out var type)&&type.GetString()=="Item").ToArray();
   var foods=actual.Where(p=>ChildOf(p.Name,"543be6674bdc2df1348b4569")).ToArray();
   var needles=actual.Where(p=>ChildOf(p.Name,"5448f3a64bdc2d60728b456a")).ToArray();
   Check(foods.Length>0&&needles.Length>0&&foods.All(p=>!ChildOf(p.Name,"5448f3a64bdc2d60728b456a")),"installed food/drink and injector template families are disjoint");
   var foodBuffs=foods.Where(p=>p.Value.GetProperty("_props").TryGetProperty("StimulatorBuffs",out var buffs)&&!string.IsNullOrWhiteSpace(buffs.GetString())).ToArray();
   Check(foodBuffs.Length>0&&foodBuffs.All(p=>!ConsumableUseRules.Selected(ConsumableUseRules.Classify(true,true),true,false)),"food with stimulator buffs still consumes normally when only infinite injectors is on");
   Check(foods.All(p=>ConsumableUseRules.Selected(ConsumableUseRules.Classify(true,false),false,true))&&needles.All(p=>!ConsumableUseRules.Selected(ConsumableUseRules.Classify(false,true),false,true)),"food-only mode covers all installed food/drinks while excluding every injector");
   Console.WriteLine($"Catalog: {foods.Length} food/drinks ({foodBuffs.Length} with buffs), {needles.Length} injectors.");
  }
  using(var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"))){
   MethodReference[] Calls(MethodDefinition method)=>method.HasBody?method.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray():Array.Empty<MethodReference>();
   var type=core.MainModule.Types.Single(t=>t.Name=="InfiniteInjectors");
   MethodDefinition Method(string name)=>type.Methods.Single(m=>m.Name==name);
   var init=Method("Initialize");var strings=init.Body.Instructions.Where(i=>i.OpCode.Code==Code.Ldstr).Select(i=>(string)i.Operand).ToArray();
   Check(strings.Contains("Infinite injectors")&&strings.Contains("Infinite food and drinks")&&new[]{"Enabled","FoodEnabled"}.All(name=>type.Fields.Any(f=>f.Name==name)),"legacy injector key remains compatible and food has its own bound config entry");
   bool DefaultOff(string key){var instructions=init.Body.Instructions;int index=instructions.ToList().FindIndex(i=>i.OpCode.Code==Code.Ldstr&&(string)i.Operand==key);return index>=0&&instructions.Skip(index+1).TakeWhile(i=>i.Operand is not MethodReference method||method.Name!="Bind").Any(i=>i.OpCode.Code==Code.Ldc_I4_0);}
   Check(DefaultOff("Infinite food and drinks")&&DefaultOff("Infinite injectors"),"food defaults off independently and does not inherit the saved injector switch");
   Check(!strings.Contains("GetItemResourceUsageMultiplier")&&!type.Methods.Any(m=>m.Name=="AfterResourceMultiplier"),"no shared perk multiplier hook can globally make food free");
   var kindCalls=Calls(Method("Kind"));
   Check(kindCalls.OfType<GenericInstanceMethod>().Any(m=>m.Name=="GetItemComponent"&&m.GenericArguments.Any(a=>a.Name=="FoodDrinkComponent"))&&kindCalls.Any(m=>m.Name=="Classify")&&!kindCalls.OfType<GenericInstanceMethod>().Any(m=>m.GenericArguments.Any(a=>a.Name=="StimulatorBuffsComponent")),"native classification checks food resources explicitly and never treats buffs as injector identity");
   var protection=Calls(Method("ShouldProtect"));
   Check(protection.Any(m=>m.Name=="Selected")&&protection.Any(m=>m.Name=="get_Active")&&protection.Any(m=>m.Name=="get_IsYourPlayer")&&protection.Any(m=>m.Name=="get_IsAlive")&&protection.Any(m=>m.Name=="TryFindItem")&&protection.Any(m=>m.Name=="get_HandsController"),"both switches retain raid, living local player and exact inventory/hand ownership guards");
   foreach(var name in new[]{"BeforeRegularUpdate","BeforeResidue"})Check(Calls(Method(name)).Any(m=>m.Name=="BeginUse"),name+" creates its own scoped native resource override");
   foreach(var name in new[]{"AfterRegularUpdate","AfterResidue","FinishRegularUpdate","FinishResidue"})Check(Calls(Method(name)).Any(m=>m.Name=="Restore"),name+" restores the original multiplier and protection context");
   var restore=Method("Restore");var restoreCalls=Calls(restore);var fields=restore.Body.Instructions.Select(i=>i.Operand).OfType<FieldReference>().ToArray();
   Check(restoreCalls.Any(m=>m.Name=="set__itemResourceUsageMultiplier")&&fields.Any(f=>f.Name=="Multiplier")&&fields.Any(f=>f.Name=="Restored")&&fields.Any(f=>f.Name=="PreviousItem")&&restore.Body.ExceptionHandlers.Any(h=>h.HandlerType==ExceptionHandlerType.Finally),"restoration is idempotent, restores the saved multiplier and unwinds nested protection even on exceptions");
   Check(restoreCalls.Any(m=>m.DeclaringType.Name=="ConsumableUseRules"&&m.Name=="PreserveResource")&&restoreCalls.Any(m=>m.Name=="set_HpPercent")&&restoreCalls.Any(m=>m.Name=="set_HpResource"),"both food and injector resources use the tested preservation policy");
   Check(Calls(Method("BeforeRemoveMedItem")).Any(m=>m.Name=="ShouldProtect")&&strings.Contains("RemoveItem"),"single-use removal consults the same independent item policy");
   var armor=core.MainModule.Types.Single(t=>t.Name=="ArmorCare");
   Check(armor.Methods.Single(m=>m.Name=="DrawBody").Body.Instructions.Select(i=>i.Operand).OfType<FieldReference>().Any(f=>f.DeclaringType.Name=="InfiniteInjectors"&&f.Name=="FoodEnabled"),"the repair/durability page exposes the separate food/drink checkbox");
  }
  using(var native=AssemblyDefinition.ReadAssembly(Path.Combine(gameRoot,"BepInEx/interop/Assembly-CSharp.dll"))){
   var effect=native.MainModule.GetTypes().Single(t=>t.FullName=="EFT.HealthSystem.ActiveHealthController/MedEffect");
   Check(effect.Methods.Any(m=>m.Name=="RegularUpdate"&&m.Parameters.Count==1)&&effect.Methods.Any(m=>m.Name=="Residue"&&m.Parameters.Count==0)&&effect.Properties.Any(p=>p.Name=="_itemResourceUsageMultiplier"&&p.SetMethod!=null)&&effect.Properties.Any(p=>p.Name=="_foodDrink"),"installed 48982 native MedEffect supports scoped multiplier and food resource access");
   var helper=native.MainModule.Types.Single(t=>t.FullName=="EFT.HealthSystem.MedEffectHelper");
   Check(helper.Methods.Any(m=>m.Name=="RemoveItem"&&m.IsStatic&&m.ReturnType.FullName=="System.Boolean"&&m.Parameters.Count==1&&m.Parameters[0].ParameterType.Name=="Item"),"installed native single-use removal signature still matches the protection hook");
  }
  Console.WriteLine($"PASS {count} independent consumable checks");
 }
}
