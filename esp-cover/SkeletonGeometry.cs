using System;
using System.Numerics;
namespace LocalSpt5Esp;

internal static class SkeletonGeometry {
 internal const int JointCount=19;
 internal const int HeadSegments=24;
 internal static readonly (int A,int B)[] Edges=[
  (0,1),(1,2),(2,3),(3,4),
  (2,5),(5,6),(6,7),(7,8),(2,9),(9,10),(10,11),(11,12),
  (4,13),(13,14),(14,15),(4,16),(16,17),(17,18)
 ];
 internal static bool Finite(Vector3 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);
 internal static bool HeadOutline(Vector3 head,Vector3 neck,out Vector3 center,out float radius){
  var direction=head-neck;center=head+direction*.35f;radius=direction.Length()*.85f;
  return Finite(center)&&float.IsFinite(radius)&&radius>0;
 }
 internal static Vector2 CirclePoint(Vector2 center,float radius,int segment){
  float angle=(segment%HeadSegments)*(MathF.Tau/HeadSegments);
  return center+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*radius;
 }
 // Unity view space looks down -Z. Clip before dividing by depth.
 internal static bool ClipNear(ref Vector3 a,ref Vector3 b,float near){
  if(!Finite(a)||!Finite(b)||!float.IsFinite(near)||near<=0)return false;
  bool aInside=a.Z<=-near,bInside=b.Z<=-near;
  if(!aInside&&!bInside)return false;
  if(aInside&&bInside)return true;
  double t=(-near-(double)a.Z)/((double)b.Z-a.Z);
  var p=new Vector3((float)(a.X+((double)b.X-a.X)*t),(float)(a.Y+((double)b.Y-a.Y)*t),-near);
  if(!Finite(p))return false;
  if(aInside)b=p;else a=p;return true;
 }
 // Clip the actual segment, preserving its slope at every screen edge.
 internal static bool ClipViewport(ref Vector2 a,ref Vector2 b,float width,float height){
  if(!float.IsFinite(a.X)||!float.IsFinite(a.Y)||!float.IsFinite(b.X)||!float.IsFinite(b.Y)
   ||!float.IsFinite(width)||!float.IsFinite(height)||width<=0||height<=0)return false;
  double dx=(double)b.X-a.X,dy=(double)b.Y-a.Y,first=0,last=1;
  if(dx==0&&dy==0)return false;
  if(!Limit(-dx,a.X,ref first,ref last)||!Limit(dx,width-(double)a.X,ref first,ref last)
   ||!Limit(-dy,a.Y,ref first,ref last)||!Limit(dy,height-(double)a.Y,ref first,ref last)||last<=first)return false;
  var start=a;
  a=new((float)(start.X+dx*first),(float)(start.Y+dy*first));
  b=new((float)(start.X+dx*last),(float)(start.Y+dy*last));return true;
 }
 static bool Limit(double p,double q,ref double first,ref double last){
  if(p==0)return q>=0;double t=q/p;
  if(p<0){if(t>last)return false;if(t>first)first=t;}
  else{if(t<first)return false;if(t<last)last=t;}return true;
 }
}
