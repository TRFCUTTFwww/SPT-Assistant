using BepInEx.Configuration;
using EFT;
using EFT.UI;
using EFT.UI.Matchmaker;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace LocalSpt5Esp;

internal static class MatchmakingTextControl {
 sealed record Option(string Label,ConfigEntry<string> Entry);
 sealed class LabelState(TMP_Text label) {
  internal readonly TMP_Text Label=label;
  internal readonly bool Rich=label.richText;
  internal string Original=label.text,Written="";
 }
 static readonly Dictionary<EMatchingStage,Option> stages=[];
 static readonly Dictionary<string,Option> countdown=new(StringComparer.Ordinal);
 static readonly Dictionary<IntPtr,LabelState> labels=[];
 static readonly Dictionary<IntPtr,MatchmakerTimeHasCome> screens=[];
 static readonly Dictionary<IntPtr,MatchingProgressView> progress=[];
 static readonly Dictionary<IntPtr,MatchmakerFinalCountdown> countdowns=[];
 static Option mode=null!,preparation=null!;
 static readonly Dictionary<IntPtr,TMP_Text> preparationLabels=[];
 static readonly Type[] preparationTypes=[typeof(MatchMakerSideSelectionScreen),typeof(MatchMakerSelectionLocationScreen),typeof(MatchmakerMapPointsScreen),typeof(MatchmakerOfflineRaidScreen),typeof(MatchmakerInsuranceScreen),typeof(MatchMakerAcceptScreen)];
 static bool dirty,discover;
 static float nextPreparation;
 static Vector2 scroll;
 static readonly Dictionary<ConfigEntry<string>,string> drafts=[];

