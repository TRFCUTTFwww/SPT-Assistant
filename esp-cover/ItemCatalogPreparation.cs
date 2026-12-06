using System;
using System.Threading.Tasks;
namespace LocalSpt5Esp;

// Only completed tasks are inspected by the UI. A failed refresh keeps the last good snapshot.
internal sealed class ItemCatalogPreparation {
 readonly Lazy<Task<ItemSpawnCatalog.Snapshot>> local;
 Task<ItemSpawnCatalog.Snapshot>? refresh,observedLocal,observedRefresh;
 bool runtimePublished;
 internal ItemSpawnCatalog.Snapshot? Current {get;private set;}
 internal string? Error {get;private set;}
 internal ItemCatalogPreparation(Func<ItemSpawnCatalog.Snapshot> load)=>local=new(()=>Task.Run(load));
 internal void Prepare()=>local.Value.GetAwaiter().GetResult();
 internal void StartRefresh(Func<Task<ItemSpawnCatalog.Snapshot>> load){if(refresh==null)refresh=Task.Run(load);}
 internal ItemSpawnCatalog.Snapshot? Poll(){
  var task=local.Value;
  if(task.IsCompleted&&!ReferenceEquals(task,observedLocal)){
   observedLocal=task;
   try{var value=task.GetAwaiter().GetResult();if(!runtimePublished){Current=value;Error=null;}}
   catch(Exception error){if(Current==null)Error=error.Message;}
  }
  if(refresh is {IsCompleted:true} ready&&!ReferenceEquals(ready,observedRefresh)){
   observedRefresh=ready;
   try{Current=ready.GetAwaiter().GetResult();runtimePublished=true;Error=null;}
   catch(Exception error){Error="运行时物品目录读取失败："+error.Message;}
  }
  return Current;
 }
}
