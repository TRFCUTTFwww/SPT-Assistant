using System;
using System.Linq;
using System.IO;
using Mono.Cecil;
using LocalSpt5Esp;

internal static class ExfilSafetyChecks {
 internal static void Run(string sourceRoot){
  int checks=0;
  void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
  var entries=ExfilPolicy.ExpandedEntries(new[]{"original"},"PMC_ENTRY","infiltration");
  Check(entries.SequenceEqual(new[]{"original","PMC_ENTRY","pmc_entry","infiltration"}),"Native lowercase lookup and both local entry aliases remain eligible");
  Check(ExfilPolicy.ExpandedEntries(new[]{"entry"},"entry","entry").SequenceEqual(new[]{"entry"}),"Entry expansion does not duplicate aliases");
  Check(ExfilPolicy.ExpandedEntries(null,null,"").Length==0,"Missing entry aliases add no wildcard");
  Check(ExfilPolicy.SameFaction(false,false)&&!ExfilPolicy.SameFaction(false,true)&&ExfilPolicy.SameFaction(true,true),"Force stays restricted to matching faction");
    Check(ExfilPolicy.EntryAssigned(new[]{"entry"},"ENTRY",1),"Managed eligibility preserves native lower-case entry matching");
  Check(!ExfilPolicy.EntryAssigned(new[]{"other"},"ENTRY",1)&&!ExfilPolicy.EntryAssigned(new[]{"ENTRY"},"ENTRY",1),"Managed eligibility never grants unmatched entry points");
  Check(!ExfilPolicy.EntryAssigned(new[]{"entry"},"entry",0)&&!ExfilPolicy.EntryAssigned(new[]{"entry"},"entry",float.NaN),"Absent and invalid exit chance stays ineligible");
  Check(!ExfilPolicy.EntryAssigned(null,"entry",1)&&!ExfilPolicy.EntryAssigned(new[]{"entry"},null,1),"Missing assignments cannot become wildcard eligibility");
  Check(ExfilPolicy.CanForce(false,false,40,false,false,false),"A loaded PMC exit missed by the random roll can receive force permissions");
  Check(!ExfilPolicy.CanForce(false,true,100,false,false,false)&&!ExfilPolicy.CanForce(true,false,100,false,false,false),"Both cross-faction directions stay blocked");
  Check(!ExfilPolicy.CanForce(false,false,0,false,false,false)&&!ExfilPolicy.CanForce(false,false,float.NaN,false,false,false)&&!ExfilPolicy.CanForce(false,false,float.PositiveInfinity,false,false,false),"Map-disabled and invalid exits are never forced");
  Check(!ExfilPolicy.CanForce(false,false,100,true,false,false)&&!ExfilPolicy.CanForce(false,false,100,false,true,false)&&!ExfilPolicy.CanForce(false,false,100,false,false,true),"Force does not activate secret, vehicle or train lifecycle");
  Check(ExfilPolicy.CanReactivate("NotPresent",0,0,false),"Absent untimed ordinary exits can run native initialization");
  Check(!ExfilPolicy.CanReactivate("Countdown",0,0,false)&&!ExfilPolicy.CanReactivate("Hidden",0,0,false)&&!ExfilPolicy.CanReactivate("Pending",0,0,false),"Running, hidden and pending states are never reinitialized");
  Check(!ExfilPolicy.CanReactivate("NotPresent",1,0,false)&&!ExfilPolicy.CanReactivate("NotPresent",0,30,false)&&!ExfilPolicy.CanReactivate("NotPresent",0,0,true),"Scheduled and switched exits retain native activation");
  Check(!ExfilPolicy.ShouldDisplay(0,"NotPresent"),"Retired Chance=0 extract markers do not label a replacement transit");
  Check(ExfilPolicy.ShouldDisplay(40,"NotPresent")&&ExfilPolicy.ShouldDisplay(0,"Countdown")&&ExfilPolicy.ShouldDisplay(100,"Pending"),"Random absent, running and pending valid exits retain visibility");
  Check(TransitDestinationRules.KnownMapName("laboratory")=="实验室"&&TransitDestinationRules.KnownMapName(" LABORATORY ")=="实验室","Transit destination uses canonical map metadata");
  Check(TransitDestinationRules.KnownMapName("6a294a5b5eb5f9a1700417b7")==null&&TransitDestinationRules.KnownMapName(null)==null,"Opaque IDs and missing destinations do not fabricate map names");
  using var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"));
  var display=core.MainModule.Types.Single(t=>t.Name=="ExfilDisplay");
  var init=display.Methods.Single(m=>m.Name=="Initialize");
  Check(!init.Body.Instructions.Any(i=>i.Operand is TypeReference t&&t.Name=="ExfiltrationController"),"Initialization never discovers or detours native EligiblePoints overloads");
  Check(!display.Methods.Any(m=>m.Name is "EligibleProfile" or "EligibleEntryPoint"),"Native result-array postfixes are removed");
  var local=display.Methods.Single(m=>m.Name=="EligibleForPlayer");
  Check(!local.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="EligiblePoints")&&local.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="MergeEligible"),"Owned HUD queries read assignments without invoking the crashing native Profile overload");
  var unlock=display.Methods.Single(m=>m.Name=="UnlockPoint");
  Check(unlock.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="ExpandedEntries")&&unlock.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="set_EligibleEntryPoints"),"Force permission updates native entry list without result-array hooks");
  var corner=core.MainModule.Types.Single(t=>t.Name=="CornerGameSnapshot").Methods.Single(m=>m.Name=="ReadExits");
  Check(corner.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="EligibleForPlayer"),"Script snapshots use the same local forced-exit query");
    System.Collections.Generic.IEnumerable<MethodDefinition> Methods(TypeDefinition type)=>type.Methods.Concat(type.NestedTypes.SelectMany(Methods));
  Check(!core.MainModule.Types.SelectMany(Methods).Where(method=>method.HasBody).SelectMany(method=>method.Body.Instructions).Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="ExfiltrationController"&&m.Name is ("EligiblePoints" or "SecretEligiblePoints")),"No Assistant method or nested callback invokes native exit-array queries");
  Check(unlock.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="SetInitialStatus"),"Dormant force activation invokes the native initialization path");
  Check(unlock.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="AssignScavIdToPoint"),"Same-faction Scav permissions use the native status and id assignment path");
  var sync=display.Methods.Single(m=>m.Name=="SyncNativeExfilTimers");
  Check(!sync.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name is ("SetTime" or "EligiblePoints" or "SecretEligiblePoints")),"O-list extension never reinitializes the raid HUD or invokes native array queries");
  Check(display.Methods.Single(m=>m.Name=="Restore").Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="RestoreActivations")&&display.Methods.Single(m=>m.Name=="ResetNativeExfilTimers").HasBody,"Force restoration covers activated status and only owned native timer rows");
  Console.WriteLine($"PASS {checks} exfil native-query safety and force-permission checks");
 }
}
