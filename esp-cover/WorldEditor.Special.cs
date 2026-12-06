using EFT;
using EFT.GameTriggers;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 const string SpecialPrefix="Assistant placed special ";
 static bool createSpecial;
 static IntPtr specialWorld;
 static Vector2 specialScroll;
 static readonly List<GameObject> specialProps=[];
 static void ResetSpecial(){specialProps.Clear();specialWorld=IntPtr.Zero;specialScroll=Vector2.zero;}
 static void DiscoverSpecial(){
  var world=Current();if(specialWorld==world.Pointer)return;
  specialWorld=world.Pointer;specialProps.Clear();
  foreach(var handler in UnityEngine.Object.FindObjectsOfType<HandlerExplosion>(true))if(handler.name.StartsWith(SpecialPrefix,StringComparison.Ordinal))specialProps.Add(handler.gameObject);
 }
 static void RequireSpecial(GameObject? target=null){
  RequireMineEditing();if(specialWorld!=Current().Pointer)throw new ArgumentException("特殊道具已离开当前战局。");
  if(target!=null&&(!specialProps.Any(p=>p!=null&&p.Pointer==target.Pointer)||target.GetComponent<HandlerExplosion>()?._isDone!=false))throw new ArgumentException("道具已爆炸或删除。");
 }
 static void PlaceSpecial(string kind,Vector3 position,Quaternion rotation){
  DiscoverSpecial();RequireSpecial();
  if(!SpecialPropLibrary.TryGet(kind,out var model,out var native)){FeatureToasts.Show(SpecialPropLibrary.Status);return;}
  var staging=new GameObject("Assistant special staging");staging.SetActive(false);GameObject? clone=null;
  try{
   clone=UnityEngine.Object.Instantiate(model!,staging.transform);clone.name=SpecialPrefix+kind;clone.SetActive(false);
   clone.transform.SetPositionAndRotation(position,rotation);clone.transform.SetParent(null,true);
   // Extracted meshes keep their native materials and collision geometry.
   SpecialPropLibrary.Bind(clone,native);specialProps.Add(clone);SpecialPropLibrary.Active(clone,true);ContainerRendering.Created(clone.transform);
   var placed=clone;IntPtr owner=specialWorld;
   PushUndo("放置"+SpecialPropLibrary.Name(kind),()=>{if(Current().Pointer!=owner)throw new ArgumentException("已离开原战局。");RequireSpecial(placed);SpecialPropLibrary.Active(placed,false);});
  }catch{if(clone!=null)UnityEngine.Object.Destroy(clone);throw;}finally{UnityEngine.Object.Destroy(staging);}
 }
 static void OpenSpecial(){createSpecial=true;createContainer=false;createAi=false;createItemSample=null;BeginCreate();}
 static void DrawSpecial(Rect rect){
  DiscoverSpecial();float y=rect.y;
  foreach(string kind in new[]{"claymore","oxygen","oxygen-orange","extinguisher"}){
   string label=kind=="claymore"?"阔剑":SpecialPropLibrary.Name(kind);
   if(InterfaceMenu.Button(new(rect.x,y,rect.width,36),"连续放置"+label))Run(()=>{BeginSpecialBuild(kind);});y+=46;
  }
  InterfaceMenu.Paragraph(new(rect.x,y,rect.width,48),operationError.Length>0?operationError:SpecialPropLibrary.Status.Length>0?SpecialPropLibrary.Status:"右键连续放置，左键删除，滚轮调距离，Alt + 滚轮旋转，F7 / Esc 退出。与容器共用浮空、穿模与网格设置；Ctrl+Z 撤销。",InterfaceMenu.Accent,12);y+=58;
  InterfaceMenu.Label(new(rect.x,y,rect.width,28),"本局已放置的特殊道具");y+=34;
  var placed=specialProps.Where(p=>p!=null&&p.activeInHierarchy&&p.GetComponent<HandlerExplosion>()?._isDone==false).ToArray();
  var view=new Rect(rect.x,y,rect.width,Math.Max(40,rect.yMax-y));specialScroll=GUI.BeginScrollView(view,specialScroll,new Rect(0,0,rect.width-22,placed.Length*72f));
  try{var rows=VisibleListRows.At(specialScroll.y,view.height,72,placed.Length);for(int i=rows.First;i<rows.End;i++){
   var obj=placed[i];string kind=obj.name[SpecialPrefix.Length..];float top=i*72f,w=rect.width-28;
   InterfaceMenu.Label(new(0,top,w,26),SpecialPropLibrary.Name(kind)+" · "+obj.transform.position.ToString("F1"),null,12);
   if(InterfaceMenu.Button(new(0,top+30,w/3-6,30),"移至放置点"))Run(()=>{RequireSpecial(obj);var before=obj.transform.position;IntPtr owner=specialWorld;obj.transform.position=point;PushUndo("移动特殊道具",()=>{if(Current().Pointer!=owner)throw new ArgumentException("已离开原战局。");RequireSpecial(obj);obj.transform.position=before;});CompleteOperation();});
   if(InterfaceMenu.Button(new(w/3,top+30,w/3-6,30),"旋转 15°"))Run(()=>{RequireSpecial(obj);var before=obj.transform.rotation;IntPtr owner=specialWorld;obj.transform.rotation=before*Quaternion.Euler(0,15,0);PushUndo("旋转特殊道具",()=>{if(Current().Pointer!=owner)throw new ArgumentException("已离开原战局。");RequireSpecial(obj);obj.transform.rotation=before;});});
   if(InterfaceMenu.Button(new(w*2/3,top+30,w/3-6,30),"删除"))Run(()=>{RequireSpecial(obj);IntPtr owner=specialWorld;SpecialPropLibrary.Active(obj,false);PushUndo("删除特殊道具",()=>{if(Current().Pointer!=owner||obj==null)throw new ArgumentException("已离开原战局。");SpecialPropLibrary.Active(obj,true);});});
  }}finally{GUI.EndScrollView();}
 }
}
