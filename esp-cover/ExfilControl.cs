using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.Interactive.SecretExfiltrations;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class ExfilControl {
 const string Section="14. Exfiltration";
 static ConfigEntry<bool> freeVehicle=null!,soloCoop=null!,fastExfil=null!;
 static ConfigEntry<float> fastSeconds=null!;
 static readonly HashSet<IntPtr> singleForced=new();
 static readonly HashSet<IntPtr> unlockedSecrets=new();
 static readonly Dictionary<IntPtr,(ExfiltrationPoint Point,float OriginalSeconds)> originalExfilTimes=new();
 static Vector2 scroll;
 static string filter="",notice="";
 static bool lastFast;
 static float lastFastSeconds;

 internal static bool FreeVehicleActive=>freeVehicle?.Value==true;
 internal static bool SoloCoopActive=>soloCoop?.Value==true;
 internal static bool FastExfilActive=>fastExfil?.Value==true;
 internal static bool HasSingleForced=>singleForced.Count>0;
 internal static bool HasUnlockedSecrets=>unlockedSecrets.Count>0;
 internal static bool HasForcedOrSecretOverrides=>singleForced.Count>0||unlockedSecrets.Count>0;
 internal static bool HasActiveOverrides=>FreeVehicleActive||SoloCoopActive||FastExfilActive||HasForcedOrSecretOverrides||originalExfilTimes.Count>0;
 internal static bool IsSingleForced(IntPtr pointer)=>singleForced.Contains(pointer);
 internal static bool IsSecretUnlocked(ExfiltrationPoint? point)=>point!=null&&unlockedSecrets.Contains(point.Pointer);

 internal static void Initialize(){
  freeVehicle=FeatureConfig.Bind(Section,"Free vehicle exits","付费撤离免卢布",false,"黑车等付费撤离点无需携带卢布即可直接乘车登记。");
  soloCoop=FeatureConfig.Bind(Section,"Solo coop exits","单人启用合作撤离",false,"无需阵营AI同站即可单人触发PMC/Scav合作撤离读秒。");
  fastExfil=FeatureConfig.Bind(Section,"Fast exfil enabled","自定义撤离读秒",false,"覆盖撤离点的倒计时秒数，关闭后自动恢复原值。");
  fastSeconds=FeatureConfig.Bind(Section,"Fast exfil seconds","撤离读秒时长（秒）",1f,"开启自定义撤离读秒后生效。",new AcceptableValueRange<float>(0.2f,60f));
 }

 internal static void Reset(){
  RestoreExfilTimes();
  singleForced.Clear();
  unlockedSecrets.Clear();
  lastFast=false;
  lastFastSeconds=0;
  notice="";
 }

 static void RestoreExfilTimes(){
  foreach(var pair in originalExfilTimes.Values){
   try{if(pair.Point?.Settings!=null)pair.Point.Settings.ExfiltrationTime=pair.OriginalSeconds;}catch{}
  }
  originalExfilTimes.Clear();
 }

 internal static void ApplyFastExfilTimes(IEnumerable<ExfiltrationPoint> points){
  bool fast=FastExfilActive;
  float targetSeconds=fastSeconds?.Value??1f;
  if(!fast){
   if(lastFast&&originalExfilTimes.Count>0)RestoreExfilTimes();
   lastFast=false;
   return;
  }
  lastFast=true;lastFastSeconds=targetSeconds;
  foreach(var point in points){
   var settings=point?.Settings;if(settings==null)continue;
   if(!originalExfilTimes.TryGetValue(point!.Pointer,out var saved)){
    saved=(point,settings.ExfiltrationTime);
    originalExfilTimes[point.Pointer]=saved;
   }
   settings.ExfiltrationTime=ExfilControlRules.ResolveExfiltrationTime(true,targetSeconds,saved.OriginalSeconds);
  }
 }

 static void Action(Action work){
  try{work();}
  catch(Exception e){notice=e.Message;FeatureToasts.Show(notice);Plugin.Self.Log.LogWarning("Exfil control: "+e.Message);}
 }

 static (GameWorld World,Player Player) RequireRaid(){
  var world=Singleton<GameWorld>.Instance;var player=world?.MainPlayer;
  if(!RaidClock.Active||world==null||player?.HealthController?.IsAlive!=true)
   throw new ArgumentException("请先进入战局并保持角色存活。");
  return (world,player);
 }

 static void ToggleSingleForced(ExfilDisplay.ControlRow row){
  RequireRaid();
  var pointer=row.Point.Pointer;
  if(singleForced.Remove(pointer)){
   ExfilDisplay.ReleaseSingleForced(pointer);
   notice=$"已取消单独激活：{row.Name}";
  }else{
   singleForced.Add(pointer);
   ExfilDisplay.RequestImmediateScan();
   notice=$"已单独激活撤离点：{row.Name}";
  }
  FeatureToasts.Show(notice);
 }

 static int OpenSwitchChain(Switch? sw,HashSet<IntPtr> visited){
  if(sw==null||!visited.Add(sw.Pointer))return 0;
  int opened=OpenSwitchChain(sw.PreviousSwitch,visited);
  if(sw.DoorState==EDoorState.Locked)sw.DoorState=EDoorState.Shut;
  if(sw.DoorState!=EDoorState.Open){
   sw.Interact(new InteractionResult(EInteractionType.Open));
   opened++;
  }
  return opened;
 }

 static void OpenExitSwitches(ExfilDisplay.ControlRow row){
  RequireRaid();
  var visited=new HashSet<IntPtr>();
  int count=0;
  foreach(var sw in row.Switches)count+=OpenSwitchChain(sw,visited);
  ExfilDisplay.RequestImmediateScan();
  notice=count>0?$"已远程开启「{row.Name}」关联电闸 ×{count}":$"「{row.Name}」关联电闸已是开启状态。";
  FeatureToasts.Show(notice);
 }

 static void OpenAllSwitches(){
  RequireRaid();
  var visited=new HashSet<IntPtr>();
  int count=0;
  foreach(var row in ExfilDisplay.ControlRows)foreach(var sw in row.Switches)count+=OpenSwitchChain(sw,visited);
  foreach(var sw in UnityEngine.Object.FindObjectsByType<Switch>(FindObjectsSortMode.None))
   if(sw?.ExfiltrationPoint!=null)count+=OpenSwitchChain(sw,visited);
  ExfilDisplay.RequestImmediateScan();
  notice=count>0?$"已开启全图撤离关联电闸 ×{count}":"当前地图没有待开启的撤离电闸。";
  FeatureToasts.Show(notice);
 }

 static void UnlockSecretPoint(ExfiltrationPoint rawPoint,string displayName,Player player,bool silent=false){
  var secret=rawPoint.TryCast<SecretExfiltrationPoint>()??throw new ArgumentException("该撤离点不是暗号撤离点。");
  secret.EligibleForPmc=true;
  secret.EligibleForScav=true;
  secret.ItemTransferred=true;
  unlockedSecrets.Add(secret.Pointer);
  secret.ExternalDiscoverOfPoint(false);
  var banned=CommonAssets.Scripts.Game.ExfiltrationController.Instance?.BannedPlayers?.Contains(player.RaidId)==true;
  ExfilDisplay.TryEnterIfInside(secret,player,banned);
  ExfilDisplay.RequestImmediateScan();
  if(!silent){
   notice=$"已破译并解锁暗号撤离：{displayName}";
   FeatureToasts.Show(notice);
  }
 }

 static void UnlockAllSecrets(){
  var (_,player)=RequireRaid();
  int count=0;
  foreach(var row in ExfilDisplay.ControlRows.Where(r=>r.Secret).ToArray()){
   UnlockSecretPoint(row.Point,row.Name,player,true);
   count++;
  }
  notice=count>0?$"已解锁本局全部暗号撤离点 ×{count}":"当前地图没有暗号撤离点。";
  FeatureToasts.Show(notice);
 }

 static void GiveSecretNote(ExfilDisplay.ControlRow row){
  var (_,player)=RequireRaid();
  var secret=row.Point.TryCast<SecretExfiltrationPoint>()??throw new ArgumentException("该撤离点不是暗号撤离点。");
  string tpl=secret.SecretTransferItemRequirement?.Id??"";
  if(string.IsNullOrWhiteSpace(tpl))throw new ArgumentException("该暗号撤离点没有关联暗号纸条模板。");
  var controller=player.InventoryController??throw new ArgumentException("角色库存控制器尚未就绪。");
  var equipment=player.Profile?.Inventory?.Equipment??throw new ArgumentException("角色装备栏尚未就绪。");
  var factory=Singleton<ItemFactory>.Instance??throw new ArgumentException("物品工厂尚未就绪。");
  var item=factory.CreateItem(factory.NextId.ToString(),tpl,null)??throw new ArgumentException("无法生成暗号纸条。");
  item.SpawnedInSession=true;
  ItemAddress? placed=null;
  foreach(var slotId in new[]{EquipmentSlot.Pockets,EquipmentSlot.TacticalVest,EquipmentSlot.Backpack,EquipmentSlot.SecuredContainer}){
   var container=equipment.GetSlot(slotId)?.ContainedItem?.TryCast<CompoundItem>();
   if(container?.Grids==null)continue;
   foreach(var grid in container.Grids){
    var candidate=grid?.FindLocationForItem(item);
    if(candidate!=null&&ItemManipulator.Add(item,candidate,controller,true).Succeeded){placed=candidate;break;}
   }
   if(placed!=null)break;
  }
  if(placed==null)throw new ArgumentException("口袋、胸挂与背包空间不足，无法放入暗号纸条。");
  controller.AddAndRaiseEvents(item,placed);
  notice=$"已发放暗号纸条：{LootDisplay.ItemName(item,false)}";
  FeatureToasts.Show(notice);
 }

 static void SummonCoopPartner(ExfilDisplay.ControlRow row){
  var (world,player)=RequireRaid();
  bool playerScav=player.Profile?.Side==EPlayerSide.Savage;
  Player? chosen=null;float best=float.MaxValue;
  var alive=world.AllAlivePlayersList;
  if(alive!=null)for(int i=0;i<alive.Count;i++){
   var candidate=alive[i];
   if(candidate==null||candidate.IsYourPlayer||!candidate.IsAI||candidate.HealthController?.IsAlive!=true||candidate.AIData?.BotOwner==null)continue;
   bool actorScav=candidate.Profile?.Side==EPlayerSide.Savage;
   if(!ExfilControlRules.OppositeCoopSide(playerScav,actorScav))continue;
   float d=(candidate.Position-row.Position).sqrMagnitude;
   if(d<best){best=d;chosen=candidate;}
  }
  if(chosen==null)throw new ArgumentException("当前场上没有存活的对立阵营 AI 可供召唤；可直接开启「单人启用合作撤离」。");
  AiActorControl.CommandRelations(world,chosen,1,null);
  TeleportControl.DirectorMove(new[]{chosen},row.Position);
  notice=$"已召唤友好合作搭档「{chosen.Profile?.Nickname??"AI"}」至 {row.Name}";
  FeatureToasts.Show(notice);
 }

 static void CompleteEnteredNow(){
  RequireRaid();
  var entered=ExfilDisplay.ControlRows.FirstOrDefault(r=>r.Entered);
  if(entered==null||entered.Point?.Settings==null)throw new ArgumentException("角色当前未站在任何撤离区内。");
  if(!originalExfilTimes.ContainsKey(entered.Point.Pointer))
   originalExfilTimes[entered.Point.Pointer]=(entered.Point,entered.Point.Settings.ExfiltrationTime);
  entered.Point.Settings.ExfiltrationTime=0.05f;
  notice=$"已加速完成当前撤离读秒：{entered.Name}";
  FeatureToasts.Show(notice);
 }

 internal static void Draw(Rect rect){
  if(FastExfilActive&&(Math.Abs(fastSeconds.Value-lastFastSeconds)>.01f||!lastFast))ExfilDisplay.RequestImmediateScan();
  float x=rect.x,y=rect.y,w=rect.width;
  InterfaceMenu.Label(new Rect(x,y,w-140,28),"撤离控制台",InterfaceMenu.Accent,19);
  if(InterfaceMenu.Button(new Rect(rect.xMax-132,y,132,28),"刷新撤离状态"))Action(ExfilDisplay.RequestImmediateScan);
  y+=36;
  var entries=InterfaceMenu.EntriesForPage("传送与导航","撤离控制");
  var view=new Rect(x,y,w,Math.Max(120,rect.yMax-y-52));
  var rows=ExfilDisplay.ControlRows.Where(r=>filter.Length==0||(r.Name+" "+r.Kind+" "+r.State).Contains(filter,StringComparison.OrdinalIgnoreCase)).ToArray();
  int cols=w>=640?2:1;
  float cardW=(w-24-12*(cols-1))/cols;
  float configH=MathF.Ceiling(entries.Length/(float)cols)*96+8;
  float listH=rows.Length*104+130;
  scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,w-20,Math.Max(view.height-1,configH+listH)));
  try{
   float cy=0;
   for(int i=0;i<entries.Length;i++)
    InterfaceMenu.DrawEntry(entries[i],new Rect(4+i%cols*(cardW+12),cy+i/cols*96,cardW,88));
   cy+=configH;
   float qCol=(w-28-16)/3;
   bool inRaid=RaidClock.Active;
   bool old=GUI.enabled;GUI.enabled=old&&inRaid;
   if(InterfaceMenu.Button(new Rect(4,cy,qCol,34),"一键开启全图撤离电闸"))Action(OpenAllSwitches);
   if(InterfaceMenu.Button(new Rect(4+qCol+8,cy,qCol,34),"解锁全部暗号撤离"))Action(UnlockAllSecrets);
   bool anyEntered=inRaid&&ExfilDisplay.ControlRows.Any(r=>r.Entered);
   GUI.enabled=old&&anyEntered;
   if(InterfaceMenu.Button(new Rect(4+2*(qCol+8),cy,qCol,34),"立即完成当前读秒"))Action(CompleteEnteredNow);
   GUI.enabled=old;
   cy+=44;
   filter=InterfaceMenu.Field(new Rect(4,cy,w-28,30),filter);
   if(filter.Length==0)InterfaceMenu.Label(new Rect(16,cy,w-48,30),"筛选撤离点名称、类型（拉闸／黑车／合作／暗号）或状态…",Color.Lerp(InterfaceMenu.Text,InterfaceMenu.Background,.55f),12);
   cy+=40;
   if(!inRaid){
    InterfaceMenu.Paragraph(new Rect(4,cy,w-28,48),"进入战局后将在此列出本局所有撤离点，支持单点激活、远程拉闸、破译暗号、发暗号纸条与召唤合作 AI。",null,13);
   }else if(rows.Length==0){
    InterfaceMenu.Paragraph(new Rect(4,cy,w-28,48),"暂无匹配的撤离点，或战局撤离控制器仍在初始化。",null,13);
   }else{
    for(int i=0;i<rows.Length;i++){
     var row=rows[i];float ry=cy+i*104,rw=w-26;
     InterfaceMenu.Surface(new Rect(4,ry,rw,96),Color.Lerp(InterfaceMenu.Background,InterfaceMenu.Text,.04f),9);
     Color titleColor=row.Available?Color.green:row.Forced||row.SecretUnlocked?Color.cyan:InterfaceMenu.Accent;
     InterfaceMenu.Label(new Rect(16,ry+6,rw-24,24),$"[{row.Kind} · {ExfilPolicy.FactionLabel(row.Faction)}] {row.Name} · {row.Distance:F0} 米",titleColor,14);
     InterfaceMenu.Paragraph(new Rect(16,ry+30,rw-24,24),row.State,null,11);
     float bx=16,by=ry+58;
     void Btn(string label,float bw,bool activeState,Action click){
      if(bx+bw>rw-8)return;
      if(InterfaceMenu.Button(new Rect(bx,by,bw,28),label,activeState))Action(click);
      bx+=bw+6;
     }
     string id=row.Point.Pointer.ToInt64().ToString();
     Btn("路面导航",82,GroundNavigation.IsExitTarget(id),()=>GroundNavigation.ToExitFromControl(id,row.Name));
     Btn("传送附近",82,false,()=>TeleportControl.ToExit(id));
     if(!row.Secret)Btn(row.SingleForced?"取消单激活":"单独激活",92,row.SingleForced,()=>ToggleSingleForced(row));
     if(row.Switches.Length>0){
      bool allOpen=row.Switches.All(s=>s!=null&&s.DoorState==EDoorState.Open);
      Btn(allOpen?"电闸已开":"远程拉闸",86,allOpen,()=>OpenExitSwitches(row));
     }
     if(row.Secret){
      Btn(row.SecretUnlocked?"暗号已解":"发现并解锁",94,row.SecretUnlocked,()=>{var (_,p)=RequireRaid();UnlockSecretPoint(row.Point,row.Name,p);});
      Btn("发暗号条",82,false,()=>GiveSecretNote(row));
     }
     if(row.Coop)Btn("召唤AI同撤",98,false,()=>SummonCoopPartner(row));
    }
   }
  }finally{GUI.EndScrollView();}
  string reminder=ExfilDepartureAlert.ActiveSummary;
  string footer=notice.Length>0?notice:reminder.Length>0?reminder:"支持单点独立激活、远程按序开启前置电闸、暗号破译与合作撤离搭档召唤。";
  InterfaceMenu.Paragraph(new Rect(x,rect.yMax-44,w,42),footer,reminder.Length>0&&notice.Length==0?new Color(1,.78f,.32f):InterfaceMenu.Accent,12);
 }
}
