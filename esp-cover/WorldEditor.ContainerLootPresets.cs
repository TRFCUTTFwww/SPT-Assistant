using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 sealed record ContainerRecipePreset(string Name,ContainerLootRecipe[] Sections);
 static readonly List<ContainerRecipePreset> containerRecipePresets=new();
 static bool containerPresetsLoaded;
 static string containerPresetName="",containerPresetStatus="";
 static Vector2 containerPresetScroll;
 static string ContainerRecipePath=>Path.Combine(BepInEx.Paths.PluginPath,"LocalSpt5ESP","container-loot-presets.json");
 static ContainerLootDraft[] ContainerRecipeDrafts()=>containerLootSections.Count>0?containerLootSections.Select(s=>s.Draft).ToArray():new[]{containerDefaultLoot};
 static void LoadContainerRecipePresets(){if(containerPresetsLoaded)return;var loaded=PresetStorage.Load<ContainerRecipePreset>(ContainerRecipePath);foreach(var preset in loaded){if(preset.Sections==null||preset.Sections.Length==0||string.IsNullOrWhiteSpace(preset.Name))throw new ArgumentException("物资预设文件无效，原文件已保留。");foreach(var r in preset.Sections)r.Validate();}containerRecipePresets.Clear();containerRecipePresets.AddRange(loaded);containerPresetsLoaded=true;}
 static void SaveContainerRecipePreset(){
  LoadContainerRecipePresets();string name=containerPresetName.Trim();if(name.Length==0)throw new ArgumentException("请填写预设名称。");
  var entry=new ContainerRecipePreset(name,ContainerRecipeDrafts().Select(d=>d.Recipe()).ToArray());
  int at=containerRecipePresets.FindIndex(p=>p.Name==name);var next=containerRecipePresets.ToList();if(at<0)next.Add(entry);else next[at]=entry;
  PresetStorage.Save(ContainerRecipePath,next);containerRecipePresets.Clear();containerRecipePresets.AddRange(next);containerPresetStatus="已保存整组分区配置，可跨战局复用。";
 }
 static void DrawContainerLootPresets(Rect rect){
  try{LoadContainerRecipePresets();}catch(Exception error){InterfaceMenu.Paragraph(rect,error.Message,containerInputWarning,13);return;}
  float x=rect.x,y=rect.y,w=rect.width;containerPresetName=InterfaceMenu.Field(new(x,y,w,32),containerPresetName);y+=40;
  if(ContainerLootButton(new(x,y,w,32),"保存／覆盖同名整柜预设"))Run(SaveContainerRecipePreset);y+=42;
  InterfaceMenu.Paragraph(new(x,y,w,40),containerPresetStatus.Length>0?containerPresetStatus:"保存当前所选全部分区；载入时分区数量必须一致。",null,13);y+=46;
  var view=new Rect(x,y,w,Math.Max(30,rect.yMax-y));containerPresetScroll=GUI.BeginScrollView(view,containerPresetScroll,new Rect(0,0,w-22,containerRecipePresets.Count*76f));
  try{
   var visible=VisibleListRows.At(containerPresetScroll.y,view.height,76,containerRecipePresets.Count);
   foreach(var preset in containerRecipePresets.Skip(visible.First).Take(visible.End-visible.First).ToArray()){
    int i=containerRecipePresets.IndexOf(preset);float cy=i*76,cw=w-28;
    InterfaceMenu.Paragraph(new(0,cy,cw,30),$"物资预设：{preset.Name} · {preset.Sections.Length} 个分区" ,InterfaceMenu.Accent,13);
    if(ContainerLootButton(new(0,cy+34,(cw-8)/2,30),"载入整柜预设"))Run(()=>{var drafts=ContainerRecipeDrafts();if(drafts.Length!=preset.Sections.Length)throw new ArgumentException("预设与当前选择的分区数量不同，请选择相同数量的分区。");foreach(var recipe in preset.Sections)recipe.Validate();CancelContainerLootPreview();for(int n=0;n<drafts.Length;n++)drafts[n].Restore(preset.Sections[n]);containerPresetStatus="预设已载入；生成前可继续调整各分区。";});
    if(ContainerLootButton(new((cw+8)/2,cy+34,(cw-8)/2,30),"删除此物资预设"))Run(()=>{var next=containerRecipePresets.Where(p=>!ReferenceEquals(p,preset)).ToList();PresetStorage.Save(ContainerRecipePath,next);containerRecipePresets.Clear();containerRecipePresets.AddRange(next);});
   }
  }finally{GUI.EndScrollView();}
 }
}
