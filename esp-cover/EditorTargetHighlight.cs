using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.Interactive;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
namespace LocalSpt5Esp;

// Use each original renderer so animation, LOD, bounds and blend shapes stay native.
// Only this renderer's material slots are replaced; shared material assets stay intact.
internal static class EditorTargetHighlight {
 const string Prefix="Assistant editor highlight";
 sealed record Layer(Renderer Source,Material?[] Original);
 static readonly Dictionary<IntPtr,Layer> layers=new();
 static readonly Il2CppStructArray<RaycastHit> hits=new(512);
 static GameObject? target;static Material? material;static float lastSeen,nextScan;

 internal static void Tick(GameWorld current,Ray ray,float range){
  var contact=CrosshairProbe.Read(current,current.MainPlayer,ray,range);
  if(contact.State==CrosshairState.Overflow){Clear();return;}
  float nearest=contact.State==CrosshairState.Empty?range:contact.Distance+.025f;
  GameObject? actor=contact.Actor?.gameObject,next=actor;
  int count=Physics.RaycastNonAlloc(ray,hits,range,~0,QueryTriggerInteraction.Ignore);
  if(count>=hits.Length){Clear();return;}
  for(int i=0;i<count;i++){
   var hit=hits[i];var collider=hit.collider;
   if(collider==null||hit.distance>nearest||CrosshairProbe.LocalCollider(current,current.MainPlayer,collider))continue;
   // A held item or an attachment on the hit actor must not replace its whole-body target.
   if(actor!=null&&collider.transform.IsChildOf(actor.transform))continue;
   var container=collider.GetComponentInParent<LootableContainer>();var loot=collider.GetComponentInParent<LootItem>();
   if(container!=null){next=ContainerScene.Root(container).gameObject;nearest=hit.distance;}
   else if(loot!=null){next=loot.gameObject;nearest=hit.distance;}
  }
  if(next==null&&target!=null&&contact.State==CrosshairState.Empty&&Time.unscaledTime-lastSeen<.10f)return;
  if(next!=target){Clear();target=next;nextScan=0;}
  if(target==null)return;
  lastSeen=Time.unscaledTime;
  if(Time.unscaledTime<nextScan)return;nextScan=Time.unscaledTime+.12f;
  foreach(var source in target.GetComponentsInChildren<Renderer>(true)){
   if(source==null||source.name.StartsWith(Prefix,StringComparison.Ordinal)||source.name.StartsWith("SPT Assistant tint",StringComparison.Ordinal)||source.name.StartsWith("Blackwall",StringComparison.Ordinal))continue;
   if(source.TryCast<SkinnedMeshRenderer>()?.sharedMesh==null&&source.GetComponent<MeshFilter>()?.sharedMesh==null)continue;
   Apply(source);
  }
  foreach(var key in layers.Where(pair=>pair.Value.Source==null).Select(pair=>pair.Key).ToArray())layers.Remove(key);
 }
 internal static void Focus(GameObject value){
  if(target!=value){Clear();target=value;}
  if(target==null)return;
  foreach(var source in target.GetComponentsInChildren<Renderer>(true)){
   if(source==null||source.TryCast<SkinnedMeshRenderer>()?.sharedMesh==null&&source.GetComponent<MeshFilter>()?.sharedMesh==null)continue;
   Apply(source);
  }
 }
 static bool MaterialReady(){
  if(material!=null)return true;
  var shader=new[]{"Hidden/Internal-Colored","Sprites/Default","Unlit/Color"}.Select(Shader.Find).FirstOrDefault(value=>value!=null&&value.isSupported);
  if(shader==null)return false;
  material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,renderQueue=4100,color=new Color(1,.04f,.03f,.72f)};
  material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
  material.SetInt("_ZWrite",0);material.SetInt("_ZTest",(int)CompareFunction.Always);material.SetInt("_Cull",(int)CullMode.Off);
  return true;
 }
 static bool Own(Material? value)=>value!=null&&material!=null&&value.Pointer==material.Pointer;
 internal static void Apply(Renderer source){
  if(source==null||!MaterialReady())return;
  var slots=source.sharedMaterials;if(slots==null||slots.Length==0)return;
  if(layers.TryGetValue(source.Pointer,out var prior)&&slots.All(Own))return;
  // Preserve any external material update while retaining our original for owned slots.
  var original=new Material?[slots.Length];
  for(int i=0;i<original.Length;i++)original[i]=Own(slots[i])&&prior!=null&&i<prior.Original.Length?prior.Original[i]:slots[i];
  layers[source.Pointer]=new(source,original);
  var replacement=new Il2CppReferenceArray<Material>(slots.Length);
  for(int i=0;i<replacement.Length;i++)replacement[i]=material!;
  source.sharedMaterials=replacement;
 }
 internal static void Clear(){
  foreach(var layer in layers.Values)if(layer.Source!=null){
   var current=layer.Source.sharedMaterials;if(current==null)continue;
   bool changed=false;
   for(int i=0;i<current.Length;i++)if(Own(current[i])&&i<layer.Original.Length){current[i]=layer.Original[i]!;changed=true;}
   if(changed)layer.Source.sharedMaterials=current;
  }
  layers.Clear();target=null;lastSeen=nextScan=0;
  if(material!=null)UnityEngine.Object.Destroy(material);material=null;
 }
}
