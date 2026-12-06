using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LocalSpt5Esp;
using Mono.Cecil;

internal static class Version242Checks {
 internal static void Run(string sourceRoot,string gameRoot){
  int count=0;
  void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;Console.WriteLine("PASS "+text);}
  void Reject(Action action,string text){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}Check(rejected,text);}
  var clock=Stopwatch.StartNew();
  var snapshot=ItemSpawnCatalog.ReadLocal(gameRoot,Path.Combine(gameRoot,"BepInEx/plugins"));
  Console.WriteLine($"Catalog worker: {snapshot.Items.Count} items, {clock.Elapsed.TotalMilliseconds:F1} ms.");
  using(var raw=JsonDocument.Parse(File.ReadAllText(Path.Combine(gameRoot,"SPT_Runtime/SPT_Data/database/templates/items.json")))){
   var ids=raw.RootElement.EnumerateObject().Where(p=>p.Value.TryGetProperty("_type",out var t)&&t.GetString()=="Item").Select(p=>p.Name).ToHashSet(StringComparer.Ordinal);
   Check(ids.SetEquals(snapshot.Items.Select(i=>i.Id)),"full installed catalog retains every item without truncation");
   Check(ids.SetEquals(snapshot.Commands.Search("").Select(i=>i.Id)),"command index and item sidebar contain the same complete catalog");
   var ammo=snapshot.Items.First(i=>i.IsAmmo);
   Check(ammo.Numbers["Damage"]==raw.RootElement.GetProperty(ammo.Id).GetProperty("_props").GetProperty("Damage").GetDouble(),"numeric filter values retain the real ammo damage");
   Check(snapshot.ById.Count==ids.Count&&snapshot.Items.SequenceEqual(snapshot.Items.OrderBy(i=>i.Name,StringComparer.OrdinalIgnoreCase)),"complete sorted snapshot includes an ID index");
  }
  const string runtime="""{"err":0,"data":{"category":{"_type":"Node","_parent":"5485a8684bdc2da71d8b4567"},"mod-added":{"_type":"Item","_parent":"category","_name":"MOD AMMO","_props":{"Damage":65,"PenetrationPower":36,"Caliber":"Caliber556x45NATO","StackMaxSize":120}}}}""";
  var remote=ItemSpawnCatalog.ReadRuntime(runtime,"{\"data\":{\"mod-added Name\":\"Mod bullet\"}}","{\"data\":{\"mod-added Name\":\"模组子弹\"}}",Path.Combine(gameRoot,"BepInEx/plugins"));
  Check(remote.Items.Count==1&&remote.Commands.Resolve("Mod bullet")=="mod-added"&&remote.Items[0].Caliber=="Caliber556x45NATO","runtime-only mod templates retain bilingual search, caliber and parent data");
  bool malformed=false;try{ItemSpawnCatalog.ReadRuntime("{\"data\":[]}","{}","{}",gameRoot);}catch(InvalidDataException){malformed=true;}
  Check(malformed&&snapshot.Items.Count>1,"invalid runtime data cannot mutate an existing complete snapshot");
  using(var gate=new ManualResetEventSlim(false)){
   var prep=new ItemCatalogPreparation(()=>{gate.Wait();return snapshot;});
   var poll=Task.Run(()=>prep.Poll());
   bool returned=poll.Wait(TimeSpan.FromSeconds(2));gate.Set();prep.Prepare();
   Check(returned&&poll.Result==null&&ReferenceEquals(prep.Poll(),snapshot),"UI polling returns while background catalog work is blocked");
  }
  using(var gate=new ManualResetEventSlim(false)){
   var prep=new ItemCatalogPreparation(()=>{gate.Wait();return snapshot;});
   prep.Poll();prep.StartRefresh(()=>Task.FromResult(remote));
   bool published=SpinWait.SpinUntil(()=>ReferenceEquals(prep.Poll(),remote),2000);
   gate.Set();prep.Prepare();
   Check(published&&ReferenceEquals(prep.Poll(),remote),"late disk completion never overwrites a newer runtime catalog");
  }
  var failed=new ItemCatalogPreparation(()=>snapshot);failed.Prepare();failed.Poll();failed.StartRefresh(()=>Task.FromException<ItemSpawnCatalog.Snapshot>(new InvalidDataException("fixture")));
  SpinWait.SpinUntil(()=>{failed.Poll();return failed.Error!=null;},2000);
  Check(failed.Error!=null&&ReferenceEquals(failed.Current,snapshot),"failed remote refresh retains the last good local snapshot");
  var rows=new ProgressiveMenuRows();rows.Reset(50000);int measured=0;
  float Measure(int i){measured++;return i%13==0?88:44;}
  rows.Measure(0,100,Measure,TimeSpan.Zero);
  Check(measured>0&&measured<10&&rows.Heights[0]==88&&!rows.Complete,"first frame measures visible wrapped names without measuring the full list");
  rows.Measure(0,100,Measure,TimeSpan.FromSeconds(2));
  Check(rows.Complete&&rows.Heights.Length==50000&&measured==50000,"remaining row measurements eventually include the whole collection");
  Check(rows.Visible(rows.Height-100,100).End==50000,"the final item remains reachable after progressive sizing");

  string? Parent(string id)=>remote.Parents.GetValueOrDefault(id);
  double? Value(string key)=>key=="$value"?100000:remote.Items[0].Numbers.TryGetValue(key,out var value)?value:null;
  string? Text(string key)=>key=="$caliber"?remote.Items[0].Caliber:null;
  var empty=new HashSet<string>(StringComparer.Ordinal);
  AutoLootCondition C(string property,string op,string value)=>new(){Property=property,Comparison=op,Value=value};
  var rule=new AutoLootRule{Category="ammo",Conditions=new(){C("Damage",">","60"),C("PenetrationPower",">=","35"),C("$caliber","=","5.56×45")}};
  bool Match(IEnumerable<AutoLootRule> rules,HashSet<string>? white=null,HashSet<string>? black=null,HashSet<string>? whiteCats=null,HashSet<string>? blackCats=null,bool byValue=false,bool quest=false)=>AutoLootPolicy.Matches("mod-added",quest,byValue,50000,white??empty,black??empty,whiteCats??empty,blackCats??empty,rules.ToArray(),Parent,Value,Text);
  Check(Match(new[]{rule}),"caliber, damage and penetration combine with AND in one whitelist rule");
  rule.Conditions[0].Value="65";Check(!Match(new[]{rule}),"strict greater-than excludes the exact boundary");rule.Conditions[0].Comparison=">=";
  Check(Match(new[]{rule}),"greater-or-equal includes the exact boundary");
  Check(AutoLootPolicy.Compare(35,C("x","<=","35"))&&!AutoLootPolicy.Compare(35,C("x","<","35"))&&AutoLootPolicy.Compare(35,C("x","!=","34")),"numeric less-than, less-or-equal and not-equal retain their boundaries");
  Check(!AutoLootPolicy.Compare(null,C("missing","!=","0"))&&!AutoLootPolicy.Compare(double.NaN,C("x",">","0")),"missing and nonfinite properties never match a numeric rule");
  Check(AutoLootPolicy.CompareCaliber("Caliber556x45NATO",C("$caliber","=","5.56x45"))&&AutoLootPolicy.CompareCaliber("Caliber9x19PARA",C("$caliber","contains","9×19"))&&!AutoLootPolicy.CompareCaliber("",C("$caliber","!=","9x19")),"caliber rules normalize native IDs, decimals, multiplication signs and NATO/PARA suffixes");
  var deny=new AutoLootRule{Blacklist=true,Category="ammo",Conditions=new(){C("PenetrationPower","<","40")}};
  Check(!Match(new[]{rule,deny},new(){"mod-added"},byValue:true),"property blacklist overrides item whitelist and high value");
  Check(!Match(new[]{rule},black:new(){"mod-added"})&&!Match(new[]{rule},blackCats:new(){"ammo"}),"item and ancestor-category blacklists override property whitelist");
  Check(Match(Array.Empty<AutoLootRule>(),whiteCats:new(){"ammo"})&&!Match(Array.Empty<AutoLootRule>(),whiteCats:new(){"meds"}),"category whitelist includes descendants and excludes unrelated categories");
  Check(Match(Array.Empty<AutoLootRule>(),byValue:true)&&!Match(new[]{rule},quest:true,byValue:true),"legacy value selection remains available and quest items stay excluded");
  deny.Enabled=false;Check(Match(new[]{deny,rule}),"disabled blacklist rules do not block an active whitelist");
  rule.Conditions[0].Value="999";Check(Match(new[]{rule,new AutoLootRule{Category="ammo",Conditions=new(){C("Damage","=","65")}}}),"separate whitelist rules combine with OR");
  var many=Enumerable.Range(0,1000).Select(_=>new AutoLootRule()).ToList();
  Check(AutoLootPolicy.Read(JsonSerializer.Serialize(many)).Count==1000,"saved rules round-trip without a rule-count cap");
  Reject(()=>AutoLootPolicy.Read("[{\"Conditions\":[]}]"),"empty AND groups are rejected rather than matching every item");
  Reject(()=>AutoLootPolicy.Read("[{\"Conditions\":[{\"Value\":\"NaN\"}]}]"),"nonfinite thresholds cannot replace saved rules");
  Reject(()=>AutoLootPolicy.Read("[null]"),"null rules cannot replace saved rules");

  var sounds=new SoundDirectionFeed();
  sounds.Add(new(1,VisualSoundKind.Footstep,new(1,0,0),1));sounds.Add(new(1,VisualSoundKind.Footstep,new(2,0,0),1.1f));
  sounds.Add(new(1,VisualSoundKind.Gunshot,new(1,0,0),1));
  Check(sounds.Count==2&&sounds.Entries.Single(e=>e.Kind==VisualSoundKind.Footstep).Origin.X==2,"sound events coalesce by actor and type while keeping the actual last origin");
  sounds.Prune(2.7f,1.5f,2.5f);Check(sounds.Count==1,"footsteps and gunshots expire using independent lifetimes");
  sounds.Prune(.5f,1.5f,2.5f);Check(sounds.Count==0,"backward time jumps clear stale sound directions");
  for(int i=0;i<10000;i++)sounds.Add(new(i,VisualSoundKind.Gunshot,new(1,0,0),1));
  Check(sounds.Count==10000,"sound sources have no arbitrary display-count cap");
  Check(SoundDirectionFeed.Nearness(5,100)>SoundDirectionFeed.Nearness(90,100)&&!SoundDirectionFeed.Within(101,100),"nearby sound sources receive a deeper color and configured range is respected");
  Check(Math.Abs(DamageDirection.Angle(Vector3.UnitX,Vector3.UnitZ)-90)<.001&&Math.Abs(DamageDirection.Angle(-Vector3.UnitZ,Vector3.UnitZ))==180,"sound directions use the same camera-relative angle calculation as damage");
  Check(MenuSections.Pages("数据").Contains("角色管理")&&!MenuSections.Pages("开发工具").Contains("角色管理")&&MenuSections.Pages(MenuSections.Personalization).Contains("主题与布局")&&!MenuSections.Pages("设置与热键").Contains("主题与布局")&&!MenuSections.Pages("镜头与画面").Contains("界面布局"),"personalization and character management have one canonical workspace");
  Check(MenuSections.Pages("镜头与画面").Contains("声音可视化")&&MenuSections.Group("78. 声音可视化")=="镜头与画面"&&MenuSections.OnPage("镜头与画面","声音可视化","78. 声音可视化","Footstep color"),"sound controls have a dedicated visual page");
  using(var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"))){
   MethodReference[] Calls(MethodDefinition m)=>m.HasBody?m.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray():Array.Empty<MethodReference>();
   var spawner=core.MainModule.Types.Single(t=>t.Name=="ItemSpawner");
   Check(!Calls(spawner.Methods.Single(m=>m.Name=="Load")).Any(m=>m.DeclaringType.Namespace.StartsWith("System.IO",StringComparison.Ordinal)||m.DeclaringType.Namespace.StartsWith("System.Text.Json",StringComparison.Ordinal)||m.DeclaringType.Name=="ItemSpawnCatalog"),"UI catalog publication contains no file IO, JSON parsing or catalog construction");
   var runtimeType=core.MainModule.Types.Single(t=>t.Name=="RuntimeModule");
   Check(Calls(runtimeType.Methods.Single(m=>m.Name=="PrepareInBackground")).Any(m=>m.DeclaringType.Name=="ItemSpawner"),"hot reload prepares the item catalog before activation");
   Check(core.Name.Version.ToString()=="2.4.2.0"&&File.ReadAllText(Path.Combine(sourceRoot,"VERSION")).Trim()=="2.4.2","core assembly and release metadata agree on 2.4.2");
   var sound=core.MainModule.Types.Single(t=>t.Name=="SoundVisualization");
   Check(sound.Fields.Where(f=>f.Name is "stepColor" or "shotColor").All(f=>f.FieldType.FullName.Contains("System.String",StringComparison.Ordinal))&&Calls(core.MainModule.Types.Single(t=>t.Name=="InterfaceMenu").Methods.Single(m=>m.Name=="DrawCategoryBody")).Any(m=>m.DeclaringType.Name=="SoundVisualization"&&m.Name=="DrawSettings"),"sound colors use editable config fields and the visual page opens their editor");
  }
  using(var client=AssemblyDefinition.ReadAssembly(Path.Combine(gameRoot,"BepInEx/interop/Assembly-CSharp.dll"))){
   var player=client.MainModule.Types.Single(t=>t.FullName=="EFT.Player");
   Check(player.Methods.Any(m=>m.Name=="PlayStepSound"&&m.Parameters.Count==0)&&player.Methods.Any(m=>m.Name=="OnMakingShot"&&m.Parameters.Count==2),"both native sound hook signatures exist in the installed 48982 client");
  }
  Console.WriteLine($"Passed {count} version 2.4.2 checks.");
 }
}
