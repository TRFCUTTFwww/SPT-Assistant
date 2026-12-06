using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace Il2CppInterop.Runtime.InteropTypes.Arrays {
 internal sealed class Il2CppStructArray<T>(int length) where T:struct {
  readonly T[] values=new T[length];
  public int Length=>values.Length;
  public T this[int index] {get=>values[index];set=>values[index]=value;}
 }
}

namespace UnityEngine {
 internal class Object {
  static long nextPointer;
  public IntPtr Pointer {get;}=new(++nextPointer);
  public bool Destroyed=false;
  public static implicit operator bool(Object? value)=>value is not null&&!value.Destroyed;
  public static bool operator !(Object? value)=>!(bool)value;
  public T? TryCast<T>() where T:class=>this as T;
 }
 internal readonly struct Vector3(float x,float y,float z=0):IEquatable<Vector3> {
  public readonly float x=x,y=y,z=z;
  public static Vector3 zero=>default;
  public static Vector3 up=>new(0,1,0);
  public float sqrMagnitude=>x*x+y*y+z*z;
  public float magnitude=>MathF.Sqrt(sqrMagnitude);
  public Vector3 normalized=>magnitude>0?this/magnitude:zero;
  public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
  public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
  public static Vector3 operator *(Vector3 a,float scale)=>new(a.x*scale,a.y*scale,a.z*scale);
  public static Vector3 operator /(Vector3 a,float scale)=>new(a.x/scale,a.y/scale,a.z/scale);
  public static bool operator ==(Vector3 a,Vector3 b)=>a.Equals(b);
  public static bool operator !=(Vector3 a,Vector3 b)=>!a.Equals(b);
  public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
  public bool Equals(Vector3 other)=>x.Equals(other.x)&&y.Equals(other.y)&&z.Equals(other.z);
  public override bool Equals(object? other)=>other is Vector3 vector&&Equals(vector);
  public override int GetHashCode()=>HashCode.Combine(x,y,z);
  public override string ToString()=>$"({x}, {y}, {z})";
 }
 internal readonly struct Ray(Vector3 origin,Vector3 direction) {
  public readonly Vector3 origin=origin,direction=direction.normalized;
 }
 internal sealed class Transform {
  public Transform? Parent;
  public bool IsChildOf(Transform target){for(Transform? current=this;current!=null;current=current.Parent)if(ReferenceEquals(current,target))return true;return false;}
 }
 internal sealed class GameObject {public int layer=1;public bool activeInHierarchy=true;}
 internal class Component:Object {
  public Transform transform=new();
  public GameObject gameObject=new();
  public string name="test component";
  public readonly Dictionary<Type,Component> Components=new();
  public T? GetComponent<T>() where T:class=>Components.TryGetValue(typeof(T),out var value)?value as T:null;
  public T? GetComponentInParent<T>() where T:class=>GetComponent<T>();
 }
 internal readonly struct Bounds(Vector3 center,Vector3 size) {
  public readonly Vector3 center=center,size=size;
  public bool IntersectRay(Ray ray,out float distance) {
   float near=0,far=float.PositiveInfinity;
   bool Axis(float origin,float direction,float lower,float upper){
    if(Math.Abs(direction)<1e-7f)return origin>=lower&&origin<=upper;
    float a=(lower-origin)/direction,b=(upper-origin)/direction;
    if(a>b)(a,b)=(b,a);
    near=Math.Max(near,a);far=Math.Min(far,b);return near<=far;
   }
   bool result=Axis(ray.origin.x,ray.direction.x,center.x-size.x/2,center.x+size.x/2)
    &&Axis(ray.origin.y,ray.direction.y,center.y-size.y/2,center.y+size.y/2)
    &&Axis(ray.origin.z,ray.direction.z,center.z-size.z/2,center.z+size.z/2);
   distance=near;return result;
  }
 }
 internal struct RaycastHit {public Collider? collider;public Vector3 point;public float distance;}
 internal sealed class Collider:Component {
  public bool enabled=true,isTrigger=false;
  public Bounds bounds;
  public int ExactQueries;
  public bool Raycast(Ray ray,out RaycastHit hit,float maxDistance){
   ExactQueries++;
   bool result=bounds.IntersectRay(ray,out float distance)&&distance<=maxDistance;
   hit=result?new(){collider=this,point=ray.origin+ray.direction*distance,distance=distance}:default;
   return result;
  }
 }
 internal sealed class Camera:Object {public Ray Ray=new(new(0,.9f,0),new(0,0,1));}
 internal static class Time {public static float unscaledTime;public static int frameCount;}
 internal enum QueryTriggerInteraction {Collide,Ignore}
 internal static class LayerMask {
  public static int GetMask(params string[] names)=>2;
  public static string LayerToName(int layer)=>$"layer {layer}";
 }
 internal static class Physics {
  public static readonly List<Collider> Scene=new();
  public static int Queries;
  public static float LastMaxDistance;
  public static int RaycastNonAlloc(Vector3 origin,Vector3 direction,Il2CppStructArray<RaycastHit> hits,float maxDistance,int mask,QueryTriggerInteraction triggerMode){
   Queries++;LastMaxDistance=maxDistance;int count=0;var ray=new Ray(origin,direction);
   foreach(var collider in Scene){
    if(!collider.enabled||!collider.gameObject.activeInHierarchy||((1<<collider.gameObject.layer)&mask)==0||triggerMode==QueryTriggerInteraction.Ignore&&collider.isTrigger)continue;
    if(!collider.bounds.IntersectRay(ray,out float distance)||distance>maxDistance)continue;
    if(count==hits.Length)return count;
    hits[count++]=new(){collider=collider,point=ray.origin+ray.direction*distance,distance=distance};
   }
   return count;
  }
  public static void Reset(){Scene.Clear();Queries=0;LastMaxDistance=0;}
 }
}

namespace EFT {
 using UnityEngine;
 internal sealed class HealthController {public bool IsAlive=true;}
 internal sealed class Profile {public string Nickname="test actor";}
 internal sealed class AIData {public object? BotOwner=null;}
 internal sealed class Player:Component {
  public bool IsYourPlayer,IsAI=true;
  public string ProfileId=Guid.NewGuid().ToString();
  public HealthController? HealthController=new();
  public Profile? Profile=new();
  public AIData? AIData=null;
  public Vector3 Position;
  public BodyPartCollider[]? _hitColliders;
 }
 internal sealed class BodyPartCollider:Component {
  public Collider? Collider;
  public Player? Player;
  public string? PlayerProfileID=>Player?.ProfileId;
 }
 internal sealed class BaseBallistic:Component {public Component? Get(Vector3 point)=>null;}
 internal sealed class GameWorld:Object {
  public List<Player>? AllAlivePlayersList=new();
  public Dictionary<Collider,Player>? PlayersColliders=new();
 }
 internal sealed class EFTHardSettings {public static EFTHardSettings? Instance=new();public int GunshotMask=2;}
}

namespace LocalSpt5Esp {
 using UnityEngine;
 internal sealed class Plugin {public static Plugin Self=new();public TestLogger Log=new();}
 internal sealed class TestLogger {public void LogInfo(string message){} }
 internal static class UnityCompat {public static Ray ViewportPointToRay(Camera camera,Vector3 point)=>camera.Ray;}
}
