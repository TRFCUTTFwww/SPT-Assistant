using System;
using System.Numerics;
namespace LocalSpt5Esp;
internal static class OverlayProjectionRules {
 // Unity indexes matrices by column. TAA changes only the two lens offsets
 // (translation for orthographic cameras); reject stale FOV/depth matrices.
 internal static bool CanUseStable(ReadOnlySpan<float> rendered,ReadOnlySpan<float> stable,bool orthographic){
  if(rendered.Length!=16||stable.Length!=16||Math.Abs(stable[0])<.000001f||Math.Abs(stable[5])<.000001f)return false;
  int offset=orthographic?12:8;
  for(int i=0;i<16;i++){
   if(!float.IsFinite(rendered[i])||!float.IsFinite(stable[i]))return false;
   float difference=Math.Abs(rendered[i]-stable[i]);
   if(difference>(i==offset||i==offset+1?.1f:.0001f*Math.Max(1,Math.Abs(rendered[i]))))return false;
  }
  return true;
 }
 // CameraConstant uses a GPU projection for a render texture. Undo only its Y
 // convention; mapping through the internal render size would scale ESP twice.
 internal static float GpuYSign(float cameraY,float gpuY)
  =>!float.IsFinite(cameraY)||!float.IsFinite(gpuY)||Math.Abs(cameraY)<.000001f||Math.Abs(gpuY)<.000001f?0:Math.Sign(cameraY)==Math.Sign(gpuY)?1:-1;
 internal static bool CurrentSnapshot(int sampleFrame,int currentFrame,int sampleWidth,int sampleHeight,int width,int height)
  =>currentFrame>=0&&sampleFrame==currentFrame&&width>0&&height>0&&sampleWidth==width&&sampleHeight==height;
 internal static bool ValidMatrix(ReadOnlySpan<float> values){
  if(values.Length!=16)return false;
  bool nonzero=false;foreach(float value in values){if(!float.IsFinite(value))return false;nonzero|=Math.Abs(value)>.000001f;}return nonzero;
 }
 internal static bool TryViewport(float clipX,float clipY,float clipW,float depth,float ySign,out Vector3 point){
  point=default;
  if(!float.IsFinite(clipX)||!float.IsFinite(clipY)||!float.IsFinite(clipW)||Math.Abs(clipW)<.000001f
   ||!float.IsFinite(depth)||!float.IsFinite(ySign)||Math.Abs(ySign)!=1)return false;
  point=new(clipX/clipW*.5f+.5f,clipY/clipW*ySign*.5f+.5f,depth);
  return float.IsFinite(point.X)&&float.IsFinite(point.Y);
 }
 // A normalized scene point maps to the final display, never camera.rect or the
 // upscaler's input extent. This covers every quality ratio without a preset table.
 internal static Vector2 OutputPixels(float x,float y,int width,int height)=>new(x*width,y*height);
 internal static Vector2 Pixels(float x,float y,float rectX,float rectY,float rectWidth,float rectHeight,int width,int height)
  =>new((rectX+x*rectWidth)*width,(rectY+y*rectHeight)*height);
 internal static bool InViewport(float x,float y,float depth,float rectX,float rectY,float rectWidth,float rectHeight,int width,int height)
  =>float.IsFinite(depth)&&depth>0&&width>0&&height>0&&rectWidth>0&&rectHeight>0
   &&x>=Math.Max(0,rectX*width)&&x<=Math.Min(width,(rectX+rectWidth)*width)
   &&y>=Math.Max(0,rectY*height)&&y<=Math.Min(height,(rectY+rectHeight)*height);
}
