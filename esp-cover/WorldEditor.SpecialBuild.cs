using EFT;
using EFT.GameTriggers;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 static void BeginSpecialBuild(string kind){
  RequireMineEditing();GameObject? source;
  if(kind=="claymore"){source=MineLibrary.Model?.gameObject;if(source==null){MineLibrary.Request();FeatureToasts.Show(MineLibrary.Status);return;}}
  else if(!SpecialPropLibrary.TryGet(kind,out source,out _)){FeatureToasts.Show(SpecialPropLibrary.Status);return;}
  StopContainerBuild();ClearSelection();CloseDialog();altCursor=false;SyncCursor();
  containerGhost=new GameObject("Assistant special placement preview"){hideFlags=HideFlags.HideAndDontSave};
  try{
   // Copy only mesh geometry. Preview objects never contain native triggers.
   var origin=source!.transform;containerGhost.transform.SetPositionAndRotation(origin.position,origin.rotation);
   PlacementPreviewGeometry.Copy(origin,containerGhost.transform,renderer=>kind!="claymore"||
    string.Equals(renderer.GetComponent<MeshFilter>().sharedMesh.name,"mine_mon50_LOD0",StringComparison.OrdinalIgnoreCase)||
    string.Equals(renderer.name,"mine_mon50_LOD0",StringComparison.OrdinalIgnoreCase));
   lastSpecialBuildKind=specialBuildKind=kind;specialBuildRotation=kind=="claymore"?Quaternion.identity:origin.rotation;
   containerGhost.transform.rotation=specialBuildRotation;StartPlacementGhost();
  }catch{StopContainerBuild();throw;}
 }

 static void PlaceSpecialBuild(Vector3 position,Quaternion rotation){
  if(specialBuildKind=="claymore"){
   var source=MineLibrary.Model??throw new ArgumentException("阔剑模型尚未就绪。");
   var mine=PlaceMine(new(source,rotation),position);var reference=new MineReference(Current(),mine);
   PushUndo("放置阔剑",()=>DeleteMine(reference));
  }else PlaceSpecial(specialBuildKind,position,rotation);
 }
 static void DeleteSpecialAtRay(GameWorld current,Ray ray){
  DiscoverSpecial();RequireSpecial();GameObject? prop=null;MineDirectional? mine=null;
  var surface=CrosshairProbe.Read(current,current.MainPlayer,ray,20);float distance=surface.State==CrosshairState.Empty?20:surface.Distance+.025f;
  void Hit(GameObject target,MineDirectional? candidate){foreach(var collider in target.GetComponentsInChildren<Collider>(true))if(collider!=null&&collider.enabled&&collider.gameObject.activeInHierarchy&&collider.Raycast(ray,out var hit,distance)){distance=hit.distance;prop=target;mine=candidate;}}
  foreach(var p in specialProps)if(p!=null&&p.activeInHierarchy&&p.GetComponent<HandlerExplosion>()?._isDone==false)Hit(p,null);
  foreach(var m in Mines(current))if(m.name==MineLibrary.PlacedName)Hit(m.gameObject,m);
  if(prop==null){FeatureToasts.Show("准星处没有可删除的特殊道具。");return;}
  if(mine!=null){var reference=new MineReference(current,mine);DeleteMine(reference);PushUndo("删除阔剑",()=>RestoreMine(reference));}
  else{var placed=prop;var owner=current.Pointer;SpecialPropLibrary.Active(placed,false);PushUndo("删除特殊道具",()=>{if(Current().Pointer!=owner||placed==null)throw new ArgumentException("已离开原战局。");SpecialPropLibrary.Active(placed,true);});}
 }
}
