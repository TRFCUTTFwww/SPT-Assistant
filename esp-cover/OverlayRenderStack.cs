using UnityEngine;
#if !EFT_48558
using RenderStackStructure.Core;
#endif
namespace LocalSpt5Esp;

internal static class OverlayRenderStack {
 internal static bool TryRead(Camera camera,out Matrix4x4 view,out Matrix4x4 viewProjection,out float clipYSign,out Vector2Int inputSize){
  view=viewProjection=default;clipYSign=1;inputSize=default;
#if !EFT_48558
  if(!RenderStackInstance.IsInitialized)return false;
  var renderer=RenderStackInstance.Instance?.FindRenderer(camera);
  var cameraData=renderer?.CameraData;
  // Never mix last frame's rendered view with this frame's moving targets.
  if(cameraData==null||cameraData._frame!=Time.frameCount||cameraData._buffer==null)return false;
  inputSize=cameraData._inputSize;if(inputSize.x<=0||inputSize.y<=0)return false;
  var data=cameraData._buffer.Data;
  clipYSign=OverlayProjectionRules.GpuYSign(camera.projectionMatrix.m11,data.Projection.m11);
  if(clipYSign==0)return false;
  view=data.View;viewProjection=data.NonJitteredViewProjection;
  return true;
#else
  return false;
#endif
 }
}
