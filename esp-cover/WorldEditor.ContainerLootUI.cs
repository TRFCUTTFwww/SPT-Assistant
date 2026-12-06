using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace LocalSpt5Esp;

internal static partial class WorldEditor {
 static Vector2 containerSearchScroll,containerChoiceScroll;
 static bool containerShowWeights,containerShowChosen;
 static int containerLootPage;
 static Vector2 containerRulesScroll;
 static string? containerSearchSnapshot;
 static float containerSearchRefresh;
 static (string Id,string Name)[] containerSearchResults=Array.Empty<(string,string)>();
 static Dictionary<string,string> containerWeightDrafts=>containerLootDraft.Weights;
 static readonly Dictionary<string,string> containerChoiceNames=new(StringComparer.Ordinal);
 static readonly Color containerInputWarning=new(1,.65f,.4f);

 static void OpenContainerLoot(){
  OpenContainerLootSections();
  operationError="";
  containerSearchSnapshot=null;
  containerSearchScroll=containerChoiceScroll=Vector2.zero;
  containerShowChosen=false;
  containerLootPage=0;
  if(containerChoices.Any(c=>c.Weight!=1))containerShowWeights=true;
  foreach(var choice in containerChoices){
   containerWeightDrafts.TryAdd(choice.Template,choice.Weight.ToString(CultureInfo.InvariantCulture));
   containerChoiceNames[choice.Template]=ItemSpawner.TemplateName(choice.Template);
  }
  Modal("container-loot");
 }

 static bool ContainerLootButton(Rect rect,string text,bool available=true,bool selected=false){
  bool enabled=GUI.enabled;
  GUI.enabled=enabled&&available;
  try{return InterfaceMenu.Button(rect,text,selected);}
  finally{GUI.enabled=enabled;}
 }

 static bool TryContainerWeight(string text,out double weight)=>ContainerLootDraft.TryWeight(text,out weight);
 static string ContainerLootInputError(out int rolls)=>containerLootDraft.Error(out rolls);

 static void SetContainerRolls(int value){
  containerRolls=Math.Max(0,value).ToString(CultureInfo.InvariantCulture);
  operationError="";
  GUI.FocusControl(null);
 }

 static void DrawContainerLoot(Rect rect){
  float x=rect.x,y=rect.y,w=rect.width;
  bool editing=containerLootSections.Count>0,separate=containerLootSections.Count>1;
  InterfaceMenu.Paragraph(new(x,y,w,36),editing
   ?$"已选 {selectedContainers.Count} 个容器，共 {containerLootSections.Count} 个分区；可分别配置与生成。"
   :"为新容器选择物资，完成后返回容器目录。",null,13);
  y+=42;
  if(separate){if(DrawContainerLootSections(new(x,y,w,82)))return;y+=88;}
  string[] pages={"物品池","随机类型","生成规则","整柜预设","生成预览"};float tab=(w-24)/pages.Length;
  for(int i=0;i<pages.Length;i++)if(ContainerLootButton(new(x+i*(tab+6),y,tab,32),pages[i],true,containerLootPage==i)){containerLootPage=i;GUI.FocusControl(null);}
  y+=42;
  float bottom=rect.yMax-92;
  var body=new Rect(x,y,w,Math.Max(30,bottom-y));
  if(containerLootPage==1)DrawContainerRandomTypes(body);
  else if(containerLootPage==2)DrawContainerLootRules(body);
  else if(containerLootPage==3)DrawContainerLootPresets(body);
  else if(containerLootPage==4)DrawContainerLootPreview(body);
  else if(w>=860){
   float left=(w-16)*.44f;
   DrawContainerLootSearch(new(x,y,left,bottom-y));
   DrawContainerLootChoices(new(x+left+16,y,w-left-16,bottom-y));
  }else{
   float tabWidth=(w-8)/2;
   if(ContainerLootButton(new(x,y,tabWidth,32),"1  搜索添加",true,!containerShowChosen)){containerShowChosen=false;GUI.FocusControl(null);}
   if(ContainerLootButton(new(x+tabWidth+8,y,tabWidth,32),$"2  已选物品 · {containerChoices.Count}",true,containerShowChosen)){containerShowChosen=true;GUI.FocusControl(null);}
   y+=40;
   if(containerShowChosen)DrawContainerLootChoices(new(x,y,w,bottom-y));
   else DrawContainerLootSearch(new(x,y,w,bottom-y));
  }

  string error=ContainerLootInputError(out int rolls);
  string summary=operationError.Length>0?operationError:error.Length>0?error:$"{I18n.Text(containerLootDraft.RandomTypes?"随机类型":"已选物品")} · {I18n.Text("随机抽取次数")} {rolls} · "+I18n.Text(containerLootDraft.Supplement?"保留全部原物品，只补充空位":"替换物资（按保护设置保留物品）");
  InterfaceMenu.Paragraph(new(x,rect.yMax-82,w,40),summary,error.Length>0||operationError.Length>0||rolls==0?containerInputWarning:InterfaceMenu.Accent,13);
  string apply=editing?"预览当前分区":"完成配置并返回";
  float applyWidth=separate?(w-10)/2:w;
  if(editing&&containerLootPage==4&&containerPreviews.Count>0){
   if(ContainerLootButton(new(x,rect.yMax-36,(w-10)/2,36),"应用本次预览结果",ContainerPreviewReady,true))Run(ApplyContainerLootPreview);
   if(ContainerLootButton(new(x+(w+10)/2,rect.yMax-36,(w-10)/2,36),containerPreviewBusy?"取消预览":"重新抽取本次范围"))Run(()=>{if(containerPreviewBusy)CancelContainerLootPreview();else BeginContainerLootPreview(containerPreviewAll);});
   return;
  }
  if(ContainerLootButton(new(x,rect.yMax-36,applyWidth,36),apply,error.Length==0&&!containerPreviewBusy,true))Run(()=>{
   if(editing)RegenerateContainerLootSections(false);
   else{LootOptions("custom").Validate();createContainer=true;containerMode="custom";Modal("create");}
  });
  if(separate&&ContainerLootButton(new(x+applyWidth+10,rect.yMax-36,applyWidth,36),"预览全部分区（各自配置）",!containerPreviewBusy))Run(()=>RegenerateContainerLootSections(true));
 }

