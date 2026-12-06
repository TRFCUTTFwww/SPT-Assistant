using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using EFT;

namespace LocalSpt5Esp;

internal static class CombatWarmup {
 static MethodInfo[] pending=Array.Empty<MethodInfo>();
 static int index,failures;
 static double totalMs,peakMs;
 internal static void Initialize(){
  const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly;
  pending=new[]{typeof(HitDisplay),typeof(HitFeed),typeof(DamageReadout),typeof(HitSounds),typeof(ScopeSticker),typeof(ScopeStickerRules),typeof(ScopeBoxes),typeof(ScopeBoxRules),typeof(VehicleEsp),typeof(Unity6Mesh),typeof(KillEffects),typeof(GlobalKillFeed),typeof(IncomingDamage),typeof(AiHealthAudit),typeof(AmmoTuning),typeof(AmmoTuningRules),typeof(BulletTrajectories)}
   .SelectMany(t=>t.GetMethods(flags)).Where(m=>!m.ContainsGenericParameters&&m.GetMethodBody()!=null).ToArray();
  index=failures=0;totalMs=peakMs=0;
 }
 internal static void Tick(){
  if(index>=pending.Length||RaidClock.Active||InterfaceMenu.InputBlocked)return;
  // Prepare managed code without invoking a shot, damage, sound or Unity draw.
  // Prepare one method per menu/loading frame; never add JIT work during a raid.
  long started=Stopwatch.GetTimestamp();
  try{RuntimeHelpers.PrepareMethod(pending[index++].MethodHandle);}
  catch{failures++;}
  double ms=Stopwatch.GetElapsedTime(started).TotalMilliseconds;totalMs+=ms;peakMs=Math.Max(peakMs,ms);
 }
 internal static object Snapshot()=>new{prepared=index,total=pending.Length,failures,totalMs,peakMs};
}
