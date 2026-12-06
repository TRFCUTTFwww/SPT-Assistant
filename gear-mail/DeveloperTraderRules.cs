using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace LocalGearMail;

internal static class DeveloperTraderRules {
 public const string Id="a7d000000000000000000001";
 public const string ItemRoot="54009119af1c881c07000029";

 public static void ConfigureBuying(TraderBase trader,IEnumerable<MongoId> templates){
  if(trader.Id.ToString()!=Id)return;
  trader.Avatar=DeveloperTraderImages.Route;
  // The root covers future descendants; explicit templates also cover custom
  // items whose authors did not put them below the standard item root.
  trader.ItemsBuy=new(){Category=[new(ItemRoot)],IdList=templates.ToHashSet()};
  trader.ItemsBuyProhibited=new(){Category=[],IdList=[]};
 }

 public static void ConfigureSales(TraderBase trader,TraderAssort assort){
  if(trader.Id.ToString()!=Id)return;
  // Do not advertise Jaeger's four loyalty tiers after cloning his identity.
  // An empty custom catalogue is valid and still permits the sell tab.
  trader.ItemsSell=[];
  foreach(var group in assort.Items.Where(i=>i.ParentId=="hideout"&&assort.LoyalLevelItems.ContainsKey(i.Id))
   .GroupBy(i=>assort.LoyalLevelItems[i.Id]))
   trader.ItemsSell[group.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)]=new(){Category=[],IdList=group.Select(i=>i.Template).ToHashSet()};
 }
}
