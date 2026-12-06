using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LocalGearMail;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
int count=0;
count+=InRaidChecks.Run();
void Check(bool value,string name){if(!value)throw new Exception(name);count++;}
void Reject(Action action){try{action();}catch(ArgumentException){count++;return;}throw new Exception("Invalid XP was accepted");}
Check(RaidExperienceRules.Read(int.MaxValue)==int.MaxValue,"native integer maximum is editable");
foreach(double value in new[]{-1d,.5,double.NaN,double.PositiveInfinity,(double)int.MaxValue+1})Reject(()=>RaidExperienceRules.Read(value));
int changed=RaidExperienceRules.Total(1000,200,800);
Check(changed==1600,"replace the recorded award by delta");
Check(RaidExperienceRules.Total(changed,800,800)==1600,"repeating an award does not grant it again");
Check(RaidExperienceRules.Total(changed,800,0)==800,"zero removes only this raid's award");
Reject(()=>RaidExperienceRules.Total(int.MaxValue,0,1));Reject(()=>RaidExperienceRules.Total(0,1,0));
Reject(()=>RaidExperienceRules.Level(0,[]));
using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("SPT_GAME_ROOT")??"D:/build","SPT_Runtime/SPT_Data/database/globals.json")));
var costs=doc.RootElement.GetProperty("config").GetProperty("exp").GetProperty("level").GetProperty("exp_table").EnumerateArray().Select(e=>e.GetProperty("exp").GetInt32()).ToArray();
var globals=(GlobalTable)Activator.CreateInstance(typeof(GlobalTable))!;
object Child(object target,string key){var p=target.GetType().GetProperty(key)!;var value=Activator.CreateInstance(p.PropertyType)!;p.SetValue(target,value);return value;}
var config=Child(globals,"Configuration");var exp=Child(config,"Exp");var level=Child(exp,"Level");
level.GetType().GetProperty("ExperienceTable")!.SetValue(level,costs.Select(c=>new ExperienceTable{Experience=c}).ToArray());
var native=(ProfileHelper)RuntimeHelpers.GetUninitializedObject(typeof(ProfileHelper));
typeof(ProfileHelper).GetField("<globalTable>P",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(native,globals);
long sum=0;
foreach(int cost in costs){sum+=cost;if(sum>int.MaxValue)break;foreach(int xp in new[]{Math.Max(0,(int)sum-1),(int)sum,(int)Math.Min(int.MaxValue,sum+1)})Check(RaidExperienceRules.Level(xp,costs)==native.GetLevelFromExperience(xp),"match native level boundary at "+xp);}
Check(RaidExperienceRules.Level(int.MaxValue,costs)==native.GetLevelFromExperience(int.MaxValue),"match native maximum XP level");
Console.WriteLine($"PASS {count} raid XP checks, including every installed native level boundary.");
