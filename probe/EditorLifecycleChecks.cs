using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
internal static class EditorLifecycleChecks {
 internal static void Run(string sourceRoot){
  int count=0;void Check(bool value,string message){if(!value)throw new Exception(message);count++;}
  using var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"));
  var types=core.MainModule.Types;
  Check(!types.Any(type=>type.Name.StartsWith("AiPilot",StringComparison.Ordinal)),"Retired AI possession types and their hooks are absent from the compiled client");
  using var admin=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"gear-admin-module/bin/Release/net10.0/LocalGearAdmin.dll"));
  Check(!admin.MainModule.Types.Any(type=>type.Name=="AiPilotExtractionMail"),"Retired AI extraction mail implementation is absent from the server module");
  MethodDefinition Method(string type,string method)=>types.Single(t=>t.Name==type).Methods.Single(m=>m.Name==method);
  bool Calls(MethodDefinition method,string type,string name)=>method.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name==type&&m.Name==name);
  var remove=Method("CorpseRemoval","Remove");
  Check(Calls(remove,"GameWorld","DestroyLoot")&&Calls(remove,"GameWorld","UnregisterPlayer"),"Corpse cleanup preserves native inventory and world unregistration");
  Check(Calls(remove,"Collider","set_enabled")&&Calls(remove,"GameObject","SetActive")&&Calls(remove,"Object","Destroy"),"Corpse cleanup removes interaction colliders and the remaining object");
  int native=remove.Body.Instructions.ToList().FindIndex(i=>i.Operand is MethodReference m&&m.Name=="DestroyLoot");
  int hide=remove.Body.Instructions.ToList().FindIndex(i=>i.Operand is MethodReference m&&m.Name=="SetActive");
  Check(native>=0&&hide>native,"Native corpse notifications run before destroying the interaction shell");
  Check(Calls(remove,"Player","get_IsYourPlayer")&&remove.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="get_IsAlive"),"Cleanup protects the local player and living actors");
  foreach(var pair in new[]{("CorpseCleanup","Clear"),("WorldEditor","Delete"),("WorldEditor","PlaceCorpse"),("CorpseRevival","Complete")})
   Check(Calls(Method(pair.Item1,pair.Item2),"CorpseRemoval","Remove"),pair.Item1+"."+pair.Item2+" shares full corpse removal");
  var highlight=types.Single(t=>t.Name=="EditorTargetHighlight");
  Check(!highlight.Methods.Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions).Any(i=>i.Operand is MethodReference m&&m.Name=="AddComponent"),"Hover highlighting never clones renderers or animation state");
  Check(Calls(Method("EditorTargetHighlight","Apply"),"Renderer","set_sharedMaterials"),"Highlight uses the original renderer and its native LOD");
  Check(Calls(Method("EditorTargetHighlight","Clear"),"Renderer","set_sharedMaterials")&&!Calls(Method("EditorTargetHighlight","Clear"),"Component","get_gameObject"),"Highlight cleanup restores materials without deleting scene targets");
  Console.WriteLine($"PASS {count} corpse lifecycle, editor fan-out and original-renderer highlight checks");
 }
}
