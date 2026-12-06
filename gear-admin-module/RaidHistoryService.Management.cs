using System.Text.Json;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Utils;
namespace LocalGearMail;
public static partial class RaidHistoryService {
 sealed record PendingCleanup(string Token,HistoryDeletePlan Plan,HistoryCleanupResult? Result=null);
 static readonly Dictionary<string,PendingCleanup> cleanupPlans=new(StringComparer.Ordinal);
 public static bool IsManagement(string action)=>action is "raidHistoryManagement" or "raidHistoryRetentionSave" or "raidHistoryRetentionPreview" or "raidHistoryDeletePreview" or "raidHistoryDelete" or "raidHistoryCompact";
 static HistoryRetention ReadPolicy(CharacterDataRequest request){
  if(!request.Settings.TryGetValue("mode",out var mode)||mode.ValueKind!=JsonValueKind.String||!request.Settings.TryGetValue("value",out var value)||value.ValueKind!=JsonValueKind.Number||!value.TryGetInt32(out int number)||!request.Settings.TryGetValue("auto",out var auto)||auto.ValueKind is not (JsonValueKind.True or JsonValueKind.False))throw new ArgumentException("保留范围无效，请填写正整数。");
  return new HistoryRetention(mode.GetString()??"",number,auto.GetBoolean()).Validate();
 }
 static void OutsideRaid(MongoId session){var profile=saves.GetProfile(session)??throw new ArgumentException("当前角色不存在。");var location=profile.InraidData?.Location;if(!string.IsNullOrEmpty(location)&&location!="none"&&location!="hideout")throw new ArgumentException("请先退出战局再清理历史记录。");}
 static string Manage(CharacterDataRequest request,MongoId session,HttpResponseUtil http){
  var key=session.ToString();
  if(request.Action=="raidHistoryManagement")return http.GetBody(new{ok=true,management=new{policy=store!.Retention(key),storage=store.Storage()}});
  if(request.Action=="raidHistoryRetentionSave"){var policy=store!.SaveRetention(key,ReadPolicy(request));cleanupPlans.Remove(key);return http.GetBody(new{ok=true,management=new{policy,storage=store.Storage()}});}
  if(request.Action is "raidHistoryRetentionPreview" or "raidHistoryDeletePreview"){
   var plan=request.Action=="raidHistoryDeletePreview"?store!.PreviewSelected(key,request.Categories):store!.PreviewRetention(key,ReadPolicy(request),DateTimeOffset.UtcNow);
   var pending=new PendingCleanup(Guid.NewGuid().ToString("N"),plan);cleanupPlans[key]=pending;
   return http.GetBody(new{ok=true,cleanupPreview=new{token=pending.Token,count=plan.Targets.Length,recordBytes=plan.RecordBytes,policy=request.Action=="raidHistoryDeletePreview"?store.Retention(key):ReadPolicy(request),storage=store.Storage()}});
  }
  OutsideRaid(session);
  if(request.Action=="raidHistoryCompact")return http.GetBody(new{ok=true,cleanupResult=store!.Compact()});
  if(!cleanupPlans.TryGetValue(key,out var preview)||preview.Token!=request.Revision)throw new ArgumentException("清理预览已失效，请重新预览。");
  if(preview.Result is {} old)return http.GetBody(new{ok=true,cleanupResult=old});
  int deleted=store!.Delete(key,preview.Plan);
  // Save the committed outcome before compaction so a lost response can be retried safely.
  var result=new HistoryCleanupResult(deleted,false,"记录已删除，可以重试压缩数据库。",new(0,0,0));cleanupPlans[key]=preview with{Result=result};
  result=store.Compact(deleted);cleanupPlans[key]=preview with{Result=result};
  return http.GetBody(new{ok=true,cleanupResult=result});
 }
 static void AutoRetain(string session){lock(Gate){try{if(store==null)return;var policy=store.Retention(session);if(!policy.Auto||policy.Mode=="all")return;var plan=store.PreviewRetention(session,policy,DateTimeOffset.UtcNow);if(plan.Targets.Length==0)return;var result=store.Compact(store.Delete(session,plan));if(result.Warning.Length>0)Error=result.Warning;}catch{Error="自动清理历史记录失败，请在保留与清理中重试。";}}}
}
