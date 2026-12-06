using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 sealed class ContainerPreviewPart {
  internal readonly ContainerLootSection Section;
  internal readonly string Template,Revision,RootId,RecipeJson;
  internal readonly ContainerLootBuild Build;
  internal (string Name,int Count,string Grid,int X,int Y,int Cells)[] Rows=Array.Empty<(string,int,string,int,int,int)>();
  internal ContainerPreviewPart(ContainerLootSection section){
   Section=section;var target=section.Reference.Resolve();ContainerScene.RequireIdle(target);
   var source=target.ItemOwner?.RootItem??throw new ArgumentException("容器库存尚未就绪。");
   Template=ContainerScene.Template(target);RootId=source.Id.ToString();Revision=ContainerInventoryRules.Revision(CaptureItem(source).Json);
   var recipe=section.Draft.Recipe();RecipeJson=System.Text.Json.JsonSerializer.Serialize(recipe);Build=new(Template,recipe,source);
  }
 }
 static readonly List<ContainerPreviewPart> containerPreviews=new();
 static int containerPreviewIndex;
 static bool containerPreviewBusy,containerPreviewAll;
 static string containerPreviewStatus="";
 static Vector2 containerPreviewScroll;
 static void CancelContainerLootPreview(){foreach(var p in containerPreviews)p.Build.Dispose();containerPreviews.Clear();containerPreviewIndex=0;containerPreviewBusy=false;containerPreviewStatus="";}
 static void BeginContainerLootPreview(bool all){
  _=Current();if(containerJobs.Count>0||containerJob!=null)throw new ArgumentException("请等待已排队的容器操作完成。");
  var sections=all?containerLootSections.ToArray():new[]{containerLootSections[containerLootSectionIndex]};
  foreach(var section in sections){try{section.Draft.Recipe();ContainerScene.RequireIdle(section.Reference.Resolve());}catch(ArgumentException error){throw new ArgumentException(I18n.Text(section.Label)+"："+error.Message);}}
  CancelContainerLootPreview();
  try{foreach(var section in sections)containerPreviews.Add(new(section));}
  catch{CancelContainerLootPreview();throw;}
  containerPreviewAll=all;containerPreviewBusy=true;containerLootPage=4;containerPreviewScroll=Vector2.zero;
 }
 static void TickContainerLootPreview(){
  if(!containerPreviewBusy)return;
  try{
   if(!Active||dialog!="container-loot"){CancelContainerLootPreview();return;}
   var part=containerPreviews[containerPreviewIndex];part.Section.Reference.Resolve();part.Build.Tick();
   containerPreviewStatus=$"正在生成预览 {containerPreviewIndex+1}/{containerPreviews.Count} · {part.Build.Added}";
   if(!part.Build.Ready)return;
   var rows=new List<(string,int,string,int,int,int)>();var storage=part.Build.Root!.TryCast<CompoundItem>();
   if(storage?.Grids!=null)foreach(var grid in storage.Grids)foreach(var item in grid.Items){var at=grid.GetItemLocation(item);var size=item.CalculateCellSize();rows.Add((LootDisplay.ItemName(item,false),item.StackObjectsCount,grid.ID,at.x,at.y,checked(size.X*size.Y)));}
   part.Rows=rows.ToArray();containerPreviewIndex++;
   if(containerPreviewIndex==containerPreviews.Count){containerPreviewBusy=false;containerPreviewStatus="预览已完成；应用将使用这些物品，不会再次随机。";}
  }catch(Exception error){containerPreviewBusy=false;containerPreviewStatus=operationError=error.GetBaseException().Message;}
 }
 static bool ContainerPreviewReady=>containerPreviews.Count>0&&!containerPreviewBusy&&containerPreviews.All(p=>p.Build.Ready);
 static void ApplyContainerLootPreview(){
  if(!ContainerPreviewReady)throw new ArgumentException("请先完成物资预览。");
  var current=Current();if(containerJobs.Count>0||containerJob!=null)throw new ArgumentException("请等待已排队的容器操作完成。");
  foreach(var part in containerPreviews){var target=part.Section.Reference.Resolve();ContainerScene.RequireIdle(target);if(ContainerInventoryRules.Revision(CaptureItem(target.ItemOwner.RootItem).Json)!=part.Revision)throw new ArgumentException("预览后原库存发生变化，请重新预览。");if(System.Text.Json.JsonSerializer.Serialize(part.Section.Draft.Recipe())!=part.RecipeJson)throw new ArgumentException("物资配置已修改，请重新预览。");}
  var player=current.MainPlayer;
  foreach(var part in containerPreviews)containerJobs.Enqueue(new(current.Pointer,player.Pointer,player.ProfileId,current.LocationId,part.Template,Vector3.zero,Quaternion.identity,false,null,null,part.Section.Reference,part.RootId,null,part.Build.Root,part.Revision));
  CompleteOperation();
 }
 static void PushContainerLootUndo(ContainerScene.Reference reference,Item previous,Item next){
  string expected=ContainerInventoryRules.Revision(CaptureItem(next).Json);
  PushUndo("容器物资重刷",()=>{
   var current=Current();if(containerJob!=null||containerJobs.Count>0)throw new ArgumentException("请等待容器队列完成后撤销。");
   var target=reference.Resolve();ContainerScene.RequireIdle(target);
   if(ContainerInventoryRules.Revision(CaptureItem(target.ItemOwner.RootItem).Json)!=expected)throw new ArgumentException("重刷后的物品已改变或被转移，无法恢复此次库存。");
   ContainerScene.Replace(current,target,previous);
  });
 }
 static void DrawContainerLootPreview(Rect rect){
  InterfaceMenu.Paragraph(new(rect.x,rect.y,rect.width,42),containerPreviewStatus.Length>0?containerPreviewStatus:"点击底部按钮预览当前分区或全部分区。",InterfaceMenu.Accent,13);
  var lines=new List<(string Text,bool Header)>();
  foreach(var part in containerPreviews){lines.Add(($"{I18n.Text(part.Section.Label)} · "+I18n.Text(part.Build.Status),true));foreach(var row in part.Rows)lines.Add(($"{row.Name} ×{row.Count} · {I18n.Text("占格")} {row.Cells} · {row.Grid} ({row.X}, {row.Y})",false));}
  var view=new Rect(rect.x,rect.y+48,rect.width,Math.Max(30,rect.height-48));
  containerPreviewScroll=GUI.BeginScrollView(view,containerPreviewScroll,new Rect(0,0,view.width-22,lines.Count*42f));
  try{var visible=VisibleListRows.At(containerPreviewScroll.y,view.height,42,lines.Count);for(int i=visible.First;i<visible.End;i++)InterfaceMenu.Paragraph(new(0,i*42,view.width-28,40),lines[i].Text,lines[i].Header?InterfaceMenu.Accent:null,12);}finally{GUI.EndScrollView();}
 }
}
