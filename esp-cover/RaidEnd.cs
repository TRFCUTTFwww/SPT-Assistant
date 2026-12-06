using System;
using Comfort.Common;
using EFT;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class RaidEnd {
 static RaidEndMode mode;static bool dropdown;
 static RaidEndRequest? request;
 static string notice="";
 static IntPtr endingWorld;
 internal static bool ManualEnding=>endingWorld!=IntPtr.Zero&&Singleton<GameWorld>.Instance?.Pointer==endingWorld;
 internal static void Tick(){
  if(RaidClock.Active)return;
  endingWorld=IntPtr.Zero;request=null;dropdown=false;
 }
 internal static void CancelConfirmation(){request=null;dropdown=false;}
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
   dropdown=false;InterfaceMenu.Close();endingWorld=world.Pointer;
   Plugin.Self.Log.LogInfo("Manual raid end requested: "+result);
   local.Stop(world.MainPlayer.ProfileId,result,"控制中心 · "+RaidEndRules.Name(pending.Mode),0);
   notice="正在按"+RaidEndRules.Name(pending.Mode)+"结算…";
  }catch(Exception e){endingWorld=IntPtr.Zero;notice="未结束战局："+e.Message;Plugin.Self.Error(e);}
  finally{request=null;}
 }
 internal static void Draw(Rect rect){
  InterfaceMenu.Surface(rect,Color.Lerp(InterfaceMenu.Background,InterfaceMenu.Text,.035f),11);float x=rect.x+18,w=rect.width-36;
  InterfaceMenu.Label(new Rect(x,rect.y+12,w,28),"结束当前战局",InterfaceMenu.Accent,17);
  InterfaceMenu.Label(new Rect(x,rect.y+53,76,32),"结算状态",null,13);
  if(InterfaceMenu.Button(new Rect(x+88,rect.y+53,196,32),RaidEndRules.Name(mode)+"   ▾",dropdown)){dropdown=!dropdown;request=null;}
  if(InterfaceMenu.Button(new Rect(x+300,rect.y+53,150,32),ManualEnding?"正在结束…":"结束本局")&&!ManualEnding){dropdown=false;Arm();}
  float y=rect.y+99;
  if(dropdown){int index=0;foreach(var option in Enum.GetValues<RaidEndMode>()){if(InterfaceMenu.Button(new Rect(x+88,y+index++*34,196,31),RaidEndRules.Name(option),mode==option)){mode=option;dropdown=false;request=null;notice="";}}}
  else if(request!=null){string reminder=ExfilDepartureAlert.ActiveSummary;string prompt="确认以「"+RaidEndRules.Name(request.Mode)+"」结束本局？"+RaidEndRules.Consequence(request.Mode)+(reminder.Length>0?"\n⚠ "+reminder:"");InterfaceMenu.Paragraph(new Rect(x,y,w,reminder.Length>0?56:42),prompt,new Color(1,.8f,.4f),12);if(InterfaceMenu.Button(new Rect(x,y+(reminder.Length>0?60:54),196,33),"确认结束 · "+RaidEndRules.Name(request.Mode)))Confirm();if(InterfaceMenu.Button(new Rect(x+208,y+(reminder.Length>0?60:54),108,33),"取消"))request=null;}
  else InterfaceMenu.Paragraph(new Rect(x,y,w,56),notice.Length>0?notice:RaidEndRules.Consequence(mode),null,13);
 }
}
