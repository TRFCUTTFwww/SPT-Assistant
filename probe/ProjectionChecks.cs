using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using LocalSpt5Esp;

internal static class ProjectionChecks {
 internal static void Run(string sourceRoot){
  int count=0;void Check(bool value,string message){if(!value)throw new Exception(message);count++;}
  void Near(float actual,float expected,string message)=>Check(Math.Abs(actual-expected)<.001f,message);
  foreach(var output in new[]{(1920,1080),(2560,1440),(3840,2160)}){
   // A GPU render-texture clip point above/right of centre must stay above/right
   // at the physical output size, independent of DLSS/FSR's input resolution.
   Check(OverlayProjectionRules.TryViewport(2,-1,4,4,-1,out var p),"GPU clip is projectable");
   var pixel=OverlayProjectionRules.Pixels(p.X,p.Y,0,0,1,1,output.Item1,output.Item2);
   Near(pixel.X,output.Item1*.75f,"Physical horizontal output position");
   Near(pixel.Y,output.Item2*.625f,"Undo GPU Y inversion exactly once");
   Check(OverlayProjectionRules.TryViewport(2,1,4,4,1,out var native)&&native==p,"Native and render-texture conventions agree");
  }
  // Regression from a live 2560x1600 DLSS Quality capture: input=1707x1067,
  // camera.rect=(0,0,1707/2560,1067/1600). The old centre was (853.5,533.5).
  var centre=OverlayProjectionRules.OutputPixels(.5f,.5f,2560,1600);
  Near(centre.X,1280,"DLSS scene centre uses final output width");
  Near(centre.Y,800,"DLSS scene centre uses final output height");
  var oldCentre=OverlayProjectionRules.Pixels(.5f,.5f,0,0,1707f/2560,1067f/1600,2560,1600);
  Check(Math.Abs(oldCentre.X-centre.X)>400&&Math.Abs(oldCentre.Y-centre.Y)>250,"Captured input viewport reproduces the reported offset");
  foreach(var output in new[]{(1920,1080),(2560,1600),(3840,2160)}){
   var edge=OverlayProjectionRules.OutputPixels(.9f,.9f,output.Item1,output.Item2);
   Check(OverlayProjectionRules.InViewport(edge.X,edge.Y,1,0,0,1,1,output.Item1,output.Item2),"Final-output edges remain visible beyond a reduced render viewport");
   Near(edge.X,output.Item1*.9f,"World anchor remains at the final horizontal position");
   Near(edge.Y,output.Item2*.9f,"World anchor remains at the final vertical position");
  }
  var unclamped=OverlayProjectionRules.OutputPixels(-.25f,1.25f,2560,1600);
  Check(unclamped.X==-640&&unclamped.Y==2000,"Output mapping preserves offscreen line endpoints");
  Check(OverlayProjectionRules.GpuYSign(1.8f,-1.8f)==-1&&OverlayProjectionRules.GpuYSign(-1.8f,-1.8f)==1,"GPU orientation follows matrix signs rather than a graphics backend guess");
  Check(OverlayProjectionRules.GpuYSign(0,1)==0&&OverlayProjectionRules.GpuYSign(float.NaN,1)==0,"Invalid lens is rejected");
  Check(OverlayProjectionRules.TryViewport(-6,8,2,2,1,out var outside)&&outside.X==-1&&outside.Y==2.5f,"Offscreen endpoints remain unclamped for ESP line clipping");
  Check(OverlayProjectionRules.TryViewport(0,0,-2,-2,1,out var behind)&&behind.Z<0,"Behind-camera depth is retained for existing rejection");
  foreach(float bad in new[]{0f,float.NaN,float.PositiveInfinity})Check(!OverlayProjectionRules.TryViewport(1,1,bad,1,1,out _),"Invalid homogeneous depth cannot make a visible point");
  Check(!OverlayProjectionRules.TryViewport(float.PositiveInfinity,1,1,1,1,out _)&&!OverlayProjectionRules.TryViewport(1,1,1,float.NaN,1,out _),"Nonfinite screen/depth coordinates are rejected");
  Check(OverlayProjectionRules.CurrentSnapshot(51,51,2560,1440,2560,1440),"Current frame and physical output match");
  Check(!OverlayProjectionRules.CurrentSnapshot(50,51,2560,1440,2560,1440),"Previous rendered camera cannot be paired with current moving targets");
  Check(!OverlayProjectionRules.CurrentSnapshot(51,51,2560,1440,3840,2160)&&!OverlayProjectionRules.CurrentSnapshot(51,51,2560,1440,0,0),"Resolution changes invalidate the capture immediately");
  Check(!OverlayProjectionRules.CurrentSnapshot(-1,-1,2560,1440,2560,1440),"Uninitialized frame cannot be accepted");
  float[] identity={1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1};
  Check(OverlayProjectionRules.ValidMatrix(identity)&&!OverlayProjectionRules.ValidMatrix(new float[16]),"Uninitialized shader matrices are rejected");
  identity[11]=float.NaN;Check(!OverlayProjectionRules.ValidMatrix(identity),"Corrupt shader constants are rejected");
  using var assembly=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"));
  var projection=assembly.MainModule.Types.Single(t=>t.Name=="OverlayProjection");
  var begin=projection.Methods.Single(m=>m.Name=="BeginGui");
  Check(begin.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.FullName=="UnityEngine.Screen"&&m.Name=="get_width")&&!begin.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="InterfaceScreen"),"Projection dimensions bypass menu scaling");
  foreach(string name in new[]{"Capture","ScreenPoint","InView","PointerRay"}){
   var method=projection.Methods.Single(m=>m.Name==name);
   Check(!method.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="Camera"&&m.Name=="get_rect"),name+" must not reuse the internal render viewport");
  }
  var selection=assembly.MainModule.Types.Single(t=>t.Name=="WorldEditor").Methods.Single(m=>m.Name=="PointerRay");
  Check(selection.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="OverlayProjection"&&m.Name=="PointerRay"),"Editor pointer rays share final-output coordinates with markers");
  var shutdown=projection.Methods.Single(m=>m.Name=="Shutdown");
  Check(new[]{"set_onPreRender","set_onPostRender"}.All(name=>shutdown.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name==name))&&shutdown.Body.Instructions.Count(i=>i.Operand is MethodReference m&&m.Name=="op_Subtraction"&&m.DeclaringType.Name=="CameraCallback")==2,"Both camera callbacks detach on module reload");
  var reader=assembly.MainModule.Types.Single(t=>t.Name=="OverlayRenderStack").Methods.Single(m=>m.Name=="TryRead");
  bool modern=assembly.MainModule.AssemblyReferences.Any(a=>a.Name=="RenderStack");
  if(modern){
   Check(projection.Methods.Single(m=>m.Name=="PointerRay").Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="UnityCompat"&&m.Name=="ViewportPointToRay"),"Unity 6 pointer rays retain the client adapter instead of an unresolved legacy icall");
   Check(reader.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="get__frame")&&reader.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="get_frameCount"),"Native shader constants must belong to the current frame");
   Check(reader.Body.Instructions.Any(i=>i.Operand is FieldReference f&&f.Name=="NonJitteredViewProjection")&&reader.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.Name=="get_Data"),"Use the renderer's shader constants rather than the restored camera projection");
   Check(!reader.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Namespace.StartsWith("Harmony")),"Projection sampling adds no native detours");
  }
  Console.WriteLine($"PASS {count} output projection, GPU orientation, frame/resolution freshness and camera integration checks (RenderStack={modern})");
 }
}
