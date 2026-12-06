using System.IO;
using System.Text.Json;
using EFT;
using EFT.GameTriggers;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class SpecialPropLibrary {
 sealed record Model(GameObject Prefab,JsonElement Native);
 static readonly Dictionary<string,Model> models=[];
 static readonly List<AssetBundle> bundles=[];
 static AssetBundleCreateRequest? loading;
 static AssetBundleRequest? prefab;
 static AssetBundle? current;
 static readonly Queue<string> pending=[];
 static readonly HashSet<string> attempted=[];
 static bool preloadStarted;
 static string kind="";
 static JsonElement definition;
 internal static string Status{get;private set;}="";
 internal static bool Busy=>loading!=null||prefab!=null;
 internal static string Name(string id)=>id switch{"claymore"=>"阔剑","oxygen"=>"氧气罐","oxygen-orange"=>"橙色氧气罐（燃气瓶）","extinguisher"=>"灭火器",_=>id};
 static AssetBundle? FindLoadedBundle(string assetName){
  try{
   var existing=Resources.FindObjectsOfTypeAll<AssetBundle>();
   if(existing!=null)foreach(var candidate in existing){
    var names=candidate?.GetAllAssetNames();
    if(names!=null&&names.Any(n=>n!=null&&n.EndsWith(assetName,StringComparison.OrdinalIgnoreCase)))return candidate;
   }
  }catch{}
  return null;
 }
 internal static bool TryGet(string id,out GameObject? model,out JsonElement native){
  if(models.TryGetValue(id,out var found)){model=found.Prefab;native=found.Native;return true;}
  model=null;native=default;if(Busy)return false;
  string home=Path.Combine(BepInEx.Paths.PluginPath,"LocalSpt5ESP","special-library");
  string catalogPath=Path.Combine(home,"catalog.json");
  if(!File.Exists(catalogPath))throw new IOException("本机尚未构建特殊道具模型库。");
  using var doc=JsonDocument.Parse(File.ReadAllText(catalogPath));
  definition=doc.RootElement.GetProperty(id).Clone();kind=id;
  if(definition.GetProperty("eftBuild").GetInt32()!=48982)throw new IOException("特殊道具模型库与当前游戏版本不匹配。");
  var existing=FindLoadedBundle(id+".prefab");
  if(existing!=null){
   Status="正在加载"+Name(id)+"模型，请稍候。";
   current=existing;prefab=existing.LoadAssetAsync(id+".prefab",Il2CppInterop.Runtime.Il2CppType.Of<GameObject>());
   return false;
  }
  string file=Path.Combine(home,definition.GetProperty("file").GetString()!);
  if(!File.Exists(file))throw new IOException("特殊道具模型文件缺失，请重新构建模型库。");
  Status="正在加载"+Name(id)+"模型，请稍候。";
  loading=AssetBundle.LoadFromFileAsync(file);return false;
 }
 internal static void Tick(){try{
  if(!preloadStarted){
   preloadStarted=true;
   string specialCatalog=Path.Combine(BepInEx.Paths.PluginPath,"LocalSpt5ESP","special-library","catalog.json");
   if(File.Exists(specialCatalog))foreach(string id in new[]{"oxygen","oxygen-orange","extinguisher"})pending.Enqueue(id);
   string mineBundle=Path.Combine(BepInEx.Paths.PluginPath,"LocalSpt5ESP","mine-library","claymore.bundle");
   if(File.Exists(mineBundle))try{MineLibrary.Request(false);}catch(Exception e){Plugin.Self.Log.LogWarning(e.Message);}
  }
  if(!Busy&&pending.Count>0){var id=pending.Dequeue();if(!models.ContainsKey(id)&&attempted.Add(id))TryGet(id,out _,out _);}
  if(loading!=null){if(!loading.isDone)return;current=loading.assetBundle;loading=null;if(current==null)throw new IOException("特殊道具模型加载失败。");bundles.Add(current);prefab=current.LoadAssetAsync(kind+".prefab",Il2CppInterop.Runtime.Il2CppType.Of<GameObject>());}
  if(prefab!=null){if(!prefab.isDone)return;var obj=prefab.asset?.TryCast<GameObject>();prefab=null;if(obj==null||obj.GetComponentsInChildren<EFT.Ballistics.BallisticCollider>(true).Length==0)throw new IOException("特殊道具缺少原生命中碰撞器。");models[kind]=new(obj,definition);Status=Name(kind)+"模型已就绪。";}
 }catch(Exception error){loading=null;prefab=null;Status=error.GetBaseException().Message;Plugin.Self.Log.LogWarning(Status);}}
 internal static MineDirectional.MineSettings Settings(JsonElement native){
  var n=native.GetProperty("HandlerExplosion").GetProperty("_mineSettings");
  float F(string key)=>n.GetProperty(key).GetSingle();
  Vector3 V(string key){var v=n.GetProperty(key);return new(v.GetProperty("x").GetSingle(),v.GetProperty("y").GetSingle(),v.GetProperty("z").GetSingle());}
  return new(){_blindness=V("_blindness"),_contusion=V("_contusion"),_armorDistanceDistanceDamage=V("_armorDistanceDistanceDamage"),_minExplosionDistance=F("_minExplosionDistance"),_maxExplosionDistance=F("_maxExplosionDistance"),_fragmentsCount=n.GetProperty("_fragmentsCount").GetInt32(),_strength=F("_strength"),_tag=n.GetProperty("_tag").GetString(),_armorDamage=F("_armorDamage"),_staminaBurnRate=F("_staminaBurnRate"),_penetrationPower=F("_penetrationPower"),_fragmentType=n.GetProperty("_fragmentType").GetString(),_fxName=n.GetProperty("_fxName").GetString(),_ignoreRole=(WildSpawnType)n.GetProperty("_ignoreRole").GetInt32(),_directionalDamageAngle=F("_directionalDamageAngle"),_directionalDamageMultiplier=F("_directionalDamageMultiplier"),_IsDummy_k__BackingField=false};
 }
 internal static void Bind(GameObject root,JsonElement native){
  string id="Assistant.Special."+Guid.NewGuid().ToString("N");
  var explosion=root.AddComponent<HandlerExplosion>();explosion._triggerId=id;explosion._mineSettings=Settings(native);explosion._damageType=(EDamageType)native.GetProperty("HandlerExplosion").GetProperty("_damageType").GetInt32();explosion._isDone=false;
  var hide=root.AddComponent<HandlerGOState>();hide._triggerIdEnable="";hide._triggerIdDisable=id;hide._target=root;
  var config=native.GetProperty("TriggerBallistic");
  foreach(var collider in root.GetComponentsInChildren<EFT.Ballistics.BallisticCollider>(true)){
   var trigger=root.AddComponent<TriggerBallistic>();trigger._triggerId=id;trigger._targetCollider=collider;trigger._once=config.GetProperty("_once").GetBoolean();trigger._canBreakByKnife=config.GetProperty("_canBreakByKnife").GetBoolean();trigger._damageThreshold=config.GetProperty("_damageThreshold").GetSingle();trigger._triggerCause=(TriggerBallistic.ETriggerCause)config.GetProperty("_triggerCause").GetInt32();trigger._isDone=false;
  }
 }
 internal static void Active(GameObject root,bool active){
  foreach(var trigger in root.GetComponents<TriggerBallistic>())trigger._isDone=!active;
  foreach(var handler in root.GetComponents<HandlerExplosion>())handler._isDone=!active;
  root.SetActive(active);
 }
 internal static void Shutdown(){try{if(loading?.isDone==true)loading.assetBundle?.Unload(false);}catch{}loading=null;prefab=null;models.Clear();pending.Clear();attempted.Clear();preloadStarted=false;foreach(var bundle in bundles)if(bundle!=null)try{bundle.Unload(false);}catch{}bundles.Clear();current=null;kind="";definition=default;Status="";}
}
