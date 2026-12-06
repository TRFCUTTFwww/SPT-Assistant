using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 static Vector2 scroll,settingsScroll;static string query="",lastQuery="",rename="",stack="1",yaw="0";
 static bool createAi=true,paused;static int difficulty=1;
 static (string Id,string Name)[] items=Array.Empty<(string,string)>();
 static readonly Dictionary<string,(string Max,string Current)> health=new();
 static ItemComponentEditor? componentEditor;
 internal static void DrawSettings(Rect rect){
  if(showingBlueprints){DrawBlueprints(rect,()=>showingBlueprints=false);return;}
  float topH=78;
  float btnW=Math.Max(120,(rect.width-12)/2f);
  if(InterfaceMenu.Button(new(rect.x,rect.y,btnW,32),"场景蓝图（导入 / 导出 / 恢复）"))showingBlueprints=true;
  if(InterfaceMenu.Button(new(rect.x+btnW+12,rect.y,btnW,32),CanUndo?I18n.Text("撤销：")+I18n.Text(UndoLabel):I18n.Text("撤销（暂无记录）"),CanUndo))Run(Undo);
  InterfaceMenu.Label(new(rect.x,rect.y+38,rect.width,24),notice.Length>0?notice:blueprintStatus.Length>0?blueprintStatus:"提示：编辑模式支持 Ctrl+Z 撤销移动/旋转/重命名/删除，并可导出或导入场景蓝图。",InterfaceMenu.Accent,12);
  var listRect=new Rect(rect.x,rect.y+topH,rect.width,Math.Max(120,rect.height-topH));
  var entries=new BepInEx.Configuration.ConfigEntryBase[]{enabled!,toggleEditor!,containerBuildKey!,containerFloating!,
   containerThroughGeometry!,containerTransparentPreview!,containerSurfaceSnap!,throughWallSelection!,moveInvincible!,moveIgnored!};
  settingsScroll=GUI.BeginScrollView(listRect,settingsScroll,new Rect(0,0,rect.width-22,entries.Length*96));
  try{for(int i=0;i<entries.Length;i++)InterfaceMenu.DrawEntry(entries[i],new Rect(0,i*96,rect.width-28,86));}finally{GUI.EndScrollView();}
 }
 internal static void Draw(){
  if(!Active||InterfaceMenu.Open)return;int depth=LocalSpt5Esp.UnityCompat.GetGuiDepth();bool oldEnabled=GUI.enabled;LocalSpt5Esp.UnityCompat.SetGuiDepth(-900);
  try{
   if(dialog.Length==0){if(containerBuilding){DrawContainerBuild();return;}DrawEditorCrosshair();DrawSelection();return;}
   if(dialog=="context"){DrawContext();return;}
   using var uiScale=UiScale.Begin();
   KeepCursor();GUI.enabled=oldEnabled&&Time.frameCount>dialogFrame;float w=Math.Min(dialog=="rename"?380:dialog=="container-loot"?1040:actor!=null&&dialog=="properties"?860:700,Screen.width-24),h=Math.Min(dialog=="rename"?174+(SelectionCount>1?38:0):760,Screen.height-24);var rect=new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h);InterfaceMenu.Panel(rect);float x=rect.x+18,y=rect.y+14,width=w-36;
   InterfaceMenu.Label(new Rect(x,y,width-90,30),dialog switch{"blueprints"=>"场景蓝图","context-settings"=>"自定义右键菜单","context"=>"场景编辑","create"=>"创建","rename"=>"重命名","container-rotation"=>"旋转容器","container-loot"=>"自定义容器物资",_=>"属性"},InterfaceMenu.Accent,20);
   if(InterfaceMenu.Button(new Rect(rect.xMax-94,y,76,30),"关闭")){CloseDialog();return;}y+=44;
   if(dialog is "properties" or "rename")DrawTargetNavigation(x,ref y,width);
   switch(dialog){case "blueprints":DrawBlueprints(new Rect(x,y,width,rect.yMax-y-18));break;case "container-rotation":DrawContainerRotation(new Rect(x,y,width,rect.yMax-y-18));break;case "container-loot":DrawContainerLoot(new Rect(x,y,width,rect.yMax-y-18));break;case "context-settings":DrawContextSettings(new Rect(x,y,width,rect.yMax-y-18));break;case "create":DrawCreate(new Rect(x,y,width,rect.yMax-y-18));break;case "rename":DrawRename(x,y,width);break;case "properties":DrawProperties(new Rect(x,y,width,rect.yMax-y-18));break;}
   var e=Event.current;if(e.isMouse||e.type==EventType.ScrollWheel)e.Use();
  }catch(Exception error){notice=error.Message;CloseDialog();FeatureToasts.Show(notice);}finally{LocalSpt5Esp.UnityCompat.SetGuiDepth(depth);GUI.enabled=oldEnabled;}
 }
 static void DrawEditorCrosshair(){
  if(altCursor||dragging||Cursor.visible||Event.current.type!=EventType.Repaint)return;
  float x=MathF.Round(Screen.width*.5f),y=MathF.Round(Screen.height*.5f);
  InterfaceMenu.Surface(new Rect(x-7,y-2,15,5),new Color(0,0,0,.8f),0);
  InterfaceMenu.Surface(new Rect(x-2,y-7,5,15),new Color(0,0,0,.8f),0);
  InterfaceMenu.Surface(new Rect(x-6,y,13,1),Color.white,0);
  InterfaceMenu.Surface(new Rect(x,y-6,1,13),Color.white,0);
 }
 static void DrawCreate(Rect rect){
  if(createContainer){DrawContainerCatalog(rect);return;}
  if(!createSpecial&&!createAi&&createItemSample!=null){DrawCreateItem(rect);return;}
  float half=(rect.width-30)/4;
  if(InterfaceMenu.Button(new Rect(rect.x,rect.y,half,32),"AI",createAi&&!createSpecial)){createAi=true;createContainer=createSpecial=false;query="";scroll=Vector2.zero;}
  if(InterfaceMenu.Button(new Rect(rect.x+half+10,rect.y,half,32),"物品",!createAi&&!createSpecial)){createAi=false;createContainer=createSpecial=false;query="";scroll=Vector2.zero;}
  if(InterfaceMenu.Button(new Rect(rect.x+2*(half+10),rect.y,half,32),"容器",createContainer)){createContainer=true;createSpecial=false;query="";scroll=Vector2.zero;}
  if(InterfaceMenu.Button(new Rect(rect.x+3*(half+10),rect.y,half,32),"特殊",createSpecial)){createSpecial=true;createContainer=false;query="";scroll=Vector2.zero;}
  if(createSpecial){DrawSpecial(new(rect.x,rect.y+44,rect.width,rect.height-44));return;}
  query=InterfaceMenu.Field(new Rect(rect.x,rect.y+42,rect.width,30),query);
  float top=rect.y+82;
  if(createAi){var names=new[]{"简单","普通","困难","极难"};for(int d=0;d<names.Length;d++)if(InterfaceMenu.Button(new Rect(rect.x+d*rect.width/4,top,rect.width/4-6,30),names[d],difficulty==d))difficulty=d;top+=40;
   var options=AiSpawnCatalog.Options.Where(o=>o.Enabled&&(query.Length==0||(o.Name+o.Role+o.Group).Contains(query,StringComparison.OrdinalIgnoreCase))).ToArray();var view=new Rect(rect.x,top,rect.width,Math.Max(40,rect.yMax-top-64));scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,rect.width-22,options.Length*40));for(int i=0;i<options.Length;i++){var option=options[i];if(InterfaceMenu.Button(new Rect(0,i*40,rect.width-28,32),option.Group+" · "+option.Name))Run(()=>{AiSpawnService.Enqueue(Current(),point,option,difficulty,1,new AiBirthPreset(0,100,false,false,false,0,0,Array.Empty<string>(),EBodyPart.LeftLeg,60,1),"场景编辑");CompleteOperation();});}GUI.EndScrollView();
  }else{
   if(items.Length==0||lastQuery!=query){items=ItemSpawner.FindTemplates(query).ToArray();lastQuery=query;}
   var view=new Rect(rect.x,top,rect.width,Math.Max(40,rect.yMax-top-64));scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,rect.width-22,items.Length*40f));var visible=VisibleListRows.At(scroll.y,view.height,40,items.Length);for(int i=visible.First;i<visible.End;i++){var option=items[i];if(InterfaceMenu.Button(new Rect(0,i*40,rect.width-28,32),option.Name))Run(()=>BeginCreateItem(option.Id));}GUI.EndScrollView();
  }
  InterfaceMenu.Paragraph(new Rect(rect.x,rect.yMax-60,rect.width,60),operationError.Length>0?operationError:createAi?AiSpawnService.Status:WorldItemPlacement.Status.Length>0?WorldItemPlacement.Status:"可按名称或模板 ID 搜索，滚动查看全部结果。",operationError.Length>0?new Color(1,.55f,.4f):InterfaceMenu.Accent,12);
 }
 static void DrawRename(float x,float y,float width){rename=InterfaceMenu.Field(new Rect(x,y,width,32),rename);if(InterfaceMenu.Button(new Rect(x,y+44,width,32),"应用"))Run(()=>{string name=rename.Trim();if(name.Length<1)throw new ArgumentException("请填写名称。");string previous=RenameValue;if(selectionKind==SelectionKind.Containers)ContainerScene.Rename(selectedContainers[selectionIndex].Resolve(),name);else Actor().Profile.Info.Nickname=name;PushRenameUndo(selectionKind,selectionIndex,previous);if(SelectionCount>1){notice="已应用当前对象。";FeatureToasts.Show(notice);}else CloseDialog();});}
 static void OpenProperties(){ReadProperties();Modal("properties");}
 static void ReadProperties(){
  health.Clear();componentEditor=null;ReleasePropertyEditors();
  if(actor!=null)ReadAiProperties();
  else{var item=loot!.Resolve().Item;stack=item.StackObjectsCount.ToString(CultureInfo.InvariantCulture);componentEditor=new(item,new ItemComponentParameters());}
 }
 static void DrawProperties(Rect rect){
  if(actor!=null){DrawAiProperties(rect);return;}
  var details=loot!=null?ItemSpawner.TemplateDetails(loot.Resolve().Item.TemplateId.ToString()):Array.Empty<ItemDetails.Detail>();
  float contentHeight=actor!=null?610:260+(componentEditor?.Height??0)+details.Length*26;scroll=GUI.BeginScrollView(rect,scroll,new Rect(0,0,rect.width-22,contentHeight));float y=0,w=rect.width-28;
  try{
   var item=loot!.Resolve().Item;InterfaceMenu.Paragraph(new Rect(0,y,w,66),ItemSpawner.TemplateName(item.TemplateId.ToString())+"\n"+item.Id+" · "+item.TemplateId,null,12);y+=74;
   foreach(var detail in details){InterfaceMenu.Label(new Rect(0,y,w,24),I18n.Text(detail.Label)+": "+I18n.Text(detail.Value)+" "+detail.Unit,null,12);y+=26;}
   InterfaceMenu.Label(new Rect(0,y,w,24),"堆叠数量");y+=26;stack=InterfaceMenu.Field(new Rect(0,y,w,30),stack);y+=42;GUI.BeginGroup(new Rect(0,y,w,componentEditor!.Height));componentEditor.Draw(w);GUI.EndGroup();y+=componentEditor.Height+16;
   if(InterfaceMenu.Button(new Rect(0,y,w,34),"应用"))Run(()=>{var value=loot!.Resolve().Item;int count=ItemSpawnRules.Integer(stack,1,Math.Max(1,value.StackMaxSize),"堆叠数量");var parameters=componentEditor.Read();var detached=CloneItem(CaptureItem(value));parameters.Apply(detached);parameters.Apply(value);value.StackObjectsCount=count;if(SelectionCount>1){notice="已应用当前对象。";FeatureToasts.Show(notice);}else CloseDialog();});
  }finally{GUI.EndScrollView();}
 }
}
