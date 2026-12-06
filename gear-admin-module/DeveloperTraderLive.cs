using HarmonyLib;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LocalGearMail;

internal static class DeveloperTraderLive {
 static TemplateTable templates=null!;
 static bool imagesRegistered;
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Trader,object> configured=new();
 internal static void Install(Harmony harmony,TemplateTable table){
  templates=table;
  harmony.Patch(AccessTools.Method(typeof(TradersTable),nameof(TradersTable.GetTrader)),
   postfix:new HarmonyMethod(typeof(DeveloperTraderLive),nameof(Configure)));
  harmony.Patch(AccessTools.Method(typeof(ImageRouter),nameof(ImageRouter.CanHandle)),
   prefix:new HarmonyMethod(typeof(DeveloperTraderLive),nameof(RegisterImages)));
 }
 static void RegisterImages(ImageRouter __instance){if(!imagesRegistered)imagesRegistered=DeveloperTraderImages.Register(__instance);}
 static void Configure(Trader? __result){
  if(__result?.Base?.Id.ToString()!=DeveloperTraderRules.Id)return;
  configured.GetValue(__result,trader=>{
   DeveloperTraderRules.ConfigureBuying(trader.Base,templates.Items.Values.Where(i=>i.Type=="Item").Select(i=>i.Id));
   if(trader.Assort!=null)DeveloperTraderRules.ConfigureSales(trader.Base,trader.Assort);
   return new();
  });
 }
}
