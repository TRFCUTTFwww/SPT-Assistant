using System;
namespace LocalSpt5Esp;

internal enum ConsumableKind { Other,Injector,FoodDrink }
internal static class ConsumableUseRules {
 internal static ConsumableKind Classify(bool foodDrink,bool injector)=>foodDrink?ConsumableKind.FoodDrink:injector?ConsumableKind.Injector:ConsumableKind.Other;
 internal static bool Selected(ConsumableKind kind,bool injectors,bool foodDrink)=>kind switch{ConsumableKind.Injector=>injectors,ConsumableKind.FoodDrink=>foodDrink,_=>false};
 internal static float PreserveResource(float before,float after)=>float.IsFinite(before)&&before>0f&&float.IsFinite(after)&&after<before?before:after;
}
