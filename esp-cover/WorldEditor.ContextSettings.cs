using System;
using System.Linq;
using BepInEx.Configuration;
using EFT.Interactive;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 static ConfigEntry<string> contextOrder=null!;static ConfigEntry<bool> splitMixedContext=null!;static Vector2 contextSettingsScroll;
 static void InitializeContextSettings(){
  contextOrder=FeatureConfig.Bind("63. 场景编辑","Context menu actions","右键菜单项目与顺序",EditorContextRules.Default,"在编辑模式设置中勾选、隐藏和排序；按对象类型显示适用项目。删除所有武器包含近战；A/B 仅作队伍标记。");
  splitMixedContext=FeatureConfig.Bind("63. 场景编辑","Show both actions for mixed states","混合状态显示两个按钮",true,"开启：状态不一致时同时显示两个明确操作；关闭：只显示一个按钮，先统一暂停、开启无敌或停战（A/B 则统一敌对）。状态一致时始终只显示反向操作。");
  contextOrder.Value=string.Join(",",EditorContextRules.Read(contextOrder.Value));
  var migrated=FeatureConfig.Bind("63. 场景编辑","Door menu migration","门菜单已初始化",false);if(!migrated.Value){contextOrder.Value=string.Join(",",EditorContextRules.Read(contextOrder.Value).Concat(new[]{"door-lock-toggle","door-open-toggle"}).Distinct());migrated.Value=true;}
  var poseMigrated=FeatureConfig.Bind("63. 场景编辑","Pose menu migration","姿态菜单已初始化",false);if(!poseMigrated.Value){contextOrder.Value=string.Join(",",EditorContextRules.Read(contextOrder.Value).Concat(new[]{"stand","crouch"}).Distinct());poseMigrated.Value=true;}
 }
 static void OpenContextSettings(){contextSettingsScroll=Vector2.zero;Modal("context-settings");}
 internal static void DrawContextSettings(Rect rect){
  var order=EditorContextRules.Read(contextOrder.Value);
  InterfaceMenu.Label(new(rect.x,rect.y,rect.width-130,28),"自定义右键菜单",InterfaceMenu.Accent,16);
  if(InterfaceMenu.Button(new(rect.xMax-124,rect.y,124,28),"恢复默认菜单"))contextOrder.Value=EditorContextRules.Default;

  if(InterfaceMenu.Button(new(rect.x,rect.y+38,rect.width,30),I18n.Text("混合状态显示两个按钮")+(splitMixedContext.Value?" ✓":" ○"),splitMixedContext.Value))splitMixedContext.Value=!splitMixedContext.Value;
  var rows=order.Concat(EditorContextRules.Options.Select(o=>o.Id).Except(order)).ToArray();
  var view=new Rect(rect.x,rect.y+78,rect.width,Math.Max(30,rect.height-78));contextSettingsScroll=GUI.BeginScrollView(view,contextSettingsScroll,new Rect(0,0,rect.width-22,rows.Length*50));
  try{for(int i=0;i<rows.Length;i++){
   string id=rows[i],name=EditorContextRules.Options.First(o=>o.Id==id).Name;int index=Array.IndexOf(order,id);bool on=index>=0;float y=i*50,w=rect.width-28;
   if(InterfaceMenu.WrappedButton(new(0,y,Math.Max(60,w-144),44),(on?"✓  ":"○  ")+I18n.Text(name),on))contextOrder.Value=EditorContextRules.Toggle(contextOrder.Value,id);
   bool was=GUI.enabled;
   try{GUI.enabled=was&&index>0;if(InterfaceMenu.Button(new(w-136,y,64,44),"上移"))contextOrder.Value=EditorContextRules.Move(contextOrder.Value,id,-1);GUI.enabled=was&&on&&index<order.Length-1;if(InterfaceMenu.Button(new(w-66,y,64,44),"下移"))contextOrder.Value=EditorContextRules.Move(contextOrder.Value,id,1);}finally{GUI.enabled=was;}
  }}finally{GUI.EndScrollView();}
 }
 static void ContextRemoveWeapons(){var targets=SelectedActors();AiEquipmentRemoval.RemoveWeapons(Current(),targets);notice=AiEquipmentRemoval.Status;CompleteOperation();}
 static bool ContextPaused(EFT.Player target)=>AiTestControl.IsPaused(target)||AiFreePlacement.Pinned(target)||ModelPoseLock.Locked(target)||SceneTemplates.IsStaging(target);
 static void ContextTeam(int side){var current=Current();var targets=SelectedActors();foreach(var target in targets)AiActorControl.MarkEditorSide(current,target,side);FeatureToasts.Show(side==0?"已清除队伍标记。":side==1?"已标记为 A 方。":"已标记为 B 方。");CompleteOperation();}
 static void ContextPause(bool value){var targets=SelectedActors();if(value){AiTestControl.SetPaused(targets,true);FeatureToasts.Show("所选 AI 已暂停");}else AiTestControl.ResumeActors(targets);CompleteOperation();}
 static void ContextPose(ScenePose pose){
  var current=Current();var targets=SelectedActors();
  foreach(var target in targets)if(ModelPoseLock.Locked(target)||SceneTemplates.IsStaging(target))throw new ArgumentException("请先解除动作锁定或等待场景载入完成。");
  var snapshot=targets.Select(target=>(Reference:new LiveActorReference(current,target),State:AiSceneDirector.CaptureEditorPose(target))).ToArray();
  void Restore(){var now=Current();var errors=AiCleanupRules.AllSteps(snapshot.Select(entry=>("AI #"+entry.Reference.Pointer,(Action)(()=>AiSceneDirector.RestoreEditorPose(now,entry.Reference.Resolve(),entry.State)))).ToArray());if(errors.Length>0)throw new ArgumentException(string.Join("；",errors));}
  try{foreach(var target in targets)AiSceneDirector.SetEditorPose(current,target,pose);}catch(Exception error){try{Restore();}catch(Exception rollback){throw new ArgumentException(error.Message+"；"+rollback.Message,error);}throw;}
  PushUndo(pose==ScenePose.Crouched?"蹲下":"站立",Restore);CompleteOperation();
 }
 static void ContextSides(bool hostile){AiActorControl.CommandEditorSides(hostile);CompleteOperation();}
 static void ContextPlayerRelation(int mode){var current=Current();foreach(var target in SelectedActors())AiActorControl.CommandRelations(current,target,mode,null);FeatureToasts.Show(mode==0?"已恢复所选 AI 对玩家的默认关系。":mode==1?"所选 AI 已对玩家停战。":"所选 AI 已对玩家敌对。");CompleteOperation();}
 static void ContextInvincible(bool value){var current=Current();foreach(var target in SelectedActors()){var state=AiActorControl.EditorState(target);AiActorControl.ApplyEditorState(current,target,value,state.Damage);}FeatureToasts.Show(value?"所选 AI 已开启无敌。":"所选 AI 已关闭无敌。");CompleteOperation();}
 static void ContextClearEffects(){foreach(var target in SelectedActors())CharacterBuffs.ClearBirthEffects(target);FeatureToasts.Show("已清除所选 AI 可移除的异常状态。");CompleteOperation();}
 static void SetDoors(EDoorState state,bool unlockOnly=false){
  Current();
  var snapshot=selectedDoors.Select(reference=>{var door=reference.Resolve();return (reference,previous:door.DoorState,blocked:EditorDoorNavigation.Blocks(door));}).ToArray();
  foreach(var entry in snapshot)DoorReference.RequireIdle(entry.reference.Resolve());
  int applied=0;
  void Restore(){foreach(var entry in snapshot.Take(applied).Reverse())DoorReference.Set(entry.reference.Resolve(),entry.previous,entry.blocked);}
  try{
   foreach(var entry in snapshot){
    if((!unlockOnly||entry.previous==EDoorState.Locked)&&!(state==EDoorState.Shut&&!unlockOnly&&entry.previous==EDoorState.Locked))
     DoorReference.Set(entry.reference.Resolve(),state);
    applied++;
   }
  }catch{Restore();throw;}
  PushUndo(unlockOnly?"门解锁":state==EDoorState.Locked?"门上锁":state==EDoorState.Open?"打开门":state==EDoorState.Shut?"关闭门":"修改门状态",Restore);
  FeatureToasts.Show(unlockOnly?"已解锁。":state==EDoorState.Locked?"已上锁。":state==EDoorState.Open?"已打开。":state==EDoorState.Shut?"已关闭。":"已修改门状态。");CompleteOperation();
 }
}
