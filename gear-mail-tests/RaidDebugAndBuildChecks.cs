using System.Text.Json;
using LocalGearMail;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Utils;
using Path=System.IO.Path;

internal static class RaidDebugAndBuildChecks {
 internal static void Run(){
  int checks=0;void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
  var json=new JsonUtil([new SPTarkov.Server.Core.Utils.Json.SptJsonConverterRegistrator()]);
  MongoId eq=new(),bag=new(),ammo=new(),gun=new(),scope=new(),pockets=new(),secure=new(),stash=new(),session=new(),template=new();
  var pmc=new PmcData{Inventory=new(){Equipment=eq,Stash=stash,Items=[
   new(){Id=eq,Template=template},new(){Id=stash,Template=template},
   new(){Id=bag,Template=template,ParentId=eq.ToString(),SlotId="Backpack"},
   new(){Id=ammo,Template=template,ParentId=bag.ToString(),SlotId="main",Location=new ItemLocation{X=2,Y=3},Upd=new(){StackObjectsCount=87,SpawnedInSession=false}},
   new(){Id=gun,Template=template,ParentId=eq.ToString(),SlotId="FirstPrimaryWeapon",Upd=new(){Repairable=new(){Durability=17,MaxDurability=53}}},
   new(){Id=scope,Template=template,ParentId=gun.ToString(),SlotId="mod_scope"},
   new(){Id=pockets,Template=template,ParentId=eq.ToString(),SlotId="Pockets"},
   new(){Id=secure,Template=template,ParentId=eq.ToString(),SlotId="SecuredContainer"}]}};
  string before=json.Serialize(pmc.Inventory)!;
  var snapshot=DebugRaidSettlement.Capture(session,true,pmc,json) with{ServerId="woods.pmc-test"};
  pmc.Inventory.Items![3].Upd!.StackObjectsCount=1;pmc.Inventory.Items[3].Upd!.SpawnedInSession=true;
  pmc.Inventory.Items[4].Upd!.Repairable!.Durability=0;pmc.Inventory.Items.RemoveAll(i=>i.Id==scope);
  pmc.Inventory.Items.Add(new(){Id=new MongoId(),Template=template,ParentId=bag.ToString(),SlotId="main",Upd=new(){SpawnedInSession=false}});
  var restored=json.Deserialize<PmcData>(snapshot.Profile.GetRawText())!;
  Check(json.Serialize(restored.Inventory)==before,"JSON restores exact entry quantities, durability, attachments, location and IDs despite non-FIR loot");
  Check(DebugRaidSnapshot.Field(snapshot.Profile,"Stats").ValueKind==JsonValueKind.Undefined,"inventory snapshot excludes unrelated progression");
  Check(restored.Inventory!.Items!.Single(i=>i.Id==ammo).Upd!.StackObjectsCount==87,"merged and consumed ammo restored to entry quantity");
  string dir=Path.Combine(Path.GetTempPath(),"raid-debug-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{
   for(int i=0;i<8;i++){
    var current=snapshot with{ServerId="woods.pmc-"+i};current.Write(dir);
    new LatestDebugRaid(current,DebugRaidSettlement.InventoryJson(pmc,json),DateTime.UtcNow.ToString("O")).Write(dir);
   }
   Check(Directory.GetFiles(dir,"*.json").Length==2,"only active entry and latest outcome JSON remain after multiple debug raids");
   Check(DebugRaidSnapshot.Read(dir,session.ToString(),"woods.pmc-0")==null,"old raid identity never reuses another raid's entry");
   Check(DebugRaidSnapshot.Read(dir,session.ToString(),"woods.pmc-7")!.Profile.GetRawText()==snapshot.Profile.GetRawText(),"entry JSON survives process/module reload");
   var latest=LatestDebugRaid.Read(dir,session.ToString())!;
   Check(latest.Entry.ServerId=="woods.pmc-7"&&!latest.Recovered,"latest outcome replaces prior recovery slot");
   (latest with{Recovered=true,BeforeRecovery=snapshot.Profile}).Write(dir);
   Check(LatestDebugRaid.Read(dir,session.ToString())!.Recovered,"recovery consumed marker persists");
   Check(!Directory.GetFiles(dir).Any(p=>p.EndsWith(".sqlite")||p.EndsWith(".tmp")),"debug storage creates no database or leftover staging files");
   bool rejected=false;try{(snapshot with{Profile=JsonSerializer.SerializeToElement(new{Inventory=new{Items="broken"}})}).Write(dir);}catch(InvalidDataException){rejected=true;}
   Check(rejected,"invalid entry inventory is refused before replacing a valid snapshot");
   Check(DebugRaidSnapshot.Active(dir,session.ToString())?.ServerId=="woods.pmc-7","debug raid state survives module reload until settlement");
   (snapshot with{Settled=true}).Write(dir);Check(DebugRaidSnapshot.Active(dir,session.ToString())==null,"settled debug raid cannot suppress later manual actions");
   snapshot.Write(dir);DebugRaidSnapshot.ClearActive(dir,session.ToString());Check(DebugRaidSnapshot.Active(dir,session.ToString())==null,"ordinary raid start clears abandoned debug state");
   bool badOutcome=false;try{new LatestDebugRaid(snapshot,JsonSerializer.SerializeToElement(new{Inventory=new{Items="broken"}}),"now").Write(dir);}catch(InvalidDataException){badOutcome=true;}
   Check(badOutcome&&LatestDebugRaid.Read(dir,session.ToString())!.Recovered,"invalid recovery inventory never replaces the valid latest snapshot");
  }finally{Directory.Delete(dir,true);}
  var build=new EquipmentBuild{Id=new MongoId(),Root=eq,Name="native test",Items=restored.Inventory.Items!.Where(i=>i.Id!=stash&&i.Id!=pockets).ToList()};
  string originalBuild=json.Serialize(build)!;
  var imported=NativeScavBuildRules.Capture(build,restored.Inventory,json);
  var importedAgain=NativeScavBuildRules.Capture(build,restored.Inventory,json);
  Check(json.Serialize(imported)==json.Serialize(importedAgain),"import revision is stable when native build and fallback pockets are unchanged");
  Check(imported.Items.Any(i=>i.Id==scope)&&imported.Items.Single(i=>i.Id==ammo).Upd!.StackObjectsCount==87,"native build preserves nested attachments and ammunition");
  Check(!imported.Items.Any(i=>i.Id==secure)&&imported.Items.Any(i=>i.SlotId=="Pockets"),"native import excludes PMC secure container and fills omitted Scav pockets");
  imported.Items.Single(i=>i.Id==gun).Upd!.Repairable!.Durability=9;
  Check(json.Serialize(build)==originalBuild,"editing imported draft cannot modify native saved build");
  var scavRoot=new MongoId();var scav=new BotBaseInventory{Equipment=scavRoot,Items=[new(){Id=scavRoot,Template=template}]};
  ScavLoadoutRules.Apply(scav,imported);
  Check(scav.Items!.All(i=>i.Id==scavRoot||!imported.Items.Any(s=>s.Id==i.Id)),"applying native build remaps all imported instance IDs");
  int count=scav.Items.Count;ScavLoadoutRules.Apply(scav,imported);Check(scav.Items.Count==count,"repeated application replaces equipment without duplication");
  var bad=build with{Items=[..build.Items!,build.Items![0]]};bool duplicateRejected=false;
  try{NativeScavBuildRules.Capture(bad,restored.Inventory,json);}catch(ArgumentException){duplicateRejected=true;}
  Check(duplicateRejected,"duplicate IDs in malformed native build are refused");
  Check(typeof(SPTarkov.Server.Core.Services.InRaid.LocationLifecycleService).GetMethod("EndLocalRaidAsync")!=null,"current server raid-end contract exists");
  Check(typeof(SPTarkov.Server.Core.Services.Commerce.TarcoinStoreService).GetMethod("DepositCarriedTarcoinsAsync")!.ReturnType==typeof(Task<int>),"debug coin-deposit suppression matches native Task<int> contract");
  try{
   var saves=(SPTarkov.Server.Core.Servers.SaveServer)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(SPTarkov.Server.Core.Servers.SaveServer));
   Check(RaidHistoryService.Install(saves,json),"history/debug Harmony patches install against current server signatures");
  }finally{new HarmonyLib.Harmony("local.spt5.raid-history").UnpatchSelf();}
  Console.WriteLine($"PASS {checks} debug JSON rollback/recovery and native Scav equipment-build checks");
 }
}
