using System.Collections;
namespace BepInEx.Configuration {
 public record ConfigDefinition(string Section,string Key);
 public class ConfigEntryBase {public ConfigDefinition Definition{get;set;}=new("","");}
 public class ConfigEntry<T>(T value):ConfigEntryBase{public T Value{get;set;}=value;}
 public class ConfigFile {
  public readonly Dictionary<ConfigDefinition,object> Entries=[];
  private Dictionary<ConfigDefinition,string> OrphanedEntries{get;}=[];
  public int Saves;
  public bool Remove(ConfigDefinition key){LocalSpt5Esp.FeatureConfig.Values.Remove(key.Key);return Entries.Remove(key);}
  public void Save()=>Saves++;
  public void SeedOrphan(ConfigDefinition key,string value)=>OrphanedEntries[key]=value;
  public bool HasOrphan(ConfigDefinition key)=>OrphanedEntries.ContainsKey(key);
 }
 public class AcceptableValueRange<T>(T min,T max){}
}
namespace Comfort.Common {public static class Singleton<T>{public static T? Instance;}}
namespace Il2CppSystem {public class Object{static long serial;public IntPtr Pointer{get;}=new(++serial);}public class Type(System.Type type){public System.Type Managed=type;}}
namespace Il2CppInterop.Runtime {public static class Il2CppType{public static Il2CppSystem.Type Of<T>()=>new(typeof(T));}}
namespace Il2CppInterop.Runtime.InteropTypes.Arrays {public class Il2CppReferenceArray<T>(T[] values):IEnumerable<T>{public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)values).GetEnumerator();IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();}}
namespace UnityEngine {
 public class Object:Il2CppSystem.Object {
  internal static List<Object> All=[];
  public Object(){All.Add(this);}
  public static T[] FindObjectsOfType<T>(bool includeInactive)=>All.OfType<T>().ToArray();
  public static void Destroy(Object obj){All.Remove(obj);if(obj is GameObject go){go.activeSelf=false;foreach(var c in go.Components.Values)All.Remove(c);All.Remove(go.transform);}}
 }
 public class Component:Object{public GameObject gameObject=null!;public Transform transform=>gameObject.transform;public T? TryCast<T>() where T:class=>this as T;}
 public class Transform:Component{public Transform? parent;public void SetParent(Transform value,bool world)=>parent=value;public void SetAsFirstSibling(){} }
 public class RectTransform:Transform{public Vector2 anchorMin,anchorMax,offsetMin,offsetMax;}
 public class GameObject:Object {
  public bool activeSelf=true;public bool activeInHierarchy=>activeSelf&&(transform.parent?.gameObject.activeInHierarchy??true);
  public readonly Dictionary<System.Type,Component> Components=[];public Transform transform;
  public GameObject(string name="",IEnumerable<Il2CppSystem.Type>? types=null){transform=new Transform{gameObject=this};if(types!=null)foreach(var t in types)Add(t.Managed);}
  Component Add(System.Type type){var c=(Component)Activator.CreateInstance(type)!;c.gameObject=this;Components[type]=c;if(c is Transform t)transform=t;return c;}
  public T AddComponent<T>() where T:Component,new()=>(T)Add(typeof(T));
  public T GetComponent<T>() where T:Component=>(T)Components[typeof(T)];
 }
 public class Camera:Component{}
 public readonly struct Vector2{public static Vector2 zero=>new();public static Vector2 one=>new();}
 public struct Color(float r,float g,float b,float a){public float r=r,g=g,b=b,a=a;public static Color Lerp(Color a,Color b,float t)=>a;}
 public readonly record struct Rect(float x,float y,float width,float height);
 public static class Mathf{public static bool Approximately(float a,float b)=>Math.Abs(a-b)<.00001f;public static float Clamp01(float v)=>Math.Clamp(v,0,1);}
 public static class Time{public static float unscaledTime;}
 public class CanvasRenderer{float alpha=1;public float GetAlpha()=>alpha;public void SetAlpha(float v)=>alpha=v;}
}
namespace UnityEngine.UI {public class Image:UnityEngine.Component{public bool raycastTarget;public UnityEngine.Color color=new(0,0,0,1);public UnityEngine.CanvasRenderer canvasRenderer=new();}}
namespace EFT {
 public enum GameStatus{Stopped,Running,Runned,Starting,Started,Stopping,SoftStopping}
 public class AbstractGame:Il2CppSystem.Object{public bool InRaid=true;public GameStatus Status=GameStatus.Starting;public T? TryCast<T>() where T:class=>this as T;}
 public class HideoutGame:AbstractGame{}
 public class GameWorld{public Player? MainPlayer;}
 public class Player{public bool IsYourPlayer=true;public Bones PlayerBones=new();public Animation ProceduralWeaponAnimation=new();}
 public class Bones{public object? Head=new();}
 public class Animation{public bool IsAiming;}
}
namespace EFT.CameraControl {
 public class ICameraManager:Il2CppSystem.Object{public UnityEngine.Camera? Camera;public bool IsActive;}
 public static class CameraManager{public static ICameraManager? Instance;}
}
namespace EFT.UI {
 public class EnvironmentUI:UnityEngine.Component{public static EnvironmentUI? Instance;public bool _lastVisibleStateCamera=true;public void ShowCameraContainer(bool v)=>_lastVisibleStateCamera=v;}
 public class PreloaderUI{public static PreloaderUI? Instance;public UnityEngine.UI.Image? _overlapBlackImage;}
}
namespace EFT.UI.Matchmaker {public class MatchmakerTimeHasCome:UnityEngine.Component{}public class MatchmakerFinalCountdown:UnityEngine.Component{}}
namespace LocalSpt5Esp {
 using BepInEx.Configuration;
 internal static class FeatureConfig{internal static readonly Dictionary<string,object> Values=[];internal static ConfigEntry<T> Bind<T>(string section,string key,string name,T value,string help="",AcceptableValueRange<T>? range=null){if(Values.TryGetValue(key,out var saved))return (ConfigEntry<T>)saved;var c=new ConfigEntry<T>(value){Definition=new(section,key)};Values[key]=c;Plugin.Self.Config.Entries[c.Definition]=c;return c;}}
 internal static class ItemSpawner{internal static bool InRaid()=>Comfort.Common.Singleton<EFT.AbstractGame>.Instance?.InRaid==true;}
 internal class Plugin{internal static Plugin Self=new();internal Logger Log=new();internal ConfigFile Config=new();internal ConfigEntry<bool> People=new(true);}
 internal class Logger{internal void LogWarning(string text)=>throw new Exception("Unexpected production warning: "+text);}
 internal static class SkeletonEsp{internal static ConfigEntry<bool> Enabled=new(false){Definition=new("1. ESP","Skeleton ESP")};}
 internal static class BodyTint{internal static ConfigEntry<bool> Enabled=new(true){Definition=new("7. Character colors","Enabled")};}
 internal static partial class InterfaceMenu{
  internal static UnityEngine.Color Background,Text;
  internal static int Click=-1;internal static readonly List<(string Label,bool Selected)> Buttons=[];
  internal static bool Button(UnityEngine.Rect rect,string label,bool selected){int index=Buttons.Count;Buttons.Add((label,selected));return index==Click;}
  internal static void Surface(UnityEngine.Rect rect,UnityEngine.Color color,int radius){}
  internal static bool Hidden(ConfigEntryBase entry)=>PlayerEspSecondary(entry);
  internal static void RenderEsp(){Buttons.Clear();DrawPlayerEspViews(PlayerEspViews.BoxEnabled,new(0,0,320,92));Click=-1;}
  internal static void DrawEntry<T>(ConfigEntry<T> entry,UnityEngine.Rect rect){}
 }
}
