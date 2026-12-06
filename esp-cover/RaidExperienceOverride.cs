namespace LocalSpt5Esp;

// Native pointers are scoped to this process and are never saved in the character profile.
internal readonly record struct RaidExperienceScope(long World,long Player,long Manager,long Profile,string Session,string ProfileId);
internal sealed record RaidExperienceAward(RaidExperienceScope Scope,int Base,int Earned,int Total);
internal sealed class RaidExperienceOverride {
 internal sealed record Snapshot(RaidExperienceScope? Scope,int? Earned,int? SettledBase);
 internal RaidExperienceScope? Scope {get;private set;}
 internal int? Earned {get;private set;}
 internal int? SettledBase {get;private set;}
 internal bool Finalized=>SettledBase.HasValue;
 internal bool Observe(RaidExperienceScope scope){if(Scope==scope)return false;Reset();Scope=scope;return true;}
 internal void Reset(){Scope=null;Earned=SettledBase=null;}
 static int Total(int baseline,int earned){long total=(long)baseline+earned;if(baseline<0||earned<0||total>int.MaxValue)throw new ArgumentException("修改后的角色总经验超出游戏整数范围。");return (int)total;}
 internal void Set(RaidExperienceScope scope,int earned,int currentTotal){
  if(Scope==scope&&Finalized)throw new ArgumentException("本局经验已结算。");
  _=Total(currentTotal,earned);Observe(scope);Earned=earned;
 }
 internal void Cancel(RaidExperienceScope scope){if(Scope==scope&&!Finalized)Earned=null;}
 internal RaidExperienceAward? Prepare(RaidExperienceScope scope,int currentTotal){
  if(Scope!=scope||Earned is not {} earned)return null;
  int baseline=SettledBase??currentTotal;
  return new(scope,baseline,earned,Total(baseline,earned));
 }
 internal void Complete(RaidExperienceAward award){if(Scope!=award.Scope||Earned!=award.Earned)throw new InvalidOperationException("Raid XP scope changed during settlement");SettledBase=award.Base;}
 internal Snapshot Capture()=>new(Scope,Earned,SettledBase);
 internal void Restore(Snapshot saved){
  if(saved.Earned is {} earned){_=Total(saved.SettledBase??0,earned);if(saved.Scope==null)throw new ArgumentException("Missing raid XP scope");}
  Reset();Scope=saved.Scope;Earned=saved.Earned;SettledBase=saved.SettledBase;
 }
}
