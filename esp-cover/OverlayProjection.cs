using System;
using BepInEx.Configuration;
using EFT.CameraControl;
using Il2CppInterop.Runtime;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class OverlayProjection {
 static Camera.CameraCallback? callback;
 static ConfigEntry<bool> markersInViewOnly=null!;
 static IntPtr pointer;static Matrix4x4 view,viewProjection;
 static int frame=-10,guiFrame=-10,outputWidth,outputHeight,captureWidth,captureHeight;
 static float clipYSign=1,nextReport,nextCaptureError;
 static bool fromRenderStack,stableProjection;static Vector2Int inputSize;
 internal static Camera? MainCamera {
  get { var camera=CameraManager.Instance?.Camera;return camera!=null&&camera.isActiveAndEnabled?camera:Camera.main; }
 }
 internal static void Initialize(){
  markersInViewOnly=FeatureConfig.Bind("14. Exfiltration","Markers in view only","地点标记仅显示镜头内",false,
   "按当前镜头视野过滤撤离点、BTR 站点、追踪物品和传送标记。");
  callback=DelegateSupport.ConvertDelegate<Camera.CameraCallback>(new Action<Camera>(Capture));
  Camera.onPreRender+=callback;Camera.onPostRender+=callback;
 }
 static void Capture(Camera camera){
  try{
   var main=MainCamera;if(camera==null||main==null||camera.Pointer!=main.Pointer)return;
   // RenderStack owns temporal jitter and restores Unity's camera after rendering.
   // Its current shader constants retain the exact view and the stable output lens.
   bool renderStack=OverlayRenderStack.TryRead(camera,out var capturedView,out var capturedVp,out var ySign,out var input);
   bool stable=false;
   if(!renderStack){
    // Keep a valid pre-render capture if a later callback sees reset camera state.
    if(pointer==camera.Pointer&&frame==Time.frameCount)return;
    capturedView=camera.worldToCameraMatrix;var rendered=camera.projectionMatrix;var nonJittered=camera.nonJitteredProjectionMatrix;
    Span<float> renderValues=stackalloc float[16],stableValues=stackalloc float[16];
    for(int i=0;i<16;i++){renderValues[i]=rendered[i];stableValues[i]=nonJittered[i];}
    stable=OverlayProjectionRules.CanUseStable(renderValues,stableValues,camera.orthographic);
    capturedVp=(stable?nonJittered:rendered)*capturedView;ySign=1;
   }
   Span<float> viewValues=stackalloc float[16],vpValues=stackalloc float[16];
   for(int i=0;i<16;i++){viewValues[i]=capturedView[i];vpValues[i]=capturedVp[i];}
   if(!OverlayProjectionRules.ValidMatrix(viewValues)||!OverlayProjectionRules.ValidMatrix(vpValues))return;
   view=capturedView;viewProjection=capturedVp;clipYSign=ySign;
   captureWidth=UnityEngine.Screen.width;captureHeight=UnityEngine.Screen.height;
   pointer=camera.Pointer;frame=Time.frameCount;
   fromRenderStack=renderStack;stableProjection=renderStack||stable;inputSize=input;
  }catch(Exception e){pointer=IntPtr.Zero;if(Time.unscaledTime>=nextCaptureError){nextCaptureError=Time.unscaledTime+20;Plugin.Self.Log.LogWarning("ESP camera capture: "+e);}}
 }
 internal static void Shutdown(){if(callback!=null){Camera.onPreRender-=callback;Camera.onPostRender-=callback;callback=null;}pointer=IntPtr.Zero;frame=guiFrame=-10;}
 internal static void BeginGui(){
  guiFrame=Time.frameCount;outputWidth=UnityEngine.Screen.width;outputHeight=UnityEngine.Screen.height;
  if(pointer!=IntPtr.Zero&&OverlayProjectionRules.CurrentSnapshot(frame,guiFrame,captureWidth,captureHeight,outputWidth,outputHeight)&&Time.unscaledTime>=nextReport){
   nextReport=Time.unscaledTime+30;Plugin.Self.Log.LogInfo($"ESP projection: source={(fromRenderStack?"RenderStack shader constants":"Unity camera")}, frame={frame}, stable={stableProjection}, input={inputSize.x}x{inputSize.y}, output={outputWidth}x{outputHeight}, gpuY={clipYSign}");
  }
 }
 static bool HasCapturedView(Camera camera)=>pointer==camera.Pointer&&OverlayProjectionRules.CurrentSnapshot(frame,guiFrame,captureWidth,captureHeight,outputWidth,outputHeight);
 internal static bool ShouldDrawMarker(Camera camera,Vector3 screen)=>!markersInViewOnly.Value||InView(camera,screen);
 internal static bool InView(Camera camera,Vector3 screen){
  screen=UiScale.ToPhysical(screen);
  bool captured=HasCapturedView(camera);
  return OverlayProjectionRules.InViewport(screen.x,screen.y,screen.z,0,0,1,1,
   captured?outputWidth:UnityEngine.Screen.width,captured?outputHeight:UnityEngine.Screen.height);
 }
 // RenderStack may leave camera.rect set to its input render region (e.g. 2/3).
 // Screen overlays and pointer rays belong to the complete final output instead.
 internal static Ray PointerRay(Camera camera,Vector2 physicalPoint){
  int width=UnityEngine.Screen.width,height=UnityEngine.Screen.height;
  if(width<=0||height<=0)throw new ArgumentException("Display output is not ready.");
  var point=new Vector3(physicalPoint.x/width,physicalPoint.y/height);
#if EFT_48982
  return UnityCompat.ViewportPointToRay(camera,point);
#else
  return camera.ViewportPointToRay(point);
#endif
 }
 internal static Vector3 ScreenPoint(Camera camera,Vector3 position){
  if(HasCapturedView(camera)){
   float depth=-(view.m20*position.x+view.m21*position.y+view.m22*position.z+view.m23);
   float cx=viewProjection.m00*position.x+viewProjection.m01*position.y+viewProjection.m02*position.z+viewProjection.m03;
   float cy=viewProjection.m10*position.x+viewProjection.m11*position.y+viewProjection.m12*position.z+viewProjection.m13;
   float w=viewProjection.m30*position.x+viewProjection.m31*position.y+viewProjection.m32*position.z+viewProjection.m33;
   if(!OverlayProjectionRules.TryViewport(cx,cy,w,depth,clipYSign,out var point))return new(0,0,-1);
   var pixel=OverlayProjectionRules.OutputPixels(point.X,point.Y,outputWidth,outputHeight);
   return UiScale.ToGui(new Vector3(pixel.X,pixel.Y,point.Z));
  }
  var fallbackPoint=camera.WorldToViewportPoint(position);
  var fallback=OverlayProjectionRules.OutputPixels(fallbackPoint.x,fallbackPoint.y,UnityEngine.Screen.width,UnityEngine.Screen.height);
  return UiScale.ToGui(new Vector3(fallback.X,fallback.Y,fallbackPoint.z));
 }
}
