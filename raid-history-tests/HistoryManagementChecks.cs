using System.Text.Json;
using LocalGearMail;
internal static class HistoryManagementChecks {
 internal static void Run(Action<bool,string> check){
  var dir=Path.Combine(Path.GetTempPath(),"history-cleanup-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  try{
   var file=Path.Combine(dir,"raids.sqlite");var store=new RaidHistoryStore(file);var now=new DateTimeOffset(2026,12,3,0,0,0,TimeSpan.Zero);
   void Reject(Action action){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}check(rejected,"invalid or stale cleanup rejected");}
   var policy=store.Retention("a");check(policy.Mode=="all"&&!policy.Auto,"upgrade defaults retain everything without automatic deletion");
   using var doc=JsonDocument.Parse(JsonSerializer.Serialize(new{state=new string('x',65536)}));
   for(int i=0;i<90;i++){var stamp=now.AddDays(-i).ToString("O");store.Put("a",new(){Id="a"+i,Started=stamp,Ended=stamp,Settled=true,Status="SURVIVED",Entry=[new("item","tpl","eq","main",1,doc.RootElement.Clone())]});}
   store.Put("a",new(){Id="pending",Started=now.AddDays(-900).ToString("O")});store.Put("a",new(){Id="unknown",Settled=true,Started="corrupt-time"});store.Put("b",new(){Id="b",Settled=true,Started=now.AddDays(-100).ToString("O")});
   check(store.PreviewRetention("a",policy,now).Targets.Length==0,"retain-all never targets a record");
   var count=store.PreviewRetention("a",new("count",3),now);check(count.Targets.Length==87&&!count.Targets.Any(t=>t.Id is "a0" or "a1" or "a2" or "pending" or "unknown" or "b"),"count retention respects newest completed raids and preserves unsettled, undated and foreign records");
   check(store.PreviewRetention("a",new("days",7),now).Targets.Length==82,"day retention uses UTC completed timestamps and retains the exact boundary");
   check(store.PreviewRetention("a",new("days",int.MaxValue),now).Targets.Length==0&&store.PreviewRetention("a",new("count",int.MaxValue),now).Targets.Length==0,"full integer retention ranges accepted without date overflow");
   Reject(()=>store.SaveRetention("a",new("count",0)));Reject(()=>store.SaveRetention("a",new("invalid",7)));
   store.SaveRetention("a",new("count",120001,true));check(new RaidHistoryStore(file).Retention("a")==new HistoryRetention("count",120001,true)&&store.Retention("b")==new HistoryRetention(),"policy persists independently per profile without artificial count cap");
   Reject(()=>store.PreviewSelected("a",["a0","b"]));check(store.Find("a","a0")!=null,"invalid mixed-profile preview changes nothing");
   var stale=store.PreviewSelected("a",["a0","pending"]);store.Put("a",store.Find("a","pending")! with{Status="SAVE_FAILED"});Reject(()=>store.Delete("a",stale));check(store.Find("a","a0")!=null&&store.Find("a","pending")!=null,"stale preview aborts all deletion before any row changes");
   var selected=store.PreviewSelected("a",Enumerable.Range(0,90).Select(i=>"a"+i).Concat(["pending","pending"]));check(selected.Targets.Length==91,"manual selection spans every page and deduplicates IDs without truncation");Reject(()=>store.Delete("b",selected));
   long before=store.Compact().Storage.DatabaseBytes;int deleted=store.Delete("a",selected);var result=store.Compact(deleted);
   check(result.Deleted==91&&result.Compacted&&result.Warning==""&&result.Storage.DatabaseBytes<before/4&&result.Storage.WalBytes==0,"delete commits and VACUUM/checkpoint actually release SQLite and WAL file bytes");
   Console.WriteLine($"PASS cleanup fixture: {before} -> {result.Storage.DatabaseBytes} bytes; deleted={deleted}, WAL={result.Storage.WalBytes}");
   check(new RaidHistoryStore(file).Export("a","","").Single().Id=="unknown"&&store.Find("b","b")!=null,"reopened database stays valid and other profiles remain intact");
   Reject(()=>store.Delete("a",selected));check(store.Find("b","b")!=null,"replaying stale store deletion cannot affect another profile");
   store.Put("a",new(){Id="busy",Settled=true,Started=now.ToString("O")});var busyPlan=store.PreviewSelected("a",["busy"]);
   using(var reader=new SqliteSnapshots.Db(file)){
    reader.Exec("BEGIN");using var query=reader.Prepare("SELECT body FROM raids WHERE id='busy'");query.Row();
    var blocked=store.Compact(store.Delete("a",busyPlan));
    check(blocked.Deleted==1&&!blocked.Compacted&&blocked.Warning.Length>0&&store.Find("a","busy")==null,"busy compaction reports committed deletion accurately without restoring or repeating it");
   }
   check(store.Compact().Compacted,"standalone compaction retry succeeds after the reader releases its snapshot");
  }finally{Directory.Delete(dir,true);}
 }
}
