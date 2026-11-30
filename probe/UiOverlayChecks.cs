using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using LocalSpt5Esp;

internal static class UiOverlayChecks {
 internal static void Run(string sourceRoot){
  int checks=0;
  void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
  void Near(float actual,float expected,string message)=>Check(Math.Abs(actual-expected)<.001f,message);
  foreach(var sample in new[]{(1920,1080,1f),(2560,1440,4f/3),(3840,2160,2f),(3440,1440,4f/3)}){
   float scale=UiScaleRules.Resolve(sample.Item1,sample.Item2,true,100);
   Near(scale,sample.Item3,"Automatic scale follows display height and aspect");
   Near(UiScaleRules.Logical(sample.Item1*.5f,scale),sample.Item1/(2*sample.Item3),"Reticle stays at the logical screen centre");
   foreach(float physical in new[]{0f,18f,240f,1280f,-50f,sample.Item1+30f})
    Near(UiScaleRules.Physical(UiScaleRules.Logical(physical,scale),scale),physical,"World anchors and offscreen clipping survive GUI scaling once");
   float left=UiScaleRules.Logical(1020,scale),right=UiScaleRules.Logical(1140,scale);
   Near(UiScaleRules.Physical(right-left,scale),120,"An actor's projected box never grows with the HUD");
   Near(UiScaleRules.Physical(12,scale),12*sample.Item3,"Text and widget padding grow with the HUD");
   float windowX=UiScaleRules.Logical(sample.Item1,scale)-622;
   float physicalLeft=UiScaleRules.Physical(windowX,scale),physicalWidth=UiScaleRules.Physical(610,scale);
   Near(physicalLeft+physicalWidth,sample.Item1-12*scale,"Right anchored floating window keeps its margin");
   float mouse=physicalLeft+physicalWidth*.25f;
   Near(UiScaleRules.Logical(mouse,scale)-windowX,152.5f,"Physical pointer enters the same logical widget cell");
  }
  foreach(float scale in new[]{0f,-1f,float.NaN,float.PositiveInfinity}){
   Near(UiScaleRules.Logical(100,scale),100,"Invalid scale falls back to identity");
   Near(UiScaleRules.Physical(100,scale),100,"Invalid scale never corrupts input bounds");
  }
  using var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"));
  TypeDefinition Type(string name)=>core.MainModule.Types.Single(t=>t.Name==name);
  MethodDefinition Method(string type,string method)=>Type(type).Methods.Single(m=>m.Name==method);
  bool Calls(MethodDefinition method,string type,string name)=>method.Body.Instructions.Any(i=>i.Operand is MethodReference m&&m.DeclaringType.Name==type&&m.Name==name);
  void Scaled(string type,string name)=>Check(Calls(Method(type,name),"UiScale","Begin"),type+"."+name+" must draw in a GUI scale scope");
  Scaled("Overlay","OnGUI");
  Check(Method("Overlay","OnGUI").Body.ExceptionHandlers.Any(h=>h.HandlerType==Mono.Cecil.Cil.ExceptionHandlerType.Finally),"Overlay scope restores the GUI matrix even after an error");
  var point=Method("OverlayProjection","ScreenPoint");
  Check(point.Body.Instructions.Count(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="UiScale"&&m.Name=="ToGui")==2,"Both shader-constant and native-camera projection paths cross the GUI boundary once");
  Check(Calls(Method("OverlayProjection","BeginGui"),"Screen","get_width")&&!Calls(Method("OverlayProjection","BeginGui"),"InterfaceScreen","get_width"),"Projection snapshots retain physical display dimensions");
  Check(Calls(Method("OverlayProjection","InView"),"UiScale","ToPhysical"),"Marker clipping compares physical coordinates with the physical viewport");
  var runtime=Method("RuntimeModule","OnGUI");
  foreach(string hud in new[]{"FloatingStatus","RaidNotifications","PerformanceHud","PasscodeHints"}){
   var instructions=runtime.Body.Instructions;
   int at=Enumerable.Range(0,instructions.Count).First(i=>instructions[i].Operand is MethodReference m&&m.DeclaringType.Name==hud&&m.Name=="Draw");
   Check(instructions.Skip(at).Take(16).Any(i=>i.Operand is MethodReference m&&m.Name=="DrawScaled"),hud+" must use the common scaled HUD dispatcher");
  }
  var menu=Method("InterfaceMenu","Draw");
  int begin=Enumerable.Range(0,menu.Body.Instructions.Count).First(i=>menu.Body.Instructions[i].Operand is MethodReference m&&m.DeclaringType.Name=="UiScale"&&m.Name=="Begin");
  int editing=Enumerable.Range(0,menu.Body.Instructions.Count).First(i=>menu.Body.Instructions[i].Operand is FieldReference f&&f.Name=="editing");
  Check(begin<editing,"Layout editor must share the floating windows' logical coordinates");
  Check(Calls(Method("FloatingStatus","Draw"),"UiScale","ToPhysical")&&Calls(Method("FloatingStatus","get_Capturing"),"Screen","get_height"),"Floating-window capture bounds remain physical outside OnGUI");
  Check(Calls(Method("FleaMarketShortcut","UpdateBlocker"),"FleaMarketShortcut","get_PhysicalBounds"),"Native raycast blocker matches the scaled flea window");
  Check(Calls(Method("FleaClientHooks","Draw"),"UiScale","ToGui")&&Calls(Method("RaidSelectionClock","Draw"),"UiScale","ToGui"),"Native Canvas anchors convert to logical GUI coordinates");
  Check(Calls(Method("WorldEditor","PointerRay"),"OverlayProjection","PointerRay")&&Calls(Method("OverlayProjection","PointerRay"),"Screen","get_width")&&!Calls(Method("OverlayProjection","PointerRay"),"InterfaceScreen","get_width"),"Editor world rays retain physical mouse coordinates through the shared output mapping");
  Scaled("WorldEditor","DrawContext");Scaled("WorldEditor","DrawSelection");Scaled("WorldEditor","DrawContainerBuild");
  Check(!Calls(Method("WorldEditor","ContextInput"),"UiScale","Begin"),"Update input handling must not access GUI.matrix");
  Scaled("ScopeSticker","DrawEditor");Scaled("ScopeSticker","DrawRangeCore");Scaled("KillEffects","Draw");Scaled("GrenadeArc","Draw");Scaled("FleaMarketShortcut","Draw");
  Console.WriteLine($"PASS {checks} high-resolution HUD geometry, pointer bounds, scene projection and compiled draw-scope checks");
 }
}
