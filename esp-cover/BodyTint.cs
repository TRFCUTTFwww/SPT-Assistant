using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.CameraControl;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using UiColor=UnityEngine.Color;
namespace LocalSpt5Esp;
internal static class BodyTint {
 internal static ConfigEntry<bool> Enabled=null!,ThroughWalls=null!;static ConfigEntry<bool> visibilityLabels=null!,splitDepth=null!;static ConfigEntry<float> opacity=null!,hiddenOpacity=null!,tintRange=null!;
 static readonly ConfigEntry<string>[] colors=new ConfigEntry<string>[Enum.GetValues<CharacterKind>().Length];static readonly string?[] paletteCodes=new string?[Enum.GetValues<CharacterKind>().Length];static readonly UiColor[] palette=new UiColor[Enum.GetValues<CharacterKind>().Length];
 static readonly Material?[] visible=new Material?[Enum.GetValues<CharacterKind>().Length],hidden=new Material?[Enum.GetValues<CharacterKind>().Length];
 sealed record Mesh(SkinnedMeshRenderer Renderer,int Parts,int Color);
 sealed record View(Camera Camera,CommandBuffer Commands){internal int Revision=-1;}
 sealed record Layer(SkinnedMeshRenderer Source,SkinnedMeshRenderer Visible,SkinnedMeshRenderer Hidden,int Color,IntPtr Mesh);
 static readonly Dictionary<IntPtr,Layer> layers=new();static readonly HashSet<IntPtr> ownedRenderers=new(),tintedActors=new();
 static readonly Dictionary<IntPtr,View> views=new();static readonly List<Mesh> meshes=new();static readonly Dictionary<IntPtr,CharacterKind> kinds=new();static readonly Dictionary<IntPtr,(SkinnedMeshRenderer[] Renderers,float Expires)> rendererCache=new();
 static readonly Dictionary<IntPtr,(string Id,float Time,string Label)> visibility=new();static float nextScan,nextShader,nextColors,nextError,nextStatus;static int revision,layerRevision=-1,visibilityFrame=-1,visibilityActorsThisFrame;static bool active;static int environmentMask;static string lastState="";
 internal static void Initialize(Plugin plugin){const string section="7. Character colors";Enabled=CnConfig.Bind(plugin.Config,section,"Enabled",true);ThroughWalls=CnConfig.Bind(plugin.Config,section,"Through walls",true);opacity=CnConfig.Bind(plugin.Config,section,"Opacity",.65f,new ConfigDescription("",new AcceptableValueRange<float>(.15f,1)));foreach(var kind in Enum.GetValues<CharacterKind>())colors[(int)kind]=CnConfig.Bind(plugin.Config,section,kind+" color",RolePalette.Hex(kind));
  splitDepth=FeatureConfig.Bind(section,"Separate visible and occluded colors","区分直视与遮挡颜色",true,"直视部分使用明亮阵营色，遮挡部分使用暗色和较低透明度。");hiddenOpacity=FeatureConfig.Bind(section,"Occluded tint opacity","遮挡部分上色透明度",.3f,"",new AcceptableValueRange<float>(.08f,.8f));visibilityLabels=FeatureConfig.Bind(section,"Visibility state labels","人物标签显示直视与遮挡状态",true,"人物标签显示直视、遮挡或部分遮挡。");tintRange=FeatureConfig.Bind(section,"Character tint max distance","人物上色最大距离（米）",200f,"普通视角下生成 3D 骨骼轮廓上色的最大距离，降低街区等高 AI 地图蒙皮开销；开镜时自动扩展至完整人物显示范围。",new AcceptableValueRange<float>(30,1000));
 }
 internal static void BeginScan(){kinds.Clear();FikaTeams.BeginScan();}
 internal static CharacterKind Kind(Player actor){if(!kinds.TryGetValue(actor.Pointer,out var kind))kinds[actor.Pointer]=kind=FikaTeams.IsTeammate(actor)?CharacterKind.Teammate:RolePalette.Classify(actor.Profile?.Info?.Settings?.Role.ToString()??"",actor.Profile?.Side==EPlayerSide.Savage);return kind;}
 internal static string KindName(Player actor)=>I18n.Text(RolePalette.Name(Kind(actor)));
 static UiColor ForKind(CharacterKind kind){int index=(int)kind;string code=colors[index]?.Value??RolePalette.Hex(kind);if(paletteCodes[index]==code)return palette[index];string hex=code.Trim().TrimStart('#');if(hex.Length!=6||!uint.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint rgb))rgb=uint.Parse(RolePalette.Hex(kind)[1..],NumberStyles.HexNumber,CultureInfo.InvariantCulture);paletteCodes[index]=code;return palette[index]=new UiColor(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f);}
 internal static UiColor Color(Player actor)=>ForKind(Kind(actor));
 static bool Materials(){if(visible.All(m=>m!=null)&&hidden.All(m=>m!=null))return true;if(Time.unscaledTime<nextShader)return false;nextShader=Time.unscaledTime+15;var shader=new[]{"Hidden/Internal-Colored","Unlit/Color","Sprites/Default"}.Select(Shader.Find).FirstOrDefault(s=>s!=null&&s.isSupported);if(shader==null)return false;for(int i=0;i<visible.Length;i++){visible[i]??=Make(shader,CompareFunction.LessEqual);hidden[i]??=Make(shader,CompareFunction.Greater);}return true;}
 static Material Make(Shader shader,CompareFunction depth){var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,renderQueue=depth==CompareFunction.Greater?4000:4001};material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);material.SetInt("_Cull",(int)CullMode.Off);material.SetInt("_ZWrite",0);material.SetInt("_ZTest",(int)depth);return material;}
 static void Colors(){if(Time.unscaledTime<nextColors)return;nextColors=Time.unscaledTime+.15f;for(int i=0;i<visible.Length;i++){var color=ForKind((CharacterKind)i);visible[i]!.color=new(color.r,color.g,color.b,opacity.Value);var dark=splitDepth.Value?UiColor.Lerp(color,UiColor.black,.52f):color;hidden[i]!.color=new(dark.r,dark.g,dark.b,splitDepth.Value?hiddenOpacity.Value:opacity.Value);}}
 internal static void Update(IReadOnlyList<Player> players,Player local,bool showPeople,float range){if(!Enabled.Value||!showPeople||!RaidClock.Active){Clear();return;}active=true;if(!Materials())return;Colors();if(Time.unscaledTime<nextScan)return;nextScan=Time.unscaledTime+.75f;meshes.Clear();var current=new HashSet<IntPtr>();bool aiming=local.ProceduralWeaponAnimation?.IsAiming==true;float baseLimit=aiming?range:Math.Min(range,tintRange.Value);foreach(var actor in players){if(actor==null||actor.IsYourPlayer||actor.HealthController?.IsAlive!=true)continue;float dist=Vector3.Distance(local.Position,actor.Position);if(dist>range)continue;current.Add(actor.Pointer);float limit=tintedActors.Contains(actor.Pointer)?Math.Min(range,baseLimit+15f):baseLimit;if(dist>limit){tintedActors.Remove(actor.Pointer);continue;}tintedActors.Add(actor.Pointer);int color=(int)Kind(actor);if(!rendererCache.TryGetValue(actor.Pointer,out var cached)||Time.unscaledTime>=cached.Expires){float ttl=8f+(unchecked((int)actor.Pointer.ToInt64())&7)*.6f;cached=(actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r!=null&&!ownedRenderers.Contains(r.Pointer)&&!r.name.StartsWith("Blackwall",StringComparison.Ordinal)&&!r.name.StartsWith("Assistant editor highlight",StringComparison.Ordinal)).ToArray(),Time.unscaledTime+ttl);rendererCache[actor.Pointer]=cached;}foreach(var renderer in cached.Renderers)if(renderer!=null&&!ownedRenderers.Contains(renderer.Pointer)&&renderer.enabled&&renderer.gameObject.activeInHierarchy&&renderer.sharedMesh!=null)meshes.Add(new(renderer,renderer.sharedMesh.subMeshCount,color));}foreach(var key in rendererCache.Keys.Where(k=>!current.Contains(k)).ToArray()){rendererCache.Remove(key);tintedActors.Remove(key);}foreach(var key in visibility.Keys.Where(k=>!current.Contains(k)).ToArray())visibility.Remove(key);revision++;}
 // General tints are native scene renderers, so they enter the game's scene color
 // before SSAA/DLSS/FSR and post-processing. Only optics use camera command buffers.
 internal static void Tick(){try{
  if(!active||!Enabled.Value||!Plugin.Self.People.Value||!PlayerEspViews.TintCurrent||!RaidClock.Active){DropViews();DropLayers();return;}
  if(!Materials()){DropViews();DropLayers();return;}Colors();
  var manager=CameraManager.Instance;var optic=manager?.OpticCameraManager;
  Camera? scope=Singleton<GameWorld>.Instance?.MainPlayer?.ProceduralWeaponAnimation?.IsAiming==true&&optic?.CurrentOpticSight!=null?optic.Camera:null;
  if(scope!=null&&!scope.isActiveAndEnabled)scope=null;
  if(scope==null){DropViews();NormalView();Status(null);return;}
  DropLayers();
  foreach(var key in views.Keys.Where(k=>k!=scope?.Pointer).ToArray())RemoveView(key);
  if(scope!=null)SyncView(scope);Status(scope);
 }catch(Exception error){DropViews();DropLayers();if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+10;Plugin.Self.Log.LogWarning("Character tint rendering: "+error);}}}
 static float nextLayers;
 static void NormalView(){
  if(Time.unscaledTime<nextLayers)return;
  bool pending=false;
  if(layerRevision!=revision){
   var current=new HashSet<IntPtr>();int budget=16;
   foreach(var entry in meshes){var source=entry.Renderer;if(source==null||source.sharedMesh==null)continue;current.Add(source.Pointer);
    if(layers.TryGetValue(source.Pointer,out var layer)&&(layer.Color!=entry.Color||layer.Mesh!=source.sharedMesh.Pointer||layer.Visible==null||layer.Hidden==null)){RemoveLayer(source.Pointer);layer=null;}
    if(layer==null){if(budget--<=0){pending=true;continue;}SkinnedMeshRenderer? shown=null;try{shown=MakeLayer(source,visible[entry.Color]!,entry.Parts,"visible");var occluded=MakeLayer(source,hidden[entry.Color]!,entry.Parts,"occluded");layers[source.Pointer]=new(source,shown,occluded,entry.Color,source.sharedMesh.Pointer);}catch{DestroyLayer(shown);throw;}}
   }
   foreach(var key in layers.Keys.Where(k=>!current.Contains(k)).ToArray())RemoveLayer(key);if(!pending)layerRevision=revision;
  }
  nextLayers=Time.unscaledTime+(pending||layerRevision!=revision?.04f:.12f);
  foreach(var layer in layers.Values){bool enabled=layer.Source!=null&&layer.Source.enabled&&layer.Source.gameObject.activeInHierarchy;
   if(layer.Visible!=null&&layer.Visible.enabled!=enabled)layer.Visible.enabled=enabled;
   bool occluded=enabled&&ThroughWalls.Value;if(layer.Hidden!=null&&layer.Hidden.enabled!=occluded)layer.Hidden.enabled=occluded;
  }
 }
 static SkinnedMeshRenderer MakeLayer(SkinnedMeshRenderer source,Material material,int parts,string pass){
  var node=new GameObject("SPT Assistant tint "+pass){hideFlags=HideFlags.HideAndDontSave,layer=source.gameObject.layer};
  try{node.transform.SetParent(source.transform,false);var renderer=node.AddComponent<SkinnedMeshRenderer>();renderer.enabled=false;
   renderer.sharedMesh=source.sharedMesh;renderer.bones=source.bones;renderer.rootBone=source.rootBone;
   renderer.updateWhenOffscreen=false;renderer.allowOcclusionWhenDynamic=false;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
   var materials=new Il2CppReferenceArray<Material>(parts);for(int part=0;part<parts;part++)materials[part]=material;renderer.sharedMaterials=materials;
   for(int shape=0;shape<source.sharedMesh.blendShapeCount;shape++)renderer.SetBlendShapeWeight(shape,source.GetBlendShapeWeight(shape));
   ownedRenderers.Add(renderer.Pointer);return renderer;
  }catch{node.SetActive(false);UnityEngine.Object.Destroy(node);throw;}
 }
 static void DestroyLayer(SkinnedMeshRenderer? renderer){if(renderer==null)return;ownedRenderers.Remove(renderer.Pointer);renderer.enabled=false;renderer.gameObject.SetActive(false);UnityEngine.Object.Destroy(renderer.gameObject);}
 static void RemoveLayer(IntPtr key){if(!layers.Remove(key,out var layer))return;DestroyLayer(layer.Visible);DestroyLayer(layer.Hidden);}
 static void DropLayers(){foreach(var key in layers.Keys.ToArray())RemoveLayer(key);layerRevision=-1;}
 static void Status(Camera? scope){if(Time.unscaledTime<nextStatus)return;nextStatus=Time.unscaledTime+5;
  string state=$"enabled={Enabled.Value}, path={(scope!=null?"optic commands":"native scene layers")}, optic={scope?.name??"none"}, meshes={meshes.Count}, layers={layers.Count}, buffers={views.Count}";
  if(state!=lastState){lastState=state;Plugin.Self.Log.LogInfo("Character tint rendering: "+state);}
 }
 static void SyncView(Camera camera){if(!views.TryGetValue(camera.Pointer,out var view)){var commands=new CommandBuffer{name="SPT Assistant character visibility tints"};camera.AddCommandBuffer(CameraEvent.BeforeImageEffects,commands);views[camera.Pointer]=view=new(camera,commands);}int state=revision*2+(ThroughWalls.Value?1:0);if(view.Revision==state)return;view.Revision=state;view.Commands.Clear();foreach(var entry in meshes){if(entry.Renderer==null)continue;for(int part=0;part<entry.Parts;part++){if(ThroughWalls.Value)view.Commands.DrawRenderer(entry.Renderer,hidden[entry.Color]!,part,0);view.Commands.DrawRenderer(entry.Renderer,visible[entry.Color]!,part,0);}}}
 static void RemoveView(IntPtr key){if(!views.Remove(key,out var view))return;try{if(view.Camera!=null)view.Camera.RemoveCommandBuffer(CameraEvent.BeforeImageEffects,view.Commands);}catch{}view.Commands.Dispose();}
 static void DropViews(){foreach(var key in views.Keys.ToArray())RemoveView(key);}
 internal static void SampleVisibility(IReadOnlyList<Player> players,Camera? camera){
  if(!visibilityLabels.Value||!RaidClock.Active||camera==null||players.Count==0)return;
  try{
   int frame=Time.frameCount;if(visibilityFrame==frame)return;
   visibilityFrame=frame;visibilityActorsThisFrame=0;
   if(environmentMask==0)environmentMask=LayerMask.GetMask("HighPolyCollider","Terrain","LowPolyCollider");
   if(environmentMask==0)return;
   var origin=camera.transform.position;float now=Time.unscaledTime;
   Span<Vector3> points=stackalloc Vector3[3];
   for(int idx=0;idx<players.Count&&visibilityActorsThisFrame<4;idx++){
    var actor=players[idx];if(actor==null||actor.HealthController?.IsAlive!=true)continue;
    var actorPos=actor.Position;
    if((actorPos-origin).sqrMagnitude>220f*220f)continue;
    if(visibility.TryGetValue(actor.Pointer,out var cached)&&cached.Id==actor.ProfileId&&now<cached.Time)continue;
    visibilityActorsThisFrame++;
    var bones=actor.PlayerBones;
    points[0]=bones?.Head?.Original?.position??actorPos+Vector3.up*1.6f;
    points[1]=bones?.Spine3?.Original?.position??actorPos+Vector3.up*1.05f;
    points[2]=bones?.Pelvis?.Original?.position??actorPos+Vector3.up*.65f;
    int clear=0;
    for(int i=0;i<3;i++){
     var delta=points[i]-origin;float distance=delta.magnitude;
     if(distance<.1f||!Physics.Raycast(origin,delta/Math.Max(.001f,distance),Math.Max(0,distance-.08f),environmentMask,QueryTriggerInteraction.Ignore))clear++;
    }
    string tag=clear==3?" · 直视":clear==0?" · 遮挡":" · 部分遮挡";
    float jitter=(unchecked((int)actor.Pointer.ToInt64())&7)*.035f;
    visibility[actor.Pointer]=(actor.ProfileId,now+.3f+jitter,tag);
   }
  }catch{}
 }
 internal static string VisibilityTag(Player actor,Camera camera){
  if(!visibilityLabels.Value||!RaidClock.Active)return "";
  return visibility.TryGetValue(actor.Pointer,out var cached)&&cached.Id==actor.ProfileId?cached.Label:"";
 }
 internal static void Clear(){active=false;DropViews();DropLayers();meshes.Clear();rendererCache.Clear();tintedActors.Clear();kinds.Clear();FikaTeams.Reset();visibility.Clear();visibilityFrame=-1;visibilityActorsThisFrame=environmentMask=0;nextScan=nextLayers=0;}
 internal static void Dispose(){Clear();for(int i=0;i<visible.Length;i++){if(visible[i]!=null)UnityEngine.Object.Destroy(visible[i]);if(hidden[i]!=null)UnityEngine.Object.Destroy(hidden[i]);visible[i]=hidden[i]=null;}}
}
