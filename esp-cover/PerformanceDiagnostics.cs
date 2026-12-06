using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class PerformanceDiagnostics {
 static readonly Queue<object> hits=new();
 static int hitCount;
 internal static void Hit(double elapsedMs,double feedbackMs,bool aiming){if(hits.Count>=16)hits.Dequeue();hits.Enqueue(new{utc=DateTime.UtcNow,frame=Time.frameCount,firstInWorld=++hitCount==1,aiming,elapsedMs,feedbackMs});}
 internal static void ResetHits(){hits.Clear();hitCount=0;}
 static readonly PerformanceWindow window=new();static readonly Queue<object> slow=new();static float next,lastSlow;static long allocated;static int gc0,gc1,gc2;
 internal static void Frame(int completedFrame,double ms,double update,double late,double gui,double render){
  window.Add(new(ms,update,late,gui,render));
  if(ms>50&&Time.unscaledTime>=lastSlow){lastSlow=Time.unscaledTime+1;if(slow.Count>=20)slow.Dequeue();slow.Enqueue(new{utc=DateTime.UtcNow,frame=completedFrame,frameMs=ms,assistantCpuMs=update+late+gui+render,updateMs=update,lateMs=late,guiMs=gui,renderMs=render});}
  if(Time.unscaledTime<next)return;next=Time.unscaledTime+2;
  var stats=window.Read();long now=GC.GetTotalAllocatedBytes(false);int a=GC.CollectionCount(0),b=GC.CollectionCount(1),c=GC.CollectionCount(2);
  DiagnosticsPanel.Performance(JsonSerializer.Serialize(new{utc=DateTime.UtcNow,sampleSeconds=stats.Seconds,fps=stats.Fps,frameMs=stats.Frame,p99Ms=stats.P99,peakMs=stats.Peak,slowFrames=stats.Slow,assistantCpuMs=stats.Mod,updateMs=stats.Update,lateMs=stats.Late,guiMs=stats.Gui,renderMs=stats.Render,managedAllocatedBytesSincePrevious=allocated==0?0:now-allocated,gcCollections=new[]{a-gc0,b-gc1,c-gc2},detailed=DiagnosticsPanel.DetailedTiming,features=DiagnosticsPanel.DetailedTiming?RuntimeCosts.Snapshot():Array.Empty<object>(),recentSlowFrames=slow.ToArray(),recentPlayerHits=hits.ToArray(),combatCodeWarmup=CombatWarmup.Snapshot(),limitation="Assistant callback timing excludes native game, other mods and GPU work. Hit elapsedMs separately includes the ApplyShot call and its nested work; feedbackMs measures the Assistant AfterShot callback, not GPU execution."}));
  allocated=now;gc0=a;gc1=b;gc2=c;
 }
 internal static void Reset(){window.Clear();slow.Clear();ResetHits();allocated=0;next=lastSlow=0;}
}
