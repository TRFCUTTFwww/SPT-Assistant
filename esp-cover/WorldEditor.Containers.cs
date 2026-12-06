using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using LocalSpt.WorldEditing;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 sealed record ContainerCopy(ItemCopy[] Contents,string Template,Quaternion Rotation,bool Opened,string Name);
 sealed record ContainerMove(ContainerScene.Reference Reference,Vector3 Origin,Quaternion Rotation);
 sealed record ContainerJob(IntPtr World,IntPtr Player,string Profile,string Map,string Template,Vector3 Position,Quaternion Rotation,bool Opened,ContainerLootOptions? Options,ContainerCopy? Copy,ContainerScene.Reference? Target,string ExpectedRoot,ContainerLootRecipe? Recipe=null,Item? Prepared=null,string ExpectedRevision="");
 static readonly List<ContainerScene.Reference> selectedContainers=new();
 static readonly List<ContainerMove> moveContainers=new();
 static readonly Queue<ContainerJob> containerJobs=new();
 static ContainerJob? containerJob;static Task<JsonElement>? containerResponse;static Item? containerRoot;
 static readonly List<Item> containerRoots=new();static int containerRequired;
 static Il2CppSystem.Threading.Tasks.Task? containerLoading;static bool containerDraining;
 static ContainerLootBuild? containerBuild;
 static string containerStatus="",containerLootQuery="";
 static readonly ContainerLootDraft containerDefaultLoot=new();
 static ContainerLootDraft containerLootDraft=containerDefaultLoot;
 static string containerRolls{get=>containerLootDraft.Rolls;set=>containerLootDraft.Rolls=value;}
 static List<ContainerLootChoice> containerChoices=>containerLootDraft.Items;
 static bool containerFir{get=>containerLootDraft.FoundInRaid;set=>containerLootDraft.FoundInRaid=value;}
 static bool createContainer;
 static void InitializeContainerContext(){
  var migrated=FeatureConfig.Bind("63. 场景编辑","Container menu migration","容器菜单已初始化",false,"内部迁移标记：仅首次加入新增容器菜单，之后保留自定义显隐。");
  if(migrated.Value)return;contextOrder.Value=string.Join(",",EditorContextRules.Read(contextOrder.Value).Concat(new[]{"rotate","loot-server","loot-custom","container-open"}).Distinct());migrated.Value=true;
 }
 static ContainerLootOptions LootOptions(string mode)=>containerLootDraft.Options(mode);
 static ContainerCopy CaptureContainer(LootableContainer c)=>new(ContainerScene.Group(c).Select(v=>CaptureItem(v.ItemOwner?.RootItem??throw new ArgumentException("容器库存尚未就绪。"))).ToArray(),ContainerScene.Template(c),ContainerScene.Root(c).rotation,ContainerScene.Open(c),ContainerScene.Name(c));
 static void PlaceContainerCopy(ContainerCopy copy,Vector3 position)=>QueueContainer(copy.Template,position,copy.Rotation,copy.Opened,null,copy,null);
 static void QueueContainer(string template,Vector3 position,Quaternion rotation,bool opened,ContainerLootOptions? options,ContainerCopy? copy,ContainerScene.Reference? target){
  var current=Current();if(containerDraining)throw new ArgumentException("正在更新，请稍候。");
  if(target==null&&ContainerScene.Prototype(current,template)==null)throw new ArgumentException("请先加载所选容器模型。");
  if(options?.Mode=="server"&&!ContainerLootAvailability.Allows(current,template))throw new ArgumentException(ContainerLootAvailability.Reason(current,template));
  options?.Validate();var p=current.MainPlayer;string expected=target?.Resolve().ItemOwner?.RootItem?.Id.ToString()??"";
  containerJobs.Enqueue(new(current.Pointer,p.Pointer,p.ProfileId,current.LocationId,template,position,rotation,opened,options,copy,target,expected,options?.Mode=="custom"?containerLootDraft.Recipe():null));containerStatus="已排队 · "+(containerJobs.Count+(containerJob==null?0:1));
 }
 static GameWorld ResolveContainerJob(ContainerJob job){
  var current=Singleton<GameWorld>.Instance;var p=current?.MainPlayer;
  if(!RaidClock.Active||current?.Pointer!=job.World||p?.Pointer!=job.Player||p.ProfileId!=job.Profile||p.HealthController?.IsAlive!=true)throw new ArgumentException("战局已改变，已取消容器操作。");
  if(job.Target is {} reference){var target=reference.Resolve();if(target.ItemOwner?.RootItem?.Id.ToString()!=job.ExpectedRoot||job.ExpectedRevision.Length>0&&ContainerInventoryRules.Revision(CaptureItem(target.ItemOwner.RootItem).Json)!=job.ExpectedRevision)throw new ArgumentException("容器库存已改变，请重新预览后操作。");ContainerScene.RequireIdle(target);}
  return current;
 }
 internal static bool PrepareContainersForReload(){StopContainerBuild();CancelContainerLootPreview();containerDraining=true;containerJobs.Clear();return !ContainerLibrary.Busy&&!MineLibrary.Busy&&(containerLoading==null||containerLoading.IsCompleted);}
 internal static void TickContainers(){
  if(containerDraining)return;
  TickContainerLootPreview();
  if(containerJob==null&&containerJobs.Count>0)containerJob=containerJobs.Dequeue();var job=containerJob;if(job==null)return;
  try{
   var current=ResolveContainerJob(job);
   if(containerRequired==0){containerRequired=job.Target!=null?1:ContainerScene.Group(ContainerScene.Prototype(current,job.Template)??throw new ArgumentException("原模型已不可用。")).Length;if(job.Copy!=null&&job.Copy.Contents.Length!=containerRequired)throw new ArgumentException("复制库存与当前模型的抽屉数量不同，请重新复制。");}
   if(containerRoot==null){
    if(job.Prepared!=null)containerRoot=job.Prepared;
    else if(job.Recipe!=null){containerBuild??=new(job.Template,job.Recipe);containerBuild.Tick();if(!containerBuild.Ready)return;containerRoot=containerBuild.Root!;containerBuild.Dispose();containerBuild=null;}
    else if(job.Copy!=null)containerRoot=CloneItem(job.Copy.Contents[containerRoots.Count]);
    else if(job.Options?.Mode=="empty"){var factory=Singleton<ItemFactory>.Instance;containerRoot=factory.CreateItem(factory.NextId.ToString(),job.Template,null);}
    else{
     containerResponse??=WorldEditorClient.Call("loot",job.Map,job.Template,job.Options);
     if(!containerResponse.IsCompleted)return;
     var data=containerResponse.GetAwaiter().GetResult();containerRoot=CloneItem(new(data.GetProperty("items").GetRawText(),data.GetProperty("root").GetString()!));
     foreach(var item in containerRoot.GetAllItems())item.SpawnedInSession=job.Options?.FoundInRaid??true;
    }
   }
   if(containerRoots.Count==0||containerRoots[^1]!=containerRoot)containerRoots.Add(containerRoot);
   if(containerRoots.Count<containerRequired){containerRoot=null;containerResponse=null;return;}
   if(containerLoading==null){
    var factory=Singleton<ObjectsFactory>.Instance??throw new ArgumentException("物品模型工厂尚未就绪。");
    var resources=new Il2CppSystem.Collections.Generic.List<ResourceKey>();var seen=new HashSet<string>();
    foreach(var root in containerRoots)foreach(var item in root.GetAllItems())foreach(var key in item.Template.AllResources)if(key!=null&&!key.IsEmpty()&&seen.Add(key.path))resources.Add(key);
    if(resources.Count>0)containerLoading=factory.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid,ObjectsFactory.AssemblyType.Local,resources.Cast<Il2CppSystem.Collections.Generic.ICollection<ResourceKey>>(),Diz.Jobs.JobYieldPriority.General,null,factory.PoolsCancellationToken);
   }
   if(containerLoading!=null){if(!containerLoading.IsCompleted)return;if(containerLoading.IsCanceled||containerLoading.IsFaulted)throw new ArgumentException("容器物资资源加载失败，原库存未替换。");}
   current=ResolveContainerJob(job);
   if(job.Target is {} target){var value=target.Resolve();var previous=value.ItemOwner!.RootItem;ContainerScene.Replace(current,value,containerRoot);PushContainerLootUndo(target,previous,containerRoot);}
   else {var placed=ContainerScene.Create(current,ContainerScene.Prototype(current,job.Template)??throw new ArgumentException("原模型已不可用。"),containerRoots,job.Position,job.Rotation,job.Opened);if(job.Copy!=null)ContainerScene.Rename(placed,job.Copy.Name);}
   containerStatus=job.Target==null?"容器已放置。":"容器物资已重新生成。";FeatureToasts.Show(containerStatus);ClearContainerJob();
  }catch(Exception e){containerStatus="容器操作失败："+e.GetBaseException().Message;Plugin.Self.Log.LogWarning(containerStatus+"\n"+e);FeatureToasts.Show(containerStatus);ClearContainerJob();}
 }
 static void ClearContainerJob(){containerBuild?.Dispose();containerBuild=null;containerJob=null;containerResponse=null;containerRoot=null;containerRoots.Clear();containerRequired=0;containerLoading=null;}
 static void ResetContainerJobs(){containerJobs.Clear();if(containerResponse is {} pending)_=pending.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);ClearContainerJob();containerDraining=false;}
 static void RegenerateContainers(){var options=LootOptions("server");var current=Current();var targets=selectedContainers.SelectMany(r=>ContainerScene.Group(r.Resolve())).DistinctBy(c=>c.Pointer).Select(c=>new ContainerScene.Reference(current,c)).ToArray();foreach(var reference in targets)if(!ContainerLootAvailability.Allows(current,ContainerScene.Template(reference.Resolve())))throw new ArgumentException(ContainerLootAvailability.Reason(current,ContainerScene.Template(reference.Resolve())));foreach(var reference in targets){var c=reference.Resolve();QueueContainer(ContainerScene.Template(c),Vector3.zero,Quaternion.identity,false,options,null,reference);}CompleteOperation();}
 static void SetContainersOpen(bool value){foreach(var c in selectedContainers.SelectMany(r=>ContainerScene.Group(r.Resolve())).DistinctBy(c=>c.Pointer))ContainerScene.SetOpen(c,value);CompleteOperation();}
 static readonly List<ContainerMove> rotateContainers=new();static string containerAngle="0",containerPitchText="0",containerRollText="0";
 static void BeginContainerRotation(){rotateContainers.Clear();foreach(var r in selectedContainers){var t=ContainerScene.Root(r.Resolve());rotateContainers.Add(new(r,t.position,t.rotation));}containerAngle=containerPitchText=containerRollText="0";Modal("container-rotation");}
 static void CancelContainerRotation(){foreach(var value in rotateContainers)try{ContainerScene.Root(value.Reference.Resolve()).SetPositionAndRotation(value.Origin,value.Rotation);}catch{}rotateContainers.Clear();}
 static void DrawContainerRotation(Rect rect){
  InterfaceMenu.Paragraph(new(rect.x,rect.y,rect.width,54),"三轴旋转，单位为度。实时预览；应用保存，关闭或 Esc 恢复原方向。",null,13);
  string[] labels={"俯仰 X（上下）","朝向 Y（左右）","翻滚 Z（侧倾）"};string[] values={containerPitchText,containerAngle,containerRollText};
  for(int i=0;i<3;i++){float y=rect.y+64+i*44;InterfaceMenu.Label(new(rect.x,y,150,32),labels[i]);values[i]=InterfaceMenu.Field(new(rect.x+158,y,rect.width-158,32),values[i]);}
  containerPitchText=values[0];containerAngle=values[1];containerRollText=values[2];
  bool valid=TryRotation(out var rotation);if(valid)foreach(var value in rotateContainers)ContainerScene.Root(value.Reference.Resolve()).rotation=value.Rotation*rotation;
  if(InterfaceMenu.Button(new(rect.x,rect.y+210,rect.width,34),"三轴角度归零"))containerPitchText=containerAngle=containerRollText="0";
  if(InterfaceMenu.Button(new(rect.x,rect.y+258,rect.width,34),"应用旋转"))Run(()=>{if(!TryRotation(out _))throw new ArgumentException("请填写有效的三轴角度。");PushRotateUndo(rotateContainers);rotateContainers.Clear();CompleteOperation();});
 }
 static bool TryRotation(out Quaternion rotation){rotation=Quaternion.identity;if(!float.TryParse(containerPitchText,NumberStyles.Float,CultureInfo.InvariantCulture,out float pitch)||!float.TryParse(containerAngle,NumberStyles.Float,CultureInfo.InvariantCulture,out float yaw)||!float.TryParse(containerRollText,NumberStyles.Float,CultureInfo.InvariantCulture,out float roll)||!float.IsFinite(pitch)||!float.IsFinite(yaw)||!float.IsFinite(roll))return false;rotation=Quaternion.Euler(ContainerBuildRules.Yaw(pitch),ContainerBuildRules.Yaw(yaw),ContainerBuildRules.Yaw(roll));return true;}
}
