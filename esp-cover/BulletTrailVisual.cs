using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace LocalSpt5Esp;

internal sealed class BulletTrailVisual {
 static Material? coreMaterial,glowMaterial;
 GameObject? root;
 Mesh? coreMesh,glowMesh;
 MeshRenderer? coreRenderer,glowRenderer;
 readonly MaterialPropertyBlock properties=new();
 internal static bool Resources(){
  if(coreMaterial!=null&&glowMaterial!=null)return true;
  var shader=Shader.Find("Hidden/Internal-Colored");if(shader==null||!shader.isSupported)return false;
  Material Make(int queue){
   var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,renderQueue=queue};
   material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
   material.SetInt("_Cull",(int)CullMode.Off);material.SetInt("_ZWrite",0);material.SetInt("_ZTest",(int)CompareFunction.LessEqual);
   return material;
  }
  coreMaterial??=Make(3001);glowMaterial??=Make(3000);return true;
 }
 void Create(){
  if(root!=null)return;
  root=new GameObject("SPT Assistant world bullet trajectory"){hideFlags=HideFlags.HideAndDontSave};
  (Mesh,MeshRenderer) Part(string name,Material material){
   var child=new GameObject(name){hideFlags=HideFlags.HideAndDontSave};child.transform.SetParent(root.transform,false);
   var mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave,indexFormat=IndexFormat.UInt32};mesh.MarkDynamic();
   child.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
   renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
   renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
   return(mesh,renderer);
  }
  (glowMesh,glowRenderer)=Part("Glow tube",glowMaterial!);(coreMesh,coreRenderer)=Part("Bright core tube",coreMaterial!);
 }
 static void Upload(Mesh mesh,TrajectoryTube.Geometry data){
  if(data.Vertices.Length==0){mesh.Clear();return;}
  var vertices=new Vector3[data.Vertices.Length];var colors=new Color[vertices.Length];
  for(int i=0;i<vertices.Length;i++){var p=data.Vertices[i];vertices[i]=new(p.X,p.Y,p.Z);float shade=data.Shade[i];colors[i]=new(shade,shade,shade,1);}
  mesh.Clear();Unity6Mesh.Vertices(mesh,new Il2CppStructArray<Vector3>(vertices));Unity6Mesh.Colors(mesh,new Il2CppStructArray<Color>(colors));
  Unity6Mesh.Indices(mesh,new Il2CppStructArray<int>(data.Indices));mesh.RecalculateBounds();
 }
 internal bool Update(TrajectoryTube.Geometry core,TrajectoryTube.Geometry glow){
  if(core.Vertices.Length==0||!Resources())return false;Create();
  root!.transform.position=new(core.Origin.X,core.Origin.Y,core.Origin.Z);Upload(coreMesh!,core);Upload(glowMesh!,glow);return true;
 }
 internal void Style(Color tint,float fade,bool visible){
  if(root==null)return;root.SetActive(visible&&fade>0);if(!visible||fade<=0)return;
  Color core=Color.Lerp(tint,Color.white,.62f);core.a=tint.a*fade;
  properties.SetColor("_Color",core);coreRenderer!.SetPropertyBlock(properties);
  tint.a*=fade*.18f;properties.SetColor("_Color",tint);glowRenderer!.SetPropertyBlock(properties);
 }
 internal void Dispose(){
  if(root!=null){root.SetActive(false);Object.Destroy(root);}if(coreMesh!=null)Object.Destroy(coreMesh);if(glowMesh!=null)Object.Destroy(glowMesh);
  root=null;coreMesh=glowMesh=null;coreRenderer=glowRenderer=null;
 }
 internal static void DisposeMaterials(){if(coreMaterial!=null)Object.Destroy(coreMaterial);if(glowMaterial!=null)Object.Destroy(glowMaterial);coreMaterial=glowMaterial=null;}
}
