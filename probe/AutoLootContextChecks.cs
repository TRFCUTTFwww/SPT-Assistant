using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LocalSpt5Esp;
using Mono.Cecil;

internal static class AutoLootContextChecks {
 internal static void Run(string sourceRoot,string gameRoot){
  int count=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;Console.WriteLine("PASS "+text);}
  const string template="0123456789abcdef01234567";
  var white=new HashSet<string>(StringComparer.Ordinal){"other-white"};var black=new HashSet<string>(StringComparer.Ordinal){"other-black"};
  void Set(AutoLootItemList list)=>AutoLootPolicy.SetItemList(white,black,template,list);
  Set(AutoLootItemList.Whitelist);
  Check(white.Contains(template)&&!black.Contains(template)&&white.Contains("other-white")&&black.Contains("other-black"),"whitelisting an item type preserves unrelated entries");
  Set(AutoLootItemList.Blacklist);
  Check(black.Contains(template)&&!white.Contains(template),"blacklisting switches the same item type out of its direct whitelist");
  Set(AutoLootItemList.Blacklist);Check(white.Count==1&&black.Count==2,"repeating a context action never duplicates or toggles membership");
  Set(AutoLootItemList.Whitelist);Check(white.Contains(template)&&!black.Contains(template),"whitelisting switches the same item type out of its direct blacklist");
  black.Add(template);Set(AutoLootItemList.None);
  Check(!white.Contains(template)&&!black.Contains(template)&&white.Contains("other-white")&&black.Contains("other-black"),"removing an item type clears both direct lists even if external settings put it in both");
  Set(AutoLootItemList.None);Check(white.Count==1&&black.Count==1,"removing an already unlisted type leaves other entries intact");
  var empty=new HashSet<string>(StringComparer.Ordinal);string? Parent(string id)=>id==template?"5485a8684bdc2da71d8b4567":null;
  bool Match(bool byValue=false,int value=0,bool quest=false,IReadOnlySet<string>? whiteCats=null,IReadOnlySet<string>? blackCats=null,IReadOnlyList<AutoLootRule>? rules=null)=>AutoLootPolicy.Matches(template,quest,byValue,50000,white,black,whiteCats??empty,blackCats??empty,rules??Array.Empty<AutoLootRule>(),Parent,key=>key=="$value"?value:100);
  Set(AutoLootItemList.Whitelist);Check(Match(),"direct whitelisting permits low-value items with value pickup disabled");
  Check(!Match(quest:true),"whitelisting never bypasses quest-item exclusion");
  Check(!Match(blackCats:new HashSet<string>{"ammo"}),"a category blacklist overrides a direct item whitelist");
  var deny=new AutoLootRule{Category="ammo",Blacklist=true,Conditions=new(){new(){Property="Damage",Comparison=">=",Value="90"}}};
  Check(!Match(rules:new[]{deny}),"a property blacklist overrides a direct item whitelist");
  Set(AutoLootItemList.Blacklist);
  Check(!Match(true,100000,whiteCats:new HashSet<string>{"ammo"}),"a direct item blacklist overrides category whitelists and high value");
  Set(AutoLootItemList.None);
  Check(Match(whiteCats:new HashSet<string>{"ammo"}),"removing a direct blacklist leaves category whitelist selection active");
  Check(Match(true,50000)&&!Match(true,49999)&&!Match(),"removing direct entries restores normal value boundaries and whitelist-only behavior");
  var manyWhite=new HashSet<string>(Enumerable.Range(0,2000).Select(i=>"existing-"+i),StringComparer.Ordinal);var manyBlack=new HashSet<string>(StringComparer.Ordinal);
  for(int i=0;i<1000;i++)AutoLootPolicy.SetItemList(manyWhite,manyBlack,"added-"+i,AutoLootItemList.Blacklist);
  Check(manyWhite.Count==2000&&manyBlack.Count==1000&&manyBlack.Contains("added-999"),"context changes retain all existing and newly listed item types without truncation");
  using(var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"))){
   MethodReference[] Calls(MethodDefinition method)=>method.HasBody?method.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray():Array.Empty<MethodReference>();
   var menu=core.MainModule.Types.Single(t=>t.Name=="ItemFirContext");var auto=core.MainModule.Types.Single(t=>t.Name=="ContainerAutoLoot");
   var open=menu.Methods.Single(m=>m.Name=="Menu");var instructions=open.Body.Instructions;
   int Position(string name)=>instructions.Select((i,index)=>(i,index)).First(pair=>pair.i.Operand is MethodReference method&&method.Name==name).index;
   Check(Position("AddPickupButtons")<Position("Owned"),"native item-list actions are added before the player-ownership guard so loot sources are supported");
   var add=menu.Methods.Single(m=>m.Name=="AddPickupButtons");var strings=add.Body.Instructions.Select(i=>i.Operand).OfType<string>().ToArray();
   Check(new[]{"assistant.pickup-whitelist","assistant.pickup-blacklist","assistant.pickup-list-remove"}.All(strings.Contains),"all three native context actions have distinct stable button IDs");
   Check(strings.Contains("assistant.pickup-rules")&&strings.Contains("编辑自动拾取规则"),"native context menu exposes the item rule editor with its own cleanup identity");
   var editCallbacks=menu.NestedTypes.SelectMany(t=>t.Methods).Where(m=>Calls(m).Any(c=>c.Name=="EditItemRules")).ToArray();
   Check(editCallbacks.Length==1&&Calls(editCallbacks[0]).Any(m=>m.Name=="Close")&&!Calls(editCallbacks[0]).Any(m=>m.Name=="TryRunNetworkTransaction"),"right-click editing closes the native menu and opens the dedicated per-item rule modal without moving the item");
   var modal=core.MainModule.Types.Single(t=>t.Name=="ItemPickupRuleModal");
   Check(Calls(auto.Methods.Single(m=>m.Name=="EditItemRules")).Any(m=>m.DeclaringType==modal&&m.Name=="Show"),"right-click rule editing launches the dedicated per-item modal instead of reusing the category property tab");
   Check(Calls(auto.Methods.Single(m=>m.Name=="EditRules")).Any(m=>m.Name=="ShowItemRulesPage")&&Calls(auto.Methods.Single(m=>m.Name=="ShowItemRulesPage")).Any(m=>m.Name=="ShowPage"),"template-level rule navigation opens the dedicated per-item rules page");
   var ui=core.MainModule.Types.Single(t=>t.Name=="InterfaceMenu");
   Check(new[]{"Navigate","SetOpen"}.All(name=>Calls(ui.Methods.Single(m=>m.Name=="ShowPage")).Any(m=>m.Name==name)),"external page requests navigate and activate the existing menu input gate");
   Check(Calls(ui.Methods.Single(m=>m.Name=="get_ModalInputBlocked")).Any(m=>m.DeclaringType==modal&&m.Name=="get_InputBlocked"),"dedicated per-item rule modal participates in the native input blocker gate");
   Check(Calls(add).Any(m=>m.Name=="get_StringTemplateId")&&Calls(add).Any(m=>m.Name=="TemplateLists")&&Calls(add).Any(m=>m.Name=="HasItemRule"),"menu state checks both direct lists and dedicated per-item rule state");
   Check(new[]{"RefreshTemplates","RefreshPolicy"}.All(name=>Calls(auto.Methods.Single(m=>m.Name=="TemplateLists")).Any(m=>m.Name==name)),"every menu opening refreshes membership from the current saved configuration");
   Check(new[]{"RefreshTemplates","RefreshPolicy","SetItemList","SaveTemplates","SaveBlocked"}.All(name=>Calls(auto.Methods.Single(m=>m.Name=="SetTemplateList")).Any(m=>m.Name==name)),"context changes update and save the same two lists used by the sidebar");
   var callbacks=menu.NestedTypes.SelectMany(t=>t.Methods).Where(m=>Calls(m).Any(c=>c.Name=="SetPickupList")).ToArray();
   Check(callbacks.Length==3&&callbacks.All(m=>m.DeclaringType.DeclaringType==menu)&&Calls(menu.Methods.Single(m=>m.Name=="ClearButtons")).Any(m=>m.Name=="IsAssistantButton"),"all new callback owners remain recognizable by native-menu hot-reload cleanup");
   var change=Calls(menu.Methods.Single(m=>m.Name=="SetPickupList"));
   Check(change.Any(m=>m.Name=="SetTemplateList")&&change.Any(m=>m.Name=="Close")&&!change.Any(m=>m.Name=="TryRunNetworkTransaction"),"list actions save configuration and close the menu without moving the clicked item");
  }
  using(var native=AssemblyDefinition.ReadAssembly(Path.Combine(gameRoot,"BepInEx/interop/Assembly-CSharp.dll"))){
   var context=native.MainModule.Types.Single(t=>t.FullName=="EFT.UI.ItemUiContext");
   Check(context.Methods.Any(m=>m.Name=="ShowContextMenu"&&m.Parameters.Count>0&&m.Parameters[0].ParameterType.Name=="ItemContext"),"installed native context-menu hook still receives the clicked item context");
  }
  Console.WriteLine($"PASS {count} item context pickup-list checks");
 }
}
