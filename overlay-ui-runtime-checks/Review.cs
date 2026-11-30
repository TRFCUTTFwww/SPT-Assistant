using System.Reflection;
using System.Text.Json;
using Local.ModHost;
using UnityEngine;

namespace OverlayUiReview;

// Temporary checks in the existing universal host. No gameplay or configuration writes.
public sealed class ReviewModule : IHotModule {
 public int ApiVersion=>1;
 public string Version=>"1.0.0";
 public bool CanReload=>true;
 const BindingFlags Flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
 ModuleContext? context;Assembly? core;bool done;
 readonly List<object> results=new();
 Type Core(string name)=>core!.GetType("LocalSpt5Esp."+name,true)!;
 object? Call(string type,string name,params object[] args)=>Core(type).GetMethod(name,Flags,null,args.Select(a=>a.GetType()).ToArray(),null)!.Invoke(null,args);
 object? Property(string type,string name)=>Core(type).GetProperty(name,Flags)!.GetValue(null);
 IDisposable Scale(float value)=>(IDisposable)Call("UiScale","Begin",value)!;
 void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
 void Test(string name,Func<object> test){try{results.Add(new{name,passed=true,details=test()});}catch(Exception e){results.Add(new{name,passed=false,error=e.GetBaseException().ToString()});}}
 public void Initialize(ModuleContext value){context=value;Directory.CreateDirectory(value.DataDirectory);}
 public void Tick(){
  core=AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a=>a.GetName().Name=="Local.Spt5.ESP.Core"&&a.GetType("LocalSpt5Esp.Plugin")?.GetField("Self",Flags)?.GetValue(null)!=null&&a.GetType("LocalSpt5Esp.UiScale")?.GetMethods(Flags).Any(m=>m.Name=="ToGui")==true);
 }
 public void LateTick(){}
 public void Draw(){
  if(done||core==null||context?.IsActive!=true||Event.current.type!=EventType.Repaint)return;
  done=true;var matrix=GUI.matrix;int keyboard=GUIUtility.keyboardControl;
  try{
   Test("native-gui-scale-pointer-and-restoration",()=>{
    Call("UnityCompat","BeginGuiFrame");var mouse=Event.current.mousePosition;
    var expected=(Vector2)Call("UnityCompat","GuiToScreenPoint",new Vector2(160,120))!;
    foreach(float scale in new[]{4f/3,2f}){
     using(Scale(scale)){
      var actual=(Vector2)Call("UnityCompat","GuiToScreenPoint",new Vector2(160/scale,120/scale))!;
      Check((actual-expected).magnitude<1,"Scaled glyph anchors shifted on screen");
      Check((Event.current.mousePosition-mouse/scale).magnitude<1,"Mouse did not enter the logical coordinate space");
      using(Scale(scale))Check(Math.Abs(GUI.matrix.m00-matrix.m00*scale)<.001f,"Nested window scaling compounded");
     }
     Check(Math.Abs(GUI.matrix.m00-matrix.m00)<.001f,"GUI matrix leaked after drawing the HUD");
    }
    return new{width=Screen.width,height=Screen.height,scales=new[]{4f/3,2f}};
   });
   Test("native-camera-projection-stays-on-target",()=>{
    var node=new GameObject("SPT temporary projection check"){hideFlags=HideFlags.HideAndDontSave};node.SetActive(false);
    try{
     var camera=node.AddComponent<Camera>();camera.enabled=false;camera.fieldOfView=60;camera.aspect=16f/9;camera.rect=new Rect(0,0,1,1);
     var world=new Vector3(1,1,10);Call("OverlayProjection","BeginGui");
     var physical=(Vector3)Call("OverlayProjection","ScreenPoint",camera,world)!;
     var native=camera.WorldToViewportPoint(world);
     Check(Math.Abs(physical.x-native.x*Screen.width)<1&&Math.Abs(physical.y-native.y*Screen.height)<1,"Native camera baseline differs from output pixels");
     foreach(float scale in new[]{4f/3,2f})using(Scale(scale)){
      var gui=(Vector3)Call("OverlayProjection","ScreenPoint",camera,world)!;
      Check(Math.Abs(gui.x*scale-physical.x)<1&&Math.Abs(gui.y*scale-physical.y)<1&&Math.Abs(gui.z-physical.z)<.001f,"UI scaling moved a world anchor or changed depth");
      Check((bool)Call("OverlayProjection","InView",camera,gui)!,"Scaled in-view marker was clipped");
     }
     return new{physical=new[]{physical.x,physical.y,physical.z},nativeCamera=true};
    }finally{UnityEngine.Object.Destroy(node);}
   });
   Test("floating-window-physical-input-bounds",()=>{
    using(Scale(4f/3)){
     var logical=new Rect(80,100,610,132);var physical=(Rect)Call("UiScale","ToPhysical",logical)!;
     Check(Math.Abs(physical.width-610*4f/3)<.01f&&Math.Abs(physical.x-80*4f/3)<.01f,"Floating bounds were not scaled into physical input pixels");
     var point=(Vector2)Call("UiScale","ToGui",new Vector2(physical.x+physical.width/2,physical.y+physical.height/2))!;
     Check(logical.Contains(point),"A physical pointer missed the enlarged floating window");
     return new{logicalWidth=logical.width,physicalWidth=physical.width};
    }
   });
   Test("native-flea-raycast-bounds",()=>{
    var logical=(Rect)Property("FleaMarketShortcut","Bounds")!;
    var physical=(Rect)Property("FleaMarketShortcut","PhysicalBounds")!;
    float scale=(float)Property("UiScale","Resolved")!;
    Check(Math.Abs(physical.x-logical.x*scale)<.01f&&Math.Abs(physical.width-logical.width*scale)<.01f,"Native blocker differs from the GUI's physical rectangle");
    return new{scale,width=physical.width};
   });
  }finally{
   GUI.matrix=matrix;GUIUtility.keyboardControl=keyboard;
   bool passed=results.All(r=>JsonSerializer.SerializeToElement(r).GetProperty("passed").GetBoolean());
   File.WriteAllText(Path.Combine(context.DataDirectory,"report.json"),JsonSerializer.Serialize(new{passed,checks=results,utc=DateTime.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
  }
 }
 public void Shutdown(){}
}
