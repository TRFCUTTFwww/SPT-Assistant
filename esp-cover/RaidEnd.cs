using System;
using Comfort.Common;
using EFT;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class RaidEnd {
 static RaidEndMode mode;
 static RaidEndRequest? request;
 static string notice="";
 static IntPtr endingWorld;
 internal static float PanelHeight=>request!=null?256:184;
 internal static bool ManualEnding=>endingWorld!=IntPtr.Zero&&Singleton<GameWorld>.Instance?.Pointer==endingWorld;
 internal static void Tick(){
  if(RaidClock.Active)return;
  endingWorld=IntPtr.Zero;request=null;
 }
 internal static void CancelConfirmation(){request=null;}
 static void Arm(){
  request=null;
  try{
   var game=Singleton<AbstractGame>.Instance;var world=Singleton<GameWorld>.Instance;
   if(!RaidClock.Active||game==null||world?.MainPlayer?.HealthController?.IsAlive!=true)throw new ArgumentException("需要进入战局且角色存活。");
   if(game.TryCast<LocalGame>()==null)throw new ArgumentException("当前战局类型不支持本地结算。");
   if(SettlementStarted(game))throw new ArgumentException("本局已开始结算。");
   request=new(world.Pointer.ToInt64(),game.Pointer.ToInt64(),world.MainPlayer.ProfileId,mode);notice="";
  }catch(Exception e){notice=e.Message;}
 }
 static void Confirm(){
  try{
   var pending=request??throw new ArgumentException("请先选择结算状态并点击结束本局。");
   var game=Singleton<AbstractGame>.Instance;var world=Singleton<GameWorld>.Instance;
   if(!RaidClock.Active||game==null||world?.MainPlayer?.HealthController?.IsAlive!=true||!pending.Matches(world.Pointer.ToInt64(),game.Pointer.ToInt64(),world.MainPlayer.ProfileId))
    throw new ArgumentException("当前战局已改变，请重新选择。");
   if(SettlementStarted(game)){notice="本局已开始结算。";return;}
   var local=game.TryCast<LocalGame>()??throw new ArgumentException("当前战局类型不支持本地结算。");
   var result=Enum.Parse<ExitStatus>(RaidEndRules.StatusName(pending.Mode));
   InterfaceMenu.Close();endingWorld=world.Pointer;
   Plugin.Self.Log.LogInfo("Manual raid end requested: "+result);
   local.Stop(world.MainPlayer.ProfileId,result,"控制中心 · "+RaidEndRules.Name(pending.Mode),0);
   notice="正在按"+RaidEndRules.Name(pending.Mode)+"结算…";
  }catch(Exception e){endingWorld=IntPtr.Zero;notice="未结束战局："+e.Message;Plugin.Self.Error(e);}
  finally{request=null;}
 }
 internal static void Draw(Rect rect){
  InterfaceMenu.Surface(rect,Color.Lerp(InterfaceMenu.Background,InterfaceMenu.Text,.035f),11);float x=rect.x+18,w=rect.width-36;
  InterfaceMenu.Label(new Rect(x,rect.y+12,w,28),"结束当前战局",InterfaceMenu.Accent,17);
  var options=Enum.GetValues<RaidEndMode>();float choiceWidth=(w-8*(options.Length-1))/options.Length;
  for(int i=0;i<options.Length;i++){var option=options[i];if(InterfaceMenu.Button(new Rect(x+i*(choiceWidth+8),rect.y+52,choiceWidth,34),RaidEndRules.Name(option),mode==option)){mode=option;request=null;notice="";}}
  if(InterfaceMenu.Button(new Rect(x,rect.y+98,w,34),ManualEnding?"正在结束…":"结束本局")&&!ManualEnding)Arm();
  float y=rect.y+146;
  if(request!=null){string reminder=ExfilDepartureAlert.ActiveSummary;string prompt="确认以「"+RaidEndRules.Name(request.Mode)+"」结束本局？"+RaidEndRules.Consequence(request.Mode)+(reminder.Length>0?"\n⚠ "+reminder:"");InterfaceMenu.Paragraph(new Rect(x,y,w,reminder.Length>0?56:42),prompt,new Color(1,.8f,.4f),12);float cancelWidth=Math.Min(108,w*.3f);if(InterfaceMenu.Button(new Rect(x,y+62,w-cancelWidth-8,33),"确认结束 · "+RaidEndRules.Name(request.Mode)))Confirm();if(InterfaceMenu.Button(new Rect(x+w-cancelWidth,y+62,cancelWidth,33),"取消"))request=null;}
  else if(notice.Length>0)InterfaceMenu.Label(new Rect(x,y,w,24),notice,null,12);
 }
}
