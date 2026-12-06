using System.Collections;
using System.Reflection;
using System.Text.Json;
using Local.ModHost;
using LocalSpt5Esp;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace PlacementPreviewChecks;

public sealed class Checks:IHotModule {
 public int ApiVersion=>1;public string Version=>"1.0.0";public bool CanReload=>true;
 const BindingFlags Flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
 ModuleContext? context;bool done;int checks;
 readonly List<UnityEngine.Object> owned=[];
 public void Initialize(ModuleContext value){context=value;Directory.CreateDirectory(value.DataDirectory);}
 public void Tick(){}public void LateTick(){}public void Shutdown(){}
 void Check(bool pass,string label){checks++;if(!pass)throw new Exception(label);}
 T Own<T>(T value) where T:UnityEngine.Object{owned.Add(value);return value;}
 public void Draw(){
  if(done||context==null||Event.current.type!=EventType.Repaint)return;done=true;
  var reports=new List<object>();string? error=null;var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
  try{
   var core=AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a=>a.GetName().Name=="Local.Spt5.ESP.Core"&&a.GetType("LocalSpt5Esp.Plugin")?.GetField("Self",Flags)?.GetValue(null)!=null);
   var texture=Own(new Texture2D(2,2,TextureFormat.RGBA32,false,true));
   var red=new Color(1,0,0,0);texture.SetPixels(new Il2CppStructArray<Color>(new[]{red,red,red,red}));texture.Apply(false,false);
   var native=Own(new Material(Shader.Find("p0/Reflective/Bumped Specular SMap")));native.mainTexture=texture;native.color=Color.white;
   var mesh=Own(new Mesh());mesh.vertices=new Il2CppStructArray<Vector3>(new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)});
   mesh.uv=new Il2CppStructArray<Vector2>(new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)});mesh.triangles=new Il2CppStructArray<int>(new[]{0,1,2,0,2,3});mesh.RecalculateBounds();
   var source=Own(new GameObject("Temporary preview regression source"));source.SetActive(false);
   MeshRenderer Part(string name,Material material){var child=new GameObject(name);child.transform.SetParent(source.transform,false);child.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;return renderer;}
   var high=Part("high",native);var low=Part("low",native);
   var shadowMaterial=Own(new Material(Shader.Find("shadow")));var shadow=Part("shadow",shadowMaterial);
   var inactive=Part("inactive",native);inactive.gameObject.SetActive(false);
   var aux=Part("aux",native);aux.transform.localPosition=new Vector3(3,0,0);
   source.AddComponent<LODGroup>().SetLODs(new Il2CppReferenceArray<LOD>(new[]{new LOD(.5f,new Il2CppReferenceArray<Renderer>(new Renderer[]{high,shadow})),new LOD(.01f,new Il2CppReferenceArray<Renderer>(new Renderer[]{low}))}));
   var selected=PlacementPreviewGeometry.Sources(source.transform).ToArray();
   Check(selected.Select(r=>r.name).Order().SequenceEqual(new[]{"aux","high"}),"only highest LOD, visible parts and no native shadow proxies");
   var target=Own(new RenderTexture(128,128,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear));target.Create();
   var read=Own(new Texture2D(128,128,TextureFormat.RGBA32,false,true));
   var cameraObject=Own(new GameObject("Temporary preview regression camera"));var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.aspect=1;camera.nearClipPlane=.01f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.cullingMask=1<<31;camera.targetTexture=target;camera.allowHDR=false;camera.allowMSAA=false;GL.sRGBWrite=false;
   GameObject Visual(Transform origin,bool filtered){
    var root=Own(new GameObject("Temporary preview regression visual"));root.SetActive(false);root.transform.SetPositionAndRotation(origin.position,origin.rotation);
    if(filtered)PlacementPreviewGeometry.Copy(origin,root.transform);
    else foreach(var renderer in origin.GetComponentsInChildren<MeshRenderer>(true)){
     var sourceMesh=renderer.GetComponent<MeshFilter>()?.sharedMesh;if(sourceMesh==null)continue;
     var child=new GameObject(renderer.name);child.transform.SetParent(root.transform,false);child.transform.SetPositionAndRotation(renderer.transform.position,renderer.transform.rotation);child.transform.localScale=renderer.transform.lossyScale;child.AddComponent<MeshFilter>().sharedMesh=sourceMesh;child.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
    }
    foreach(var transform in root.GetComponentsInChildren<Transform>(true))transform.gameObject.layer=31;
    root.transform.position=new Vector3(10000,10000,10000);return root;
   }
   Color[] Render(GameObject root,Color background){
    root.SetActive(true);var renderers=root.GetComponentsInChildren<MeshRenderer>(true);var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
    float radius=Math.Max(.1f,bounds.extents.magnitude);camera.orthographicSize=radius*1.05f;camera.transform.position=bounds.center+new Vector3(0,0,-radius*3);camera.transform.LookAt(bounds.center);camera.backgroundColor=background;camera.Render();
    RenderTexture.active=target;read.ReadPixels(new Rect(0,0,128,128),0,0);read.Apply(false,false);root.SetActive(false);return read.GetPixels().ToArray();
   }
   object Measure(Transform origin,bool filtered){
    var root=Visual(origin,filtered);
    IDisposable materials;
    if(!filtered&&core!=null){
     var baselinePath=Path.Combine(context.DataDirectory,"baseline.module");
     var baseline=File.Exists(baselinePath)?Assembly.Load(File.ReadAllBytes(baselinePath)):core;
     var type=baseline.GetType("LocalSpt5Esp.PlacementPreviewMaterials")!;
     materials=(IDisposable)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{root,true},null)!;
     type.GetMethod("Update",Flags|BindingFlags.Instance)!.Invoke(materials,new object[]{true,true});
    }else{var current=new PlacementPreviewMaterials(root,true);current.Update(true,true);materials=current;}
    using var release=materials;
    var black=Render(root,Color.black);var white=Render(root,Color.white);var opacity=new List<float>();
    for(int i=0;i<black.Length;i++){float alpha=1-(white[i].r-black[i].r+white[i].g-black[i].g+white[i].b-black[i].b)/3;if(alpha>.02f)opacity.Add(alpha);}
    return new{filtered,meshes=root.GetComponentsInChildren<MeshRenderer>(true).Length,visiblePixels=opacity.Count,meanOpacity=opacity.Count>0?opacity.Average():0,maxOpacity=opacity.Count>0?opacity.Max():0};
   }
   // An actual MeshRenderer, not a Blit, must blend the native red texture over blue.
   aux.gameObject.SetActive(false);var quad=Visual(source.transform,true);
   using(var appearance=new PlacementPreviewMaterials(quad,true)){
    appearance.Update(true,true);var pixels=Render(quad,Color.blue);var center=pixels[64*128+64];
    Check(Math.Abs(center.r-.3f)<.015f&&center.g<.015f&&Math.Abs(center.b-.7f)<.015f,"native GPU mesh preserves texture and 30% surface alpha blend");
    reports.Add(new{kind="gpu-quad",red=center.r,green=center.g,blue=center.b});
   }
   // An offset pivot and rotated/nonuniform model must contact floors, walls and ceilings.
   mesh.bounds=new Bounds(new Vector3(1,2,3),new Vector3(2,4,6));high.transform.localScale=new Vector3(2,.5f,3);
   low.gameObject.SetActive(false);shadow.gameObject.SetActive(false);var snapRoot=Visual(source.transform,true);var snap=new PlacementSurfaceSnap(snapRoot.transform);
   foreach(var rotation in new[]{Quaternion.identity,Quaternion.Euler(25,70,15)})foreach(var normal in new[]{Vector3.up,Vector3.down,Vector3.right,new Vector3(1,1,1).normalized}){
    var hit=new Vector3(1.13f,2.37f,3.22f);var position=snap.Position(hit,normal,rotation);snapRoot.transform.SetPositionAndRotation(position,rotation);
    float minimum=float.PositiveInfinity;foreach(var filter in snapRoot.GetComponentsInChildren<MeshFilter>(true))for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){var point=filter.sharedMesh.bounds.center+Vector3.Scale(filter.sharedMesh.bounds.extents,new Vector3(x,y,z));minimum=Math.Min(minimum,Vector3.Dot(filter.transform.TransformPoint(point)-hit,normal));}
    Check(Math.Abs(minimum-.005f)<.001f,"rotated mesh bounds touch the requested surface without penetration");
    var grid=PlacementSurfaceSnap.GridContact(hit,normal,.25f);Check(Math.Abs(Vector3.Dot(grid-hit,normal))<.0001f,"grid snapping retains the contact plane");
   }
   reports.Add(new{kind="synthetic-geometry-and-surface",checks});
   var models=core?.GetType("LocalSpt5Esp.SpecialPropLibrary")?.GetField("models",Flags)?.GetValue(null) as IEnumerable;
   if(models!=null)foreach(var pair in models){var value=pair.GetType().GetProperty("Value")!.GetValue(pair)!;var prefab=(GameObject)value.GetType().GetProperty("Prefab")!.GetValue(value)!;reports.Add(new{kind="native-prop",prefab=prefab.name,before=Measure(prefab.transform,false),after=Measure(prefab.transform,true)});}
   var world=Comfort.Common.Singleton<EFT.GameWorld>.Instance;var scene=core?.GetType("LocalSpt5Esp.ContainerScene");
   if(world!=null&&scene!=null){var containers=scene.GetMethod("Read",Flags)!.Invoke(null,new object[]{world,false}) as EFT.Interactive.LootableContainer[];var container=containers?.FirstOrDefault();if(container!=null){var root=(Transform)scene.GetMethod("Root",Flags)!.Invoke(null,new object[]{container})!;reports.Add(new{kind="native-container",prefab=root.name,before=Measure(root,false),after=Measure(root,true)});}}
  }catch(Exception e){error=e.ToString();}
  finally{RenderTexture.active=previous;GL.sRGBWrite=srgb;foreach(var value in owned){if(value is GameObject go)go.SetActive(false);if(value is RenderTexture rt)rt.Release();UnityEngine.Object.Destroy(value);}owned.Clear();}
  File.WriteAllText(Path.Combine(context.DataDirectory,"report.json"),JsonSerializer.Serialize(new{passed=error==null,checks,error,reports,utc=DateTime.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
 }
}
