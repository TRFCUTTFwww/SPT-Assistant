using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LocalSpt5Esp;
using Mono.Cecil;

internal static class CorpsePickupChecks {
 sealed class Node(string id,bool searched=true,bool storage=false){internal readonly string Id=id;internal bool Searched=searched;internal readonly bool Storage=storage;internal string Template="";internal double Value;internal readonly List<Node> Children=new();}
 internal static void Run(string sourceRoot,string gameRoot){
  int count=0;
  void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;Console.WriteLine("PASS "+text);}
  void Reject(Action action,string text){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}Check(rejected,text);}
  var snapshot=ItemSpawnCatalog.ReadLocal(gameRoot,Path.Combine(gameRoot,"BepInEx/plugins"));
  string? Parent(string id)=>snapshot.Parents.GetValueOrDefault(id);
  var tags=snapshot.Items.Where(i=>Parent(i.Id)=="6aa0113024680d57d406b661").ToArray();
  Check(tags.Length>2&&tags.All(t=>AutoLootPolicy.InCategory(t.Id,"dogtags",Parent)),"every installed dogtag variant matches the dedicated category");
  Check(!AutoLootPolicy.InCategory("5c093e3486f77430cb02e593","dogtags",Parent),"the dogtag storage case is not mistaken for a dogtag");
  Check(AutoLootPolicy.PropertiesFor("dogtags").Any(p=>p.Key=="$dogtagLevel")&&AutoLootPolicy.PropertiesFor("dogtags").Any(p=>p.Key=="$dogtagSide")&&!AutoLootPolicy.PropertiesFor("ammo").Any(p=>p.Key.StartsWith("$dogtag",StringComparison.Ordinal)),"dogtag level and faction appear only for dogtags");
  Check(AutoLootRuleDrafts.NewCondition("dogtags").Property=="$dogtagLevel","new dogtag conditions default to level");
  var rule=new AutoLootRule{Category="dogtags",Conditions=new(){new(){Property="$dogtagLevel",Comparison=">=",Value="30"},new(){Property="$dogtagSide",Comparison="=",Value="USEC"}}};
  bool Match(int? level,string? side)=>AutoLootPolicy.RuleMatches(rule,tags[0].Id,Parent,_=>level,_=>side);
  Check(Match(30,"Usec")&&!Match(29,"Usec")&&!Match(45,"Bear"),"dogtag level and faction combine with AND and respect level boundaries");
  Check(!Match(null,"Usec")&&!Match(45,null),"missing native dogtag values never match");
  Check(AutoLootPolicy.CompareDogtagSide("Savage",new(){Comparison="=",Value="SCAV"})&&!AutoLootPolicy.CompareDogtagSide(null,new(){Comparison="!=",Value="USEC"}),"native Savage normalizes to SCAV while missing faction remains excluded");
  var empty=new HashSet<string>(StringComparer.Ordinal);var deny=new AutoLootRule{Category="dogtags",Blacklist=true,Conditions=new(){new(){Property="$dogtagLevel",Comparison="<",Value="30"}}};
  bool Policy(int level,IReadOnlySet<string> blackCats)=>AutoLootPolicy.Matches(tags[0].Id,false,true,0,empty,empty,new HashSet<string>{"dogtags"},blackCats,new[]{deny},Parent,k=>k=="$value"?100000:level);
  Check(!Policy(29,empty)&&Policy(30,empty)&&!Policy(45,new HashSet<string>{"dogtags"}),"dogtag category and property blacklists override category whitelist and high value");
  Check(AutoLootPolicy.Read(JsonSerializer.Serialize(new[]{rule}))[0].Conditions[1].Value=="USEC","saved dogtag conditions round-trip intact");
  Reject(()=>AutoLootPolicy.Read("""[{"Category":"dogtags","Conditions":[{"Property":"$dogtagSide","Comparison":"=","Value":"unknown"}]}]"""),"invalid faction edits cannot replace a saved rule");
  Reject(()=>AutoLootPolicy.Read("""[{"Category":"dogtags","Conditions":[{"Property":"$dogtagSide","Comparison":">","Value":"USEC"}]}]"""),"factions reject numeric comparison operators");
  var slots=OpenedLootRules.CorpseSlots;
  Check(slots[0].Name=="Dogtag"&&slots.Where(s=>s.Name is "Backpack" or "TacticalVest" or "Pockets").All(s=>!s.Pickable)&&!slots.Any(s=>s.Name is "SecuredContainer" or "Scabbard"),"corpse scans prioritize dogtags, keep backpack, rig and pocket shells and exclude protected slots");
  var tag=new Node("tag");var bag=new Node("bag",false,true);var pockets=new Node("pockets",false,true);var ammo=new Node("ammo");var medicine=new Node("medicine");bag.Children.Add(ammo);pockets.Children.Add(medicine);
  var roots=new[]{(Item:tag,Pickable:true),(Item:bag,Pickable:false),(Item:pockets,Pickable:false)};
  string[] Visible()=>OpenedLootRules.VisibleItems(roots,n=>n.Id,n=>n.Searched,n=>n.Children,n=>!n.Storage).OfType<Node>().Select(n=>n.Id).ToArray();
  Check(Visible().SequenceEqual(new[]{"tag"}),"unsearched backpacks and pockets expose neither shells nor hidden contents");
  pockets.Searched=true;Check(Visible().SequenceEqual(new[]{"tag","medicine"}),"searching pockets exposes their items without waiting for the backpack");
  bag.Searched=true;Check(Visible().SequenceEqual(new[]{"tag","ammo","medicine"}),"a later backpack search exposes contents while leaving the backpack at the source");
  bag.Children.Add(tag);ammo.Children.Add(bag);Check(Visible().Distinct().Count()==3&&Visible().Length==3,"duplicate IDs and cyclic mod inventory references cannot duplicate pickup candidates");
  // Keep the same open roots and stale item flags while the player's live search progresses.
  var liveBag=new Node("live-bag",false,true);var livePockets=new Node("live-pockets",false,true);var liveNested=new Node("live-nested",false,true);
  liveBag.Children.Add(new("live-ammo"));liveBag.Children.Add(liveNested);liveNested.Children.Add(new("live-nested-tag"));livePockets.Children.Add(new("live-medicine"));
  var openRoots=new[]{(Item:liveBag,Pickable:false),(Item:livePockets,Pickable:false)};
  var searched=new HashSet<string>(StringComparer.Ordinal);var unknown=new HashSet<string>(new[]{liveBag.Id,livePockets.Id,liveNested.Id},StringComparer.Ordinal);
  var attemptedLive=new HashSet<string>(StringComparer.Ordinal);
  bool LiveComplete(Node n)=>!n.Storage||searched.Contains(n.Id)&&!unknown.Contains(n.Id);
  string[] Rescan()=>OpenedLootRules.VisibleItems(openRoots,n=>n.Id,LiveComplete,n=>n.Children,n=>!n.Storage).OfType<Node>().Where(n=>!attemptedLive.Contains(n.Id)).Select(n=>n.Id).ToArray();
  Check(Rescan().Length==0,"an open corpse exposes no undiscovered storage contents");
  searched.Add(liveBag.Id);Check(Rescan().Length==0,"opening a bag before its contents are discovered does not permit pickup");
  searched.Add(livePockets.Id);unknown.Remove(livePockets.Id);
  Check(Rescan().SequenceEqual(new[]{"live-medicine"})&&!livePockets.Searched,"live pocket search completion resumes pickup despite a stale item flag and a partial backpack search");
  attemptedLive.Add("live-medicine");unknown.Remove(liveBag.Id);
  Check(Rescan().SequenceEqual(new[]{"live-ammo"})&&!liveBag.Searched,"the same open corpse resumes backpack pickup when live discovery finishes without a reopen");
  attemptedLive.Add("live-ammo");searched.Add(liveNested.Id);
  Check(Rescan().Length==0,"nested storage waits for its own discovery even after its parent is fully searched");
  unknown.Remove(liveNested.Id);
  Check(Rescan().SequenceEqual(new[]{"live-nested-tag"})&&!liveNested.Searched,"later nested search completion resumes on the same roots without retrying attempted items");
  var liveMap=new Node("live-map",false,true);liveMap.Children.Add(liveBag);
  string[] RescanMap()=>LiveComplete(liveMap)?OpenedLootRules.VisibleItems(new[]{(Item:liveMap,Pickable:false)},n=>n.Id,LiveComplete,n=>n.Children,n=>!n.Storage).OfType<Node>().Select(n=>n.Id).ToArray():Array.Empty<string>();
  unknown.Add(liveMap.Id);searched.Add(liveMap.Id);Check(RescanMap().Length==0,"map-container root gating also waits for live discovery to finish");unknown.Remove(liveMap.Id);
  Check(RescanMap().SequenceEqual(new[]{"live-ammo","live-nested-tag"})&&!liveMap.Searched,"the same map-container scan resumes from live search state while item flags remain stale");
  var bagTemplate=snapshot.Items.First(i=>AutoLootPolicy.InCategory(i.Id,"bags",Parent)).Id;
  var weaponTemplate=snapshot.Items.First(i=>AutoLootPolicy.InCategory(i.Id,"weapons",Parent)).Id;
  var medicineTemplate=snapshot.Items.First(i=>AutoLootPolicy.InCategory(i.Id,"meds",Parent)).Id;
  var outer=new Node("valuable-backpack",storage:true){Template=bagTemplate,Value=500000};
  var weapon=new Node("blacklisted-weapon"){Template=weaponTemplate,Value=200000};
  var valuableMedicine=new Node("valuable-medicine"){Template=medicineTemplate,Value=60000};
  var cheapMedicine=new Node("cheap-medicine"){Template=medicineTemplate,Value=100};
  var looseTag=new Node("allowed-tag"){Template=tags[0].Id,Value=100};
  var nested=new Node("nested-storage",false,true){Template=bagTemplate,Value=100000};
  var nestedTag=new Node("nested-tag"){Template=tags[0].Id,Value=100};nested.Children.Add(nestedTag);
  outer.Children.AddRange(new[]{weapon,valuableMedicine,cheapMedicine,looseTag,nested});
  bool ItemPolicy(Node n)=>AutoLootPolicy.Matches(n.Template,false,true,50000,empty,empty,new HashSet<string>{"dogtags"},new HashSet<string>{"weapons","mods","armor"},Array.Empty<AutoLootRule>(),Parent,_=>n.Value);
  string[] Candidates(Node n)=>OpenedLootRules.VisibleItems(new[]{(Item:n,Pickable:false)},n=>n.Id,n=>n.Searched,n=>n.Children,n=>!n.Storage).OfType<Node>().Where(ItemPolicy).Select(n=>n.Id).ToArray();
  Check(ItemPolicy(outer)&&!ItemPolicy(weapon),"regression fixture reproduces aggregate bag value qualifying despite a blacklisted weapon inside");
  Check(Candidates(outer).SequenceEqual(new[]{"valuable-medicine","allowed-tag"}),"high-value bags stay put while individual value, dogtag whitelist and weapon blacklist apply to contents");
  nested.Searched=true;
  Check(Candidates(outer).SequenceEqual(new[]{"valuable-medicine","allowed-tag","nested-tag"}),"a later nested-storage search exposes allowed contents without moving either storage shell");
  var mapBox=new Node("map-box",storage:true);mapBox.Children.Add(outer);
  Check(Candidates(mapBox).SequenceEqual(Candidates(outer)),"opened map containers use the same nested contents-only traversal as corpses");
  outer.Searched=false;Check(Candidates(mapBox).Length==0,"searched map boxes cannot expose an unsearched nested bag or its contents");outer.Searched=true;
  Check(Candidates(new Node("empty-storage",storage:true)).Length==0,"empty storage shells never become automatic pickup candidates");
  var allNodes=OpenedLootRules.VisibleItems(new[]{(Item:outer,Pickable:true)},n=>n.Id,_=>true,n=>n.Children).OfType<Node>().ToArray();
  Check(allNodes.Length==7&&allNodes.Contains(outer)&&allNodes.Contains(nested)&&allNodes.Contains(weapon),"unfiltered inventory counting still visits storage shells and every contained item");
  var deep=new Node("deep-0");var cursor=deep;for(int i=1;i<=1000;i++){var next=new Node("deep-"+i);cursor.Children.Add(next);cursor=next;}
  var deepResult=OpenedLootRules.VisibleItems(new[]{(Item:deep,Pickable:true)},n=>n.Id,n=>n.Searched,n=>n.Children).OfType<Node>().ToArray();
  Check(deepResult.Length==1001&&deepResult[0].Id=="deep-1000","deeply nested searchable storage has no arbitrary depth truncation");
  var large=new Node("large");for(int i=0;i<10000;i++)large.Children.Add(new("child-"+i));
  int reads=0;IEnumerable<Node> Read(Node n){foreach(var child in n.Children){reads++;yield return child;}}
  using(var iterator=OpenedLootRules.VisibleItems(new[]{(Item:large,Pickable:false)},n=>n.Id,n=>n.Searched,Read).GetEnumerator()){
   Check(iterator.MoveNext()&&reads==0,"starting a corpse scan does not eagerly enumerate a large container");
  }
  Check(OpenedLootRules.VisibleItems(new[]{(Item:large,Pickable:false)},n=>n.Id,n=>n.Searched,n=>n.Children).OfType<Node>().Count()==10000,"frame-stepped scans eventually retain every item in a large container");
  bool disposed=false;IEnumerable<Node> Cancellable(Node n){try{foreach(var child in n.Children)yield return child;}finally{disposed=true;}}
  using(var iterator=OpenedLootRules.VisibleItems(new[]{(Item:large,Pickable:true)},n=>n.Id,n=>n.Searched,Cancellable).GetEnumerator()){iterator.MoveNext();iterator.MoveNext();}
  Check(disposed,"closing or switching a source disposes active traversal enumerators");
  Check(ForceLootRules.Confirmed(true,true,0,1,0,false)&&!ForceLootRules.Confirmed(false,false,0,1,1,true),"native pickup confirmation still requires real ownership or inventory gain");
  using(var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"))){
   MethodReference[] Calls(MethodDefinition m)=>m.HasBody?m.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray():Array.Empty<MethodReference>();
   IEnumerable<TypeDefinition> Types(TypeDefinition t)=>new[]{t}.Concat(t.NestedTypes.SelectMany(Types));
   MethodReference[] AllCalls(TypeDefinition t)=>Types(t).SelectMany(t=>t.Methods).SelectMany(Calls).ToArray();
   var auto=core.MainModule.Types.Single(t=>t.Name=="ContainerAutoLoot");var force=core.MainModule.Types.Single(t=>t.Name=="ForceLoot");
   Check(AllCalls(auto).Any(m=>m.DeclaringType.Name=="CorpseReference"&&m.Name=="Read")&&AllCalls(auto).Any(m=>m.Name=="get_UnlootableCorpseOnDeath"),"compiled open handler resolves only a real lootable corpse from the current world");
   Check(Calls(auto.Methods.Single(m=>m.Name=="IsCurrent")).Any(m=>m.Name=="SourceCurrent")&&Calls(force.Methods.Single(m=>m.Name=="Valid")).Any(m=>m.Name=="IsSource"),"source and screen identity guards remain on every automatic transaction");
   var ready=auto.Methods.SingleOrDefault(m=>m.Name=="SearchComplete");
   Check(ready!=null,"compiled automatic pickup has a shared live-player search gate");
   var readyCalls=Calls(ready!);
   Check(readyCalls.Any(m=>m.Name=="get_PlayerSearchController")&&readyCalls.Any(m=>m.Name=="get_InventoryController")&&readyCalls.Any(m=>m.Name=="get_IsYourPlayer")&&readyCalls.Any(m=>m.Name=="get_ProfileId"),"search readiness resolves the bound local inventory's search controller and verifies its profile");
   Check(readyCalls.Any(m=>m.Name=="IsSearched"&&m.DeclaringType.Name=="ISearchController")&&readyCalls.Any(m=>m.Name=="ContainsUnknownItems"&&m.DeclaringType.Name=="ISearchController"),"search readiness checks both native access and complete immediate-content discovery");
   Check(Calls(auto.Methods.Single(m=>m.Name=="Tick")).Any(m=>m.Name=="SearchComplete")&&AllCalls(force).Any(m=>m.DeclaringType.Name=="ContainerAutoLoot"&&m.Name=="SearchComplete")&&AllCalls(force).Any(m=>m.Name=="VisibleItems"),"map-root gating and corpse or nested traversal share the live search predicate");
   Check(!AllCalls(auto).Concat(AllCalls(force)).Any(m=>m.DeclaringType.Name=="SearchableItem"&&m.Name=="get_IsSearched"),"automatic pickup never waits on the stale backing item search flag");
   Check(!AllCalls(auto).Concat(AllCalls(force)).Any(m=>m.Name is "SetItemAsSearched" or "SetItemAsKnown" or "OnItemFullySearched" or "set_IsSearched"),"automatic pickup only reads search progress and never forces discovery");
   Check(Calls(auto.Methods.Single(m=>m.Name=="Tick")).Any(m=>m.Name=="IsCurrent")&&Calls(auto.Methods.Single(m=>m.Name=="Closed")).Any(m=>m.Name=="CancelAutomatic")&&auto.Methods.Single(m=>m.Name=="Tick").Body.Instructions.Select(i=>i.Operand).OfType<FieldReference>().Any(f=>f.Name=="stopped"),"continued polling retains close, source identity and explicit-stop guards");
   Check(AllCalls(force).Any(m=>m.Name=="RecordAttempt")&&AllCalls(force).Any(m=>m.Name=="CanAttempt")&&AllCalls(force).Any(m=>m.Name=="TryRunNetworkTransaction"),"corpse rescans remember attempted items and use the serial native transaction path");
   Check(Calls(auto.Methods.Single(m=>m.Name=="Matches")).First(m=>m.DeclaringType.Name=="ContainerAutoLoot").Name=="Pickable"&&Calls(auto.Methods.Single(m=>m.Name=="Pickable")).Any(m=>m.Name=="get_Grids"),"compiled automatic eligibility rejects grid storage before evaluating any value or whitelist");
   Check(Calls(force.Methods.Single(m=>m.Name=="Tick")).Any(m=>m.DeclaringType.Name=="ContainerAutoLoot"&&m.Name=="Matches"),"automatic transaction execution rechecks the shared storage and item-policy guard");
   var attempted=auto.Methods.Single(m=>m.Name=="CanAttempt");var record=auto.Methods.Single(m=>m.Name=="RecordAttempt");
   Check(new[]{attempted,record}.All(m=>!m.Body.Instructions.Select(i=>i.Operand).OfType<FieldReference>().Any(f=>f.Name=="corpse")),"attempt tracking also protects continuing map-container rescans from repeated failed moves");
   Check(!AllCalls(force.NestedTypes.Single(t=>t.Name.StartsWith("<Scan>",StringComparison.Ordinal))).Any(m=>m.DeclaringType.Name=="ContainerAutoLoot"),"explicit range pickup keeps its separate equipment-selection behavior");
   Check(AllCalls(auto).Any(m=>m.Name=="get_Level"&&m.DeclaringType.Name=="DogtagComponent")&&AllCalls(auto).Any(m=>m.Name=="get_Side"&&m.DeclaringType.Name=="DogtagComponent"),"dogtag filters read per-instance native level and faction");
  }
  using(var native=AssemblyDefinition.ReadAssembly(Path.Combine(gameRoot,"BepInEx/interop/Assembly-CSharp.dll"))){
   var screen=native.MainModule.Types.Single(t=>t.FullName=="EFT.UI.InventoryScreen");
   Check(screen.Methods.Any(m=>m.Name=="Show"&&m.Parameters.Count==10&&m.Parameters[1].ParameterType.Name=="InventoryController"&&m.Parameters[5].ParameterType.Name=="CompoundItem"),"installed 48982 inventory-screen hook matches controller and loot-root parameters");
   var searchApi=native.MainModule.Types.Single(t=>t.FullName=="EFT.ISearchController");var playerSearchApi=native.MainModule.Types.Single(t=>t.FullName=="EFT.IPlayerSearchController");
   Check(new[]{"IsSearched","ContainsUnknownItems"}.All(name=>searchApi.Methods.Any(m=>m.Name==name&&m.Parameters.Count==1&&m.Parameters[0].ParameterType.Name=="SearchableItem"))&&playerSearchApi.Methods.Any(m=>m.Name=="get_ProfileId"),"installed 48982 live-search interface matches the readiness predicate");
   var equipment=native.MainModule.Types.Single(t=>t.FullName=="EFT.InventoryLogic.EquipmentSlot");
   Check(slots.All(s=>equipment.Fields.Any(f=>f.IsLiteral&&f.Name==s.Name)),"every configured corpse equipment slot exists in the installed native enum");
  }
  Console.WriteLine($"PASS {count} dogtag and corpse pickup checks ({tags.Length} installed dogtag variants)");
 }
}
