using LocalSpt5Esp;
using Mono.Cecil;
int checks=0;
void Check(bool passed,string message){if(!passed)throw new Exception(message);checks++;Console.WriteLine("PASS "+message);}
Check(RaidRules.TimeOfDay("0","0","0")==0,"midnight is valid");
Check(RaidRules.TimeOfDay("23","59","59")==86399,"last second of the day is valid");
Check(RaidRules.TimeOfDay("12","34","56")==45296,"hours, minutes and seconds retain exact precision");
Check(RaidRules.TimeOfDay("06","07","08")==22028,"zero-padded saved times remain compatible");
foreach(var input in new[]{("24","0","0"),("-1","0","0"),("12.5","0","0"),("12","60","0"),("12","0","60"),("12","0","-1"),("12","0","1.5"),("NaN","0","0"),("","0","0"),("2147483648","0","0")}){
 bool rejected=false;try{RaidRules.TimeOfDay(input.Item1,input.Item2,input.Item3);}catch(ArgumentException){rejected=true;}
 Check(rejected,"out-of-day, fractional and malformed inputs are rejected: "+input);
}
Check(RaidRules.Hms("30","0","0")==108000,"remaining raid duration still supports more than 24 hours");
using var core=AssemblyDefinition.ReadAssembly(args[0]);
MethodReference[] Calls(string type,string method)=>core.MainModule.Types.Single(t=>t.Name==type).Methods.Single(m=>m.Name==method).Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray();
var set=Calls("RaidEnvironment","SetTime");
Check(set.Any(m=>m.Name=="TimeOfDay")&&set.Any(m=>m.Name=="AddSeconds")&&set.Any(m=>m.Name=="ResetForce")&&!set.Any(m=>m.Name=="ChangeSessionTime"),"manual clock editing uses validated seconds on the game date without changing the raid deadline");
Check(Calls("RaidStartClock","FixedSeconds").Any(m=>m.Name=="TimeOfDay")&&Calls("RaidStartClock","Save").Any(m=>m.Name=="TimeOfDay"),"current and next raid clocks share the same time-of-day validation");
Console.WriteLine($"Passed {checks} time-of-day checks.");
namespace LocalSpt5Esp { internal static class ItemSpawnRules { internal static string NormalizeSearch(string value)=>value; } }
