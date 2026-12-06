using System.Text.Json;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using LocalSpt.Shared;
using SPTushonka.Common.Http;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class WarehouseTargets {
 internal enum DisplayMode {关闭,常开,按键切换,按住显示}
 internal sealed record Goal(string Template,long Target,long FirTarget,string Source);
 internal static ConfigEntry<bool> StopAtTarget=null!,PickTargets=null!,IncludeHideout=null!;
 static ConfigEntry<DisplayMode> display=null!;static ConfigEntry<KeyCode> key=null!;static ConfigEntry<bool> showCompleted=null!;
 static readonly JsonSerializerOptions options=new(){PropertyNameCaseInsensitive=true};
 static Dictionary<string,long> carried=new(StringComparer.Ordinal);
 static WarehouseSnapshot? snapshot,built;static bool builtHideout;static readonly Dictionary<string,Goal> goals=new();static Goal[] ordered=[];
 static Task<string>? request;static string requestedSession="",session="",status="正在读取仓库与藏身处需求…",query="",selected="",amount="1",raid="";
 static Dictionary<string,long> baseline=new(),baselineFir=new(),pending=new(),pendingFir=new();
 static float nextRead,nextInventory;static int countedFrame=-1;static bool ready,toggled,writing;static Vector2 scroll,hudScroll,catalogScroll;
 static TarkovApplication? application;static float nextApplication;
 const string LedgerKey="LocalSpt5Esp.WarehouseTargetBaseline";
 sealed record Ledger(string Raid,Dictionary<string,long> All,Dictionary<string,long> Fir);
 internal static bool Ready=>ready&&snapshot!=null&&session==RequestHandler.SessionId;
 internal static bool Saving=>request!=null&&writing;
 internal static void Initialize(){const string section="79. 物品目标";
  StopAtTarget=FeatureConfig.Bind(section,"Stop at warehouse target","达到目标后停止自动拾取",true,"以仓库数量为基准，计入本局新增且仍在身上的待带回数量；黑名单与主动放回规则优先。");
  PickTargets=FeatureConfig.Bind(section,"Pick missing targets","自动拾取未达标的目标物品",true,"未达标的目标物品加入拾取白名单，仍遵守黑名单和主动放回规则。");
  IncludeHideout=FeatureConfig.Bind(section,"Use hideout targets","将藏身处下一级需求作为目标",true,"合计所有未施工区域的下一级物品需求；同种物品的手动目标优先。");
  display=FeatureConfig.Bind(section,"Target display","物品目标悬浮窗",DisplayMode.关闭);
  key=FeatureConfig.Bind(section,"Target display key","物品目标悬浮快捷键",KeyCode.None);
  showCompleted=FeatureConfig.Bind(section,"Show completed goals","悬浮窗显示已达标物品",true);
 }
 internal static void AddSlot()=>InterfaceMenu.AddSlot("warehouse-targets","仓库物品目标",new Rect(12,300,440,260));
 static Profile? Pmc(){application??=Singleton<TarkovApplication>.Instance??Singleton<AbstractApplication>.Instance?.TryCast<TarkovApplication>();if(application==null&&Time.unscaledTime>=nextApplication){nextApplication=Time.unscaledTime+10;application=UnityEngine.Object.FindObjectOfType<TarkovApplication>();}return (application?.GetClientBackEndSession()?.TryCast<ClientBackendSession>()??application?.Session?.TryCast<ClientBackendSession>())?.Profile;}
 static void Begin(Dictionary<string,object?> payload){if(request!=null||session.Length==0)return;requestedSession=session;writing=payload.GetValueOrDefault("action") as string=="warehouseGoalSave";request=CharacterDataPanel.Call("/local/gear/data","characterData",payload,session);}
 internal static void Tick(Player? local){
  string current=RequestHandler.SessionId??"";
  if(session!=current){Observe(request);request=null;session=current;snapshot=null;ready=false;selected="";amount="1";goals.Clear();raid="";nextRead=nextInventory=0;writing=false;pending.Clear();pendingFir.Clear();carried.Clear();status="正在读取当前角色仓库…";}
  if(!InterfaceMenu.InputBlocked&&key.Value!=KeyCode.None&&Input.GetKeyDown(key.Value)&&display.Value==DisplayMode.按键切换)toggled=!toggled;
  UpdatePending(local);
  if(request?.IsCompleted==true){var done=request;request=null;try{
   using var doc=JsonDocument.Parse(done.GetAwaiter().GetResult());var root=doc.RootElement;
   if(requestedSession!=session)return;
   if(root.TryGetProperty("err",out var error)&&error.GetInt32()!=0)throw new ArgumentException(root.TryGetProperty("errmsg",out var message)?message.GetString():"物品目标读取失败。");
   var value=CharacterDataPanel.Data(root).GetProperty("snapshot").Deserialize<WarehouseSnapshot>(options)??throw new InvalidDataException("物品目标数据为空。");
   var pmc=Pmc();if(pmc!=null&&pmc.Side!=EPlayerSide.Savage&&pmc.Id!=value.Profile)throw new ArgumentException("角色已切换，正在重新读取物品目标。");
   snapshot=value;ready=true;status="仓库已同步 · "+value.UpdatedUtc.ToLocalTime().ToString("HH:mm:ss");
  }catch(Exception e){ready=false;status=e.Message;}nextRead=Time.unscaledTime+(RaidClock.Active&&ready?30f:5f);}
  RebuildGoals();
  if(request==null&&session.Length>0&&Time.unscaledTime>=nextRead){nextRead=Time.unscaledTime+(RaidClock.Active&&ready?30f:5f);Begin(new(){{"action","warehouseGoals"}});}
 }
 internal static void InvalidateSnapshot()=>nextRead=0;
 static void RebuildGoals(){if(ReferenceEquals(built,snapshot)&&builtHideout==IncludeHideout.Value)return;built=snapshot;builtHideout=IncludeHideout.Value;goals.Clear();ordered=[];if(snapshot==null)return;
  if(IncludeHideout.Value)foreach(var group in snapshot.Hideout.GroupBy(n=>n.Template))goals[group.Key]=new(group.Key,group.Sum(n=>n.Target),group.Where(n=>n.Fir).Sum(n=>n.Target),"藏身处下一级合计");
  foreach(var pair in snapshot.Manual)if(pair.Value>0)goals[pair.Key]=new(pair.Key,pair.Value,0,"手动仓库目标");
  ordered=goals.Values.OrderBy(g=>g.Template,StringComparer.Ordinal).ToArray();
 }
 static void UpdatePending(Player? local){
  if(!RaidClock.Active||local?.Profile?.Inventory?.Equipment==null){if(raid.Length>0)AppDomain.CurrentDomain.SetData(LedgerKey,null);raid="";pending.Clear();pendingFir.Clear();carried.Clear();countedFrame=-1;return;}
  string identity=local.ProfileId+":"+Singleton<GameWorld>.Instance?.Pointer.ToInt64();
  if(raid==identity&&(countedFrame==Time.frameCount||Time.unscaledTime<nextInventory))return;countedFrame=Time.frameCount;nextInventory=Time.unscaledTime+.25f;
  var all=new Dictionary<string,long>();var fir=new Dictionary<string,long>();var seen=new HashSet<string>();
  var equipment=local.Profile.Inventory.Equipment;
  foreach(var item in equipment.GetAllItems()){if(item==null||item.Pointer==equipment.Pointer||!seen.Add(item.Id))continue;long count=Math.Max(1,item.StackObjectsCount);all[item.StringTemplateId]=checked(all.GetValueOrDefault(item.StringTemplateId)+count);if(item.SpawnedInSession)fir[item.StringTemplateId]=checked(fir.GetValueOrDefault(item.StringTemplateId)+count);}
  carried=all;
  if(raid!=identity){raid=identity;Ledger? saved=null;try{if(AppDomain.CurrentDomain.GetData(LedgerKey) is string json)saved=JsonSerializer.Deserialize<Ledger>(json);}catch{}
   if(saved?.Raid==raid){baseline=saved.All;baselineFir=saved.Fir;}else{baseline=new(all);baselineFir=new(fir);AppDomain.CurrentDomain.SetData(LedgerKey,JsonSerializer.Serialize(new Ledger(raid,baseline,baselineFir)));}
  }
  pending=all.ToDictionary(p=>p.Key,p=>Math.Max(0,p.Value-baseline.GetValueOrDefault(p.Key)));pendingFir=fir.ToDictionary(p=>p.Key,p=>Math.Max(0,p.Value-baselineFir.GetValueOrDefault(p.Key)));
 }
 internal static void InventoryChanged(){countedFrame=-1;nextInventory=0;}
 internal static long Carried(string template){UpdatePending(Singleton<GameWorld>.Instance?.MainPlayer);return carried.GetValueOrDefault(template);}
 static (long All,long Fir) Held(string template){var count=snapshot?.Counts.GetValueOrDefault(template);return(count?.All??0,count?.Fir??0);}
 internal static long Missing(string template){if(!goals.TryGetValue(template,out var goal))return long.MaxValue;var held=Held(template);return Math.Max(WarehouseGoals.Missing(goal.Target,held.All,pending.GetValueOrDefault(template)),WarehouseGoals.Missing(goal.FirTarget,held.Fir,pendingFir.GetValueOrDefault(template)));}
 internal static bool Allows(string template,bool fir){
  UpdatePending(Singleton<GameWorld>.Instance?.MainPlayer);
  return Allowance(template,fir)>0;
 }
 internal static long Allowance(string template,bool fir){if(!StopAtTarget.Value)return long.MaxValue;if(!Ready||Saving)return 0;if(!goals.TryGetValue(template,out var goal))return long.MaxValue;var held=Held(template);return WarehouseGoals.Allowance(goal.Target,goal.FirTarget,new(held.All,held.Fir),pending.GetValueOrDefault(template),pendingFir.GetValueOrDefault(template),fir);}
 internal static bool Whitelist(string template,bool fir)=>PickTargets.Value&&Ready&&goals.ContainsKey(template)&&Missing(template)>0&&Allows(template,fir);
 internal static IEnumerable<TaskNeeds.Need> Needs()=>snapshot?.Hideout.Select(n=>{var held=Held(n.Template);return new TaskNeeds.Need("藏身处 · "+AreaName(n.Source),new[]{n.Template},WarehouseGoals.Missing(n.Target,n.Fir?held.Fir:held.All,0),n.Fir,"仓库已有 "+(n.Fir?held.Fir:held.All)+" / 需求 "+n.Target);})??Enumerable.Empty<TaskNeeds.Need>();
 static string AreaName(string source){var split=source.Split(" / ");return int.TryParse(split[0],out int type)?((EAreaType)type).ToString()+" / "+split[1]:source;}
 internal static void Edit(string template){selected=template;amount=(snapshot?.Manual.GetValueOrDefault(template)??1).ToString();InterfaceMenu.ShowWarehouseTargets();nextRead=0;}
 static void SaveTarget(long target){if(!Ready||snapshot==null||request!=null)return;if(selected.Length!=24||selected.Any(c=>!Uri.IsHexDigit(c)))throw new ArgumentException("请选择有效物品，或输入完整物品模板 ID。");Begin(new(){{"action","warehouseGoalSave"},{"id",snapshot.Profile},{"template",selected},{"target",target},{"revision",snapshot.Revision}});}
 internal static void Draw(Rect r){
  float y=r.y;InterfaceMenu.Label(new(r.x,y,r.width-100,28),"仓库物品目标",InterfaceMenu.Accent,18);if(InterfaceMenu.Button(new(r.xMax-88,y,88,28),"刷新"))nextRead=0;y+=36;
  float third=(r.width-16)/3;
  if(InterfaceMenu.Button(new(r.x,y,third,30),StopAtTarget.Value?"达标停止 · 开":"达标停止 · 关",StopAtTarget.Value))StopAtTarget.Value=!StopAtTarget.Value;
  if(InterfaceMenu.Button(new(r.x+third+8,y,third,30),PickTargets.Value?"拾取目标 · 开":"拾取目标 · 关",PickTargets.Value))PickTargets.Value=!PickTargets.Value;
  if(InterfaceMenu.Button(new(r.x+2*(third+8),y,third,30),IncludeHideout.Value?"藏身处目标 · 开":"藏身处目标 · 关",IncludeHideout.Value))IncludeHideout.Value=!IncludeHideout.Value;y+=38;
  if(InterfaceMenu.Button(new(r.x,y,third,30),"悬浮窗："+display.Value)){display.Value=(DisplayMode)(((int)display.Value+1)%4);toggled=false;}
  InterfaceMenu.DrawEntry(key,new(r.x+third+8,y,third,65));if(InterfaceMenu.Button(new(r.x+2*(third+8),y,third,30),showCompleted.Value?"显示已达标":"隐藏已达标",showCompleted.Value))showCompleted.Value=!showCompleted.Value;y+=72;
  InterfaceMenu.Paragraph(new(r.x,y,r.width,42),"目标按仓库数量计算；本局新增物资计为待带回。手动目标优先于藏身处合计。黑名单与主动放回规则优先。",null,12);y+=48;
  InterfaceMenu.Label(new(r.x,y,Math.Max(90,r.width-330),24),"物品模板 ID",null,11);InterfaceMenu.Label(new(r.xMax-320,y,190,24),"目标仓库数量 · 0 删除",null,11);y+=25;
  selected=InterfaceMenu.Field(new(r.x,y,Math.Max(90,r.width-330),30),selected);amount=InterfaceMenu.Field(new(r.xMax-320,y,120,30),amount);
  bool enabled=GUI.enabled;GUI.enabled=enabled&&Ready&&request==null;
  if(InterfaceMenu.Button(new(r.xMax-190,y,90,30),"保存目标"))try{if(!long.TryParse(amount,out long value)||value<0)throw new ArgumentException("请输入非负整数仓库目标；0 删除目标。");SaveTarget(value);}catch(Exception e){status=e.Message;}
  if(InterfaceMenu.Button(new(r.xMax-90,y,90,30),"删除目标"))try{SaveTarget(0);}catch(Exception e){status=e.Message;}GUI.enabled=enabled;y+=38;
  query=InterfaceMenu.Field(new(r.x,y,r.width,30),query);y+=36;
  var body=new Rect(r.x,y,r.width,Math.Max(40,r.yMax-y-44));
  if(query.Length>0){var rows=ItemSpawner.FindTemplates(query).ToArray();catalogScroll=GUI.BeginScrollView(body,catalogScroll,new Rect(0,0,body.width-20,rows.Length*38));int first=Math.Max(0,(int)(catalogScroll.y/38)),last=Math.Min(rows.Length,first+(int)(body.height/38)+2);for(int i=first;i<last;i++)if(InterfaceMenu.Button(new(0,i*38,body.width-24,32),rows[i].Name+"  ["+rows[i].Id+"]",rows[i].Id==selected)){selected=rows[i].Id;amount=(snapshot?.Manual.GetValueOrDefault(selected)??1).ToString();query="";break;}GUI.EndScrollView();}
  else DrawRows(body,ref scroll,false);
  InterfaceMenu.Paragraph(new(r.x,r.yMax-38,r.width,38),status+(Ready?"":" · 目标限制开启时暂缓自动拾取"),Ready?null:InterfaceMenu.Accent,11);
 }
 static void DrawRows(Rect r,ref Vector2 position,bool hud){
  if(snapshot==null){InterfaceMenu.Paragraph(r,status,null,12);return;}
  var rows=hud&&!showCompleted.Value?ordered.Where(g=>Missing(g.Template)>0).ToArray():ordered;float height=hud?64:82;
  position=GUI.BeginScrollView(r,position,new Rect(0,0,r.width-20,Math.Max(36,rows.Length*height)));
  int first=Math.Max(0,(int)(position.y/height)),last=Math.Min(rows.Length,first+(int)(r.height/height)+2);
  for(int i=first;i<last;i++){var g=rows[i];var held=Held(g.Template);float y=i*height;long waiting=pending.GetValueOrDefault(g.Template);
   string text=ItemSpawner.TemplateName(g.Template)+"\n仓库 "+held.All+" / 目标 "+g.Target+" · 待带回 "+waiting+" · 缺 "+Missing(g.Template)+(g.FirTarget>0?"\n战局发现仓库 "+held.Fir+" / "+g.FirTarget:"");
   InterfaceMenu.Paragraph(new(0,y,r.width-(hud?24:112),height),text,Missing(g.Template)==0?InterfaceMenu.Accent:null,12);
   if(!hud&&InterfaceMenu.Button(new(r.width-104,y+8,80,30),"编辑")){selected=g.Template;amount=g.Target.ToString();}
  }
  if(rows.Length==0)InterfaceMenu.Paragraph(new(0,0,r.width-24,36),"没有待显示目标。可搜索物品或通过物品右键设置仓库目标。",null,12);GUI.EndScrollView();
 }
 internal static void DrawHud(){
  bool visible=display.Value==DisplayMode.常开||display.Value==DisplayMode.按键切换&&toggled||display.Value==DisplayMode.按住显示&&!InterfaceMenu.InputBlocked&&key.Value!=KeyCode.None&&Input.GetKey(key.Value);
  if(!visible||InterfaceMenu.Editing)return;using var opacity=InterfaceMenu.BeginWindow("warehouse-targets");var r=InterfaceMenu.Place("warehouse-targets",new Rect(12,300,440,260));InterfaceMenu.Panel(r);InterfaceMenu.Label(new(r.x+10,r.y+5,r.width-20,28),"仓库物品目标"+(Ready?"":" · 未同步"),InterfaceMenu.Accent,15);DrawRows(new(r.x+10,r.y+38,r.width-20,Math.Max(20,r.height-48)),ref hudScroll,true);
 }
 static void Observe(Task? task){if(task!=null)_=task.ContinueWith(t=>{_=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);}
 internal static void Shutdown(){Observe(request);request=null;snapshot=null;goals.Clear();pending.Clear();pendingFir.Clear();carried.Clear();baseline.Clear();baselineFir.Clear();session=raid="";application=null;ready=false;}
}
