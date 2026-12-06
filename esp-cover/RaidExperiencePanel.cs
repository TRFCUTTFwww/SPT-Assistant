using System.Globalization;
using System.Text.Json;
using EFT;
using EFT.UI.SessionEnd;
using HarmonyLib;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class RaidExperiencePanel {
 static Task<string>? request;
 static JsonElement data;
 static bool requested,ready,saving,refreshing;
 static string owner="";
 static IntPtr requestedScreen;
 static string side="PMC",draft="",status="";
 static SessionResultExperienceCount? screen;
 static Profile? resultProfile;
 static bool online;
 static ExitStatus exitStatus;
 internal static bool CanReload=>request==null;
 internal static void Initialize(Plugin plugin){InitializeRaidExperience(plugin);plugin.Patches.Patch(AccessTools.Method(typeof(SessionResultExperienceCount),nameof(SessionResultExperienceCount.Show),[typeof(Profile),typeof(bool),typeof(ExitStatus)]),postfix:new HarmonyMethod(typeof(RaidExperiencePanel),nameof(Shown)));}
 static void Shown(SessionResultExperienceCount __instance,Profile __0,bool __1,ExitStatus __2){
  if(refreshing)return;
  requested=ready=false;draft="";
  screen=__instance;resultProfile=__0;online=__1;exitStatus=__2;side=__0.Side==EPlayerSide.Savage?"Scav":"PMC";
 }
 static void Begin(bool save=false){
  if(request!=null)return;
  var payload=new Dictionary<string,object?>{{"action",save?"raidExperienceSave":"raidExperienceStatus"},{"id",side}};
  if(save){
   if(!int.TryParse(draft,NumberStyles.Integer,CultureInfo.InvariantCulture,out int value)||value<0){status="经验必须是游戏可表示的非负整数。";return;}
   payload["value"]=value;payload["revision"]=data.GetProperty("revision").GetString();
  }
  owner=SPTushonka.Common.Http.RequestHandler.SessionId??"";requestedScreen=resultProfile?.Pointer??IntPtr.Zero;
  saving=save;request=CharacterDataPanel.Call("/local/gear/data","characterData",payload,owner);status=save?"正在保存结算经验…":"正在读取结算经验…";
 }
 internal static void Tick(){
  if(raidExperience.Scope.HasValue)TrackRaidExperience();
  if(request?.IsCompleted!=true)return;
  try{
   if(owner!=(SPTushonka.Common.Http.RequestHandler.SessionId??"")){ready=requested=false;status="角色已切换，请刷新。";return;}
   using var doc=JsonDocument.Parse(request.GetAwaiter().GetResult());var root=doc.RootElement;
   if(root.TryGetProperty("err",out var err)&&err.GetInt32()!=0)throw new ArgumentException(root.GetProperty("errmsg").GetString());
   data=CharacterDataPanel.Data(root).Clone();ready=true;
   bool available=data.GetProperty("available").GetBoolean();
   if(available)draft=data.GetProperty("entry").GetProperty("Earned").GetInt32().ToString(CultureInfo.InvariantCulture);
   if(saving&&available){
    int total=data.GetProperty("total").GetInt32(),earned=int.Parse(draft,CultureInfo.InvariantCulture);
    var app=Comfort.Common.Singleton<TarkovApplication>.Instance??Comfort.Common.Singleton<AbstractApplication>.Instance?.TryCast<TarkovApplication>();
    var session=app?.GetClientBackEndSession()?.TryCast<ClientBackendSession>();var live=side=="Scav"?session?.ProfileOfPet:session?.Profile;
    if(live!=null&&live.Id.ToString()==data.GetProperty("entry").GetProperty("Profile").GetString())live.Info.Experience=total;
    if(resultProfile!=null&&resultProfile.Pointer==requestedScreen&&data.GetProperty("entry").GetProperty("ResultProfile").GetString()==resultProfile.Id.ToString()&&screen!=null&&screen.gameObject.activeInHierarchy&&total>=earned){
     // The native XP bar adds earned XP to this result snapshot's base XP.
     int original=resultProfile.Info._experience;resultProfile.EftStats.TotalSessionExperience=earned;refreshing=true;
     try{resultProfile.Info._experience=total-earned;screen.Show(resultProfile,online,exitStatus);}finally{resultProfile.Info._experience=original;refreshing=false;}
    }
   }
   status=saving?"结算经验已保存，角色总经验与等级已同步。":available?"已读取最近一次结算经验。":"尚未记录这名角色的结算经验，请完成一次战局后刷新。";
  }catch(Exception error){status=error.GetBaseException().Message;}finally{request=null;saving=false;}
 }
 internal static void DrawSettlement(){
  if(InterfaceMenu.Open||screen==null||!screen.gameObject.activeInHierarchy)return;
  if(InterfaceMenu.Button(new Rect(24,Screen.height-106,254,34),"查看 / 修改本局经验"))InterfaceMenu.ShowPage("战局与物资","结算经验");
 }
 internal static void Draw(Rect rect){
  Tick();
  InterfaceMenu.Label(new(rect.x,rect.y,rect.width,30),"结算经验",InterfaceMenu.Accent,19);
  if(ItemSpawner.InRaid()){DrawInRaid(rect);return;}
  if(!requested){requested=true;Begin();}
  bool enabled=GUI.enabled;GUI.enabled=enabled&&request==null;
  for(int i=0;i<2;i++){string choice=i==0?"PMC":"Scav";if(InterfaceMenu.Button(new(rect.x+i*100,rect.y+44,90,32),choice,side==choice)){side=choice;ready=false;Begin();}}
  if(InterfaceMenu.Button(new(rect.xMax-90,rect.y+44,90,32),"刷新"))Begin();
  if(ready){
   InterfaceMenu.Label(new(rect.x,rect.y+92,rect.width,30),"角色总经验："+data.GetProperty("total").GetInt32().ToString("N0")+" · "+I18n.Text("等级")+" "+data.GetProperty("level").GetInt32());
   if(data.GetProperty("available").GetBoolean()){
    var entry=data.GetProperty("entry");
    InterfaceMenu.Paragraph(new(rect.x,rect.y+132,rect.width,58),"最近结算："+entry.GetProperty("Ended").GetString()+"\n原始获得经验："+entry.GetProperty("Original").GetInt32().ToString("N0"),null,13);
    InterfaceMenu.Label(new(rect.x,rect.y+202,180,32),"本局获得经验");draft=InterfaceMenu.Field(new(rect.x+184,rect.y+202,Math.Max(40,rect.width-294),32),draft);
    if(InterfaceMenu.Button(new(rect.xMax-100,rect.y+202,100,32),"保存经验"))Begin(true);
    InterfaceMenu.Paragraph(new(rect.x,rect.y+248,rect.width,68),"保存会按差额同步角色总经验与等级。重复保存不会重复发放；填写 0 可移除这局获得的经验。",null,13);
   }
  }
  GUI.enabled=enabled;InterfaceMenu.Paragraph(new(rect.x,rect.yMax-64,rect.width,64),status,InterfaceMenu.Accent,13);
 }
 internal static void Shutdown(){PreserveRaidExperience();screen=null;resultProfile=null;request=null;requested=ready=saving=refreshing=false;draft=status=owner="";requestedScreen=IntPtr.Zero;}
}
