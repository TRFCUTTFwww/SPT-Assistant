using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Utils;
namespace LocalGearMail;
[Injectable(TypePriority=OnLoadOrder.TraderRegistration+5)]
public sealed class DeveloperTrader(TemplateTable templates,TradersTable traders,LocaleTable locales,TraderConfig config,JsonUtil json):IOnLoad {
 bool localeRegistered;
 public const string Id=DeveloperTraderRules.Id;
 static string Offer(string key)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("Developer:"+key))).ToLowerInvariant()[..24];
 public Task OnLoadAsync(CancellationToken ct){Rebuild();return Task.CompletedTask;}
 public void Rebuild(){
  if(!LocalGearMail.FunItemPolicy.DeveloperTraderEnabledAtStartup)return;
  var source=traders.GetTrader("5c0647fdd443bc2504c2d371")??throw new InvalidOperationException("Trader base missing");
  var baseData=JsonNode.Parse(json.Serialize(source.Base)!)!;
  baseData["_id"]=Id;baseData["name"]="Developer";baseData["surname"]="Developer";baseData["nickname"]="Developer";baseData["location"]="N/A";baseData["description"]="N/A";
  baseData["unlockedByDefault"]=true;baseData["availableInRaid"]=false;baseData["customization_seller"]=false;baseData["medic"]=false;
  if(baseData["loyaltyLevels"] is JsonArray levels&&levels.Count>0){var first=levels[0]!.DeepClone();first["minLevel"]=1;first["minSalesSum"]=0;first["minStanding"]=0;baseData["loyaltyLevels"]=new JsonArray(first);}
  var trader=new Trader{Base=json.Deserialize<TraderBase>(baseData.ToJsonString())!,Assort=new(){Items=[],BarterScheme=[],LoyalLevelItems=[]},QuestAssort=new(){{"Started",new()},{"Success",new()},{"Fail",new()}},Dialogue=[]};
  DeveloperTraderRules.ConfigureBuying(trader.Base,templates.Items.Values.Where(i=>i.Type=="Item").Select(i=>i.Id));
  using var originals=JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory,"SPT_Data","database","templates","items.json")));
  var vanilla=originals.RootElement.EnumerateObject().Select(x=>x.Name).ToHashSet();
  var prices=templates.Handbook!.Items!.Where(x=>x.Price>0).GroupBy(x=>x.Id.ToString()).ToDictionary(x=>x.Key,x=>x.First().Price!.Value);
  var custom=templates.Items.Where(x=>x.Value.Type=="Item"&&!vanilla.Contains(x.Key.ToString())&&prices.ContainsKey(x.Key.ToString())&&x.Value.Properties?.QuestItem!=true).Select(x=>x.Key.ToString()).ToHashSet();
  var all=traders.Values.Where(t=>t.Assort!=null).ToArray();
  bool FunAvailable(string id)=>FunItemPolicy.EnabledAtStartup||!FunItemPolicy.IsFunTemplate(id);
  foreach(string template in custom.Where(FunAvailable).Order()){
   var original=all.OrderBy(t=>t.Base?.Id.ToString()==Id?1:0).SelectMany(t=>t.Assort.Items.Select(item=>(Trader:t,Item:item))).FirstOrDefault(x=>x.Item.Template.ToString()==template&&x.Item.ParentId=="hideout");
   var origin=original.Trader;var rootItem=original.Item;
   MongoId rootOffer=Offer(template);
   if(origin!=null&&rootItem!=null){
    var tree=Tree(origin.Assort.Items,rootItem.Id.ToString());
    var ids=tree.ToDictionary(x=>x.Id.ToString(),x=>x.Id==rootItem.Id?rootOffer.ToString():origin.Base.Id.ToString()==Id?x.Id.ToString():Offer(template+":"+x.Id));
    foreach(var item in tree){var copied=json.Deserialize<Item>(json.Serialize(item)!)!;copied.Id=ids[item.Id.ToString()];copied.ParentId=item.Id==rootItem.Id?"hideout":ids[item.ParentId!];if(item.Id==rootItem.Id){copied.SlotId="hideout";copied.Upd??=new();copied.Upd.StackObjectsCount=999999;copied.Upd.UnlimitedCount=true;}trader.Assort.Items.Add(copied);}
    if(origin.Assort.BarterScheme.TryGetValue(rootItem.Id,out var scheme))trader.Assort.BarterScheme[rootOffer]=json.Deserialize<List<List<BarterScheme>>>(json.Serialize(scheme)!)!;
   }else trader.Assort.Items.Add(new(){Id=rootOffer,Template=template,ParentId="hideout",SlotId="hideout",Upd=new(){StackObjectsCount=999999,UnlimitedCount=true}});
   if(!trader.Assort.BarterScheme.ContainsKey(rootOffer))trader.Assort.BarterScheme[rootOffer]=[[new(){Template="5449016a4bdc2d6f028b456f",Count=prices[template]}]];
   trader.Assort.LoyalLevelItems[rootOffer]=1;
  }
  foreach(var original in all.Where(t=>t.Base?.Id.ToString()!=Id)){
   var roots=original.Assort.Items.Where(i=>i.ParentId=="hideout"&&custom.Contains(i.Template.ToString())).ToArray();
   foreach(var rootItem in roots){var remove=Tree(original.Assort.Items,rootItem.Id.ToString()).Select(i=>i.Id).ToHashSet();original.Assort.Items.RemoveAll(i=>remove.Contains(i.Id));original.Assort.BarterScheme.Remove(rootItem.Id);original.Assort.LoyalLevelItems.Remove(rootItem.Id);}
  }
  DeveloperTraderRules.ConfigureSales(trader.Base,trader.Assort);
  traders[Id]=trader;
  config.UpdateTime.RemoveAll(x=>x.TraderId.ToString()==Id);config.UpdateTime.Add(new(){TraderId=Id,Seconds=new MinMax<int>(3600,3600)});
  if(!localeRegistered){foreach(var locale in locales.Global.Values){locale.AddTransformer(data=>{if(data==null)return data;data[Id+" FullName"]="Developer";data[Id+" FirstName"]="Developer";data[Id+" Nickname"]="Developer";data[Id+" Location"]="N/A";data[Id+" Description"]="N/A";return data;});locale.Clear();}localeRegistered=true;}
  string directory=System.IO.Path.Combine(AppContext.BaseDirectory,"user","mods","LocalGearMail","Minecraft","ProjectE");Directory.CreateDirectory(directory);
  File.WriteAllText(System.IO.Path.Combine(directory,"developer-status.json"),JsonSerializer.Serialize(new{utc=DateTime.UtcNow,id=Id,name="Developer",templates=custom.Where(FunAvailable).Order().ToArray(),offers=trader.Assort!.LoyalLevelItems.Count,vanillaOffers=0,buysAllItems=true,buyTemplates=trader.Base.ItemsBuy?.IdList?.Count??0}));
 }
 static Item[] Tree(IEnumerable<Item> items,string root){var all=items.ToArray();var ids=new HashSet<string>{root};bool changed;do{changed=false;foreach(var item in all)if(item.ParentId!=null&&ids.Contains(item.ParentId))changed|=ids.Add(item.Id.ToString());}while(changed);return all.Where(item=>ids.Contains(item.Id.ToString())).ToArray();}
}

// Optional item modules register their offers after the initial trader identity.
// Collect again before the native trader caches and resupply are initialized.
[Injectable(TypePriority=OnLoadOrder.TraderRegistration+1000)]
public sealed class DeveloperTraderCatalog(DeveloperTrader trader):IOnLoad {
 public Task OnLoadAsync(CancellationToken ct){trader.Rebuild();return Task.CompletedTask;}
}
