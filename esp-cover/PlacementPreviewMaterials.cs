using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
namespace LocalSpt5Esp;

// Own only the preview's materials; source assets and placed objects stay native.
internal sealed class PlacementPreviewMaterials:IDisposable {
 readonly record struct Surface(Material Material,Color Color,bool Hidden);
 readonly List<Surface> surfaces=[];
 readonly Dictionary<IntPtr,RenderTexture> opaqueTextures=[];
 readonly bool textured;
 bool? lastThrough,lastValid;

 internal PlacementPreviewMaterials(GameObject preview,bool textured){
  this.textured=textured;
  var shader=Shader.Find(textured?"UI/Default":"Hidden/Internal-Colored");
  if(shader==null||!shader.isSupported)throw new InvalidOperationException("放置预览材质不可用。");
  var shared=new Dictionary<IntPtr,Material>();
  try{
   foreach(var renderer in preview.GetComponentsInChildren<MeshRenderer>(true)){
    var originals=renderer.sharedMaterials;
    var replacements=new Il2CppReferenceArray<Material>(originals.Length);
    for(int i=0;i<originals.Length;i++){
     var source=originals[i];var key=(textured||ShadowOnly(source))&&source!=null?source.Pointer:IntPtr.Zero;
     if(!shared.TryGetValue(key,out var material)){
      var sourceColor=ReadColor(textured?source:null);
      material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,renderQueue=4100};
      surfaces.Add(new(material,sourceColor,ShadowOnly(source)));
      material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
      material.SetInt("_ZWrite",0);material.SetInt("_Cull",(int)CullMode.Off);
      if(textured)CopyTexture(source,material);
      shared.Add(key,material);
     }
     replacements[i]=material;
    }
    renderer.sharedMaterials=replacements;renderer.allowOcclusionWhenDynamic=false;
    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
   }
   Update(false,true);
  }catch{Dispose();throw;}
 }

 internal static bool ShadowOnly(Material? source)=>source!=null&&string.Equals(source.shader?.name,"shadow",StringComparison.OrdinalIgnoreCase);
 static Color ReadColor(Material? source){
  if(source!=null){if(source.HasProperty("_Color"))return source.GetColor("_Color");if(source.HasProperty("_BaseColor"))return source.GetColor("_BaseColor");}
  return Color.white;
 }
 void CopyTexture(Material? source,Material preview){
  preview.mainTexture=Texture2D.whiteTexture;
  if(source==null)return;
  foreach(string property in new[]{"_MainTex","_BaseMap","_BaseColorMap"})if(source.HasProperty(property)&&source.GetTexture(property) is {} texture){
   string tag=source.GetTag("RenderType",false,"");
   bool alphaSurface=tag is "Transparent" or "TransparentCutout"||source.renderQueue>=2450;
   preview.mainTexture=alphaSurface?texture:OpaqueTexture(texture);
   preview.mainTextureScale=source.GetTextureScale(property);preview.mainTextureOffset=source.GetTextureOffset(property);return;
  }
 }
 RenderTexture OpaqueTexture(Texture source){
  if(opaqueTextures.TryGetValue(source.Pointer,out var texture))return texture;
  // Opaque EFT diffuse alpha commonly stores gloss, not coverage. A color-only
  // GPU copy preserves its RGB without letting gloss make the ghost disappear.
  texture=new RenderTexture(source.width,source.height,0,RenderTextureFormat.RGB111110Float,RenderTextureReadWrite.Linear){
   hideFlags=HideFlags.HideAndDontSave,useMipMap=true,autoGenerateMips=true,
   filterMode=source.filterMode,wrapMode=source.wrapMode,anisoLevel=source.anisoLevel
  };
  opaqueTextures.Add(source.Pointer,texture);
  var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
  try{if(!texture.Create())throw new InvalidOperationException("放置预览材质不可用。");GL.sRGBWrite=false;Graphics.Blit(source,texture);}
  finally{RenderTexture.active=previous;GL.sRGBWrite=srgb;}
  return texture;
 }
 internal void Update(bool through,bool valid){
  if(lastThrough==through&&lastValid==valid)return;
  foreach(var surface in surfaces){
   if(lastThrough!=through){
    int depth=(int)(through?CompareFunction.Always:CompareFunction.LessEqual);
    surface.Material.SetInt("_ZTest",depth);
    // UI/Default uses its native depth property, including world-space meshes.
    surface.Material.SetInt("unity_GUIZTestMode",depth);
   }
   var color=surface.Color;
   if(textured)color.a=.3f;
   else color=valid?new Color(.15f,.85f,.6f,.43f):new Color(1,.25f,.22f,.55f);
   if(surface.Hidden)color.a=0;
   surface.Material.color=color;
  }
  lastThrough=through;lastValid=valid;
 }
 public void Dispose(){
  foreach(var surface in surfaces)if(surface.Material!=null)UnityEngine.Object.Destroy(surface.Material);
  foreach(var texture in opaqueTextures.Values)if(texture!=null){texture.Release();UnityEngine.Object.Destroy(texture);}
  opaqueTextures.Clear();
  surfaces.Clear();lastThrough=lastValid=null;
 }
}
