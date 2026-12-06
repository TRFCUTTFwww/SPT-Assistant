using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class WorldEditor {
 static void DrawPlacementRotationAxes(){
  if(Event.current.type!=EventType.Repaint||containerGhost==null||!containerGhost.activeSelf)return;
  OverlayProjection.BeginGui();var camera=View;
  var origin=containerGhost.transform.position;
  float radius=Math.Max(.2f,ContainerScene.Bounds(containerGhost.transform).extents.magnitude*.65f);
  // Quaternion.Euler applies Z, X, then Y: show the axes changed by these controls.
  var yaw=Quaternion.Euler(0,containerYaw,0);var pitch=Quaternion.Euler(containerPitch,containerYaw,0);
  void Segment(Vector3 a,Vector3 b,Color color,float width){
   var pa=OverlayProjection.ScreenPoint(camera,a);var pb=OverlayProjection.ScreenPoint(camera,b);
   if(pa.z<=camera.nearClipPlane||pb.z<=camera.nearClipPlane)return;
   RaidLoot.Line(new Vector2(pa.x,Screen.height-pa.y),new Vector2(pb.x,Screen.height-pb.y),color,width);
  }
  void Axis(int index,Vector3 direction,Color color){
   bool selected=containerAxis==index;float width=selected?3:1.5f;
   var tip=origin+direction*radius*1.25f;
   Segment(origin,tip,color,width);
   var screen=OverlayProjection.ScreenPoint(camera,tip);
   if(screen.z>camera.nearClipPlane)InterfaceMenu.Label(new Rect(screen.x+5,Screen.height-screen.y-12,100,24),containerAxes[index]+(selected?" ◉":""),color,selected?15:12);
   var tangent=Vector3.Cross(direction,Math.Abs(direction.y)<.9f?Vector3.up:Vector3.right).normalized;
   var bitangent=Vector3.Cross(direction,tangent);var previous=origin+tangent*radius;
   color.a=selected?.95f:.4f;
   for(int i=1;i<=64;i++){
    float angle=i*Mathf.PI*2/64;var next=origin+(tangent*Mathf.Cos(angle)+bitangent*Mathf.Sin(angle))*radius;
    Segment(previous,next,color,width);previous=next;
   }
  }
  Axis(0,yaw*Vector3.right,new Color(1,.3f,.25f));
  Axis(1,Vector3.up,new Color(.3f,1,.4f));
  Axis(2,pitch*Vector3.forward,new Color(.3f,.65f,1));
 }
}
