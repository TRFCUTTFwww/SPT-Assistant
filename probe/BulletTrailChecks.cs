using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using LocalSpt5Esp;
using Mono.Cecil;

internal static class BulletTrailChecks {
 internal static void Run(string sourceRoot,string gameRoot){
  int count=0;
  void Check(bool ok,string text){if(!ok)throw new Exception(text);count++;Console.WriteLine("PASS "+text);}
  bool Finite(Vector3 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);
  var path=new TrajectoryPath();
  for(int i=0;i<10000;i++)path.Add(new(i*.1f,MathF.Sin(i*.01f),i*.02f));
  Check(path.Points.Count==10000,"all native samples survive beyond the former point cap");
  int revision=path.Revision;path.Add(path.Points[^1]);path.Add(new(float.NaN,0,0));
  Check(path.Revision==revision&&path.Points.Count==10000,"duplicate and invalid native positions do not change geometry");
  var large=TrajectoryTube.Build(path.Points,.0125f);
  Check(large.Vertices.Length>ushort.MaxValue&&large.Indices.Max()==large.Vertices.Length-1&&large.Vertices.All(Finite),"long paths retain complete geometry beyond 16-bit mesh indices");
  Check(large.Indices.Length==10000*TrajectoryTube.Sides*6,"the full long path has both end caps and every connecting segment");
  path.Clear();Check(path.Points.Count==0&&path.Revision>revision,"final native history replacement invalidates previous meshes");
  var origin=new Vector3(1500,75,-2400);var points=new[]{origin,origin+new Vector3(0,0,10),origin+new Vector3(0,0,100)};
  var tube=TrajectoryTube.Build(points,.025f);
  Check(tube.Origin==origin&&tube.Vertices[^2]==Vector3.Zero&&tube.Vertices[^1]==points[^1]-origin,"mesh-local coordinates preserve the actual world endpoints");
  Check(Enumerable.Range(0,points.Length).All(i=>Enumerable.Range(0,TrajectoryTube.Sides).All(k=>Math.Abs(Vector3.Distance(tube.Vertices[i*TrajectoryTube.Sides+k],points[i]-origin)-.025f)<.00001f)),"every cross section uses the configured world radius at every distance");
  var firstRing=tube.Vertices.Take(TrajectoryTube.Sides).ToArray();
  Check(firstRing.Max(v=>v.X)-firstRing.Min(v=>v.X)>.049f&&firstRing.Max(v=>v.Y)-firstRing.Min(v=>v.Y)>.049f,"trajectory has thickness in both axes around its flight direction");
  var edges=new Dictionary<(int,int),int>();
  for(int i=0;i<tube.Indices.Length;i+=3){
   int a=tube.Indices[i],b=tube.Indices[i+1],c=tube.Indices[i+2];
   if(Vector3.Cross(tube.Vertices[b]-tube.Vertices[a],tube.Vertices[c]-tube.Vertices[a]).LengthSquared()==0)throw new Exception("degenerate triangle");
   foreach(var e in new[]{(a,b),(b,c),(c,a)}){var key=e.Item1<e.Item2?e:(e.Item2,e.Item1);edges[key]=edges.GetValueOrDefault(key)+1;}
  }
  Check(edges.Values.All(v=>v==2),"tube sides and end caps form a closed manifold without missing faces");
  var bent=TrajectoryTube.Build(new[]{Vector3.Zero,Vector3.UnitY,Vector3.UnitY*2,new Vector3(0,1,1),Vector3.Zero},.01f);
  Check(bent.Vertices.All(Finite)&&bent.Indices.All(i=>i>=0&&i<bent.Vertices.Length),"vertical paths, bends and direction reversals retain valid frames and indices");
  Check(tube.Shade.Min()<tube.Shade.Max()&&tube.Shade.All(float.IsFinite),"radial shading gives the tube visible volume");
  Check(TrajectoryTube.Build(points,0).Vertices.Length==0&&TrajectoryTube.Build(points,-1).Vertices.Length==0&&TrajectoryTube.Build(points,float.NaN).Vertices.Length==0,"disabled glow and invalid radii produce no mesh");
  var halo=TrajectoryTube.Build(points,.025f*2.4f);
  Check(Math.Abs(halo.Vertices[0].Length()/tube.Vertices[0].Length()-2.4f)<.0001f,"outer glow scales around the same world path");
  using(var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"))){
   IEnumerable<TypeDefinition> Types(TypeDefinition t)=>new[]{t}.Concat(t.NestedTypes.SelectMany(Types));
   MethodReference[] Calls(TypeDefinition t)=>Types(t).SelectMany(n=>n.Methods).Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions).Select(i=>i.Operand).OfType<MethodReference>().ToArray();
   var capture=core.MainModule.Types.Single(t=>t.Name=="BulletTrajectories");
   var visual=core.MainModule.Types.Single(t=>t.Name=="BulletTrailVisual");
   var calls=Calls(capture).Concat(Calls(visual)).ToArray();
   Check(!calls.Any(m=>m.Name is "ScreenPoint" or "WorldToScreenPoint"||m.DeclaringType.Name=="RaidLoot"&&m.Name=="Line"),"compiled bullet rendering contains no screen-space line projection");
   Check(Calls(visual).Any(m=>m.Name=="SetPropertyBlock")&&Calls(visual).Any(m=>m.DeclaringType.Name=="Unity6Mesh"&&m.Name=="Indices"),"compiled renderer uses world meshes, per-renderer color and Unity 6 mesh upload");
   var finish=capture.Methods.Single(m=>m.Name=="Capture");
   Check(finish.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().Any(m=>m.Name=="get_PositionHistory"),"pooled shots capture native path history before reuse");
   var reset=capture.Methods.Single(m=>m.Name=="Reset");
   Check(reset.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().Any(m=>m.DeclaringType.Name=="BulletTrailVisual"&&m.Name=="Dispose")&&Calls(visual).Any(m=>m.Name=="Destroy"),"raid reset and hot unload destroy world objects, meshes and materials");
   var geometry=core.MainModule.Types.Single(t=>t.Name=="TrajectoryTube");
   Check(!Calls(geometry).Any(m=>m.DeclaringType.Namespace.StartsWith("UnityEngine",StringComparison.Ordinal)||m.DeclaringType.Namespace.StartsWith("EFT",StringComparison.Ordinal)),"background mesh calculation never accesses Unity or EFT objects");
  }
  var renderer=File.ReadAllText(Path.Combine(sourceRoot,"esp-cover/BulletTrailVisual.cs"));
  Check(renderer.Contains("CompareFunction.LessEqual")&&renderer.Contains("""material.SetInt("_ZWrite",0)""")&&renderer.Contains("indexFormat=IndexFormat.UInt32"),"world trails test terrain/wall depth without writing into scene depth and retain 32-bit indices");
  Console.WriteLine($"PASS {count} 3D bullet trajectory checks");
 }
}
