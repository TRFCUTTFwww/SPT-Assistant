using System;
using System.Linq;
using System.IO;
using Mono.Cecil;
using LocalSpt5Esp;

internal static class ExfilSafetyChecks {
 internal static void Run(string sourceRoot){
  int checks=0;
  void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
  Check(ExfilPolicy.SameFaction(false,false)&&!ExfilPolicy.SameFaction(false,true)&&ExfilPolicy.SameFaction(true,true),"Force stays restricted to matching faction");
  Check(ExfilPolicy.MatchingExitFaction(false,true,true)&&ExfilPolicy.MatchingExitFaction(true,true,true)&&!ExfilPolicy.MatchingExitFaction(false,true,false),"SharedExfiltrationPoint (derived from ScavExfiltrationPoint) matches both PMC and Scav while pure Scav stays blocked for PMC");
  Check(ExfilPolicy.CanForceExit(false,true,true,false,100,false,false,false)&&!ExfilPolicy.CanForceExit(false,true,true,true,100,false,false,false),"Non-coop shared exits can be forced for PMC while ScavCooperation exits stay guarded unless solo-coop is active");
  Check(ExfilPolicy.SecretAssigned(false,true,false)&&!ExfilPolicy.SecretAssigned(true,true,false)&&ExfilPolicy.SecretAssigned(true,false,true),"Secret eligibility respects player faction (EligibleForPmc vs EligibleForScav)");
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
  Check(ExfilPolicy.EnsureExitName(null,"  ZB-014  ","fallback")=="ZB-014"&&ExfilPolicy.EnsureExitName(""," ","exit_1")=="exit_1","Unnamed unassigned exits receive a deterministic non-empty timer key");
  Check(ExfilPolicy.ResolveTimerStartTicks(123456L,999999L)==123456L&&ExfilPolicy.ResolveTimerStartTicks(0L,999999L)==999999L,"MaxTime countdown prefers raid start ticks over mid-raid toggle time");
  Check(!ExfilPolicy.ShouldActivateNewTimer(4,1,false)&&ExfilPolicy.ShouldActivateNewTimer(4,1,true)&&ExfilPolicy.ShouldActivateNewTimer(4,4,false),"Single-timer HUD mode hides non-entered newly added rows while showing entered or full-list rows");
  Check(ExfilPolicy.SameLogicalTrigger("Exit A",new(0,0,0),"exit a",new(12,0,0))&&!ExfilPolicy.SameLogicalTrigger("Exit A",new(0,0,0),"Exit A",new(120,0,0)),"Co-located triggers merge while distant same-name triggers remain distinct");
  var occupied=new System.Collections.Generic.List<(float X,float Y,float W,float H)>{(100,200,300,28)};
  Check(ExfilPolicy.TryStackMarkerY(200,28,54,1000,occupied,120,300,out float stacked)&&Math.Abs(stacked-200)>=28,"Overlapping HUD markers stack vertically instead of disappearing");
  Check(!ExfilRequirementRules.CanBypass("UncompleteRequirements",false,false,false,true,false)&&ExfilRequirementRules.CanBypass("UncompleteRequirements",false,false,false,true,true),"Solo co-op toggle selectively bypasses ScavCooperation without opening secret/lever/train gates");
  Check(Math.Abs(ExfilControlRules.ResolveExfiltrationTime(true,0.05f,8f)-0.2f)<.001f&&Math.Abs(ExfilControlRules.ResolveExfiltrationTime(false,1f,8f)-8f)<.001f,"Fast exfil clamps duration safely and restores original when off");
  Check(ExfilControlRules.OppositeCoopSide(false,true)&&ExfilControlRules.OppositeCoopSide(true,false)&&!ExfilControlRules.OppositeCoopSide(false,false),"Co-op AI summon selects opposite faction");
  Check(ExfilControlRules.ResolveRemainingTransitActivateSeconds(120,45.2)==75&&ExfilControlRules.ResolveRemainingTransitActivateSeconds(120,130)==0,"Transit countdown computes remaining seconds accurately");
  var alerts=ExfilDepartureAlertRules.BuildWarnings(2,1,"显卡");
  Check(alerts.Length==3&&ExfilDepartureAlertRules.ShouldToastOnEnter(true,true,false,alerts.Length)&&!ExfilDepartureAlertRules.ShouldToastOnEnter(true,true,true,alerts.Length),"Departure alert summarizes unfinished quests/loot/tracked item and toasts once per zone entry");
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
  Check(unlock.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="Add"&&m.DeclaringType.Name=="HashSet`1"),"Force registers a local permission without replacing the native entry list");
  var corner=core.MainModule.Types.Single(t=>t.Name=="CornerGameSnapshot").Methods.Single(m=>m.Name=="ReadExits");
  Check(corner.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="EligibleForPlayer"),"Script snapshots use the same local forced-exit query");
  System.Collections.Generic.IEnumerable<MethodDefinition> Methods(TypeDefinition type)=>type.Methods.Concat(type.NestedTypes.SelectMany(Methods));
  Check(!core.MainModule.Types.SelectMany(Methods).Where(method=>method.HasBody).SelectMany(method=>method.Body.Instructions).Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="ExfiltrationController"&&m.Name is ("EligiblePoints" or "SecretEligiblePoints")),"No Assistant method or nested callback invokes native exit-array queries");
  Check(!core.MainModule.Types.SelectMany(Methods).Where(method=>method.HasBody).SelectMany(method=>method.Body.Instructions).Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="ExfiltrationPoint"&&m.Name=="set_EligibleEntryPoints"),"No Assistant method can replace or restore the array consumed by native eligibility LINQ");
  var match=display.Methods.Single(m=>m.Name=="BeforeInfiltrationMatch");
  Check(match.ReturnType.FullName=="System.Boolean"&&match.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="get_IsYourPlayer")&&match.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="get_MainPlayer"),"Permission prefix skips the original only for the current local player");
  Check(!match.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name is ("get_EligibleEntryPoints" or "InfiltrationMatch")),"Forced permission does not enter the native array reader recursively");
  Check(match.Body.Instructions.Any(i=>i.Operand is FieldReference f&&f.Name=="retainedExits"),"Turning Force off while standing inside an exit retains InfiltrationMatch until OnTriggerExit completes");
  Check(display.Methods.Single(m=>m.Name=="TryEnterIfInside").Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="Proceed"),"Enabling Force while already inside an unassigned exit collider immediately triggers Proceed");
  var tick=display.Methods.Single(m=>m.Name=="Tick");
  int gameStatus=Array.FindIndex(tick.Body.Instructions.ToArray(),i=>i.Operand is MethodReference m&&m.Name=="get_Status"&&m.DeclaringType.Name=="AbstractGame");
  int eligibility=Array.FindIndex(tick.Body.Instructions.ToArray(),i=>i.Operand is MethodReference m&&m.Name=="EligibleForPlayer");
  Check(gameStatus>=0&&eligibility>gameStatus,"Extraction scanning checks the completed game startup state before reading assignments");
  Check(unlock.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="SetInitialStatus"),"Dormant force activation invokes the native initialization path");
  Check(unlock.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="AssignScavIdToPoint"),"Same-faction Scav permissions use the native status and id assignment path");
  var sync=display.Methods.Single(m=>m.Name=="SyncNativeExfilTimers");
  Check(!sync.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name is ("SetTime" or "EligiblePoints" or "SecretEligiblePoints")),"O-list extension never reinitializes the raid HUD or invokes native array queries");
  Check(sync.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="add_OnStatusChanged")&&display.Methods.Single(m=>m.Name=="RemoveNativeTimer").Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="remove_OnStatusChanged"),"Owned O-list rows subscribe to status changes and detach their handler on removal");
  Check(display.Methods.Single(m=>m.Name=="UpdateOwnedTimer").Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="UpdateExfiltrationUi"),"Owned O-list refresh uses the native availability and countdown calculation");
  Check(display.Methods.Single(m=>m.Name=="Restore").Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="RestoreActivations")&&display.Methods.Single(m=>m.Name=="ResetNativeExfilTimers").HasBody,"Force restoration covers activated status and only owned native timer rows");
  if(core.MainModule.Types.Any(t=>t.Name=="Unity6Mesh")){
   var sticker=core.MainModule.Types.Single(t=>t.Name=="ScopeSticker");
   Check(!sticker.Methods.Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions).Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="Mesh"&&m.Name is ("set_vertices" or "set_uv" or "set_uv2" or "set_colors" or "set_triangles")),"48982 ScopeSticker routes all mesh channel writes through Unity6Mesh");
   Check(sticker.Fields.Any(f=>f.Name=="variantWarmupSupported"),"48982 ScopeSticker guards stripped ShaderVariantCollection.AddVariant_Injected ICall");
  }
  Console.WriteLine($"PASS {checks} exfil native-query safety, bugfix, control and Unity 6 checks");
 }
}
