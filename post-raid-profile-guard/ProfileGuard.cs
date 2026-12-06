using Comfort.Common;
using EFT;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Local.ModHost;
using NativeTask=Il2CppSystem.Threading.Tasks.Task;

namespace PostRaidProfileGuard;

public sealed class ProfileGuard:IHotModule {
 sealed class Refresh {
  internal required SessionResultShowOperation Operation;
  internal required IEftSession Session;
  internal required Profile[] Targets;
  internal required Il2CppSystem.Threading.Tasks.Task<Il2CppReferenceArray<ProfileDescriptor>> Loading;
  internal readonly Il2CppSystem.Threading.Tasks.TaskCompletionSource<bool> Completion=new();
  internal NativeTask? Replay;
 }
 static ProfileGuard? active;
 readonly Dictionary<IntPtr,Refresh> pending=new();
 readonly HashSet<IntPtr> replaying=new();
 ModuleContext? context;
 public int ApiVersion=>1;
 public string Version=>"1.0.0";
 public bool CanReload=>pending.Count==0;

 public void Initialize(ModuleContext context){
  this.context=context;active=this;
  context.OnShutdown(()=>{if(active==this)active=null;});
  new Harmony(context.PatchId).Patch(AccessTools.Method(typeof(SessionResultShowOperation),nameof(SessionResultShowOperation.Init)),
   prefix:new HarmonyMethod(typeof(ProfileGuard),nameof(BeforeInit)));
 }
 static bool BeforeInit(SessionResultShowOperation __instance,ref NativeTask __result){
  var guard=active;
  if(guard?.context?.IsActive!=true||guard.replaying.Contains(__instance.Pointer))return true;
  var session=__instance._session;
  if(session?.Profile is not {} main)return true;
  var scav=session.ProfileOfPet??__instance._savageProfile;
  var targets=new[]{main,scav}.Where(p=>p!=null&&p.Inventory?.Equipment==null).Cast<Profile>().DistinctBy(p=>p.Pointer).ToArray();
  if(targets.Length==0)return true;
  // Never replace a live player's inventory. This only runs at the result UI boundary.
  if(Singleton<GameWorld>.Instance?.MainPlayer!=null)return true;
  if(!guard.pending.TryGetValue(__instance.Pointer,out var refresh)){
   refresh=new(){Operation=__instance,Session=session,Targets=targets,
    Loading=session.LoadProfiles<Il2CppReferenceArray<ProfileDescriptor>>()};
   guard.pending.Add(__instance.Pointer,refresh);
   guard.context.Log(LogLevel.Info,"Refreshing missing post-raid equipment before creating result controllers.");
  }
  __result=refresh.Completion.Task;return false;
 }
 public void Tick(){
  foreach(var pair in pending.ToArray()){
   var refresh=pair.Value;
   try{
    if(refresh.Replay==null){
     if(!refresh.Loading.IsCompleted)continue;
     if(refresh.Operation._session?.Pointer!=refresh.Session.Pointer||Singleton<GameWorld>.Instance?.MainPlayer!=null)
      throw new InvalidOperationException("Post-raid session changed while refreshing equipment.");
     var descriptors=refresh.Loading.GetAwaiter().GetResult();
     // Construct and validate every replacement before touching the existing profiles.
     var replacements=refresh.Targets.Select(target=>{
      if(target.Pointer!=refresh.Session.Profile?.Pointer&&target.Pointer!=refresh.Session.ProfileOfPet?.Pointer&&target.Pointer!=refresh.Operation._savageProfile?.Pointer)
       throw new InvalidOperationException("Post-raid profile identity changed.");
      var descriptor=descriptors.FirstOrDefault(d=>d.Id.ToString()==target.Id)
       ??throw new InvalidOperationException("Post-raid profile was absent from the server response.");
      var copy=new Profile(descriptor);
      if(copy.Inventory?.Equipment==null||copy.Inventory.DeserializationErrors?.Count>0)
       throw new InvalidOperationException("Post-raid equipment could not be reconstructed completely.");
      return (Target:target,Inventory:copy.Inventory);
     }).ToArray();
     foreach(var replacement in replacements)replacement.Target.Inventory=replacement.Inventory;
     replaying.Add(pair.Key);
     try{refresh.Replay=refresh.Operation.Init();}finally{replaying.Remove(pair.Key);}
     context!.Log(LogLevel.Info,"Post-raid equipment refreshed; resumed native result initialization.");
    }
    if(!refresh.Replay.IsCompleted)continue;
    // Remove before completing: native continuations may immediately initialize another operation.
    pending.Remove(pair.Key);
    if(refresh.Replay.IsCanceled)refresh.Completion.TrySetCanceled();
    else if(refresh.Replay.IsFaulted)refresh.Completion.TrySetException(refresh.Replay.Exception!);
    else refresh.Completion.TrySetResult(true);
   }catch(Exception error){
    pending.Remove(pair.Key);
    refresh.Completion.TrySetException(new Il2CppSystem.InvalidOperationException(error.Message));
    context!.Log(LogLevel.Error,"Post-raid equipment refresh failed: "+error.Message);
   }
  }
 }
 public void LateTick(){}
 public void Draw(){}
 public void Shutdown(){foreach(var refresh in pending.Values)refresh.Completion.TrySetCanceled();pending.Clear();replaying.Clear();}
}