 internal static void Initialize(Plugin plugin){
  CountdownVisualControl.Initialize();
  Option Bind(string key,string label){var entry=FeatureConfig.Bind("24. Interface",key,label,"","留空使用游戏原文。");entry.SettingChanged+=Changed;return new(label,entry);}
  mode=Bind("Matchmaking mode text","匹配顶部模式文字（PVE 区域）");
  preparation=Bind("Matchmaking preparation mode text","选图至开始前的区域文字");
  countdown["GET READY!"]=Bind("Matchmaking countdown ready text","十秒倒计时 · 做好准备");
  countdown["Deploying in:"]=Bind("Matchmaking countdown deploying text","十秒倒计时 · 部署提示");
  countdown["The Time has Come"]=Bind("Matchmaking countdown title text","十秒倒计时 · 入场标题");
  countdown["DEPLOYING ON LOCATION"]=Bind("Matchmaking countdown location text","十秒倒计时 · 部署地点标题");
  foreach(var stage in Enum.GetValues<EMatchingStage>())
   stages[stage]=Bind("Matchmaking stage "+stage+" text",StageName(stage));
  void Patch(Type type,string method,string postfix,Type[]? args=null)=>plugin.Patches.Patch(AccessTools.Method(type,method,args),postfix:new HarmonyMethod(typeof(MatchmakingTextControl),postfix));
  Patch(typeof(MatchmakerTimeHasCome),nameof(MatchmakerTimeHasCome.Show),nameof(Shown),[typeof(MatchmakerTimeHasCome.TimeHasComeScreenController)]);
  Patch(typeof(MatchingProgressView),nameof(MatchingProgressView.UpdateStatus),nameof(ProgressUpdated));
  Patch(typeof(MatchmakerFinalCountdown),nameof(MatchmakerFinalCountdown.Show),nameof(CountdownShown),[typeof(MatchmakerFinalCountdown.FinalCountdownScreenController)]);
  Patch(typeof(MatchmakerFinalCountdown),nameof(MatchmakerFinalCountdown.Show),nameof(CountdownShown),[typeof(Profile),typeof(Il2CppSystem.DateTime)]);
  Patch(typeof(LocalizedText),nameof(LocalizedText.UpdateLocale),nameof(LocaleUpdated));
  foreach(var type in preparationTypes)foreach(var method in type.GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.DeclaredOnly).Where(m=>m.Name=="Show"))
   plugin.Patches.Patch(method,postfix:new HarmonyMethod(typeof(MatchmakingTextControl),nameof(PreparationShown)));
  dirty=discover=true;
 }
 static void Changed(object? sender,EventArgs args)=>dirty=true;
 static string Localize(string key)=>LocalizationExtensions.Localized(key,EStringCase.None);
 static string StageName(EMatchingStage stage)=>Localize(MatchingStage.GetStageLocaleKey(stage));
 static bool Custom(string? value)=>!string.IsNullOrWhiteSpace(value);
 static bool Alive(UnityEngine.Object? value)=>value!=null&&value.Pointer!=IntPtr.Zero;
 static void Apply(TMP_Text? label,string value,string? original=null){
  if(!Alive(label))return;
  if(!labels.TryGetValue(label!.Pointer,out var state)){
   if(!Custom(value))return;
   labels[label.Pointer]=state=new(label);
  }
  if(original!=null)state.Original=original;
  else if(label.text!=state.Written)state.Original=label.text;
  if(Custom(value)){label.richText=false;if(label.text!=value)label.text=value;state.Written=value;}
  else {if(label.text==state.Written)label.text=state.Original;label.richText=state.Rich;labels.Remove(label.Pointer);}
 }
 static void Shown(MatchmakerTimeHasCome __instance,MatchmakerTimeHasCome.TimeHasComeScreenController __0){
  CountdownVisualControl.Loading(__instance);screens[__instance.Pointer]=__instance;
  Apply(__instance._subCaption,mode.Entry.Value,Localize("EGameMode/"+__0.Session.GameMode));
 }
 static TMP_Text? PreparationLabel(Component view)=>view.TryCast<MatchMakerSideSelectionScreen>()?._subCaption??view.TryCast<MatchMakerSelectionLocationScreen>()?._subCaption??view.TryCast<MatchmakerMapPointsScreen>()?._subCaption??view.TryCast<MatchmakerOfflineRaidScreen>()?._subCaption??view.TryCast<MatchmakerInsuranceScreen>()?._subCaption??view.TryCast<MatchMakerAcceptScreen>()?._subCaption;
 static void PreparationShown(Component __instance){var label=PreparationLabel(__instance);if(!Alive(label))return;preparationLabels[label!.Pointer]=label;Apply(label,preparation.Entry.Value);}
 static void ProgressUpdated(MatchingProgressView __instance){
  progress[__instance.Pointer]=__instance;
  var state=__instance._matchingProgress;
  if(state!=null&&stages.TryGetValue(state.CurrentStage,out var option)&&
   (Custom(option.Entry.Value)||__instance._stageTitle!=null&&labels.ContainsKey(__instance._stageTitle.Pointer)))Apply(__instance._stageTitle,option.Entry.Value,StageName(state.CurrentStage));
 }
 static void CountdownShown(MatchmakerFinalCountdown __instance){CountdownVisualControl.Countdown(__instance);countdowns[__instance.Pointer]=__instance;ApplyCountdown(__instance);}
 static void ApplyLocalized(LocalizedText text){
  if(!countdown.TryGetValue(text.LocalizationKey,out var option)||text._labels==null)return;
  foreach(var label in text._labels)Apply(label,option.Entry.Value);
 }
 static void LocaleUpdated(LocalizedText __instance){
  if(countdown.ContainsKey(__instance.LocalizationKey)&&Alive(__instance.GetComponentInParent<MatchmakerFinalCountdown>(true)))ApplyLocalized(__instance);
 }
 static void ApplyCountdown(MatchmakerFinalCountdown view){
  foreach(var text in view.GetComponentsInChildren<LocalizedText>(true))ApplyLocalized(text);
  // Some countdown prefab variants contain plain TMP labels instead of LocalizedText.
  foreach(var label in view.GetComponentsInChildren<TMP_Text>(true)){
   if(label.Pointer==view._time?.Pointer||labels.ContainsKey(label.Pointer)||Alive(label.GetComponentInParent<PlayerNamePanel>(true)))continue;
   foreach(var pair in countdown)if(string.Equals(label.text,Localize(pair.Key),StringComparison.OrdinalIgnoreCase)){Apply(label,pair.Value.Entry.Value);break;}
  }
 }
 internal static void Tick(){
  CountdownVisualControl.Tick();
  if(!dirty){
   // Preparation screens can finish an asynchronous Show after its postfix.
   if(!Custom(preparation.Entry.Value)||Time.unscaledTime<nextPreparation)return;
   nextPreparation=Time.unscaledTime+.2f;
   foreach(var id in preparationLabels.Keys.ToArray()){var label=preparationLabels[id];if(!Alive(label)){preparationLabels.Remove(id);continue;}if(label.gameObject.activeInHierarchy&&label.text!=preparation.Entry.Value)Apply(label,preparation.Entry.Value);}
   return;
  }dirty=false;
  if(discover){discover=false;foreach(var type in preparationTypes)foreach(var view in UnityEngine.Object.FindObjectsOfType(Il2CppInterop.Runtime.Il2CppType.From(type),true))if(view.TryCast<Component>() is {} component)PreparationShown(component);foreach(var view in UnityEngine.Object.FindObjectsOfType<MatchmakerTimeHasCome>(true))screens[view.Pointer]=view;foreach(var view in UnityEngine.Object.FindObjectsOfType<MatchingProgressView>(true))progress[view.Pointer]=view;foreach(var view in UnityEngine.Object.FindObjectsOfType<MatchmakerFinalCountdown>(true))countdowns[view.Pointer]=view;}
  foreach(var id in preparationLabels.Keys.ToArray()){var label=preparationLabels[id];if(!Alive(label)){preparationLabels.Remove(id);continue;}Apply(label,preparation.Entry.Value);}
  foreach(var id in screens.Keys.ToArray()){var screen=screens[id];if(!Alive(screen)){screens.Remove(id);continue;}Apply(screen._subCaption,mode.Entry.Value);}
  foreach(var id in progress.Keys.ToArray()){var view=progress[id];if(!Alive(view)){progress.Remove(id);continue;}ProgressUpdated(view);}
  // Restore tracked text first so plain-label prefab variants can be matched again.
  foreach(var state in labels.Values.ToArray())if(Alive(state.Label)&&Alive(state.Label.GetComponentInParent<MatchmakerFinalCountdown>(true)))Apply(state.Label,"");
  foreach(var id in countdowns.Keys.ToArray()){var view=countdowns[id];if(!Alive(view)){countdowns.Remove(id);continue;}ApplyCountdown(view);}
  foreach(var id in labels.Keys.ToArray())if(!Alive(labels[id].Label))labels.Remove(id);
 }
 internal static void Draw(Rect content){
  float width=Math.Max(1,content.width-24),height=370+(2+countdown.Count+stages.Count)*94;
  scroll=GUI.BeginScrollView(content,scroll,new Rect(0,0,width,height));
  try{
   InterfaceMenu.Label(new(0,0,width,30),"匹配界面文字",InterfaceMenu.Accent,19);
   InterfaceMenu.Paragraph(new(0,36,width,48),"每项独立保存，留空使用游戏原文。进度百分比、耗时和倒计时数字由游戏正常更新。",null,12);
   float y=96;Row(preparation,width,ref y);Row(mode,width,ref y);
   InterfaceMenu.Label(new(0,y,width,28),"进入战局倒计时",InterfaceMenu.Accent,16);y+=40;
   CountdownVisualControl.Draw(width,ref y);
   foreach(var option in countdown.Values)Row(option,width,ref y);
   InterfaceMenu.Label(new(0,y,width,28),"进度条各阶段文字",InterfaceMenu.Accent,16);y+=40;
   foreach(var pair in stages)Row(pair.Value with{Label=StageName(pair.Key)},width,ref y);
  }finally{GUI.EndScrollView();}
 }
 static void Row(Option option,float width,ref float y){
  InterfaceMenu.Label(new(0,y,width,26),option.Label,null,13);
  string draft=drafts.GetValueOrDefault(option.Entry,option.Entry.Value);
  draft=InterfaceMenu.Field(new(0,y+32,Math.Max(1,width-184),32),draft);drafts[option.Entry]=draft;
  if(InterfaceMenu.Button(new(width-174,y+32,72,32),"应用"))option.Entry.Value=draft;
  if(InterfaceMenu.Button(new(width-94,y+32,94,32),"恢复原始")){option.Entry.Value="";drafts.Remove(option.Entry);dirty=true;}
  y+=94;
 }
 internal static void Shutdown(){
  CountdownVisualControl.Shutdown();
  foreach(var state in labels.Values)if(Alive(state.Label)){if(state.Label.text==state.Written)state.Label.text=state.Original;state.Label.richText=state.Rich;}
  foreach(var option in stages.Values.Concat(countdown.Values).Append(mode).Append(preparation))option.Entry.SettingChanged-=Changed;
  labels.Clear();screens.Clear();preparationLabels.Clear();progress.Clear();countdowns.Clear();stages.Clear();countdown.Clear();drafts.Clear();dirty=false;
 }
}
