using System;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using LocalSpt.WorldEditing;
using UnityEngine;
using UnityEngine.Rendering;
using Shortcut=BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 internal static bool ContainerBuilding=>containerBuilding;
 static ConfigEntry<Shortcut>? containerBuildKey;
 static ConfigEntry<bool>? containerFloating,containerThroughGeometry,containerTransparentPreview,containerSurfaceSnap;
 static float containerDistance=4,nextBuildHighlight;
 static bool containerBuilding,containerValid,containerGrid,placeContainerPressed;
 static string specialBuildKind="",lastSpecialBuildKind="";
 static Quaternion specialBuildRotation=Quaternion.identity;
 static string containerTemplate="",containerMode="server",containerInvalid="";
 static float containerYaw,containerPitch,containerRoll;static int containerAxis=1;
 static Quaternion BuildRotation=>Quaternion.Euler(containerPitch,containerYaw,containerRoll);
 static GameObject? containerGhost,containerImageObject;static Camera? containerCamera;static RenderTexture? containerImage;
 static string containerImageTemplate="";static IntPtr containerImageSource;
 static PlacementPreviewMaterials? containerGhostMaterials;
 static PlacementSurfaceSnap? containerSnapGeometry;
 static Vector3 containerPosition,containerBoundsOffset,containerBoundsExtents;
 static Quaternion containerRotation,containerBoundsRotation;
 static bool containerBoundsReady;
 static Il2CppStructArray<RaycastHit> buildHits=new(64);
 static Il2CppReferenceArray<Collider> buildOverlaps=new(64);
 static readonly string[] containerAxes=["X","Y","Z"];
 static void InitializeContainerBuild(){
  containerFloating=FeatureConfig.Bind("63. 场景编辑","Floating container placement","容器 / 特殊道具浮空放置",true,
   "开启时容器跟随准星，可调整远近和高度。关闭时将底部贴合地面。");
  containerThroughGeometry=FeatureConfig.Bind("63. 场景编辑","Allow overlapping container placement","容器 / 特殊道具允许穿模",true,
   "允许容器与墙壁、地面或其他物体重叠。浮空放置时可穿墙定位，预览仍然可见。");
  containerTransparentPreview=FeatureConfig.Bind("63. 场景编辑","Textured transparent placement preview","放置预览使用半透明",true,
   "保留容器与特殊道具的贴图和原色，降低放置预览的不透明度。关闭后使用绿 / 红上色；能否放置仍以落点检查和文字状态为准。");
  containerSurfaceSnap=FeatureConfig.Bind("63. 场景编辑","Surface snapping placement","容器 / 特殊道具表面吸附",true,
   "浮空放置时吸附距离范围内准星指向的地面、墙面或容器表面，保留当前旋转。放置时按 V 切换；X 单独切换网格吸附。");
  containerBuildKey=FeatureConfig.Bind("63. 场景编辑","Container placement shortcut","容器 / 特殊道具连续放置热键",new Shortcut(KeyCode.F7),
   "编辑模式下按一次进入、再按一次退出。右键放置，左键删除准星处容器，滚轮调距离，Alt + 滚轮旋转，Esc 取消。");
 }
 static void BeginContainerBuild(){
  lastSpecialBuildKind="";
  if(containerTemplate.Length==0){createContainer=true;BeginCreate();return;}var current=Current();ContainerLootAvailability.Read(current);if(containerMode=="server"&&!ContainerLootAvailability.Allows(current,containerTemplate))containerMode="empty";if(containerMode=="custom")LootOptions("custom").Validate();
  var source=ContainerScene.Prototype(Current(),containerTemplate)??throw new ArgumentException("请先在容器目录加载此模型。");
  StopContainerBuild();ClearSelection();CloseDialog();altCursor=false;SyncCursor();
  containerGhost=ContainerScene.Visual(source);
  StartPlacementGhost();
 }
 static void StartPlacementGhost(){
  try{containerGhostMaterials=new(containerGhost!,containerTransparentPreview!.Value);containerSnapGeometry=new(containerGhost!.transform);}
  catch{StopContainerBuild();throw;}
  containerBuilding=true;shortcutFrame=Time.frameCount;Current().MainPlayer.HandsController?.TryCast<Player.FirearmController>()?.SetTriggerPressed(false);
 }
 static void StopContainerBuild(){
  containerBuilding=containerValid=placeContainerPressed=containerBoundsReady=false;
  nextBuildHighlight=0;
  EditorTargetHighlight.Clear();
  if(containerGhost!=null){containerGhost.SetActive(false);UnityEngine.Object.Destroy(containerGhost);}
  containerGhost=null;specialBuildKind="";specialBuildRotation=Quaternion.identity;
  containerGhostMaterials?.Dispose();containerGhostMaterials=null;shortcutFrame=Time.frameCount;
  containerSnapGeometry=null;
 }
 static bool ContainerBuildInput(GameWorld current){
  if(containerBuildKey!=null&&(dialog is "" or "context")&&!moving&&!dragging&&!RaidChat.InputBlocked&&!FloatingStatus.Capturing&&!DirectorStage.FreeActive&&(!Cursor.visible||cursorOwned)&&ShortcutBindings.Take(containerBuildKey,true)){
   shortcutFrame=Time.frameCount;if(containerBuilding)StopContainerBuild();else if(lastSpecialBuildKind.Length>0)BeginSpecialBuild(lastSpecialBuildKind);else BeginContainerBuild();return true;
  }
  if(!containerBuilding)return false;
  if(Cursor.visible||DirectorStage.FreeActive){StopContainerBuild();return true;}
  float step=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)?1:15;
  if(Input.GetKeyDown(KeyCode.Q))containerYaw=ContainerBuildRules.Yaw(containerYaw-step);
  if(Input.GetKeyDown(KeyCode.E))containerYaw=ContainerBuildRules.Yaw(containerYaw+step);
  if(Input.GetKeyDown(KeyCode.R))containerAxis=(containerAxis+1)%3;
  float wheel=Input.mouseScrollDelta.y;
  if(wheel!=0){
   if(containerFloating!.Value&&!AltDown){
    bool fine=step==1||Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);
    containerDistance=EditorItemRules.Distance(containerDistance,fine?wheel*.125f:wheel);
   }else{
    float delta=wheel*step;
    if(containerAxis==0)containerPitch=ContainerBuildRules.Yaw(containerPitch+delta);
    else if(containerAxis==2)containerRoll=ContainerBuildRules.Yaw(containerRoll+delta);
    else containerYaw=ContainerBuildRules.Yaw(containerYaw+delta);
   }
  }
  if(Input.GetKeyDown(KeyCode.PageUp))containerPitch=ContainerBuildRules.Yaw(containerPitch-step);if(Input.GetKeyDown(KeyCode.PageDown))containerPitch=ContainerBuildRules.Yaw(containerPitch+step);
  if(Input.GetKeyDown(KeyCode.Home))containerPitch=containerYaw=containerRoll=0;
  if(Input.GetKeyDown(KeyCode.X))containerGrid=!containerGrid;
  if(Input.GetKeyDown(KeyCode.V))containerSurfaceSnap!.Value=!containerSurfaceSnap.Value;
  if(Time.frameCount<=shortcutFrame||gate.Blocked)return true;
  if(Input.GetMouseButtonDown(0)){
   var ray=PointerRay(false);if(specialBuildKind.Length>0){DeleteSpecialAtRay(current,ray);return true;}var target=ContainerAtRay(current,ray,20);
   if(target!=null){ContainerScene.Remove(current,target);containerStatus="已删除容器。";}else FeatureToasts.Show("准星处没有可删除的容器。");
  }
  placeContainerPressed=Input.GetMouseButtonDown(1);
  return true;
 }
 internal static void LateContainerBuild(){
  if(!containerBuilding)return;
  var current=Singleton<GameWorld>.Instance;
  if(!Active||current==null||current.Pointer!=world||InterfaceMenu.Open||RaidChat.Open||Cursor.visible||
   DirectorStage.FreeActive||!Application.isFocused){StopContainerBuild();return;}
  bool place=placeContainerPressed;placeContainerPressed=false;
  try{
   var ray=PointerRay(false);
   UpdateContainerGhost(current,ray);
   if(place){
    if(!containerValid)FeatureToasts.Show(containerInvalid);
    else if(specialBuildKind.Length>0)Run(()=>PlaceSpecialBuild(containerPosition,containerRotation));
    else Run(()=>QueueContainer(containerTemplate,containerPosition,containerRotation,false,LootOptions(containerMode),null,null));
   }
   if(Time.unscaledTime>=nextBuildHighlight){
    nextBuildHighlight=Time.unscaledTime+.12f;
    EditorTargetHighlight.Tick(current,ray,20);
   }
  }catch(Exception error){StopContainerBuild();notice=error.Message;Plugin.Self.Log.LogWarning("Container placement: "+error);FeatureToasts.Show(notice);}
 }
 static LootableContainer? ContainerAtRay(GameWorld current,Ray ray,float range){
  var surface=CrosshairProbe.Read(current,current.MainPlayer,ray,range);float nearest=surface.State==CrosshairState.Empty?range:surface.Distance+.025f;LootableContainer? result=null;
  foreach(var c in ContainerScene.Read(current))foreach(var collider in ContainerScene.Root(c).GetComponentsInChildren<Collider>(true))if(collider!=null&&collider.enabled&&collider.gameObject.activeInHierarchy&&collider.Raycast(ray,out var hit,nearest)){nearest=hit.distance;result=c;}
  return result;
 }
 static RaycastHit? ContainerSurface(GameWorld current,Ray ray,float range){
  int count;
  while((count=Physics.RaycastNonAlloc(ray,buildHits,range,~0,QueryTriggerInteraction.Collide))>=buildHits.Length)
   buildHits=new(checked(buildHits.Length*2));
  RaycastHit? contact=null;
  float nearest=range;
  for(int i=0;i<count;i++){
   var hit=buildHits[i];
   if(hit.distance>nearest||hit.collider==null||CrosshairProbe.LocalCollider(current,current.MainPlayer,hit.collider))continue;
   if(hit.collider.isTrigger&&hit.collider.GetComponentInParent<LootableContainer>()==null)continue;
   nearest=hit.distance;contact=hit;
  }
  return contact;
 }
 static void UpdateContainerGhost(GameWorld current,Ray ray){
  containerValid=false;
  containerInvalid="请瞄准 20 米内的平坦地面。";
  if(containerGhost==null)return;
  bool floating=containerFloating!.Value,through=containerThroughGeometry!.Value;
  bool snapEnabled=containerSurfaceSnap!.Value;
  var contact=floating&&through&&!snapEnabled?null:ContainerSurface(current,ray,floating?containerDistance:20);
  bool snapped=floating&&snapEnabled&&contact.HasValue;
  bool visible=floating||contact!=null;
  if(containerGhost.activeSelf!=visible)containerGhost.SetActive(visible);
  if(!visible)return;

  float depth=contact.HasValue?Math.Min(containerDistance,Math.Max(.5f,contact.Value.distance-.15f)):containerDistance;
  var placement=snapped?contact!.Value.point:floating?ray.GetPoint(depth):contact!.Value.point;
  if(containerGrid&&snapped)placement=PlacementSurfaceSnap.GridContact(placement,contact!.Value.normal,.25f);
  else if(containerGrid){
   placement.x=ContainerBuildRules.Snap(placement.x,.25f);placement.z=ContainerBuildRules.Snap(placement.z,.25f);
   if(floating)placement.y=ContainerBuildRules.Snap(placement.y,.25f);
  }
  bool supported=floating;
  Collider? support=null;
  if(!floating&&ContainerSurface(current,new Ray(placement+Vector3.up*.3f,Vector3.down),.7f) is {} ground){
   placement.y=ground.point.y;support=ground.collider;
   supported=ground.normal.y>=.85f&&contact!.Value.normal.y>=.85f;
  }

  var root=containerGhost.transform;
  var rotation=BuildRotation*specialBuildRotation;
  if(snapped){placement=containerSnapGeometry!.Position(placement,contact!.Value.normal,rotation);support=contact.Value.collider;}
  if(!floating||!through){
   if(!containerBoundsReady||containerBoundsRotation!=rotation){
    root.SetPositionAndRotation(placement,rotation);
    var bounds=ContainerScene.Bounds(root);
    containerBoundsOffset=bounds.center-placement;containerBoundsExtents=bounds.extents;
    containerBoundsRotation=rotation;containerBoundsReady=true;
   }
   if(!floating)placement.y+=containerBoundsExtents.y-containerBoundsOffset.y+.015f;
  }
  root.SetPositionAndRotation(placement,rotation);
  containerPosition=placement;containerRotation=rotation;
  containerValid=supported;
  if(!supported)containerInvalid="落点不够平坦，或网格吸附后没有支撑面。";
  else if(!through){
   var extents=new Vector3(Math.Max(.02f,containerBoundsExtents.x-.04f),Math.Max(.02f,containerBoundsExtents.y-.04f),Math.Max(.02f,containerBoundsExtents.z-.04f));
   int count;
   while((count=Physics.OverlapBoxNonAlloc(placement+containerBoundsOffset,extents,buildOverlaps,Quaternion.identity,~0,QueryTriggerInteraction.Ignore))>=buildOverlaps.Length)
    buildOverlaps=new(checked(buildOverlaps.Length*2));
   for(int i=0;i<count;i++){
    var collider=buildOverlaps[i];
    buildOverlaps[i]=null!;
    if(collider!=null&&collider.Pointer!=support?.Pointer)containerValid=false;
   }
   if(!containerValid)containerInvalid="空间不足：请避开墙体、人物或其他容器。";
  }
  containerGhostMaterials?.Update(through,containerValid);
 }
 static void DrawContainerBuild(){
  using var uiScale=UiScale.Begin();
  if(AltDown)DrawPlacementRotationAxes();
  DrawEditorCrosshair();float w=Math.Min(680,Screen.width-24);var box=new Rect((Screen.width-w)/2,Math.Max(12,Screen.height-166),w,150);InterfaceMenu.Panel(box);
  bool floating=containerFloating!.Value;
  string mode=I18n.Text(floating?"自由放置":"地面放置")+(floating?$" · {containerDistance:0.00} m":"");
  string collision=I18n.Text(containerThroughGeometry!.Value?"允许穿模":"避开碰撞")+" · "+I18n.Text("表面吸附")+" "+I18n.Text(containerSurfaceSnap!.Value?"开启":"关闭");
  InterfaceMenu.Label(new(box.x+14,box.y+8,w-28,26),mode+" · "+collision+" · "+(specialBuildKind.Length>0?SpecialPropLibrary.Name(specialBuildKind):ItemSpawner.TemplateName(containerTemplate)),InterfaceMenu.Accent,16);
  InterfaceMenu.Label(new(box.x+14,box.y+38,w-28,24),containerValid?I18n.Text("可放置")+
   $" · X {containerPitch:0}° / Y {containerYaw:0}° / Z {containerRoll:0}° · "+I18n.Text("当前轴")+" "+containerAxes[containerAxis]+
   " · "+I18n.Text("网格")+" "+(containerGrid?"0.25m":I18n.Text("关闭")):containerInvalid,containerValid?new Color(.3f,1,.65f):new Color(1,.5f,.4f),12);
  string wheel=I18n.Text(floating?"滚轮调距离 · Alt + 滚轮旋转":"滚轮旋转");
  string buttons=I18n.Text("右键放置 · 左键删除 · Q/E 左右旋转 · PgUp/PgDn 上下旋转");
  string options=I18n.Text("R 切换旋转轴 · Shift 精调 · Home 归零 · X 网格 · V 表面吸附 · Alt 显示旋转轴");
  InterfaceMenu.Paragraph(new(box.x+14,box.y+68,w-28,72),buttons+"\n"+wheel+" · "+options+" · "+
   ShortcutBindings.Label(containerBuildKey!.Value)+" / Esc "+I18n.Text("退出")+"\n"+containerStatus,null,12);
 }
 static void ClearContainerPreview(){
  if(containerImageObject!=null)UnityEngine.Object.Destroy(containerImageObject);containerImageObject=null;
  if(containerCamera!=null)UnityEngine.Object.Destroy(containerCamera.gameObject);containerCamera=null;
  if(containerImage!=null){containerImage.Release();UnityEngine.Object.Destroy(containerImage);}containerImage=null;containerImageTemplate="";containerImageSource=IntPtr.Zero;
 }
 static void ContainerThumbnail(LootableContainer source,string template){
  if(containerImageTemplate==template&&containerImageSource==source.Pointer&&containerImage!=null)return;
  ClearContainerPreview();containerImageTemplate=template;containerImageSource=source.Pointer;
  containerImageObject=ContainerScene.Visual(source);containerImageObject.transform.SetPositionAndRotation(new Vector3(0,-10000,0),Quaternion.Euler(0,25,0));
  foreach(var t in containerImageObject.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
  containerImage=new RenderTexture(384,256,16);containerImage.Create();
  var go=new GameObject("Assistant container thumbnail camera");go.hideFlags=HideFlags.HideAndDontSave;containerCamera=go.AddComponent<Camera>();containerCamera.enabled=false;containerCamera.cullingMask=1<<31;containerCamera.clearFlags=CameraClearFlags.SolidColor;containerCamera.backgroundColor=new Color(.04f,.055f,.07f);containerCamera.targetTexture=containerImage;containerCamera.nearClipPlane=.01f;
  var b=ContainerScene.Bounds(containerImageObject.transform);float size=Math.Max(.2f,b.extents.magnitude);containerCamera.transform.position=b.center+new Vector3(1,.65f,1).normalized*size*3;containerCamera.transform.LookAt(b.center);containerCamera.farClipPlane=size*8;containerCamera.fieldOfView=40;
  var light=go.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.3f;light.cullingMask=1<<31;go.transform.LookAt(b.center);
  // Only preview meshes are enabled for this explicit render.
  try{containerCamera.Render();}finally{containerImageObject.SetActive(false);light.enabled=false;}
 }

 static void DrawContainerCatalog(Rect viewport){
  DrawContainerCatalogContent(viewport);
 }
 static void DrawContainerCatalogContent(Rect rect){
  float x=rect.x,y=rect.y,w=rect.width;if(InterfaceMenu.Button(new(x,y,w,30),"← 返回 AI / 物品 / 容器 / 特殊分类")){createContainer=false;return;}y+=40;
  query=InterfaceMenu.Field(new(x,y,w,30),query);y+=40;
  var current=Current();ContainerLootAvailability.Read(current);var catalog=ContainerScene.Catalog.Where(d=>query.Length==0||(d.Name+d.Code+d.Id).Contains(query,StringComparison.OrdinalIgnoreCase)).ToArray();
  float listHeight=Math.Clamp((rect.height-300)*.55f,80,300);scroll=GUI.BeginScrollView(new(x,y,w,listHeight),scroll,new Rect(0,0,w-22,catalog.Length*40));
  try{for(int i=Math.Max(0,(int)(scroll.y/40)-1);i<Math.Min(catalog.Length,(int)((scroll.y+listHeight)/40)+2);i++){var entry=catalog[i];bool available=ContainerScene.Prototype(current,entry.Id)!=null;bool loadable=ContainerLibrary.Available(entry.Id);if(InterfaceMenu.Button(new(0,i*40,w-28,32),(available?"● ":loadable?"↓ ":"○ ")+entry.Name,entry.Id==containerTemplate)){containerTemplate=entry.Id;ClearContainerPreview();if(!available&&loadable)Run(()=>ContainerLibrary.Request(entry.Id));}}}finally{GUI.EndScrollView();}y+=listHeight+10;
  var source=ContainerScene.Prototype(current,containerTemplate);float previewHeight=Math.Max(68,Math.Min(128,rect.yMax-y-210)),previewWidth=Math.Min(192,w*.34f);
  if(source!=null){if(Event.current.type==EventType.Repaint)ContainerThumbnail(source,containerTemplate);if(containerImage!=null)GUI.DrawTexture(new(x,y,previewWidth,previewHeight),containerImage,ScaleMode.ScaleToFit);}
  InterfaceMenu.Paragraph(new(x+previewWidth+12,y,w-previewWidth-12,previewHeight),(containerTemplate.Length==0?"请选择容器。":ItemSpawner.TemplateName(containerTemplate)+"\n"+containerTemplate+"\n")+(source!=null?"模型可用；预览为实际网格。"+(containerTemplate=="578f87b7245977356274f2cd"?"四个抽屉独立生成库存，整柜编辑。":""):ContainerLibrary.Status(containerTemplate)),null,12);y+=previewHeight+8;
  if(source==null&&ContainerLibrary.Available(containerTemplate)){bool enabled=GUI.enabled;GUI.enabled=enabled&&!ContainerLibrary.Busy;if(InterfaceMenu.Button(new(x,y,w,30),"加载所选跨地图模型"))Run(()=>ContainerLibrary.Request(containerTemplate));GUI.enabled=enabled;y+=38;}
  string[] modes={"server","empty","custom"};string[] names={"当前服务端配置","空容器","自定义物资"};
  bool serverAvailable=ContainerLootAvailability.Allows(current,containerTemplate);if(!serverAvailable&&containerMode=="server")containerMode="empty";
  float modeWidth=(w-12)/3;bool wasEnabled=GUI.enabled;for(int i=0;i<3;i++){GUI.enabled=wasEnabled&&(i!=0||serverAvailable);if(InterfaceMenu.Button(new(x+i*(modeWidth+6),y,modeWidth,30),names[i]+(i==0&&!serverAvailable?"（不可用）":""),containerMode==modes[i]))containerMode=modes[i];}GUI.enabled=wasEnabled;y+=38;
  if(!serverAvailable){InterfaceMenu.Paragraph(new(x,y,w,36),ContainerLootAvailability.Reason(current,containerTemplate),null,11);y+=40;}
  bool old=GUI.enabled;GUI.enabled=old&&source!=null;
  if(InterfaceMenu.Button(new(x,y,w,34),"进入连续放置 · "+ShortcutBindings.Label(containerBuildKey!.Value)))Run(()=>{if(containerMode=="custom")LootOptions("custom").Validate();BeginContainerBuild();});
  GUI.enabled=old;y+=40;
  if(containerMode=="custom"&&InterfaceMenu.Button(new(x,y,w,30),"选择容器物资"))OpenContainerLoot();
 }
}
