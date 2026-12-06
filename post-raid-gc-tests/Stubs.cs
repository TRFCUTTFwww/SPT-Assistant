namespace Comfort.Common {public static class Singleton<T>{public static T? Instance;}}
namespace EFT {public class GameWorld{public IntPtr Pointer;}public class LocalGame{public IntPtr Pointer;public void CleanUp(){}}public class AbstractApplication{public T? TryCast<T>() where T:class=>this as T;}public class TarkovApplication:AbstractApplication{public CleanupTask? _postRaidResourceCleanupTask;}public class CleanupTask{public bool IsCompleted;}}
namespace UnityEngine {
 public static class Object{public static object? Found;public static T? FindObjectOfType<T>() where T:class=>Found as T;}
 public static class Time{public static int frameCount;}
 public class AsyncOperation{public bool isDone;}
 public static class Resources{public static int Unloads;public static bool Fail;public static AsyncOperation? Last;public static AsyncOperation UnloadUnusedAssets(){Unloads++;if(Fail)throw new InvalidOperationException("test failure");return Last=new();}}
}
namespace UnityEngine.SceneManagement {public struct Scene{}public static class SceneManager{public static event Action<Scene>? sceneUnloaded;public static void Unload()=>sceneUnloaded?.Invoke(new());}}
namespace UnityEngine.Scripting {public static class GarbageCollector{public enum Mode{Disabled,Enabled,Manual}public static Mode GCMode=Mode.Manual;}}
namespace Il2CppSystem {public static class GC{public static int Calls;public static void Collect(){Calls++;}}}
namespace HarmonyLib {public class HarmonyMethod{public HarmonyMethod(Type t,string name){}}public static class AccessTools{public static System.Reflection.MethodInfo? DeclaredMethod(Type t,string name,Type[] parameters)=>t.GetMethod(name,parameters);}}
namespace LocalSpt5Esp {
 public static class GC{public static int Calls;public static int MaxGeneration=>2;public static void Collect(int generation,GCCollectionMode mode,bool blocking,bool compacting){Calls++;}}
 public sealed class Options{public bool PostRaidGC;}
 public static class MiscPanel{public static Options Options=new();}
 public static class RaidClock{public static bool Active;}
 public sealed class Patches{public void Patch(System.Reflection.MethodInfo? m,HarmonyLib.HarmonyMethod? postfix=null){}}
 public sealed class Log{public int Warnings;public void LogInfo(string text){}public void LogWarning(string text){Warnings++;}}
 public sealed class Plugin{public static Plugin Self=new();public Patches Patches=new();public Log Log=new();}
}
