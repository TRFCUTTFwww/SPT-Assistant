using LocalSpt5Esp;
using Advice=LocalSpt5Esp.GearReadinessRules.Advice;

internal static class PlacementLayerReadinessChecks {
 sealed class Bag(string id,bool storage=true){internal string Id=id;internal bool Storage=storage;internal List<Bag> Children=[];}
 sealed record Window(string Id,bool Topmost,int Layer,bool Picture=false);
 internal static int Run(){
  int checks=0;void Check(bool condition,string label){checks++;if(!condition)throw new InvalidOperationException(label);}
  IEnumerable<Bag> Order(Bag? secure,Bag? pack,Bag? vest=null,Bag? pockets=null)=>AutoPlacementRules.Destinations(secure,pack,vest,pockets,b=>b.Children,b=>b.Id,b=>b.Storage);
  var secure=new Bag("secure");var docs=new Bag("docs");var injector=new Bag("injector");var dogtags=new Bag("dogtags");secure.Children.AddRange([docs,injector,dogtags]);
  var backpack=new Bag("backpack");var innerBag=new Bag("nested backpack");var ammo=new Bag("ammo");backpack.Children.Add(innerBag);innerBag.Children.Add(ammo);
  var vest=new Bag("vest");var vestCase=new Bag("vest case");vest.Children.Add(vestCase);var pockets=new Bag("pockets");
  var order=Order(secure,backpack,vest,pockets).Select(b=>b.Id).ToArray();
  Check(order.SequenceEqual(new[]{"docs","injector","dogtags","ammo","nested backpack","backpack","vest case","vest","pockets"}),"secure cases precede backpack cases and outer cells, then vest and pockets");
  Check(!order.Contains("secure"),"secure loose cells are excluded");
  Check(Order(secure,backpack).First(b=>b.Id is "docs" or "backpack")==docs,"a secure free cell wins over a lower priority existing stack");
  Check(Order(secure,backpack).First(b=>b.Id is "ammo" or "backpack")==ammo,"a full or incompatible secure case falls through to a backpack case");
  Check(Order(secure,backpack).First(b=>b.Id=="backpack")==backpack,"full cases fall through to backpack cells");
  var ancestry=new Dictionary<string,int>{{"dogtag",0},{"category",1},{"root",2}};
  var exact=AutoPlacementRules.Specificity(new[]{new[]{"dogtag"}},ancestry);var general=AutoPlacementRules.Specificity(new[]{new[]{"dogtag","key","money"}},ancestry);var broad=AutoPlacementRules.Specificity(new[]{new[]{"root"}},ancestry);
  Check(exact.CompareTo(general)<0&&general.CompareTo(broad)<0,"exact and narrower native acceptance lists favor dedicated cases");
  Check(AutoPlacementRules.Specificity(new[]{Array.Empty<string>(),new[]{"unrelated"}},ancestry)==(int.MaxValue,int.MaxValue),"unfiltered or nonmatching bags do not outrank a dedicated case");
  Check(AutoPlacementRules.Destinations(secure,backpack,vest,pockets,b=>b.Children,b=>b.Id,b=>b.Storage,b=>b==dogtags?exact:b==docs?broad:(int.MaxValue,int.MaxValue)).First()==dogtags,"dedicated case wins within secure tier while backpack and outer-root priority remain intact");
  Check(!Order(secure,null).Any(b=>b.Id=="missing"),"no destination stays a failure");
  Check(!Order(null,null).Any()&&Order(null,null,null,pockets).Single()==pockets,"missing equipment and pockets-only loadouts");
  docs.Children.Add(secure);backpack.Children.Add(docs);
  Check(Order(secure,backpack).Select(b=>b.Id).Distinct().Count()==Order(secure,backpack).Count(),"cycles and repeated native IDs do not repeat targets");
  var plain=new Bag("plain",false);backpack.Children.Add(plain);Check(!Order(secure,backpack).Contains(plain),"non-storage items cannot become targets");
  var deep=new Bag("deep");var cursor=deep;for(int i=0;i<12000;i++){var next=new Bag("depth"+i);cursor.Children.Add(next);cursor=next;}
  Check(Order(null,deep).Count()==12001&&Order(null,deep).First()==cursor,"deep modded nesting is iterative and complete");
  var many=new Bag("many");for(int i=0;i<10001;i++)many.Children.Add(new Bag("case"+i));Check(Order(null,many).Count()==10002,"large case lists are not truncated");
  var windows=new[]{new Window("normal max",false,int.MaxValue),new Window("pin min",true,int.MinValue),new Window("low",false,-1),new Window("equal a",false,7),new Window("equal b",false,7)};
  var ordered=HudLayerRules.Ordered(windows,w=>w.Topmost,w=>w.Layer).Select(w=>w.Id).ToArray();
  Check(ordered.SequenceEqual(new[]{"low","equal a","equal b","normal max","pin min"}),"stable numeric ordering supports full Int32 range and topmost group");
  Check(ordered.Reverse().First()=="pin min","layout overlap hit tests select the front window");
  var pictureOrder=new[]{new Window("hud",false,0),new Window("picture one",false,0,true),new Window("picture two",false,0,true)};
  Check(HudLayerRules.Ordered(pictureOrder,w=>w.Topmost,w=>w.Layer,w=>w.Picture).Select(w=>w.Id).SequenceEqual(new[]{"picture one","picture two","hud"}),"equal-layer pictures stay behind HUD even when imported after it");
  Check(HudLayerRules.Ordered(pictureOrder.Append(new Window("raised picture",false,int.MaxValue,true)),w=>w.Topmost,w=>w.Layer,w=>w.Picture).Last().Id=="raised picture","explicit numeric image layer still wins over default HUD layer");
  Check(HudLayerRules.Ordered(pictureOrder.Append(new Window("pinned picture",true,int.MinValue,true)),w=>w.Topmost,w=>w.Layer,w=>w.Picture).Last().Id=="pinned picture","explicitly pinned pictures retain their foreground group");
  foreach(string phase in new[]{"Inventory","ScavInventory","TransferItemsInRaid"})foreach(bool visible in new[]{false,true}){bool inventory=HudLayerRules.InventoryOpen(phase,visible);Check(inventory&&!HudLayerRules.Visible(false,inventory,false)&&HudLayerRules.Visible(true,inventory,false),"all native inventory routes hide unpinned pictures and keep pinned pictures");}
  Check(HudLayerRules.InventoryOpen("BattleUI",true)&&HudLayerRules.InventoryOpen(null,true),"native inventory root covers raid Tab opening and screen-controller transitions");
  Check(!HudLayerRules.InventoryOpen("BattleUI",false)&&!HudLayerRules.InventoryOpen("SelectLocation",false)&&!HudLayerRules.InventoryOpen("MainMenu",false),"ordinary gameplay, map selection and menu remain visible");
  foreach(bool topmost in new[]{false,true})foreach(bool tab in new[]{false,true})foreach(bool editing in new[]{false,true})Check(HudLayerRules.Visible(topmost,tab,editing)==(!editing&&(!tab||topmost)),"visibility is explicit for every Tab, editing, and pin state");
  Advice Evaluate(double current,double maximum,double standard=100,double warn=70,double replace=70)=>GearReadinessRules.Evaluate(current,maximum,standard,warn,replace);
  foreach(var a in Enum.GetValues<Advice>())foreach(var b in Enum.GetValues<Advice>())Check(GearReadinessRules.Merge(a,b)==(Advice)Math.Max((int)a,(int)b),"one outer garment combines fitted-part advice, with replacement taking precedence");
  Check(Evaluate(100,100)==Advice.None&&Evaluate(70,100)==Advice.None,"pristine and exact warning boundary do not warn");
  Check(Evaluate(60,100)==Advice.Repair&&Evaluate(0,100)==Advice.Repair,"repairable current wear advises repair");
  Check(Evaluate(60,60)==Advice.Replace&&Evaluate(20,60)==Advice.Replace,"a low maximum advises replacement even when fully repaired");
  Check(Evaluate(70,70)==Advice.None&&Evaluate(45,75)==Advice.Repair,"maximum threshold boundary and otherwise viable repair");
  Check(Evaluate(0,0)==Advice.Replace,"zero remaining maximum advises replacement");
  Check(Evaluate(30,40,50)==Advice.Repair&&Evaluate(30,30,50)==Advice.Replace,"compare against each template standard, not a hardcoded 100");
  Check(Evaluate(50,1000)==Advice.None&&Evaluate(500,10000)==Advice.None&&Evaluate(1000,1000)==Advice.None,"boosted item values are excluded even with enormous current/maximum gaps");
  Check(Evaluate(101,100)==Advice.None&&Evaluate(80,75)==Advice.None,"invalid over-standard or over-maximum current is excluded");
  foreach(double invalid in new[]{double.NaN,double.PositiveInfinity,double.NegativeInfinity,-1})Check(Evaluate(invalid,100)==Advice.None&&Evaluate(50,invalid)==Advice.None&&Evaluate(50,100,invalid)==Advice.None,"invalid durability is ignored");
  Check(Evaluate(1,100,100,0,0)==Advice.None&&Evaluate(80,100,100,90,70)==Advice.Repair&&Evaluate(80,80,100,70,90)==Advice.Replace,"independent configurable warning and replacement thresholds");
  foreach(string phase in new[]{"SelectLocation","KeyAccess","MapPoints","MatchMakerAccept","Insurance","TimeHasCome","OfflineRaid","FinalCountdown"})Check(GearReadinessRules.Active(false,phase,false)&&!GearReadinessRules.Active(true,phase,true),"preparation stages are visible and formal raid start always hides");
  Check(GearReadinessRules.Active(true,"None",false)&&GearReadinessRules.Active(true,"BattleUI",false)&&!GearReadinessRules.Active(false,"None",false),"loading/countdown keeps an existing reminder without creating one on startup");
  foreach(string phase in new[]{"MainMenu","Inventory","Hideout","SelectRaidSide","ExitStatus","SessionStatistics"})Check(!GearReadinessRules.Active(true,phase,false),"cancel/back/debrief clears the preparation reminder");
  Console.WriteLine($"PASS placement, HUD layering and pre-raid durability behavior ({checks} checks)");return checks;
 }
}
