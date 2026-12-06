namespace Comfort.Common {public static class Singleton<T>{public static T? Instance;}}
namespace Il2CppSystem {public class Exception:System.Exception{}public sealed class InvalidOperationException:Exception{readonly string message;public InvalidOperationException(string message){this.message=message;}public override string Message=>message;}}
namespace Il2CppSystem.Threading.Tasks {
 public class Task{public bool IsCompleted,IsCanceled,IsFaulted;public Il2CppSystem.Exception? Exception;}
 public class Task<T>:Task{public T Result=default!;public Task<T> GetAwaiter()=>this;public T GetResult(){if(IsCanceled||IsFaulted)throw new System.InvalidOperationException("native task failed");return Result;}}
 public sealed class TaskCompletionSource<T>{public Task<T> Task=new();public bool TrySetResult(T value){Task.Result=value;Task.IsCompleted=true;return true;}public bool TrySetCanceled(){Task.IsCanceled=Task.IsCompleted=true;return true;}public bool TrySetException(Il2CppSystem.Exception e){Task.Exception=e;Task.IsFaulted=Task.IsCompleted=true;return true;}}
}
namespace Il2CppInterop.Runtime.InteropTypes.Arrays {public sealed class Il2CppReferenceArray<T>:System.Collections.Generic.List<T>{}}
namespace EFT {
 public class Root{}
 public class Inventory{public Root? Equipment=new();public List<string>? DeserializationErrors;}
 public sealed class MongoId{readonly string id;public MongoId(string id){this.id=id;}public override string ToString()=>id;}
 public sealed class ProfileDescriptor{public MongoId Id=new("");public Inventory? Inventory;}
 public sealed class Profile{public IntPtr Pointer;public string Id="";public Inventory? Inventory;public Profile(){}public Profile(ProfileDescriptor descriptor){Id=descriptor.Id.ToString();Inventory=descriptor.Inventory;}}
 public sealed class GameWorld{public object? MainPlayer;}
 public sealed class IEftSession{public IntPtr Pointer=new(20);public Profile? Profile,ProfileOfPet;public Il2CppSystem.Threading.Tasks.Task<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ProfileDescriptor>> Loading=new();public int Requests;public Il2CppSystem.Threading.Tasks.Task<T> LoadProfiles<T>(){Requests++;return (Il2CppSystem.Threading.Tasks.Task<T>)(object)Loading;}}
 public sealed class SessionResultShowOperation{public IntPtr Pointer=new(30);public IEftSession? _session;public Profile? _savageProfile;public Il2CppSystem.Threading.Tasks.Task Work=new();public int Calls;public Action? OnInit;public Il2CppSystem.Threading.Tasks.Task Init(){Calls++;OnInit?.Invoke();return Work;}}
}
namespace HarmonyLib {public sealed class Harmony{public Harmony(string id){}public void Patch(System.Reflection.MethodInfo? method,HarmonyMethod? prefix=null){}}public sealed class HarmonyMethod{public HarmonyMethod(Type type,string name){}}public static class AccessTools{public static System.Reflection.MethodInfo? Method(Type type,string name)=>type.GetMethod(name);}}
