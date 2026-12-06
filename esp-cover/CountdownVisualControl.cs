using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.CameraControl;
using EFT.UI;
using EFT.UI.Matchmaker;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
namespace LocalSpt5Esp;

// Own only the loading backdrop. The native countdown, text and input gates run normally.
internal static class CountdownVisualControl {
 static ConfigEntry<float> opacity=null!;
 static ConfigEntry<bool> early=null!;
 static readonly Dictionary<IntPtr,Component> loading=[],countdowns=[];
 static Image? backdrop,black;
 static float originalBlack,writtenBlack;
 static ICameraManager? manager;
 static bool originalCamera;
 static EnvironmentUI? environment;
 static bool originalEnvironmentCamera;
 static float nextError;
 internal static void Initialize(){
  opacity=FeatureConfig.Bind("24. Interface","Matchmaking countdown background opacity","十秒倒计时背景不透明度（%）",100f,"0% 完全透明，100% 原始黑底。只改变背景，保留文字与十秒倒计时。",new AcceptableValueRange<float>(0,100));
  early=FeatureConfig.Bind("24. Interface","Matchmaking early scene rendering","加载时提前显示场景",false,"地图与本地人物摄像机就绪后，提前显示场景；继续正常加载与倒计时，无法提前操作角色。");
  foreach(var view in UnityEngine.Object.FindObjectsOfType<MatchmakerTimeHasCome>(true))Loading(view);
  foreach(var view in UnityEngine.Object.FindObjectsOfType<MatchmakerFinalCountdown>(true))Countdown(view);
 }
 internal static void Loading(Component view)=>loading[view.Pointer]=view;
 internal static void Countdown(Component view)=>countdowns[view.Pointer]=view;
 static Component? Visible(Dictionary<IntPtr,Component> views){
  Component? found=null;foreach(var id in views.Keys.ToArray()){var view=views[id];if(view==null){views.Remove(id);continue;}if(view.gameObject.activeInHierarchy)found=view;}return found;
 }
 internal static void Tick(){try{
  var countdown=Visible(countdowns);var load=Visible(loading);var view=countdown??load;
  bool requested=countdown!=null?(early.Value||opacity.Value<100):early.Value;
  if(view==null||!requested){Release();return;}
  var game=Singleton<AbstractGame>.Instance;var player=Singleton<GameWorld>.Instance?.MainPlayer;
  var current=CameraManager.Instance;
  if(game==null||game.Status is GameStatus.Started or GameStatus.Stopped or GameStatus.Stopping or GameStatus.SoftStopping||game.TryCast<HideoutGame>()!=null||player?.IsYourPlayer!=true||player.PlayerBones?.Head==null||current?.Camera==null){Release();return;}
  if(manager==null||manager.Pointer!=current.Pointer){Release();manager=current;originalCamera=current.IsActive;}
  if(!current.IsActive)current.IsActive=true;
  var env=EnvironmentUI.Instance;
  if(env!=null){
   if(environment==null||environment.Pointer!=env.Pointer){RestoreEnvironment();environment=env;originalEnvironmentCamera=env._lastVisibleStateCamera;}
   if(env._lastVisibleStateCamera)env.ShowCameraContainer(false);
  }
  var image=PreloaderUI.Instance?._overlapBlackImage;
  if(image!=null){
   if(black==null||black.Pointer!=image.Pointer){RestoreBlack();black=image;originalBlack=image.canvasRenderer.GetAlpha();}
   float alpha=image.canvasRenderer.GetAlpha();if(!Mathf.Approximately(alpha,writtenBlack))originalBlack=alpha;image.canvasRenderer.SetAlpha(0);writtenBlack=0;
  }
  if(backdrop==null||backdrop.transform.parent?.Pointer!=view.transform.Pointer){
   if(backdrop!=null)UnityEngine.Object.Destroy(backdrop.gameObject);
   var go=new GameObject("Assistant loading backdrop",new Il2CppReferenceArray<Il2CppSystem.Type>(new[]{Il2CppType.Of<RectTransform>(),Il2CppType.Of<Image>()}));
   go.transform.SetParent(view.transform,false);go.transform.SetAsFirstSibling();
   var rect=go.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
   backdrop=go.GetComponent<Image>();backdrop.raycastTarget=false;
  }
  backdrop.color=new Color(0,0,0,countdown!=null?Mathf.Clamp01(opacity.Value/100):0);
 }catch(Exception e){Release();if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+10;Plugin.Self.Log.LogWarning("Loading scene preview: "+e);}}}
 static bool GameplayStarted=>Singleton<AbstractGame>.Instance?.Status==GameStatus.Started;
 static void RestoreBlack(){if(black!=null&&Mathf.Approximately(black.canvasRenderer.GetAlpha(),writtenBlack))black.canvasRenderer.SetAlpha(originalBlack);black=null;writtenBlack=0;}
 static void RestoreEnvironment(){if(environment!=null&&!GameplayStarted&&!environment._lastVisibleStateCamera&&originalEnvironmentCamera)environment.ShowCameraContainer(true);environment=null;}
 static void Release(){
  if(backdrop!=null)UnityEngine.Object.Destroy(backdrop.gameObject);backdrop=null;RestoreBlack();RestoreEnvironment();
  // Once native gameplay has started, leave its active camera under game ownership.
  if(manager!=null&&CameraManager.Instance?.Pointer==manager.Pointer&&!GameplayStarted&&manager.IsActive&&!originalCamera)manager.IsActive=false;
  manager=null;
 }
 internal static void Draw(float width,ref float y){
  InterfaceMenu.DrawEntry(opacity,new Rect(0,y,width,88));y+=96;
  InterfaceMenu.DrawEntry(early,new Rect(0,y,width,88));y+=96;
 }
 internal static void Shutdown(){Release();loading.Clear();countdowns.Clear();}
}
