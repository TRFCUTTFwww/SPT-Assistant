using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using EFT;
using UnityEngine;
using N2=System.Numerics.Vector2;
namespace LocalSpt5Esp;

internal static class SkeletonEsp {
 internal static ConfigEntry<bool> Enabled=null!;
 static ConfigEntry<float> lineWidth=null!;
 internal static float Width=>float.IsFinite(lineWidth.Value)?Math.Max(0,lineWidth.Value):0;
 sealed class Entry(IntPtr skeleton,IntPtr dictionary,string id){
  internal readonly IntPtr Skeleton=skeleton,Dictionary=dictionary;
  internal readonly string Id=id;
  internal readonly Transform?[] Joints=new Transform?[SkeletonGeometry.JointCount];
  internal float ResolveAt;
 }
 static readonly Dictionary<IntPtr,Entry> cache=new();
 static readonly HashSet<IntPtr> alive=new();static readonly List<IntPtr> stale=new();
 static float nextError;
 internal static void Initialize(){
  Enabled=FeatureConfig.Bind("1. ESP","Skeleton ESP","骨骼 ESP",false,"连接人物的头颈、躯干、双臂和双腿，跟随人物 ESP 开关、距离和阵营颜色，支持普通视角与瞄准镜。");
  lineWidth=FeatureConfig.Bind("1. ESP","Skeleton line width","骨骼线条宽度（像素）",1.5f,"骨骼连线的屏幕像素宽度，普通视角与瞄准镜一致。",new AcceptableValueRange<float>(.5f,6));
 }
 internal static void Retain(IReadOnlyList<Player> actors){
  if(!Enabled.Value||!Plugin.Self.People.Value){Reset();return;}
  alive.Clear();foreach(var actor in actors)if(actor!=null)alive.Add(actor.Pointer);
  stale.Clear();foreach(var pair in cache)if(!alive.Contains(pair.Key))stale.Add(pair.Key);
  foreach(var key in stale)cache.Remove(key);stale.Clear();
 }
 internal static uint Sample(Player actor,Span<Vector3> points){
  if(points.Length<SkeletonGeometry.JointCount)throw new ArgumentException("Skeleton sample buffer is too small.",nameof(points));
  try{
   var skeleton=actor.PlayerBody?.SkeletonRootJoint;var bones=skeleton?.Bones;var playerBones=actor.PlayerBones;
   if(skeleton==null||bones==null||playerBones==null)return 0;
   if(!cache.TryGetValue(actor.Pointer,out var entry)||entry.Skeleton!=skeleton.Pointer||entry.Dictionary!=bones.Pointer||entry.Id!=actor.ProfileId){
    cache[actor.Pointer]=entry=new(skeleton.Pointer,bones.Pointer,actor.ProfileId);
   }
   if(Time.unscaledTime>=entry.ResolveAt){
    bool missing=false;
    Array.Clear(entry.Joints);
    foreach(var pair in bones){int slot=SkeletonBoneNames.Slot(pair.Key);if(slot>=0)entry.Joints[slot]=pair.Value;}
    entry.Joints[0]??=playerBones.Head?.Original;entry.Joints[1]??=playerBones.Neck;
    entry.Joints[2]??=playerBones.Spine3?.Original;entry.Joints[3]??=playerBones.Spine1;
    entry.Joints[4]??=playerBones.Pelvis?.Original;
    entry.Joints[5]??=playerBones.LeftShoulder?.Original;entry.Joints[9]??=playerBones.RightShoulder?.Original;
    entry.Joints[8]??=playerBones.LeftPalm;entry.Joints[12]??=playerBones.RightPalm;
    entry.Joints[13]??=playerBones.LeftThigh1?.Original;entry.Joints[16]??=playerBones.RightThigh1?.Original;
    foreach(var joint in entry.Joints)missing|=joint==null;
    entry.ResolveAt=missing?Time.unscaledTime+1:float.PositiveInfinity;
   }
   uint valid=0;
   for(int i=0;i<entry.Joints.Length;i++){
    var joint=entry.Joints[i];if(joint==null){entry.ResolveAt=Math.Min(entry.ResolveAt,Time.unscaledTime+1);continue;}
    var p=joint.position;if(!SkeletonGeometry.Finite(new(p.x,p.y,p.z)))continue;
    points[i]=p;valid|=1u<<i;
   }
   return valid;
  }catch(Exception error){
   cache.Remove(actor.Pointer);
   if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+20;Plugin.Self.Log.LogWarning("Skeleton ESP: "+error);}
   return 0;
  }
 }
 internal static void Draw(Camera camera,Player actor,Color color){
  float width=Width;if(!Enabled.Value||width<=0)return;
  Span<Vector3> points=stackalloc Vector3[SkeletonGeometry.JointCount];uint valid=Sample(actor,points);
  System.Numerics.Vector3 center=default;float radius=0;
  bool headValid=(valid&3)==3&&SkeletonGeometry.HeadOutline(new(points[0].x,points[0].y,points[0].z),new(points[1].x,points[1].y,points[1].z),out center,out radius);
  if(headValid){
   var origin=new Vector3(center.X,center.Y,center.Z);var c=OverlayProjection.ScreenPoint(camera,origin);
   var side=OverlayProjection.ScreenPoint(camera,origin+camera.transform.right*radius);
   if(c.z>=camera.nearClipPlane&&side.z>=camera.nearClipPlane){
    var at=new N2(c.x,Screen.height-c.y);float pixels=new N2(side.x-c.x,side.y-c.y).Length();
    for(int i=0;i<SkeletonGeometry.HeadSegments;i++){
     var a=SkeletonGeometry.CirclePoint(at,pixels,i);var b=SkeletonGeometry.CirclePoint(at,pixels,i+1);
     DrawLine(a,b,color,width/UiScale.Current);
    }
   }
  }
  for(int i=0;i<points.Length;i++)if((valid&(1u<<i))!=0)points[i]=OverlayProjection.ScreenPoint(camera,points[i]);
  float stroke=width/UiScale.Current;
  foreach(var edge in SkeletonGeometry.Edges){
   uint mask=(1u<<edge.A)|(1u<<edge.B);if((valid&mask)!=mask)continue;
   var a=points[edge.A];var b=points[edge.B];if(a.z<camera.nearClipPlane||b.z<camera.nearClipPlane)continue;
   var from=new N2(a.x,Screen.height-a.y);var to=new N2(b.x,Screen.height-b.y);
   DrawLine(from,to,color,stroke);
  }
 }
 static void DrawLine(N2 from,N2 to,Color color,float width){
  if(SkeletonGeometry.ClipViewport(ref from,ref to,Screen.width,Screen.height))RaidLoot.Line(new(from.X,from.Y),new(to.X,to.Y),color,width);
 }
 internal static void Reset(){cache.Clear();alive.Clear();stale.Clear();}
}
