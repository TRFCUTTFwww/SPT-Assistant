using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;
using HarmonyLib;
using LocalGearMail;
using LocalSpt.WorldEditing;
using LocalSpt5Esp;

if(args.Length==2&&args[0]=="--installed-base"){
 Console.WriteLine("Loaded base: "+AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1])).Location);
 ServerChecks.Installed();
}else{PureChecks.Run();ServerChecks.Source();}

static class Verify {
 internal static int Count;
 internal static void RemoveTemp(string folder){string target=Path.GetFullPath(folder),temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;if(!target.StartsWith(temp+"assistant-",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected test directory");if(Directory.Exists(target))Directory.Delete(target,true);}
 internal static void That(bool value,string message){if(!value)throw new Exception(message);Count++;Console.WriteLine("PASS "+message);}
 internal static void Reject(Action action,string message){try{action();}catch(ArgumentException){That(true,message);return;}throw new Exception(message);}
}
static class PureChecks {
 internal static void Run(){
  var templates=ContainerAutoLootRules.Templates(string.Join(',',Enumerable.Range(0,20001).Select(i=>i.ToString("x24"))));
  var reloaded=ContainerAutoLootRules.Templates(string.Join(',',templates));
  Verify.That(reloaded.Count==20001&&reloaded.Contains(20000.ToString("x24")),"20,001 pickup IDs persist including final item");
  Verify.That(ContainerAutoLootRules.Matches(20000.ToString("x24"),0,false,false,0,reloaded),"last custom item matches with value selection disabled");
  for(int count=1;count<=20001;count=count*10+1){
   var range=VisibleListRows.At((count-1)*60,180,60,count);
   Verify.That(range.First>=0&&range.First<count&&range.End==count,"virtual list reaches final row of "+count);
  }
  Verify.That(VisibleListRows.At(float.MaxValue,180,60,20001)==(20001,20001),"huge scroll avoids integer overflow");
  Verify.That(ChatCommandSyntax.Integer("1000001",1,int.MaxValue)==1000001&&ChatCommandSyntax.Single("1e20",0,float.MaxValue)==1e20f,"large counts and float inputs retain supplied values");
  Verify.Reject(()=>ChatCommandSyntax.Integer("2147483648",1,int.MaxValue),"Int32 overflow rejected before conversion");
  Verify.Reject(()=>ChatCommandSyntax.Integer("1.5",1,int.MaxValue),"fractional item count rejected");
  Verify.Reject(()=>ChatCommandSyntax.Integer("-1",1,int.MaxValue),"negative item count rejected");
  using(var json=JsonDocument.Parse("{\"count\":1000001,\"rotation\":2,\"speed\":1e20}")){
   Verify.That(ChatCommandOptions.Number(json.RootElement,"count",1,int.MaxValue,true)==1000001&&ChatCommandOptions.Single(json.RootElement,"speed",0,float.MaxValue)==1e20f,"JSON numeric options preserve large counts and speeds");
   Verify.Reject(()=>ChatCommandOptions.Number(json.RootElement,"rotation",0,1,true),"native rotation enum remains valid");
  }
  Verify.That(ChatCommandSyntax.Duration("10000h")==36000000&&TrainTimeRules.Parse("10000","0","1")>604800&&TrainTimeRules.Clock(36000001)=="10000:00:01","long command and train durations preserve total hours");
  string folder=Path.Combine(Path.GetTempPath(),"assistant-feature-limits-"+Guid.NewGuid().ToString("N"));
  try{
   var profile=new ScopeStickerProfile{Name=new string('名',501),Width=999,X=999,Y=-999,HitSeconds=5,ColorSpeed=999};
   var store=new ScopeStickerStore(folder);store.Save("scope:0",profile);
   var restored=new ScopeStickerStore(folder).Get("scope:0",new());
   Verify.That(restored.Name.Length==501&&restored.Width==999&&restored.X==999&&restored.Y==-999&&restored.HitSeconds==5&&restored.ColorSpeed==999,"sticker save/reload preserves values beyond former caps");
   var tint=ScopeStickerRules.EvaluateDynamicColor(profile with{ColorMode=3,ColorSpeed=float.MaxValue},float.MaxValue);
   Verify.That(float.IsFinite(tint.AlphaFactor)&&tint.AlphaFactor>=0&&tint.AlphaFactor<=1,"large animation speed remains numerically valid");
   Verify.That(!ScopeStickerRules.TryLayout(10,10,100,100,-1,0,0,out _),"negative image size is rejected");
  }finally{Verify.RemoveTemp(folder);}
 }
}
static class ServerChecks {
 [MethodImpl(MethodImplOptions.NoInlining)]
 internal static void Installed(){
  Console.WriteLine("Container contracts: "+typeof(ContainerLootOptions).Assembly.Location);
  var options=new ContainerLootOptions{Mode="custom",Rolls=10001,Items=Enumerable.Range(0,10001).Select(i=>new ContainerLootChoice{Template=i.ToString("x24")}).ToList()};
  Verify.Reject(options.Validate,"installed base contains the old container restriction before hot patch");
  var harmony=new Harmony("assistant.feature-limits.test");
  try{
   LiveNumericEditing.Install(harmony);options.Validate();
   Verify.That(true,"hot-loaded module removes old installed container checks for 10,001 rolls and choices");
   options.Rolls=-1;Verify.Reject(options.Validate,"live patch keeps negative roll validation");
   var target=AccessTools.Method(typeof(GearMailService),nameof(GearMailService.Send)).GetCustomAttribute<AsyncStateMachineAttribute>()!.StateMachineType.GetMethod("MoveNext",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!;
   var instructions=PatchProcessor.GetCurrentInstructions(target);
   Verify.That(instructions.All(i=>!i.LoadsConstant(1000))&&instructions.Any(i=>i.LoadsConstant(int.MaxValue)),"installed async mail length check is expanded by the real Harmony transpiler");
  }finally{harmony.UnpatchSelf();}
  Console.WriteLine($"PASS installed-base compatibility ({Verify.Count} checks)");
 }
 internal static void Source(){
  new ContainerLootOptions{Rolls=int.MaxValue,Items=Enumerable.Range(0,20001).Select(i=>new ContainerLootChoice{Template=i.ToString("x24"),Weight=double.MaxValue}).ToList()}.Validate();
  Verify.That(true,"source accepts 20,001 container choices and full Int32 roll count");
  string folder=Path.Combine(Path.GetTempPath(),"assistant-history-limits-"+Guid.NewGuid().ToString("N"));
  try{
   var history=new RaidHistoryStore(Path.Combine(folder,"raids.sqlite"));
   using(var db=new SqliteSnapshots.Db(Path.Combine(folder,"raids.sqlite"))){db.Exec("BEGIN IMMEDIATE");for(int i=0;i<2001;i++){var record=new RaidHistoryRecord{Id=i.ToString(),Started=i.ToString("D6"),Kills=[new("test","","",1,"","",0,"")]};using var q=db.Prepare("INSERT INTO raids(id,session,started,map,status,body) VALUES(?,?,?,?,?,?)");q.Text(1,record.Id);q.Text(2,"owner");q.Text(3,record.Started);q.Text(4,"");q.Text(5,"PENDING");q.Blob(6,JsonSerializer.SerializeToUtf8Bytes(record));q.Done();}db.Exec("COMMIT");}
   history.Put("other",new RaidHistoryRecord{Id="other"});
   var rows=history.Export("owner","","");
   var summary=JsonSerializer.SerializeToElement(history.List("owner",0,"",""));
   Verify.That(rows.Length==2001&&rows.All(r=>r.Id!="other"),"history export includes every matching record beyond 2,000 and isolates profile");
   Verify.That(summary.GetProperty("summary").GetProperty("kills").GetInt32()==2001&&summary.GetProperty("rows").GetArrayLength()==20,"history statistics include records beyond 1,000 while UI remains paged");
  }finally{Verify.RemoveTemp(folder);}
  Console.WriteLine($"PASS feature limits ({Verify.Count} checks)");
 }
}
