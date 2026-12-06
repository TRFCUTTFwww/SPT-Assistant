using System.Text.Json;
using LocalSpt5Esp;
using UnityEngine;
using EFT;
internal static class HistoryManagementPanelChecks {
 internal static void Run(Action<bool,string> check){
  JsonElement State()=>JsonSerializer.SerializeToElement(RaidHistoryPanel.Diagnostics());
  var app=new TarkovApplication{Backend=new(){Profile=new(){Id="cleanup-owner"}}};UnityEngine.Object.Scene=app;RaidHistoryPanel.Reset();Time.unscaledTime=400;
  string List(int page){var rows=Enumerable.Range(page==0?0:20,page==0?20:6).Select(i=>new{Id="raid-"+i,Map="woods",Status="SURVIVED",Settled=true});return JsonSerializer.Serialize(new{err=0,data=new{ok=true,history=new{rows,total=26}}});}
  const string preview="""{"err":0,"data":{"ok":true,"cleanupPreview":{"token":"server-preview-token","count":26,"recordBytes":6000000}}}""";
  string Reply(){var action=(string)CharacterDataPanel.LastPayload["action"]!;return action switch{
   "raidHistoryDeletePreview"=>preview,
   "raidHistoryDelete"=>"""{"err":0,"data":{"ok":true,"cleanupResult":{"Deleted":26,"Compacted":true,"Warning":"","Storage":{"DatabaseBytes":4096,"WalBytes":0,"ReclaimableBytes":0}}}}""",
   _=>List(Convert.ToInt32(CharacterDataPanel.LastPayload.GetValueOrDefault("value",0)))
  };}
  CharacterDataPanel.Response=()=>Task.FromResult(Reply());RaidHistoryPanel.Tick();RaidHistoryPanel.Tick();
  void Click(string text){InterfaceMenu.Clicks.Add(text);RaidHistoryPanel.Draw(new(0,0,1000,700));RaidHistoryPanel.Tick();}
  Click("本页全选");check(State().GetProperty("selectedCount").GetInt32()==20,"production list selects every row on current page");
  Click("下一页");Click("本页全选");check(State().GetProperty("selectedCount").GetInt32()==26,"production selection persists across pages with full visible count");
  Click("删除所选");check((string)CharacterDataPanel.LastPayload["action"]! =="raidHistoryDeletePreview"&&((string[])CharacterDataPanel.LastPayload["categories"]!).Length==26&&State().GetProperty("managing").GetBoolean(),"delete button only previews complete cross-page selection");
  InterfaceMenu.Labels.Clear();RaidHistoryPanel.Draw(new(0,0,1000,360));check(InterfaceMenu.Labels.Any(s=>s.Contains("待删除 26 场")),"management confirmation renders exact count even in short scrolling panel");
  Click("确认删除并压缩");check((string)CharacterDataPanel.LastPayload["action"]! =="raidHistoryList"&&State().GetProperty("selectedCount").GetInt32()==0&&State().GetProperty("cleanupToken").GetString()=="","confirmed deletion refreshes list and clears completed selection/token");
  RaidHistoryPanel.Tick();check(State().GetProperty("notice").GetString()!.Contains("已删除 26 场"),"successful deletion notice survives follow-up list refresh");
  Click("返回列表");RaidHistoryPanel.Tick();Click("本页全选");Click("删除所选");
  var delayed=new TaskCompletionSource<string>();CharacterDataPanel.Response=()=>delayed.Task;Click("确认删除并压缩");
  check((string)CharacterDataPanel.LastPayload["revision"]! =="server-preview-token","confirmation sends server-issued preview token");
  app.Backend!.Profile=new(){Id="different-owner"};CharacterDataPanel.Response=()=>Task.FromResult(List(0));RaidHistoryPanel.Tick();delayed.SetResult("""{"err":0,"data":{"ok":true,"cleanupResult":{"Deleted":26,"Compacted":true,"Storage":{}}}}""");RaidHistoryPanel.Tick();
  check(!State().GetProperty("managing").GetBoolean()&&State().GetProperty("selectedCount").GetInt32()==0&&!State().GetProperty("notice").GetString()!.Contains("26"),"profile switch clears pending destructive UI state and discards late cleanup response");
  RaidHistoryPanel.Reset();UnityEngine.Object.Scene=null;
 }
}
