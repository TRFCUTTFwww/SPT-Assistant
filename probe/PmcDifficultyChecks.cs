using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
internal static class PmcDifficultyChecks {
 internal static void Run(string root){
  int checks=0;void Check(bool v,string label){if(!v)throw new Exception(label);checks++;}
  using var core=ModuleDefinition.ReadModule(Path.Combine(root,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"));
  var pool=core.Types.Single(t=>t.Name=="AiWarmProfilePool");
  foreach(string name in new[]{"seedsByRole","roleCursors"}){
   var dictionary=(GenericInstanceType)pool.Fields.Single(f=>f.Name==name).FieldType;var key=(GenericInstanceType)dictionary.GenericArguments[0];
   Check(key.ElementType.FullName=="System.ValueTuple`2"&&key.GenericArguments[0].FullName=="System.String"&&key.GenericArguments[1].FullName=="System.Int32","warm seeds and cursors must isolate role AND difficulty");
  }
  MethodReference[] Calls(TypeDefinition type,string name)=>type.Methods.Single(m=>m.Name==name).Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray();
  foreach(string name in new[]{"EnqueueWarm","TickBackgroundWarm","CompleteWarmSeed","TryCreateInstantBatch"})Check(Calls(pool,name).Where(m=>m.Name=="ReadySeedCount").All(m=>m.Parameters.Count==2)&&Calls(pool,name).Any(m=>m.Name=="ReadySeedCount"),"difficulty must reach every warm ready-count lookup: "+name);
  Check(Calls(pool,"EnqueueWarm").Count(m=>m.Name=="get_Difficulty")>=2,"active and queued warm requests cannot merge across difficulties");
  Check(Calls(pool,"StoreWarmSeed").Any(m=>m.Name=="get_BotDifficulty")&&Calls(pool,"HarvestRaidDonors").Count(m=>m.Name=="get_BotDifficulty")>=2,"stored and harvested equipment donors must retain their actual native difficulty");
  var spawn=core.Types.Single(t=>t.Name=="AiSpawnService");Check(Calls(spawn,"Tick").Any(m=>m.Name=="get_BotDifficulty")&&Calls(pool,"TickBackgroundWarm").Any(m=>m.Name=="get_BotDifficulty"),"cold and background backend responses must be checked before use");
  var ui=File.ReadAllText(Path.Combine(root,"esp-cover/WorldEditor.UI.cs"));Check(ui.Contains("names.Length")&&ui.Contains("difficulty==d")&&ui.Contains("difficulty=d"),"editor exposes all four explicit difficulty choices");
  Console.WriteLine($"PASS {checks} compiled PMC difficulty/cache/queue/donor/backend/editor contracts (gameplay acceptance remains manual)");
 }
}
