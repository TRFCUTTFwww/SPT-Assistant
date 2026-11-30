namespace EFT {
 internal sealed class Player { internal bool Destroyed;internal MovementContext? MovementContext;internal PlayerAnimator? PlayerAnimator; }
 internal sealed class MovementContext { internal Player? _player;internal bool _impostorCCLateUpdRequested;internal object? ImpostorCC; }
 internal sealed class PlayerAnimator { internal PlayerAnimatorEventsDispatcher? _eventsDispatcher; }
 internal sealed class PlayerAnimatorEventsDispatcher { internal object? _animEventsEmitter; }
}
namespace UnityEngine {
 internal readonly record struct Vector3(float x,float y,float z) {
  internal float sqrMagnitude=>x*x+y*y+z*z;
  public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
 }
}
namespace UnityEngine.AI {
 internal struct NavMeshHit { internal UnityEngine.Vector3 position; }
 internal enum NavMeshPathStatus { PathComplete,PathInvalid }
 internal sealed class NavMeshPath { internal NavMeshPathStatus status=NavMeshPathStatus.PathComplete; }
 internal static class NavMesh {
  internal const int AllAreas=-1;
  internal static readonly Dictionary<int,UnityEngine.Vector3> Samples=new();
  internal static int Calls;
  internal static UnityEngine.Vector3 PathFrom,PathTo;
  internal static Func<UnityEngine.Vector3,bool>? CanSample;
  internal static bool SamplePosition(UnityEngine.Vector3 point,out NavMeshHit hit,float radius,int mask){
   Calls++;if(mask!=AllAreas)throw new Exception("area filter changed");
   bool found=Samples.TryGetValue(0,out var sample)&&(CanSample?.Invoke(point)??true);hit=new(){position=sample};return found;
  }
  internal static bool CalculatePath(UnityEngine.Vector3 from,UnityEngine.Vector3 to,int mask,NavMeshPath path){
   if(mask!=AllAreas)throw new Exception("area filter changed");
   PathFrom=from;PathTo=to;return true;
  }
 }
}
