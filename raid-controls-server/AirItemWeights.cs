using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LocalRaidShared;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Location;
using System.Text.Json;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
namespace LocalRaidControls;
public static partial class Patches {
 // The native parent loop decrements its slot counter on false. Consume skipped slots
 // under independent rules so a forbidden/exhausted candidate pool cannot loop forever.
 static void FinishWeightedAir(ref bool __result){if(airdrop?.HasItemWeights==true||airdrop?.HasCategoryWeights==true)__result=true;}
 static double AirFactor(string template,double price){
  if(airdrop!.HasItemWeights&&airdrop.ItemWeights.TryGetValue(template,out var value))return value;
  double cat=airdrop.CategoryFactor(CategoryOf(template));
  if(cat==0)return 0;
  double high=airdrop.AirdropEnabled&&price>=airdrop.ValueThreshold?airdrop.AirdropWeight:1;
  double product=cat*high;
  return double.IsPositiveInfinity(product)?double.MaxValue:product;
 }
 // Report only the finished crate, excluding attached and nested items.
 static readonly object receiptLock=new();
 static void ReportAirdrop(GetAirdropLootResponse __result){
  if(airdrop is not {} settings || __result?.Container==null)return;
  try{
   var items=__result.Container.ToArray();
   if(items.Length==0)return;
   var top=items.Where(item=>item.ParentId==items[0].Id.ToString()).ToArray();
   var receipt=new {
    serverPid=Environment.ProcessId,utc=DateTime.UtcNow,
    icon=__result.Icon.ToString(),count=top.Length,
    highValue=top.Count(item=>Price(item.Template.ToString())>=settings.ValueThreshold),
    threshold=settings.ValueThreshold,quality=settings.AirdropEnabled?settings.AirdropQuality:0
   };
   string file=System.IO.Path.Combine(Home,"last-airdrop.json");
   lock(receiptLock){
    File.WriteAllText(file+".tmp",JsonSerializer.Serialize(receipt));
    File.Move(file+".tmp",file,true);
   }
  }catch(Exception error){Log.Warning("Airdrop summary: "+error.Message);}
 }
 // The 48982 server samples item pools without replacement. Pass it a
 // per-request copy so exclusions and quality never accumulate in the database.
#if EFT_48982
 static void WeightAirPools(ref Dictionary<MongoId,AirdropItemPool> __0){
  var settings=airdrop;
  if(settings==null || (!settings.HasItemWeights && !settings.HasCategoryWeights && (!settings.AirdropEnabled || settings.AirdropWeight==1)))return;
  var adjusted=new Dictionary<MongoId,AirdropItemPool>(__0.Count);
  foreach(var (category,pool) in __0){
   var entries=pool.Items.ToArray();
   var weights=LootWeightMath.Scale(entries.Select(entry=>{
    string id=entry.Key.ToString();
    return (entry.Value,AirFactor(id,Price(id)));
   }).ToArray());
   var candidates=new Dictionary<MongoId,double>(entries.Length);
   for(int index=0;index<entries.Length;index++)
    if(weights[index]>0)candidates.Add(entries[index].Key,weights[index]);
   adjusted.Add(category,pool with {Items=candidates});
  }
  __0=adjusted;
 }
#endif
 static void AirWeightPatches(Harmony harmony){
#if EFT_48982
  harmony.Patch(AccessTools.Method(typeof(LootGenerator),nameof(LootGenerator.CreateItemPoolLoot)),
   prefix:new HarmonyMethod(typeof(Patches),nameof(WeightAirPools)));
#endif
  foreach(string name in new[]{"FindAndAddRandomItemToLoot","FindAndAddRandomPresetToLoot"})harmony.Patch(AccessTools.Method(typeof(LootGenerator),name),transpiler:new HarmonyMethod(typeof(Patches),nameof(AirWeightBoundary)));}
 static IEnumerable<CodeInstruction> AirWeightBoundary(IEnumerable<CodeInstruction> input){int found=0;foreach(var code in input){if(code.operand is MethodInfo method&&method.DeclaringType==typeof(RandomUtil)&&method.Name=="GetArrayValue"&&method.IsGenericMethod){var type=method.GetGenericArguments().Single();if(type!=typeof(TemplateItem)&&type!=typeof(Preset))throw new InvalidOperationException("Unexpected air loot candidate type");found++;code.opcode=OpCodes.Call;code.operand=AccessTools.Method(typeof(Patches),type==typeof(TemplateItem)?nameof(DrawAirItem):nameof(DrawAirPreset));}yield return code;}if(found!=1)throw new InvalidOperationException("Airdrop random draw layout changed");}
 static TemplateItem DrawAirItem(RandomUtil random,IEnumerable<TemplateItem> source){if(airdrop?.HasItemWeights!=true&&airdrop?.HasCategoryWeights!=true)return random.GetArrayValue(source);var items=source.ToArray();var weights=LootWeightMath.Scale(items.Select(i=>(1d,AirFactor(i.Id.ToString(),Price(i.Id.ToString())))).ToArray());int chosen=LootWeightMath.Pick(weights,random.GetDouble(0,1));return chosen<0?throw new InvalidOperationException("Empty weighted airdrop pool"):items[chosen];}
 static Preset DrawAirPreset(RandomUtil random,IEnumerable<Preset> source){if(airdrop?.HasItemWeights!=true&&airdrop?.HasCategoryWeights!=true)return random.GetArrayValue(source);var items=source.ToArray();var weights=LootWeightMath.Scale(items.Select(p=>(1d,AirFactor(p.Encyclopedia?.ToString()??"",(p.Items??[]).Sum(i=>Price(i.Template.ToString()))))).ToArray());int chosen=LootWeightMath.Pick(weights,random.GetDouble(0,1));return chosen<0?throw new InvalidOperationException("Empty weighted airdrop preset pool"):items[chosen];}
}
