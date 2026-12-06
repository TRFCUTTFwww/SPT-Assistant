using System;
using System.Collections.Generic;
using System.Numerics;
namespace LocalSpt5Esp;

// Pure geometry: no camera, projection, Unity object or game state is read here.
internal static class TrajectoryTube {
 internal const int Sides=8;
 internal sealed record Geometry(Vector3 Origin,Vector3[] Vertices,int[] Indices,float[] Shade);
 internal static Geometry Build(IReadOnlyList<Vector3> points,float radius){
  if(points.Count<2||!float.IsFinite(radius)||radius<=0)return new(Vector3.Zero,Array.Empty<Vector3>(),Array.Empty<int>(),Array.Empty<float>());
  int rings=points.Count,vertices=checked(rings*Sides+2);
  var positions=new Vector3[vertices];var shade=new float[vertices];
  var triangles=new int[checked((rings-1)*Sides*6+Sides*6)];
  Vector3 origin=points[0],normal=Vector3.Zero,lastDirection=Vector3.UnitZ;
  var light=Vector3.Normalize(new Vector3(-.3f,.8f,.5f));
  for(int ring=0;ring<rings;ring++){
   Vector3 tangent=ring==0?points[1]-points[0]:ring==rings-1?points[^1]-points[^2]:points[ring+1]-points[ring-1];
   if(tangent.LengthSquared()<1e-12f)tangent=lastDirection;else tangent=Vector3.Normalize(tangent);
   // Parallel transport avoids a new arbitrary frame at every bend.
   normal-=tangent*Vector3.Dot(normal,tangent);
   if(normal.LengthSquared()<1e-8f)normal=Vector3.Cross(tangent,Math.Abs(tangent.Y)<.9f?Vector3.UnitY:Vector3.UnitX);
   normal=Vector3.Normalize(normal);var side=Vector3.Normalize(Vector3.Cross(tangent,normal));
   for(int k=0;k<Sides;k++){
    float angle=2*MathF.PI*k/Sides;var radial=normal*MathF.Cos(angle)+side*MathF.Sin(angle);
    int index=ring*Sides+k;positions[index]=points[ring]-origin+radial*radius;shade[index]=.65f+.35f*Math.Max(0,Vector3.Dot(radial,light));
   }
   lastDirection=tangent;
  }
  int cursor=0;
  void Triangle(int a,int b,int c){triangles[cursor++]=a;triangles[cursor++]=b;triangles[cursor++]=c;}
  for(int ring=0;ring<rings-1;ring++)for(int k=0;k<Sides;k++){
   int a=ring*Sides+k,b=ring*Sides+(k+1)%Sides,c=a+Sides,d=b+Sides;
   Triangle(a,b,c);Triangle(b,d,c);
  }
  int first=vertices-2,last=vertices-1;positions[first]=Vector3.Zero;positions[last]=points[^1]-origin;shade[first]=shade[last]=1;
  for(int k=0;k<Sides;k++){Triangle(first,(k+1)%Sides,k);Triangle(last,(rings-1)*Sides+k,(rings-1)*Sides+(k+1)%Sides);}
  return new(origin,positions,triangles,shade);
 }
}
