using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using NativeGrade=RenderStackStructure.ImageEffects.GradingPostFxStructure.GradingPostFx;
using NativeFilter=RenderStackStructure.ImageEffects.GradingPostFxStructure.Filter;
using RenderContext=RenderStackStructure.Core.ImageEffectContext;
using NativeSettings=RenderStackStructure.ImageEffects.GradingPostFxStructure.GradingPostFxSettings;
using NativeProfile=RenderStackStructure.ImageEffects.GradingPostFxStructure.GradingPostFxProfile;
namespace LocalSpt5Esp;
internal static class Nw11Vision {
 // Unity 2022 supplements the ambient SH probe. In 48982 the probe ICalls
 // are stripped. ambientLight is the scene's ambient color, not a probe
 // replacement: changing it per camera changes scene illumination and can
 // overexpose Nw11. Keep the original lighting when the probe API is absent.
 static readonly bool ambientSupported=IL2CPP.il2cpp_resolve_icall("UnityEngine.RenderSettings::get_ambientProbe_Injected")!=IntPtr.Zero&&IL2CPP.il2cpp_resolve_icall("UnityEngine.RenderSettings::set_ambientProbe_Injected")!=IntPtr.Zero;
 static readonly CameraRenderValue<SphericalHarmonicsL2> ambient=new(()=>RenderSettings.ambientProbe,value=>RenderSettings.ambientProbe=value);
 sealed record Grade(Texture2D Lut,Material Material);
 sealed record Saved(Material Material,NativeFilter Filter,float Amount,bool Dirty,bool Weather,bool FilterInitialized,NativeSettings Settings,float Desaturate);
 static readonly Dictionary<IntPtr,Camera> cameras=new();
 static NativeGrade? opticReference;static IntPtr opticCamera;
 static int[]? opticalControls;
 static readonly Dictionary<(IntPtr,NightVisionProfile,int),Grade> grades=new();static Material? lastMaterial;static NativeGrade? lastGrade;static int observed;
 static Camera.CameraCallback? before,after;static int frame=-1;static string error="";static bool active;static int passes;static float nextError;
 internal static void Initialize(Plugin plugin){
  plugin.Patches.Patch(AccessTools.Method(typeof(NativeGrade),nameof(NativeGrade.Render)),prefix:new HarmonyMethod(typeof(Nw11Vision),nameof(BeforeGrade)),finalizer:new HarmonyMethod(typeof(Nw11Vision),nameof(AfterGrade)));
  plugin.Patches.Patch(AccessTools.PropertyGetter(typeof(NativeGrade),nameof(NativeGrade.IsEnabled)),postfix:new HarmonyMethod(typeof(Nw11Vision),nameof(Enabled)));
 }
 static void Enabled(NativeGrade __instance,ref bool __result){observed++;lastGrade=__instance;lastMaterial=__instance._material;if(active&&cameras.TryGetValue(__instance.Pointer,out var camera)&&NightVisionAssist.RenderProfile(camera)!=null)__result=true;}
 internal static void ObserveGrade(Camera camera,NativeGrade grade){
  cameras[grade.Pointer]=camera;
  if(EFT.CameraControl.CameraManager.Instance?.OpticCameraManager?.Camera?.Pointer==camera.Pointer){opticReference=grade;opticCamera=camera.Pointer;}
 }
 static NativeSettings Settings(NativeGrade grade)=>new(){Clarity=grade._clarity,Brightness=grade._brightness,Saturation=grade._saturation,Colourfulness=grade._colourfulness,LumaSharpen=grade._lumaSharpen,AdaptiveSharpen=grade._adaptiveSharpenAmount,ColorBlindMode=grade._colorBlindMode,ColorBlindAmount=grade._colorBlindAmount};
 static NativeSettings OpticalSettings(NativeProfile profile)=>new(){Clarity=profile.Clarity,Brightness=profile.Brightness,Saturation=profile.Saturation,Colourfulness=profile.Colourfulness,LumaSharpen=profile.LumaSharpen,AdaptiveSharpen=profile.AdaptiveSharpen,ColorBlindMode=profile.ColorBlindMode,ColorBlindAmount=profile.ColorBlindAmount};
 static NativeGrade? OpticalReference()=>EFT.CameraControl.CameraManager.Instance?.OpticCameraManager?.Camera?.Pointer==opticCamera?opticReference:null;
 static void Refresh(NativeGrade grade){if(grade._currentDirty)grade.ApplyCurrent();if(grade._weatherDirty)grade.ApplyWeather();}
 internal static void Active(bool on){
  active=on;if(!on){Stop();return;}if(before!=null)return;
  before=DelegateSupport.ConvertDelegate<Camera.CameraCallback>(new Action<Camera>(Begin));
  after=DelegateSupport.ConvertDelegate<Camera.CameraCallback>(new Action<Camera>(End));
  Camera.onPreCull+=before;Camera.onPostRender+=after;
 }
 internal static void Frame(){if(frame==Time.frameCount)return;ambient.Reset();frame=Time.frameCount;}
 static void Begin(Camera camera){try{Frame();if(!ambientSupported)return;var profile=NightVisionAssist.RenderProfile(camera);ambient.Begin(camera.Pointer.ToInt64(),profile==null?null:value=>{value.AddAmbientLight(new Color(profile.Ambient,profile.Ambient,profile.Ambient,1));return value;});}catch(Exception e){Warn(e);}}
 static void End(Camera camera){try{ambient.End(camera.Pointer.ToInt64());}catch(Exception e){Warn(e);}}
 static void BeforeGrade(NativeGrade __instance,RenderContext __0,out Saved? __state){
  __state=null;
  try{
   var profile=NightVisionAssist.RenderProfile(__0.Camera);if(profile==null)return;
   Refresh(__instance);
   var original=__instance._material;if(original==null)return;
   var optical=OpticalReference();if(optical!=null&&optical.Pointer!=__instance.Pointer)Refresh(optical);
   var opticalMaterial=optical?._material;
   var settings=optical?._value?._current??OpticalSettings(__instance._profile);
   settings.ColorBlindMode=__instance._colorBlindMode;settings.ColorBlindAmount=__instance._colorBlindAmount;
   int size=64;
   var grade=Resources(__instance.Pointer,profile,size,original);
   grade.Material.CopyPropertiesFromMaterial(original);
   __state=new(original,__instance._currentFilter,__instance._currentFilterAmount,__instance._currentDirty,__instance._weatherDirty,__instance._filterInitialized,Settings(__instance),__instance._weatherDesaturate);
   // Both channels use optical PostFX inputs. Main-camera brightness/clarity
   // must not amplify the identical Nw11 LUT a second time before display.
   __instance._material=grade.Material;__instance.Apply(ref settings);
   if(opticalMaterial!=null)foreach(int id in opticalControls??=new[]{NativeGrade.BrightnessId,NativeGrade.SaturationId,NativeGrade.ColourfulnessId,NativeGrade.ClarityStrengthId,NativeGrade.LumaSharpenStrengthId,NativeGrade.AdaptiveSharpenStrengthId,NativeGrade.DesaturateId})grade.Material.SetFloat(id,opticalMaterial.GetFloat(id));
   else grade.Material.SetFloat(NativeGrade.DesaturateId,0);
   grade.Material.SetTexture(NativeGrade.LutTextId,grade.Lut);grade.Material.SetFloat(NativeGrade.LutAmountId,1);
   __instance._currentFilter=(NativeFilter)1;__instance._currentFilterAmount=1;__instance._currentDirty=false;__instance._weatherDirty=false;
   passes++;
  }catch(Exception e){Warn(e);}
 }
 static Exception? AfterGrade(NativeGrade __instance,Saved? __state,Exception? __exception){
  if(__state!=null){
   __instance._material=__state.Material;__instance._currentFilter=__state.Filter;__instance._currentFilterAmount=__state.Amount;__instance._currentDirty=__state.Dirty;__instance._weatherDirty=__state.Weather;__instance._filterInitialized=__state.FilterInitialized;
   var s=__state.Settings;__instance._clarity=s.Clarity;__instance._brightness=s.Brightness;__instance._saturation=s.Saturation;__instance._colourfulness=s.Colourfulness;__instance._lumaSharpen=s.LumaSharpen;__instance._adaptiveSharpenAmount=s.AdaptiveSharpen;__instance._colorBlindMode=s.ColorBlindMode;__instance._colorBlindAmount=s.ColorBlindAmount;__instance._weatherDesaturate=__state.Desaturate;
  }
  return __exception;
 }
 static Grade Resources(IntPtr owner,NightVisionProfile profile,int size,Material original){
  const int edge=64,width=512;size=edge;
  var key=(owner,profile,size);if(grades.TryGetValue(key,out var existing))return existing;
  Texture2D? lut=null;Material? material=null;
  try{
   lut=new Texture2D(width,width,TextureFormat.RGBA32,false,true){name="Nw11 RenderStack LUT",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
   var pixels=new Color32[width*width];bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
   for(int b=0;b<edge;b++)for(int g=0;g<edge;g++)for(int r=0;r<edge;r++){
    float R=Math.Clamp((r/(float)(edge-1)-.04f)/.95f,0,1),G=Math.Clamp((g/(float)(edge-1)-.04f)/.95f,0,1),B=Math.Clamp((b/(float)(edge-1)-.04f)/.95f,0,1);
    if(linear){R=Mathf.LinearToGammaSpace(R);G=Mathf.LinearToGammaSpace(G);B=Mathf.LinearToGammaSpace(B);}
    var c=NightVisionRules.Pixel(profile,R,G,B);var color=new Color(c.R,c.G,c.B,1);if(linear)color=color.linear;
    int x=(b%8)*edge+r,y=width-1-((b/8)*edge+g);
    pixels[x+y*width]=(Color32)new Color(.04f+.95f*color.r,.04f+.95f*color.g,.04f+.95f*color.b,1);
   }
   lut.SetPixels32(new Il2CppStructArray<Color32>(pixels));lut.Apply(false,true);material=new Material(original){hideFlags=HideFlags.HideAndDontSave};
   foreach(var old in grades.Keys.Where(k=>k.Item1==owner).ToArray()){var prior=grades[old];UnityEngine.Object.Destroy(prior.Lut);UnityEngine.Object.Destroy(prior.Material);grades.Remove(old);}
   var grade=new Grade(lut,material);grades.Add(key,grade);return grade;
  }catch{if(lut!=null)UnityEngine.Object.Destroy(lut);if(material!=null)UnityEngine.Object.Destroy(material);throw;}
 }
 static void Warn(Exception e){error=e.Message;if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+10;Plugin.Self.Log.LogWarning("Nw11 RenderStack: "+e);}}
 internal static string Notice=>error;
 static void Stop(){active=false;ambient.Reset();if(before!=null)Camera.onPreCull-=before;if(after!=null)Camera.onPostRender-=after;before=after=null;frame=-1;}
 internal static void Reset(){try{Stop();}finally{foreach(var g in grades.Values){if(g.Material!=null)UnityEngine.Object.Destroy(g.Material);if(g.Lut!=null)UnityEngine.Object.Destroy(g.Lut);}grades.Clear();cameras.Clear();opticReference=null;opticCamera=IntPtr.Zero;passes=0;error="";}}
 internal static object Diagnostics()=>new{active,ambientDepth=ambient.Depth,lutSupported=true,pipeline="RenderStack",colorSpace=QualitySettings.activeColorSpace.ToString(),passes,observed,shader=lastMaterial?.shader?.name,luts=grades.Count,error,
  ambientSupported,ambientMode=ambientSupported?"SphericalHarmonics":"SceneLightingUnchanged",
  nativeBrightness=lastGrade?.Brightness,nativeClarity=lastGrade?.Clarity,nativeWeather=lastGrade?.WeatherDesaturation,gradeBaseline=OpticalReference()!=null?"LiveOptic":"OpticalProfileDefaults",opticBrightness=OpticalReference()?.Brightness,opticClarity=OpticalReference()?.Clarity};
 internal static object Check(){
 if(lastMaterial==null)throw new InvalidOperationException("Native grading material is not loaded yet");
 var prior=RenderTexture.active;Texture2D? source=null,read=null;RenderTexture? target=null;Material? material=null;
 var results=new List<object>();
 try{
  material=new Material(lastMaterial){hideFlags=HideFlags.HideAndDontSave};
  source=new Texture2D(4,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point};
  read=new Texture2D(4,1,TextureFormat.RGBAFloat,false,true);
  target=new RenderTexture(4,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);target.Create();
  var inputs=new[]{new Color(0,0,0,1),new Color(.05f,.05f,.05f,1),new Color(.2f,.2f,.2f,1),new Color(.7f,.1f,.05f,1)};
  bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
  source.SetPixels(new Il2CppStructArray<Color>(inputs.Select(c=>linear?c.linear:c).ToArray()));source.Apply();
  foreach(var style in new[]{NightVisionStyle.Nw11Green,NightVisionStyle.Nw11Blue,NightVisionStyle.Nw11Day}){
   var profile=NightVisionRules.Device(style);var grade=Resources(IntPtr.Zero,profile,16,material);
   material.SetTexture(NativeGrade.LutTextId,grade.Lut);material.SetFloat(NativeGrade.LutAmountId,1);
   Graphics.Blit(source,target,material,8);RenderTexture.active=target;read.ReadPixels(new Rect(0,0,4,1),0,0);read.Apply();
   var actual=read.GetPixels();float maximum=0;var samples=new List<object>();
   for(int i=0;i<inputs.Length;i++){
    var expected=NightVisionRules.Pixel(profile,inputs[i].r,inputs[i].g,inputs[i].b);var output=linear?actual[i].gamma:actual[i];
    float delta=Math.Max(Math.Abs(output.r-expected.R),Math.Max(Math.Abs(output.g-expected.G),Math.Abs(output.b-expected.B)));
    maximum=Math.Max(maximum,delta);samples.Add(new{index=i,actual=new[]{output.r,output.g,output.b},expected=new[]{expected.R,expected.G,expected.B},delta});
   }
   results.Add(new{style=style.ToString(),passed=maximum<.08f,maximumError=maximum,samples});
  }
  bool passed=results.All(r=>System.Text.Json.JsonSerializer.SerializeToElement(r).GetProperty("passed").GetBoolean());
  return new{passed,shader=material.shader.name,material.passCount,filterTextures=lastGrade?._filterTextures?.Select(t=>new{name=t?.name,width=t?.width,height=t?.height}).ToArray(),checks=results,state=Diagnostics()};
 }finally{RenderTexture.active=prior;if(source!=null)UnityEngine.Object.Destroy(source);if(read!=null)UnityEngine.Object.Destroy(read);if(material!=null)UnityEngine.Object.Destroy(material);if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}}
 }

}
