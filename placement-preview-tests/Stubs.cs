using System.Collections;
namespace Il2CppInterop.Runtime.InteropTypes.Arrays {
 public sealed class Il2CppReferenceArray<T>(int length):IEnumerable<T> {
  readonly T[] values=new T[length];
  public int Length=>values.Length;
  public T this[int index]{get=>values[index];set=>values[index]=value;}
  public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)values).GetEnumerator();
  IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
 }
}
namespace UnityEngine.Rendering {
 public enum BlendMode{Zero=0,One=1,SrcAlpha=5,OneMinusSrcAlpha=10}
 public enum CompareFunction{LessEqual=4,Always=8}
 public enum CullMode{Off=0}
 public enum ShadowCastingMode{Off=0,On=1}
}
namespace UnityEngine {
 public enum HideFlags{HideAndDontSave}
 public class Object {
  static long next;
  public readonly IntPtr Pointer=new(++next);
  public int Destructions;
  public static void Destroy(Object value)=>value.Destructions++;
 }
 public readonly record struct Vector2(float x,float y){public static Vector2 one=>new(1,1);}
 public record struct Color(float r,float g,float b,float a=1){public static Color white=>new(1,1,1,1);}
 public class Texture:Object{public int width=2,height=2,filterMode,wrapMode,anisoLevel;}
 public enum RenderTextureFormat{RGB111110Float}
 public enum RenderTextureReadWrite{Linear}
 public class RenderTexture(int w,int h,int depth,RenderTextureFormat format,RenderTextureReadWrite readWrite):Texture{
  public HideFlags hideFlags;public bool useMipMap,autoGenerateMips;public Texture? Source;public int Releases;
  public static RenderTexture? active;
  public bool Create()=>true;public void Release()=>Releases++;
 }
 public static class GL{public static bool sRGBWrite;}
 public static class Graphics{public static void Blit(Texture source,RenderTexture target)=>target.Source=source;}
 public class Texture2D:Texture{public static readonly Texture2D whiteTexture=new();}
 public class Shader(string name):Object{
  public readonly string Name=name; public string name=>Name;
  public bool isSupported=true;
  public static readonly Dictionary<string,Shader> Available=new(){["UI/Default"]=new("UI/Default"),["Hidden/Internal-Colored"]=new("Hidden/Internal-Colored")};
  public static Shader? Find(string name)=>Available.GetValueOrDefault(name);
 }
 public class Material(Shader shaderValue):Object {
  public readonly Shader Shader=shaderValue; public Shader shader=>Shader;
  public HideFlags hideFlags;public int renderQueue;
  public Color color=Color.white;
  public Texture? mainTexture;
  public Vector2 mainTextureScale=Vector2.one,mainTextureOffset;
  public readonly Dictionary<string,object> Values=[];
  public readonly Dictionary<string,Vector2> Scales=[],Offsets=[];
  public static readonly List<Material> Created=[];
  public static bool FailTextureRead;
  public static Material MakeSource(){var m=new Material(new("native"));return m;}
  public bool HasProperty(string name)=>Values.ContainsKey(name);
  public string Tag="Opaque";
  public string GetTag(string name,bool fallback,string defaultValue)=>Tag;
  public Color GetColor(string name)=>(Color)Values[name];
  public Texture? GetTexture(string name){if(FailTextureRead)throw new InvalidOperationException("texture failure");return Values[name] as Texture;}
  public Vector2 GetTextureScale(string name)=>Scales.GetValueOrDefault(name,Vector2.one);
  public Vector2 GetTextureOffset(string name)=>Offsets.GetValueOrDefault(name);
  public void SetInt(string name,int value){if(Values.Count==0)Created.Add(this);Values[name]=value;}
 }
 public sealed class MeshRenderer {
  public Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Material> sharedMaterials=new(0);
  public bool allowOcclusionWhenDynamic=true,receiveShadows=true;
  public Rendering.ShadowCastingMode shadowCastingMode=Rendering.ShadowCastingMode.On;
 }
 public sealed class GameObject {
  public readonly List<MeshRenderer> Renderers=[];
  public T[] GetComponentsInChildren<T>(bool inactive)=>Renderers.OfType<T>().ToArray();
 }
}
