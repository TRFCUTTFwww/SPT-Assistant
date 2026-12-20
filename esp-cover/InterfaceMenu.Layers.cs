using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class InterfaceMenu {
 static readonly List<(string Id,Slot Slot,Action Draw,int Order)> hudWindows=[];
 static bool nativeInventoryOpen;
 static string layoutSelection="";
 static Vector2 layoutScroll;
 static void BoxSelection(Rect bounds){RaidLoot.Line(bounds.min,new(bounds.xMax,bounds.yMin),Accent,2);RaidLoot.Line(new(bounds.xMax,bounds.yMin),bounds.max,Accent,2);RaidLoot.Line(bounds.max,new(bounds.xMin,bounds.yMax),Accent,2);RaidLoot.Line(new(bounds.xMin,bounds.yMax),bounds.min,Accent,2);}
 static IEnumerable<KeyValuePair<string,Slot>> OrderedSlots()=>HudLayerRules.Ordered(slots,p=>p.Value.Topmost.Value,p=>p.Value.Layer.Value,p=>PictureWindows.Contains(p.Key));
 internal static void SelectLayoutSlot(string id){if(!slots.ContainsKey(id)||layoutSelection==id)return;layoutSelection=id;PictureWindows.SelectForLayout(id);}
 internal static bool PreviewImageVisible(string id)=>slots.TryGetValue(id,out var slot)&&HudLayerRules.Visible(slot.Topmost.Value,nativeInventoryOpen,false);
 internal static void BeginWindows(){
  hudWindows.Clear();
  string? screen=EFT.UI.Screens.EftScreenManager.Instance?.CurrentScreenController?.ScreenType.ToString();
  nativeInventoryOpen=HudLayerRules.InventoryOpen(screen,EFT.UI.CommonUI.Instance?.InventoryScreen?.gameObject.activeInHierarchy==true);
 }
 internal static void QueueWindow(string id,Action draw){
  if(slots.TryGetValue(id,out var slot)&&HudLayerRules.Visible(slot.Topmost.Value,nativeInventoryOpen,Editing))hudWindows.Add((id,slot,draw,hudWindows.Count));
 }
 internal static void DrawWindows(){
  try{
   hudWindows.Sort(static (a,b)=>{
    int order=a.Slot.Topmost.Value.CompareTo(b.Slot.Topmost.Value);if(order!=0)return order;
    order=a.Slot.Layer.Value.CompareTo(b.Slot.Layer.Value);if(order!=0)return order;
    order=(PictureWindows.Contains(a.Id)?0:1).CompareTo(PictureWindows.Contains(b.Id)?0:1);
    return order!=0?order:a.Order.CompareTo(b.Order);
   });
   using var scale=UiScale.Begin();
   foreach(var window in hudWindows){
    long stamp=RuntimePerformance.Start();try{window.Draw();}catch(Exception error){Plugin.Self.Error(error);}finally{RuntimeCosts.Mark(ref stamp,window.Id.StartsWith("picture-",StringComparison.Ordinal)?CostStage.HudPicture:window.Id switch{"warehouse-targets"=>CostStage.HudWarehouse,"status"=>CostStage.HudStatus,"vitals"=>CostStage.HudVitals,"magazine"=>CostStage.HudMagazine,"armor"=>CostStage.HudArmor,"navigation"=>CostStage.HudNavigation,"hits"=>CostStage.HudHits,"incoming"=>CostStage.HudIncoming,"population"=>CostStage.HudPopulation,"exfil"=>CostStage.HudExfil,"chat"=>CostStage.HudChat,"raidclock"=>CostStage.HudRaidClock,"aggro"=>CostStage.HudAggro,"damagepreview"=>CostStage.HudDamagePreview,_=>CostStage.HudOther});GUI.color=Color.white;}
   }
  }finally{hudWindows.Clear();}
 }
 static void DrawLayerControls(Rect rect){
  var ordered=OrderedSlots().ToArray();if(ordered.Length==0)return;
  int index=Array.FindIndex(ordered,p=>p.Key==layoutSelection);if(index<0)index=0;
  if(Button(new(rect.x,rect.y,30,26),"‹"))index=(index+ordered.Length-1)%ordered.Length;
  if(Button(new(rect.xMax-30,rect.y,30,26),"›"))index=(index+1)%ordered.Length;
  var pair=ordered[index];SelectLayoutSlot(pair.Key);var slot=pair.Value;
  Label(new(rect.x+36,rect.y,rect.width-72,26),slot.Name,null,12);
  DrawEntry(slot.Layer,new(rect.x,rect.y+32,rect.width,76),"层级（数值越大越靠前）");
  bool chosen=GUI.Toggle(new(rect.x+8,rect.y+116,rect.width-16,28),slot.Topmost.Value,I18n.Text("置顶（允许覆盖原生 Tab 页面）"));if(chosen!=slot.Topmost.Value)slot.Topmost.Value=chosen;
  if(slot.AutoSize is {} automatic&&Button(new(rect.x,rect.y+150,rect.width,30),AutoSizeLabel(pair.Key,automatic.Value),automatic.Value))automatic.Value=!automatic.Value;
 }
}