 static void DrawContainerLootSearch(Rect rect){
  InterfaceMenu.Surface(rect,new Color(1,1,1,.025f),8);
  float x=rect.x+12,y=rect.y+8,w=rect.width-24;
  InterfaceMenu.Label(new(x,y,w,26),"1  搜索物品 · 名称 / ID",InterfaceMenu.Accent,15);
  y+=32;
  GUI.SetNextControlName("ContainerLootSearch");
  containerLootQuery=InterfaceMenu.Field(new(x,y,w-64,32),containerLootQuery);
  if(ContainerLootButton(new(x+w-58,y,58,32),"清除",containerLootQuery.Length>0)){containerLootQuery="";GUI.FocusControl("ContainerLootSearch");}
  if(containerSearchSnapshot!=containerLootQuery||Time.realtimeSinceStartup>=containerSearchRefresh){
   if(containerSearchSnapshot!=containerLootQuery)containerSearchScroll=Vector2.zero;
   containerSearchSnapshot=containerLootQuery;
   containerSearchRefresh=Time.realtimeSinceStartup+2;
   containerSearchResults=ItemSpawner.FindTemplates(containerLootQuery).ToArray();
  }
  y+=40;
  var view=new Rect(x,y,w,Math.Max(30,rect.yMax-y-34));
  int shown=containerSearchResults.Length;
  if(shown==0){InterfaceMenu.Paragraph(view,"没有找到物品，请换个名称或输入物品 ID。",null,13);return;}
  var chosen=containerChoices.Select(c=>c.Template).ToHashSet(StringComparer.Ordinal);
  containerSearchScroll=GUI.BeginScrollView(view,containerSearchScroll,new Rect(0,0,w-20,shown*60f));
  var visible=VisibleListRows.At(containerSearchScroll.y,view.height,60,shown);
  try{
   for(int i=visible.First;i<visible.End;i++){
    var item=containerSearchResults[i];float cy=i*60,cw=w-24;
    bool added=chosen.Contains(item.Id);
    InterfaceMenu.Paragraph(new(0,cy,cw-74,48),item.Name,null,13);
    if(ContainerLootButton(new(cw-68,cy+6,68,32),added?"已添加":"添加",!added,added)){
     containerChoices.Add(new(){Template=item.Id});containerWeightDrafts[item.Id]="1";containerChoiceNames[item.Id]=item.Name;
     chosen.Add(item.Id);operationError="";GUI.FocusControl(null);
     containerChoiceScroll=new(0,float.MaxValue);
    }
   }
  }finally{GUI.EndScrollView();}
  InterfaceMenu.Label(new(x,rect.yMax-28,w,24),$"找到 {shown} 项 · 点击添加",null,12);
 }

