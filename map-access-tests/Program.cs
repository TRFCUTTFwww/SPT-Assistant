using System.Text.Json;
using LocalSpt5Esp;
using Mono.Cecil;
using Location=JsonType.LocationSettings.Location;
int count=0;
void Check(bool value,string reason){if(!value)throw new Exception(reason);count++;}
string game=Environment.GetEnvironmentVariable("SPT_GAME_ROOT")??"D:/build";
var locations=Directory.GetFiles(Path.Combine(game,"SPT_Runtime/SPT_Data/database/locations"),"base.json",SearchOption.AllDirectories).Where(p=>Path.GetFileName(Path.GetDirectoryName(p))!="locations").ToArray();
foreach(string file in locations){
 var location=JsonSerializer.Deserialize<Location>(File.ReadAllText(file))!;
 string original=JsonSerializer.Serialize(location);var access=location.access;
 var state=new MapAccessLocation(location);bool enabled=location.Enabled;
 state.Apply(false,false);Check(JsonSerializer.Serialize(location)==original,"disabled features preserve "+file);
 state.Apply(true,false);
 Check(location.Enabled==enabled,"unrestricted entry does not enable unfinished maps: "+file);
 if(enabled)Check(location.access==null&&!location.Locked&&!location.LockedByQuest&&!location.HiddenWhenLockedByQuest&&!location.DisabledForScav&&location.RequiredPlayerLevelMin==0&&location.RequiredPlayerLevelMax==int.MaxValue,"all original entry restrictions removed: "+file);
 state.Apply(false,false);Check(JsonSerializer.Serialize(location)==original&&ReferenceEquals(access,location.access),"toggle off restores exact original requirements: "+file);
 state.Apply(false,true);
 if(state.Labyrinth){
  Check(location.Enabled&&!location.Locked&&!location.LockedByQuest&&!location.HiddenWhenLockedByQuest,"labyrinth becomes selectable");
  Check(ReferenceEquals(access,location.access),"direct selection preserves item requirements when unrestricted is off");
  Check(location.ForceOfflineRaidInPVE&&!location.ForceOnlineRaidInPVE&&location.SavageForceOfflineRaidInPVE&&!location.SavageForceOnlineRaidInPVE,"PMC and Scav use the local raid pipeline");
 }else Check(JsonSerializer.Serialize(location)==original,"direct labyrinth does not affect other maps: "+file);
 state.Apply(true,true);
 if(state.Labyrinth)Check(location.Enabled&&location.access==null,"direct labyrinth and unrestricted compose");
 state.Restore();Check(JsonSerializer.Serialize(location)==original,"module unload restores native fields: "+file);
 state.Apply(true,true);state.Apply(true,true);state.Restore();Check(JsonSerializer.Serialize(location)==original,"repeated refresh never overwrites baseline: "+file);
}
var synthetic=new Location{Id="LaByRiNtH",Enabled=false,Locked=true,LockedByQuest=true,HiddenWhenLockedByQuest=true,RequiredPlayerLevelMin=20,RequiredPlayerLevelMax=50,DisabledForScav=true,access=new()};
string before=JsonSerializer.Serialize(synthetic);var syntheticState=new MapAccessLocation(synthetic);syntheticState.Apply(true,true);
Check(synthetic.Enabled&&synthetic.access==null&&!synthetic.DisabledForScav,"case-insensitive labyrinth ID and Scav access");
syntheticState.Apply(true,false);Check(!synthetic.Enabled,"turning off direct selection disables labyrinth while unrestricted remains on");
syntheticState.Restore();Check(JsonSerializer.Serialize(synthetic)==before,"all synthetic locks restored");
using var native=AssemblyDefinition.ReadAssembly(Path.Combine(game,"BepInEx/interop/Assembly-CSharp.dll"));
IEnumerable<TypeDefinition> Flatten(IEnumerable<TypeDefinition> types){foreach(var t in types){yield return t;foreach(var n in Flatten(t.NestedTypes))yield return n;}}
var types=Flatten(native.MainModule.Types).ToDictionary(t=>t.FullName);
var nativeLocation=types["JsonType.LocationSettings/Location"];
foreach(var property in typeof(Location).GetProperties())Check(nativeLocation.Properties.Any(p=>p.Name==property.Name&&p.GetMethod!=null&&p.SetMethod!=null),"installed native location property: "+property.Name);
var selection=types["EFT.UI.Matchmaker.MatchMakerSelectionLocationScreen"];
Check(selection.Methods.Any(m=>m.Name=="RebuildLocationViews"&&m.Parameters.Count==4&&m.Parameters[0].ParameterType.FullName=="JsonType.LocationSettings"),"installed map rebuild hook contract");
Check(selection.Methods.Any(m=>m.Name=="DisplayLocation"&&m.ReturnType.FullName=="System.Boolean"&&m.Parameters.Count==1),"installed visibility hook contract");
Check(types["EFT.MatchmakerOperation"].Methods.Any(m=>m.Name=="LocationKeyCheck"&&m.ReturnType.FullName=="System.Boolean"&&m.Parameters.Count==0),"installed entry check hook contract");
Check(types["EFT.RaidSettings"].Properties.Any(p=>p.Name=="KeyId"&&p.SetMethod!=null),"native selected entry item can be cleared");
Console.WriteLine($"PASS {count} map access checks using {locations.Length} installed location fixtures and native hook contracts.");
