using UnityEngine;
namespace LocalSpt5Esp;

internal static class PlacementPreviewGeometry {
 internal static IEnumerable<MeshRenderer> Sources(Transform root){
  var excluded=new HashSet<IntPtr>();
  foreach(var group in root.GetComponentsInChildren<LODGroup>(true)){
   var levels=group.GetLODs();
   var highest=levels.FirstOrDefault(l=>l.renderers!=null&&l.renderers.Length>0)?.renderers;
   if(highest==null)continue;
   var selected=new HashSet<IntPtr>(highest.Where(r=>r!=null).Select(r=>r.Pointer));
   foreach(var level in levels)if(level.renderers!=null)foreach(var renderer in level.renderers)
    if(renderer!=null&&!selected.Contains(renderer.Pointer))excluded.Add(renderer.Pointer);
  }
  foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true)){
   if(excluded.Contains(renderer.Pointer)||renderer.GetComponent<MeshFilter>()?.sharedMesh==null)continue;
   bool active=true;for(var parent=renderer.transform;parent!=null&&parent.Pointer!=root.Pointer;parent=parent.parent)
    if(!parent.gameObject.activeSelf){active=false;break;}
   if(!active)continue;
   var materials=renderer.sharedMaterials;
   if(materials.Length>0&&materials.All(PlacementPreviewMaterials.ShadowOnly))continue;
   yield return renderer;
  }
 }
 internal static void Copy(Transform source,Transform target,Func<MeshRenderer,bool>? include=null){
  foreach(var renderer in Sources(source)){
   if(include!=null&&!include(renderer))continue;
   var child=new GameObject(renderer.name);child.transform.SetParent(target,false);
   child.transform.SetPositionAndRotation(renderer.transform.position,renderer.transform.rotation);
   child.transform.localScale=renderer.transform.lossyScale;
   child.AddComponent<MeshFilter>().sharedMesh=renderer.GetComponent<MeshFilter>().sharedMesh;
   var copy=child.AddComponent<MeshRenderer>();copy.sharedMaterials=renderer.sharedMaterials;
   copy.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  }
 }
}
