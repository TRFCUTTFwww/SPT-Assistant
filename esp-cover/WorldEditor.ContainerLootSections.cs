using System;
using System.Collections.Generic;
using System.Linq;
using LocalSpt.WorldEditing;
using UnityEngine;

namespace LocalSpt5Esp;

internal static partial class WorldEditor {
 sealed record ContainerLootSection(ContainerScene.Reference Reference,string Label,ContainerLootDraft Draft);
 static readonly List<ContainerLootSection> containerLootSections=new();
 static readonly Dictionary<(IntPtr Pointer,string Id),ContainerLootDraft> containerSectionDrafts=new();
 static int containerLootSectionIndex;
 static Vector2 containerSectionScroll;
 static int containerHoveredSection=-1;

 static void OpenContainerLootSections(){
  CloseContainerLootSections();containerSectionScroll=Vector2.zero;
  if(selectedContainers.Count==0)return;
  var current=Current();var seen=new HashSet<IntPtr>();int number=0;
  foreach(var reference in selectedContainers){
   var selected=reference.Resolve();var root=ContainerScene.Root(selected);
   var members=ContainerScene.Group(selected).OrderByDescending(c=>root.InverseTransformPoint(c.transform.position).y)
    .ThenBy(c=>root.InverseTransformPoint(c.transform.position).x).ThenBy(c=>root.InverseTransformPoint(c.transform.position).z).ToArray();
   number++;
   for(int i=0;i<members.Length;i++){
    var member=members[i];if(!seen.Add(member.Pointer))continue;
    var key=(member.Pointer,member.Id);
    if(!containerSectionDrafts.TryGetValue(key,out var draft))containerSectionDrafts.Add(key,draft=containerDefaultLoot.Clone());
    string label=selectedContainers.Count==1?$"分区 {i+1}":$"容器 {number} · 分区 {i+1}";
    containerLootSections.Add(new(new(current,member),label,draft));
   }
  }
  if(containerLootSections.Count==0)throw new ArgumentException("没有可编辑的容器分区。");
  SelectContainerLootSection(0);
 }

 static void SelectContainerLootSection(int index){
  GUI.FocusControl(null);containerLootSectionIndex=index;containerLootDraft=containerLootSections[index].Draft;
  containerChoiceScroll=Vector2.zero;operationError="";
  if(containerChoices.Any(c=>c.Weight!=1))containerShowWeights=true;
 }
 static void CloseContainerLootSections(){CancelContainerLootPreview();EditorTargetHighlight.Clear();containerLootSections.Clear();containerLootSectionIndex=0;containerHoveredSection=-1;containerLootDraft=containerDefaultLoot;}
 static void ResetContainerLootSections(){CloseContainerLootSections();containerSectionDrafts.Clear();}

 static bool DrawContainerLootSections(Rect rect){
  float tabWidth=containerLootSections.Any(s=>s.Label.StartsWith("容器 ",StringComparison.Ordinal))?192:128;
  var view=new Rect(rect.x,rect.y,rect.width,44);
  var mouse=Event.current.mousePosition;containerHoveredSection=view.Contains(mouse)?Math.Clamp((int)((mouse.x-view.x+containerSectionScroll.x)/tabWidth),0,containerLootSections.Count-1):-1;
  containerSectionScroll=GUI.BeginScrollView(view,containerSectionScroll,new Rect(0,0,containerLootSections.Count*tabWidth,26));
  int next=-1;
  try{
   var visible=VisibleListRows.At(containerSectionScroll.x,view.width,tabWidth,containerLootSections.Count);
   for(int i=visible.First;i<visible.End;i++)if(ContainerLootButton(new(i*tabWidth,0,tabWidth-6,26),containerLootSections[i].Label,true,i==containerLootSectionIndex))next=i;
  }finally{GUI.EndScrollView();}
  if(next>=0&&next!=containerLootSectionIndex){SelectContainerLootSection(next);return true;}
  InterfaceMenu.Label(new(rect.x,rect.y+48,rect.width*.5f,30),containerLootSections[containerLootSectionIndex].Label,InterfaceMenu.Accent,13);
  if(ContainerLootButton(new(rect.x+rect.width*.5f,rect.y+48,rect.width*.5f,30),"当前配置复制到全部分区",ContainerLootInputError(out _).Length==0)){
   foreach(var section in containerLootSections)section.Draft.CopyFrom(containerLootDraft);
   operationError="";GUI.FocusControl(null);
  }
  return false;
 }

 static void RegenerateContainerLootSections(bool all){
  BeginContainerLootPreview(all);
 }
 static void HighlightContainerLootSection(){
  if(containerLootSections.Count==0){EditorTargetHighlight.Clear();return;}
  int index=containerHoveredSection>=0?containerHoveredSection:containerLootSectionIndex;
  try{EditorTargetHighlight.Focus(containerLootSections[index].Reference.Resolve().gameObject);}catch{EditorTargetHighlight.Clear();}
 }
}
