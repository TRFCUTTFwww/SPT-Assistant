using UnityEngine;
namespace LocalSpt5Esp;

// Cache geometry once; rotation changes only the projection onto the contact normal.
internal sealed class PlacementSurfaceSnap {
 readonly Vector3[] corners;
 internal PlacementSurfaceSnap(Transform root){
  var points=new List<Vector3>();
  foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true)){
   var mesh=filter.sharedMesh;if(mesh==null)continue;var bounds=mesh.bounds;
   for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){
    var point=bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z));
    points.Add(root.InverseTransformPoint(filter.transform.TransformPoint(point)));
   }
  }
  corners=points.ToArray();
 }
 internal Vector3 Position(Vector3 contact,Vector3 normal,Quaternion rotation){
  normal=normal.normalized;float minimum=0;bool first=true;
  foreach(var point in corners){float projection=Vector3.Dot(rotation*point,normal);if(first||projection<minimum){minimum=projection;first=false;}}
  return contact+normal*(.005f-minimum);
 }
 internal static Vector3 GridContact(Vector3 contact,Vector3 normal,float grid){
  var rounded=new Vector3(LocalSpt.WorldEditing.ContainerBuildRules.Snap(contact.x,grid),
   LocalSpt.WorldEditing.ContainerBuildRules.Snap(contact.y,grid),LocalSpt.WorldEditing.ContainerBuildRules.Snap(contact.z,grid));
  normal=normal.normalized;return rounded-normal*Vector3.Dot(rounded-contact,normal);
 }
}