 static void DrawContainerLootChoices(Rect rect){
  InterfaceMenu.Surface(rect,new Color(1,1,1,.025f),8);
  float x=rect.x+12,y=rect.y+8,w=rect.width-24;
  InterfaceMenu.Label(new(x,y,w,26),$"2  已选物品 · {containerChoices.Count}",InterfaceMenu.Accent,15);
  y+=32;
  if(ContainerLootButton(new(x,y,w-106,32),containerShowWeights?"收起概率设置":"调整出现概率",true,containerShowWeights)){
   containerShowWeights=!containerShowWeights;containerChoiceScroll=Vector2.zero;GUI.FocusControl(null);
  }
  if(ContainerLootButton(new(x+w-100,y,100,32),"移除全部",containerChoices.Count>0)){
   containerChoices.Clear();containerWeightDrafts.Clear();containerChoiceNames.Clear();containerChoiceScroll=Vector2.zero;operationError="";GUI.FocusControl(null);
  }
  y+=40;
  if(containerShowWeights){
   InterfaceMenu.Label(new(x,y,w-106,28),"权重越大越常见；2 是 1 的两倍。",null,12);
   if(ContainerLootButton(new(x+w-100,y,100,28),"全部等概率",containerChoices.Count>0)){
    foreach(var choice in containerChoices){choice.Weight=1;containerWeightDrafts[choice.Template]="1";}
    operationError="";GUI.FocusControl(null);
   }
   y+=34;
  }
  var view=new Rect(x,y,w,Math.Max(30,rect.yMax-y-46));
  if(containerChoices.Count==0){InterfaceMenu.Paragraph(view,"还没有添加物品。\n在“搜索添加”中找到物品，再点“添加”。",null,13);return;}
  float rowHeight=containerShowWeights?154:118;
  var randomChoices=containerChoices.Where(c=>!containerLootDraft.Amount(c.Template).Fixed).ToArray();
  double scale=randomChoices.Select(c=>c.Weight).DefaultIfEmpty(1).Max(),total=randomChoices.Sum(c=>c.Weight/scale);
  bool valid=containerChoices.All(c=>TryContainerWeight(containerWeightDrafts.GetValueOrDefault(c.Template,c.Weight.ToString(CultureInfo.InvariantCulture)),out _));
  containerChoiceScroll=GUI.BeginScrollView(view,containerChoiceScroll,new Rect(0,0,w-20,containerChoices.Count*rowHeight));
  var visible=VisibleListRows.At(containerChoiceScroll.y,view.height,rowHeight,containerChoices.Count);
  var selected=containerChoices.GetRange(visible.First,visible.End-visible.First);
  try{
   int index=visible.First;
   foreach(var choice in selected){
    float cy=index++*rowHeight,cw=w-24;
    if(!containerChoiceNames.TryGetValue(choice.Template,out string? name))containerChoiceNames[choice.Template]=name=ItemSpawner.TemplateName(choice.Template);
    InterfaceMenu.Paragraph(new(0,cy,cw-74,48),name,null,13);
    if(ContainerLootButton(new(cw-68,cy+6,68,32),"移除")){
     containerChoices.Remove(choice);containerWeightDrafts.Remove(choice.Template);containerChoiceNames.Remove(choice.Template);operationError="";GUI.FocusControl(null);continue;
    }
    var amount=containerLootDraft.Amount(choice.Template);
    if(ContainerLootButton(new(0,cy+48,cw,28),amount.Fixed?"✓ 必出物品（仍受容量限制）":"○ 随机候选",true,amount.Fixed))amount.Fixed=!amount.Fixed;
    InterfaceMenu.Label(new(0,cy+80,46,30),"数量",null,12);
    GUI.SetNextControlName("ContainerLootMin_"+choice.Template);amount.Minimum=InterfaceMenu.Field(new(48,cy+80,(cw-76)/2,30),amount.Minimum);
    InterfaceMenu.Label(new(48+(cw-76)/2,cy+80,24,30),"～",null,12);
    GUI.SetNextControlName("ContainerLootMax_"+choice.Template);amount.Maximum=InterfaceMenu.Field(new(72+(cw-76)/2,cy+80,(cw-76)/2,30),amount.Maximum);
    if(containerShowWeights){
     InterfaceMenu.Label(new(0,cy+116,40,30),"权重",null,12);
     string draft=containerWeightDrafts.GetValueOrDefault(choice.Template,choice.Weight.ToString(CultureInfo.InvariantCulture));
     GUI.SetNextControlName("ContainerLootWeight_"+choice.Template);
     string next=InterfaceMenu.Field(new(44,cy+116,86,30),draft);
     if(next!=draft){containerWeightDrafts[choice.Template]=next;operationError="";}
     bool parsed=TryContainerWeight(next,out double weight);
     if(parsed)choice.Weight=weight;
     string chance=amount.Fixed?"必出项不参与随机权重":parsed?(valid&&total>0?$"单次抽中约 {100*(choice.Weight/scale)/total:0.##}%":"请修正无效权重"):"请输入有效正数";
     InterfaceMenu.Label(new(138,cy+116,cw-138,30),chance,parsed?null:containerInputWarning,12);
    }
   }
  }finally{GUI.EndScrollView();}
  bool equal=containerChoices.Count<2||containerChoices.All(c=>c.Weight==containerChoices[0].Weight);
  InterfaceMenu.Paragraph(new(x,rect.yMax-40,w,36),containerShowWeights?"概率为每次抽取的占比，实际物资仍受容器容量限制。":equal?"已选物品按相同概率抽取，可展开调整。":"已设置不同的出现概率，可展开查看或调整。",null,12);
 }
}
