using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
namespace LocalGearMail;

public sealed record HistoryRetention(string Mode="all",int Value=30,bool Auto=false) {
 public HistoryRetention Validate(){if(Mode is not ("all" or "count" or "days")||Value<1)throw new ArgumentException("保留范围无效，请填写正整数。");return this;}
}
public sealed record HistoryDeleteTarget(string Id,string Digest);
public sealed record HistoryDeletePlan(string Session,HistoryDeleteTarget[] Targets,long RecordBytes);
public sealed record HistoryStorage(long DatabaseBytes,long WalBytes,long ReclaimableBytes);
public sealed record HistoryCleanupResult(int Deleted,bool Compacted,string Warning,HistoryStorage Storage);

public sealed partial class RaidHistoryStore {
 public HistoryRetention Retention(string session){using var db=new SqliteSnapshots.Db(path);using var q=db.Prepare("SELECT body FROM history_retention WHERE session=?");q.Text(1,session);return q.Row()?(JsonSerializer.Deserialize<HistoryRetention>(q.Bytes(0))??new()).Validate():new();}
 public HistoryRetention SaveRetention(string session,HistoryRetention policy){policy.Validate();using var db=new SqliteSnapshots.Db(path);using var q=db.Prepare("INSERT INTO history_retention(session,body) VALUES(?,?) ON CONFLICT(session) DO UPDATE SET body=excluded.body");q.Text(1,session);q.Blob(2,JsonSerializer.SerializeToUtf8Bytes(policy));q.Done();return policy;}
 static DateTimeOffset? EndTime(RaidHistoryRecord r)=>DateTimeOffset.TryParse(r.Ended.Length>0?r.Ended:r.Started,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var time)?time.ToUniversalTime():null;
 public HistoryDeletePlan PreviewRetention(string session,HistoryRetention policy,DateTimeOffset now){
  policy.Validate();if(policy.Mode=="all")return new(session,[],0);
  var completed=Export(session,"","").Where(r=>r.Settled).Select(r=>(Raid:r,Time:EndTime(r))).Where(r=>r.Time.HasValue).OrderByDescending(r=>r.Time).ThenByDescending(r=>r.Raid.Id,StringComparer.Ordinal).ToArray();
  var cutoff=now.UtcDateTime.Ticks-(double)policy.Value*TimeSpan.TicksPerDay;
  var ids=policy.Mode=="count"?completed.Skip(policy.Value).Select(r=>r.Raid.Id):completed.Where(r=>r.Time!.Value.UtcDateTime.Ticks<cutoff).Select(r=>r.Raid.Id);
  return PreviewSelected(session,ids);
 }
 public HistoryDeletePlan PreviewSelected(string session,IEnumerable<string> ids){
  using var db=new SqliteSnapshots.Db(path);db.Exec("BEGIN");var targets=new List<HistoryDeleteTarget>();long size=0;
  foreach(var id in ids.Distinct(StringComparer.Ordinal)){
   using var q=db.Prepare("SELECT body FROM raids WHERE session=? AND id=?");q.Text(1,session);q.Text(2,id);
   if(!q.Row())throw new ArgumentException("所选记录已变化或不属于当前角色，请刷新后重试。");
   var body=q.Bytes(0);size+=body.LongLength;targets.Add(new(id,Convert.ToHexString(SHA256.HashData(body))));
  }
  db.Exec("COMMIT");return new(session,targets.ToArray(),size);
 }
 public int Delete(string session,HistoryDeletePlan plan){
  if(plan.Session!=session)throw new ArgumentException("清理预览不属于当前角色。");
  using var db=new SqliteSnapshots.Db(path);db.Exec("BEGIN IMMEDIATE");
  // Validate the complete snapshot before deleting anything. Disposal rolls back on any failure.
  foreach(var target in plan.Targets){using var q=db.Prepare("SELECT body FROM raids WHERE session=? AND id=?");q.Text(1,session);q.Text(2,target.Id);if(!q.Row()||Convert.ToHexString(SHA256.HashData(q.Bytes(0)))!=target.Digest)throw new ArgumentException("记录在预览后发生变化，请重新预览。");}
  foreach(var target in plan.Targets){using var q=db.Prepare("DELETE FROM raids WHERE session=? AND id=?");q.Text(1,session);q.Text(2,target.Id);q.Done();}
  db.Exec("COMMIT");return plan.Targets.Length;
 }
 public HistoryStorage Storage(){
  long free=0;using(var db=new SqliteSnapshots.Db(path)){long Scalar(string sql){using var q=db.Prepare(sql);return q.Row()?q.Long(0):0;}free=Scalar("PRAGMA freelist_count")*Scalar("PRAGMA page_size");}
  long Size(string file)=>File.Exists(file)?new FileInfo(file).Length:0;return new(Size(path),Size(path+"-wal"),free);
 }
 public HistoryCleanupResult Compact(int deleted=0){
  string warning="";bool compacted=false;
  try{using var db=new SqliteSnapshots.Db(path);void Checkpoint(){using var q=db.Prepare("PRAGMA wal_checkpoint(TRUNCATE)");if(!q.Row()||q.Int(0)!=0)throw new IOException("数据库正在使用中，请稍后重试压缩。");}Checkpoint();db.Exec("VACUUM");Checkpoint();compacted=true;}
  catch(Exception e){warning="记录删除已完成；数据库压缩未完成："+e.Message;if(deleted==0)warning="数据库压缩未完成："+e.Message;}
  return new(deleted,compacted,warning,Storage());
 }
}
