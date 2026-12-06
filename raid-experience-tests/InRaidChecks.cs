using System.Text.Json;
using LocalSpt5Esp;

internal static class InRaidChecks {
 internal static int Run(){
  int count=0;
  void Check(bool value,string name){if(!value)throw new Exception(name);count++;}
  void Reject(Action action){try{action();}catch(ArgumentException){count++;return;}throw new Exception("Invalid in-raid XP was accepted");}
  var scope=new RaidExperienceScope(1,2,3,4,"session","pmc");
  var state=new RaidExperienceOverride();
  state.Observe(scope);
  Check(state.Prepare(scope,1000)==null,"untouched raids use the native settlement");
  state.Set(scope,500,1000);
  Check(state.Earned==500&&!state.Finalized,"applying during play schedules the final award");
  int Settlement(int before,int nativeGrant){
   var award=state.Prepare(scope,before);
   int nativeTotal=checked(before+nativeGrant);
   if(award==null)return nativeTotal;
   state.Complete(award);return award.Total;
  }
  Check(Settlement(1000,4000)==1500,"the final override replaces the native grant including bonuses");
  Check(Settlement(1500,4000)==1500,"repeated native finalization cannot grant XP twice");
  Reject(()=>state.Set(scope,900,1500));
  var restored=new RaidExperienceOverride();
  restored.Restore(JsonSerializer.Deserialize<RaidExperienceOverride.Snapshot>(JsonSerializer.Serialize(state.Capture()))!);
  Check(restored.Prepare(scope,5500)?.Total==1500,"hot reload retains the original settlement base");
  state.Reset();state.Set(scope,0,1000);
  Check(Settlement(1000,4000)==1000,"zero is an explicit final award");
  state.Reset();state.Set(scope,500,1000);state.Set(scope,700,1000);
  Check(Settlement(1200,4000)==1900,"edits replace the scheduled award and preserve other XP acquired during play");
  state.Reset();state.Set(scope,500,1000);state.Cancel(scope);
  Check(Settlement(1000,4000)==5000,"cancelling restores all native XP and bonuses");
  state.Set(scope,500,1000);
  foreach(var changed in new[]{scope with{World=5},scope with{Player=5},scope with{Manager=5},scope with{Profile=5},scope with{Session="other"},scope with{ProfileId="scav"}}){
   Check(state.Prepare(changed,1000)==null,"foreign raid, actor, manager, profile or session cannot use the override");
   var next=new RaidExperienceOverride();next.Restore(state.Capture());next.Observe(changed);
   Check(next.Earned==null&&next.Prepare(changed,1000)==null,"a changed scope restores native calculation");
  }
  restored=new();restored.Restore(JsonSerializer.Deserialize<RaidExperienceOverride.Snapshot>(JsonSerializer.Serialize(state.Capture()))!);
  Check(restored.Prepare(scope,1000)?.Total==1500&&!restored.Finalized,"hot reload retains an unapplied current-raid award");
  state.Reset();Check(state.Prepare(scope,1000)==null,"beginning another raid clears the award even if native pointers are reused");
  state.Set(scope,int.MaxValue,0);Check(state.Prepare(scope,0)?.Total==int.MaxValue,"the actual native integer maximum remains editable");
  Reject(()=>state.Set(scope,int.MaxValue,1));Reject(()=>state.Set(scope,-1,1000));
  state.Reset();state.Set(scope,1,int.MaxValue-1);
  Reject(()=>state.Prepare(scope,int.MaxValue));
  Check(!state.Finalized,"overflow at finalization leaves the native award intact");
  Reject(()=>state.Restore(new(null,1,null)));
  return count;
 }
}
