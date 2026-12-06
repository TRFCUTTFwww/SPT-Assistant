using System;
using System.Collections.Generic;
using System.Numerics;
namespace LocalSpt5Esp;

internal enum VisualSoundKind { Footstep,Gunshot }
internal sealed class SoundDirectionFeed {
 internal sealed record Entry(long Source,VisualSoundKind Kind,Vector3 Origin,float Time);
 readonly Dictionary<(long,VisualSoundKind),Entry> entries=new();
 internal IEnumerable<Entry> Entries=>entries.Values;
 internal int Count=>entries.Count;
 internal void Add(Entry entry){
  if(!float.IsFinite(entry.Time)||!float.IsFinite(entry.Origin.X)||!float.IsFinite(entry.Origin.Y)||!float.IsFinite(entry.Origin.Z))return;
  var key=(entry.Source,entry.Kind);
  if(!entries.TryGetValue(key,out var old)||entry.Time>=old.Time)entries[key]=entry;
 }
 internal void Prune(float time,float footsteps,float gunshots){
  var expired=new List<(long,VisualSoundKind)>();
  foreach(var pair in entries)if(time<pair.Value.Time||time-pair.Value.Time>=Lifetime(pair.Value.Kind,footsteps,gunshots))expired.Add(pair.Key);
  foreach(var key in expired)entries.Remove(key);
 }
 static float Lifetime(VisualSoundKind kind,float footsteps,float gunshots)=>kind==VisualSoundKind.Footstep?footsteps:gunshots;
 internal void Clear()=>entries.Clear();
 internal static bool Within(float distance,float range)=>float.IsFinite(distance)&&distance>=0&&float.IsFinite(range)&&range>0&&distance<=range;
 internal static float Nearness(float distance,float range)=>Within(distance,range)?1-Math.Clamp(distance/range,0,1):0;
}
