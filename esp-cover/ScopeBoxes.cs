using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using EFT;
using EFT.CameraControl;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using N2=System.Numerics.Vector2;
using N3=System.Numerics.Vector3;
namespace LocalSpt5Esp;

// Draw into the actual optic texture. The game's lens shader performs the
// texture mapping, lens mask and eye relief; no guessed screen-space lens rect.
internal sealed class ScopeBoxes {
 static bool PeopleActive=>Plugin.Self.People.Value&&(PlayerEspViews.Boxes&&PlayerEspViews.BoxModes.Aiming||SkeletonEsp.Enabled.Value&&PlayerEspViews.SkeletonModes.Aiming);
 Matrix4x4 cameraToWorld;
 Camera? camera;CommandBuffer? commands;Material? material;Mesh? mesh;
 Camera.CameraCallback? renderCallback;IReadOnlyList<Player>? actors;Player? local;
 int lastRenderFrame=-10;bool renderReported,opticReported,objectsWarmed;
 readonly List<Vector3> vertices=new(1024);readonly List<Color> colors=new(1024);readonly List<int> indices=new(1536);
 Il2CppStructArray<Vector3>? vertexBuffer;Il2CppStructArray<Color>? colorBuffer;Il2CppStructArray<int>? indexBuffer;
 readonly Dictionary<IntPtr,(float Current,float Maximum,float Expires)> healthCache=new();
 float nextError;bool active;
 internal bool Active=>active&&camera!=null&&camera.isActiveAndEnabled;
 internal static void Initialize()=>PlayerEspViews.Initialize();
 internal void Tick(IReadOnlyList<Player> actors,Player? local){try{
  this.actors=actors;this.local=local;
  var optic=CameraManager.Instance?.OpticCameraManager;
  var target=(PeopleActive||VehicleEsp.Enabled)&&RaidClock.Active&&!DirectorStage.HudHidden&&local?.ProceduralWeaponAnimation?.IsAiming==true&&optic?.CurrentOpticSight!=null?optic.Camera:null;
  if(target==null||!target.isActiveAndEnabled){Detach();if(!objectsWarmed&&RaidClock.Active&&local?.ProceduralWeaponAnimation?.IsAiming!=true)WarmObjects();return;}
  if(camera==null||camera.Pointer!=target.Pointer){Detach();camera=target;}
  if(!Resources()){Detach();return;}
  if(renderCallback==null){renderCallback=DelegateSupport.ConvertDelegate<Camera.CameraCallback>(new Action<Camera>(BeforeRender));Camera.onPreRender+=renderCallback;}
  // Fallback still uses world vertices and the camera's render-time matrices.
  // Once callbacks arrive, avoid building twice during every rendered frame.
  if(lastRenderFrame<Time.frameCount-1)Build(target);
 }catch(Exception e){Failed(e);}}
 void BeforeRender(Camera target){
  if(camera==null||target==null||target.Pointer!=camera.Pointer)return;
  long stamp=RuntimePerformance.Start();
  try{
   if(!(PeopleActive||VehicleEsp.Enabled)||!RaidClock.Active||DirectorStage.HudHidden||local?.ProceduralWeaponAnimation?.IsAiming!=true){commands?.Clear();active=VehicleEsp.OpticActive=false;return;}
   Build(target);lastRenderFrame=Time.frameCount;
   if(!renderReported){renderReported=true;Plugin.Self.Log.LogInfo("Optic ESP render synchronization active: native camera onPreRender, camera-space anchors, world vertices");}
  }catch(Exception e){Failed(e);}finally{RuntimePerformance.RenderDone(stamp);}
 }
 void Build(Camera target){
  if(actors==null||local==null)return;
  commands!.Clear();vertices.Clear();colors.Clear();indices.Clear();
  // Match the texture's aspect ratio, including scopes that aren't square.
  var view=target.worldToCameraMatrix;cameraToWorld=view.inverse;var projection=target.projectionMatrix;
  float px=3f/(Math.Max(.001f,Math.Abs(projection.m00))*Math.Max(64,target.pixelWidth));
  float py=3f/(Math.Max(.001f,Math.Abs(projection.m11))*Math.Max(64,target.pixelHeight));
  Span<Vector3> skeletonPoints=stackalloc Vector3[SkeletonGeometry.JointCount];
  if(PeopleActive)foreach(var actor in actors){
   if(actor==null||actor.HealthController?.IsAlive!=true)continue;
   var feet=actor.Position;if(Vector3.Distance(feet,local!.Position)>Plugin.Self.PeopleRange.Value)continue;
   var color=BodyTint.Color(actor);
   if(SkeletonEsp.Enabled.Value&&PlayerEspViews.SkeletonModes.Aiming)Skeleton(actor,target,view,projection,skeletonPoints,color);
   if(!PlayerEspViews.Boxes||!PlayerEspViews.BoxModes.Aiming)continue;
   var head=actor.PlayerBones?.Head?.Original?.position+Vector3.up*.15f??feet+Vector3.up*1.8f;
   var f=Transform(view,feet.x,feet.y,feet.z);var h=Transform(view,head.x,head.y,head.z);
   if(!ScopeBoxRules.ViewBounds(new(f.x,f.y,f.z),new(h.x,h.y,h.z),out var b,out depth))continue;
   // Frustum rejection in camera space avoids uploading every actor on the map.
   float left=projection.m00*b.X/depth-projection.m02,right=projection.m00*(b.X+b.Width)/depth-projection.m02;
   float bottom=projection.m11*b.Y/depth-projection.m12,top=projection.m11*(b.Y+b.Height)/depth-projection.m12;
   if(Math.Min(left,right)>1||Math.Max(left,right)<-1||Math.Min(bottom,top)>1||Math.Max(bottom,top)<-1)continue;
   float tx=px*depth,ty=py*depth;
   float height=b.Height,width=b.Width,x=b.X,y=b.Y;
   Stripe(new(x,y,width,ty),color);Stripe(new(x,y+height-ty,width,ty),color);
   Stripe(new(x,y,tx,height),color);Stripe(new(x+width-tx,y,tx,height),color);
   if(Plugin.Self.ShowHealth.Value){
    if(!healthCache.TryGetValue(actor.Pointer,out var health)||Time.unscaledTime>=health.Expires){var value=actor.HealthController.GetBodyPartHealth(EBodyPart.Common,false);healthCache[actor.Pointer]=health=(value.Current,value.Maximum,Time.unscaledTime+.1f);}
    if(float.IsFinite(health.Current)&&float.IsFinite(health.Maximum)&&health.Maximum>0){
     float ratio=Math.Clamp(health.Current/health.Maximum,0,1),bar=Math.Clamp(width,px*depth*25,px*depth*90);
     Stripe(new(x+(width-bar)*.5f,y+height+ty*3,bar,ty*3),new(0,0,0,.85f));
     Stripe(new(x+(width-bar)*.5f,y+height+ty*3,bar*ratio,ty*2),ratio>.66f?Color.green:ratio>.33f?Color.yellow:Color.red);
    }
   }
  }
  foreach(var marker in BtrDisplay.Markers(local))Vehicle(marker,view,projection,px,py);
  foreach(var marker in AirdropControl.Markers(local))Vehicle(marker,view,projection,px,py);
  if(vertices.Count>0){
   if(vertexBuffer==null||vertexBuffer.Length<vertices.Count){int capacity=Math.Max(1024,vertices.Count*2);vertexBuffer=new(capacity);colorBuffer=new(capacity);}
   if(indexBuffer==null||indexBuffer.Length<indices.Count)indexBuffer=new(Math.Max(1536,indices.Count*2));
   for(int i=0;i<vertices.Count;i++){vertexBuffer[i]=vertices[i];colorBuffer![i]=colors[i];}
   for(int i=0;i<indices.Count;i++)indexBuffer[i]=indices[i];
   mesh!.Clear();Unity6Mesh.Vertices(mesh,vertexBuffer,vertices.Count);Unity6Mesh.Colors(mesh,colorBuffer!,colors.Count);Unity6Mesh.Indices(mesh,indexBuffer,indices.Count);mesh.RecalculateBounds();
   // Use the same native render matrices and texture orientation as the actors.
   // Never freeze a LateUpdate camera matrix or force an orthographic overlay.
   commands.DrawMesh(mesh,Matrix4x4.identity,material!,0,0);
  }
  if(!opticReported){opticReported=true;Plugin.Self.Log.LogInfo($"Optic ESP active: camera={target.name}, texture={target.pixelWidth}x{target.pixelHeight}, fov={target.fieldOfView:F2}; scene world geometry, one batch");}active=VehicleEsp.OpticActive=true;
 }
 void WarmObjects(){
  if(!EnsureMeshAndMaterial())return;
  // Prepare Unity objects and CPU/native upload buffers off the ADS path.
  // No draw is submitted here, so this does not warm GPU pipeline state.
  vertexBuffer??=new(1024);colorBuffer??=new(1024);indexBuffer??=new(1536);
  vertexBuffer[0]=vertexBuffer[1]=vertexBuffer[2]=Vector3.zero;
  colorBuffer[0]=colorBuffer[1]=colorBuffer[2]=Color.clear;
  indexBuffer[0]=0;indexBuffer[1]=1;indexBuffer[2]=2;
  mesh!.Clear();Unity6Mesh.Vertices(mesh,vertexBuffer,3);Unity6Mesh.Colors(mesh,colorBuffer,3);Unity6Mesh.Indices(mesh,indexBuffer,3);mesh.RecalculateBounds();
  objectsWarmed=true;
 }
 bool EnsureMeshAndMaterial(){
  if(material==null){var shader=Shader.Find("Hidden/Internal-Colored");if(shader==null||!shader.isSupported)return false;
   material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);material.SetInt("_Cull",(int)CullMode.Off);material.SetInt("_ZWrite",0);material.SetInt("_ZTest",(int)CompareFunction.Always);
  }
  if(mesh==null){mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave,indexFormat=IndexFormat.UInt32};mesh.MarkDynamic();}
  vertexBuffer??=new(1024);colorBuffer??=new(1024);indexBuffer??=new(1536);
  return true;
 }
 void Vehicle(VehicleEsp.Marker marker,Matrix4x4 view,Matrix4x4 projection,float px,float py){
  Span<System.Numerics.Vector3> corners=stackalloc System.Numerics.Vector3[8];
  for(int i=0;i<8;i++){var p=marker.Center+new Vector3((i&1)==0?-marker.Size.x/2:marker.Size.x/2,(i&2)==0?-marker.Size.y/2:marker.Size.y/2,(i&4)==0?-marker.Size.z/2:marker.Size.z/2);var v=Transform(view,p.x,p.y,p.z);corners[i]=new(v.x,v.y,v.z);}
  if(!VehicleBoxRules.ViewBounds(corners,out var b))return;
  float left=projection.m00*b.X-projection.m02,right=projection.m00*(b.X+b.Width)-projection.m02,bottom=projection.m11*b.Y-projection.m12,top=projection.m11*(b.Y+b.Height)-projection.m12;
  if(Math.Min(left,right)>1||Math.Max(left,right)<-1||Math.Min(bottom,top)>1||Math.Max(bottom,top)<-1)return;
  depth=1;float tx=Math.Min(px,b.Width),ty=Math.Min(py,b.Height);
  Stripe(new(b.X,b.Y,b.Width,ty),marker.Color);Stripe(new(b.X,b.Y+b.Height-ty,b.Width,ty),marker.Color);
  Stripe(new(b.X,b.Y,tx,b.Height),marker.Color);Stripe(new(b.X+b.Width-tx,b.Y,tx,b.Height),marker.Color);
 }
 void Failed(Exception e){Detach();if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+20;Plugin.Self.Log.LogWarning("Optic ESP: "+e);}}
 bool Resources(){
  if(!EnsureMeshAndMaterial())return false;
  if(commands==null){commands=new CommandBuffer{name="SPT Assistant optic ESP boxes"};camera!.AddCommandBuffer(CameraEvent.BeforeImageEffects,commands);}
  return true;
 }
 float depth;
 void Skeleton(Player actor,Camera target,Matrix4x4 view,Matrix4x4 projection,Span<Vector3> points,Color color){
  float width=SkeletonEsp.Width;if(width<=0)return;
  uint valid=SkeletonEsp.Sample(actor,points);
  if((valid&3)==3&&SkeletonGeometry.HeadOutline(new(points[0].x,points[0].y,points[0].z),new(points[1].x,points[1].y,points[1].z),out var center,out var radius)){
   var head=Transform(view,center.X,center.Y,center.Z);
   for(int i=0;i<SkeletonGeometry.HeadSegments;i++){
    var a=SkeletonGeometry.CirclePoint(new(head.x,head.y),radius,i);var b=SkeletonGeometry.CirclePoint(new(head.x,head.y),radius,i+1);
    SkeletonSegment(new(a.X,a.Y,head.z),new(b.X,b.Y,head.z),target,projection,color,width);
   }
  }
  for(int i=0;i<points.Length;i++)if((valid&(1u<<i))!=0){var p=points[i];points[i]=Transform(view,p.x,p.y,p.z);}
  foreach(var edge in SkeletonGeometry.Edges){
   uint mask=(1u<<edge.A)|(1u<<edge.B);if((valid&mask)!=mask)continue;
   var from=points[edge.A];var to=points[edge.B];var a=new N3(from.x,from.y,from.z);var b=new N3(to.x,to.y,to.z);
   SkeletonSegment(a,b,target,projection,color,width);
  }
 }
 void SkeletonSegment(N3 a,N3 b,Camera target,Matrix4x4 projection,Color color,float width){
   if(!SkeletonGeometry.ClipNear(ref a,ref b,Math.Max(.001f,target.nearClipPlane)))return;
   int w=target.pixelWidth,h=target.pixelHeight;
   var first=new N2((projection.m00*a.X/-a.Z-projection.m02+1)*.5f*w,(projection.m11*a.Y/-a.Z-projection.m12+1)*.5f*h);
   var last=new N2((projection.m00*b.X/-b.Z-projection.m02+1)*.5f*w,(projection.m11*b.Y/-b.Z-projection.m12+1)*.5f*h);
   if(!SkeletonGeometry.ClipViewport(ref first,ref last,w,h))return;
   var delta=last-first;float length=delta.Length();if(length<=.0001f)return;
   var normal=new N2(-delta.Y/length,delta.X/length)*(width*.5f);int index=vertices.Count;
   SkeletonVertex(first-normal,w,h,projection);SkeletonVertex(last-normal,w,h,projection);
   SkeletonVertex(last+normal,w,h,projection);SkeletonVertex(first+normal,w,h,projection);
   for(int i=0;i<4;i++)colors.Add(color);
   indices.Add(index);indices.Add(index+1);indices.Add(index+2);indices.Add(index);indices.Add(index+2);indices.Add(index+3);
 }
 void SkeletonVertex(N2 pixel,int width,int height,Matrix4x4 projection){
  float x=(pixel.X/width*2-1+projection.m02)/projection.m00,y=(pixel.Y/height*2-1+projection.m12)/projection.m11;
  vertices.Add(Transform(cameraToWorld,x,y,-1));
 }
 void Stripe(ScopeBoxRules.Stripe value,Color color){var r=value;if(r.Width<=0||r.Height<=0)return;int i=vertices.Count;
  vertices.Add(Transform(cameraToWorld,r.X,r.Y,-depth));vertices.Add(Transform(cameraToWorld,r.X+r.Width,r.Y,-depth));vertices.Add(Transform(cameraToWorld,r.X+r.Width,r.Y+r.Height,-depth));vertices.Add(Transform(cameraToWorld,r.X,r.Y+r.Height,-depth));
  for(int j=0;j<4;j++)colors.Add(color);indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
 }
 static Vector3 Transform(Matrix4x4 m,float x,float y,float z)=>new(m.m00*x+m.m01*y+m.m02*z+m.m03,m.m10*x+m.m11*y+m.m12*z+m.m13,m.m20*x+m.m21*y+m.m22*z+m.m23);
 void Detach(){active=VehicleEsp.OpticActive=false;lastRenderFrame=-10;healthCache.Clear();if(commands!=null){try{if(camera!=null)camera.RemoveCommandBuffer(CameraEvent.BeforeImageEffects,commands);}finally{commands.Dispose();commands=null;}}camera=null;}
 internal void Dispose(){if(renderCallback!=null){Camera.onPreRender-=renderCallback;renderCallback=null;}Detach();actors=null;local=null;objectsWarmed=false;renderReported=opticReported=false;if(mesh!=null)UnityEngine.Object.Destroy(mesh);if(material!=null)UnityEngine.Object.Destroy(material);mesh=null;material=null;vertexBuffer=null;colorBuffer=null;indexBuffer=null;}
}
