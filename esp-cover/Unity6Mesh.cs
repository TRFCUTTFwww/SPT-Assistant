using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Bindings;
using UnityEngine.Rendering;
namespace LocalSpt5Esp;
internal static unsafe class Unity6Mesh {
 [UnsafeAccessor(UnsafeAccessorKind.Method,Name="get_ArrayStartPointer")]
 static extern IntPtr Data(Il2CppArrayBase array);
 static void Channel<T>(Mesh mesh,VertexAttribute channel,int dimensions,Il2CppStructArray<T> data,int count) where T:unmanaged {
  var span=new ManagedSpanWrapper(Data(data).ToPointer(),checked(data.Length*sizeof(T)));
  Mesh.SetArrayForChannelImpl_Injected(mesh.GetCachedPtr(),channel,VertexAttributeFormat.Float32,dimensions,ref span,data.Length,0,count,MeshUpdateFlags.Default);
 }
 internal static void Vertices(Mesh mesh,Il2CppStructArray<Vector3> data,int count=-1)=>Channel(mesh,VertexAttribute.Position,3,data,count<0?data.Length:count);
 internal static void Colors(Mesh mesh,Il2CppStructArray<Color> data,int count=-1)=>Channel(mesh,VertexAttribute.Color,4,data,count<0?data.Length:count);
 internal static void Uv(Mesh mesh,Il2CppStructArray<Vector2> data,int channel=0)=>Channel(mesh,channel==0?VertexAttribute.TexCoord0:VertexAttribute.TexCoord1,2,data,data.Length);
 internal static void Indices(Mesh mesh,Il2CppStructArray<int> data,int count=-1){
  if(mesh.subMeshCount==0)mesh.subMeshCount=1;
  var span=new ManagedSpanWrapper(Data(data).ToPointer(),checked(data.Length*sizeof(int)));
  Mesh.SetIndicesImpl_Injected(mesh.GetCachedPtr(),0,MeshTopology.Triangles,IndexFormat.UInt32,ref span,0,count<0?data.Length:count,false,0,0);
 }
}
