using System;
using System.Globalization;
using System.Collections.Generic;
using CommonAssets.Scripts.Game;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.MovingPlatforms;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class TrainControl {
 static string arrivalH="0",arrivalM="1",arrivalS="0",departureH="0",departureM="5",departureS="0",notice="",cachedStatus="";static Vector2 scroll;
 static Locomotive? cachedTrain;static IntPtr cachedWorld;static float nextSearch,nextStatus;
 const string HelpText="进站保留完整行程。离站从原生发车预告开始，随后关门驶离。暂停只影响本列车。";
 static Locomotive? FindTrain(bool searchNow){
  if(!RaidClock.Active||Singleton<GameWorld>.Instance is not {} world){cachedTrain=null;cachedWorld=IntPtr.Zero;nextSearch=0;return null;}
  if(world.Pointer!=cachedWorld){notice="";cachedTrain=null;cachedWorld=world.Pointer;nextSearch=0;}
  if(cachedTrain!=null)return cachedTrain;
  if(!searchNow&&Time.unscaledTime<nextSearch)return null;
  nextSearch=Time.unscaledTime+2f;
  var exits=ExfiltrationController.Instance;
  cachedTrain=exits==null?null:TrainAt(exits.ExfiltrationPoints)??TrainAt(exits.ScavExfiltrationPoints)??TrainAt(exits.SecretExfiltrationPoints);
  return cachedTrain??=UnityEngine.Object.FindObjectOfType<Locomotive>();
 }
 static Locomotive Current(){if(!RaidClock.Active)throw new ArgumentException("进入有装甲列车的战局后使用。");return FindTrain(true)??throw new ArgumentException("当前地图没有装甲列车。");}
 static double Elapsed(Locomotive train)=>(EFT.DateTimeExtensions.UtcNow.Ticks-train._depart.Ticks)/(double)TimeSpan.TicksPerSecond;
 static float Seconds(string raw){if(raw.Contains(':')){var parts=raw.Split(':');if(parts.Length!=3)throw new ArgumentException("时间格式为 HH:MM:SS。");return TrainTimeRules.Parse(parts[0],parts[1],parts[2]);}double n=ChatCommandSyntax.Duration(raw);if(!double.IsFinite(n)||n<0||n>float.MaxValue)throw new ArgumentException("请输入有效的非负倒计时。");return (float)n;}
 static float Timing(Locomotive train,Locomotive.ETravelState state){var times=train._travelStateTiming;int index=(int)state;if(times==null||index>=times.Length||!float.IsFinite(times[index]))throw new ArgumentException("列车时刻尚未同步。");return times[index];}
 static Locomotive RunningTrain(){
  var train=Current();
  if(!train.Initialized||train._depart.Ticks<=0)throw new ArgumentException("列车时刻尚未同步。");
  if(WorldPause.Active||WorldPause.TrainHeld(train))throw new ArgumentException("请先恢复列车或全局运行。");
  return train;
 }

 static void Pause(bool hold){
  var train=Current();
  if(!train.Initialized || train._depart.Ticks<=0)throw new ArgumentException("列车时刻尚未同步。");
  if(hold && Elapsed(train)>=Timing(train,Locomotive.ETravelState.Finished))
   throw new ArgumentException("列车行程已结束。");
  WorldPause.SetTrainHeld(train,hold);
  notice=hold?"列车已暂停。":WorldPause.Active?"列车仍随全局暂停。":"列车已恢复。";
  nextStatus=0;
 }

 // Move the shared route clock only. Native updates drive the spline, doors,
 // departure warning, passengers and extraction callbacks in their usual order.
 static void SetEpoch(Locomotive train,double offset){
  var next=EFT.DateTimeExtensions.UtcNow.AddSeconds(offset);
  var previous=train._depart;
  var cars=new List<(Carriage Car,Il2CppSystem.DateTime Epoch)>();
  if(train.Carriage is {} consist)
   foreach(var car in consist)
    if(car!=null)cars.Add((car,car._depart));
  try{
   foreach(var entry in cars)entry.Car._depart=entry.Epoch.AddTicks(next.Ticks-previous.Ticks);
   train._depart=next;
   train.UpdateTravelState();
  }catch{
   train._depart=previous;
   foreach(var entry in cars)entry.Car._depart=entry.Epoch;
   throw;
  }
 }

 static void Arrival(float seconds){
  var train=RunningTrain();
  float approach=Timing(train,Locomotive.ETravelState.OnRouteToDestination);
  float arrived=Timing(train,Locomotive.ETravelState.Arrived);
  double offset=TrainTimeRules.ApproachEpochOffset(Elapsed(train),approach,arrived,seconds);
  SetEpoch(train,offset);
  notice=offset<=-approach?"列车开始进站。":"已调整列车到站时间。";
 }
 sealed record CurveState(MovingPlatform Platform,AnimationCurve Curve,float Duration);
 static List<CurveState> Capture(Locomotive train){var result=new List<CurveState>();void Add(MovingPlatform platform){var source=platform.MovementCurve;var curve=new AnimationCurve(source.keys){preWrapMode=source.preWrapMode,postWrapMode=source.postWrapMode};result.Add(new(platform,curve,platform._routeDuration));}Add(train);if(train.Carriage!=null)foreach(var car in train.Carriage)if(car!=null)Add(car);return result;}
 static void Departure(float seconds){
  var train=RunningTrain();double elapsed=Elapsed(train);float arrived=Timing(train,Locomotive.ETravelState.Arrived),leaving=Timing(train,Locomotive.ETravelState.Departing);
  if(elapsed>=leaving)throw new ArgumentException("列车已经发车，不能再次发车或倒回。");
  if(seconds==0 ? elapsed<arrived : elapsed+seconds<=arrived)throw new ArgumentException("发车时间必须晚于到站；立即发车请先让列车到站。");
  if(seconds==0){
   SetEpoch(train,-leaving);
   notice="列车已进入原生离站流程。";
   return;
  }
  // The game subtracts DepartTMinus from the end of the dwell segment
  // when it derives the Departing state from the movement curve.
  var curves=Capture(train);
  var timing=train._travelStateTiming;
  var previous=new float[timing.Length];
  for(int i=0;i<previous.Length;i++)previous[i]=timing[i];
  try{
   train.SetBoardingTime((float)(elapsed+seconds-arrived+train.DepartTMinus));
   float actual=Timing(train,Locomotive.ETravelState.Departing);
   if(Math.Abs(actual-(elapsed+seconds))>1)
    throw new InvalidOperationException("原生列车未接受发车时间，请重新读取后重试。");
   notice="发车倒计时已设为 "+TrainTimeRules.Clock(seconds)+"。";
  }catch{
   for(int i=0;i<previous.Length;i++)timing[i]=previous[i];
   train._travelStateTiming=timing;
   foreach(var state in curves){state.Platform.MovementCurve=state.Curve;state.Platform._routeDuration=state.Duration;}
   throw;
  }
 }
 static void Run(Action action){try{action();}catch(Exception e){notice=e.Message;}nextStatus=0;}
 static string FormatStatus(Locomotive train,float arrived,float departing){
  double now=Elapsed(train);
  string phase=now>=Timing(train,Locomotive.ETravelState.Finished)?"列车行程已结束":
   now>=Timing(train,Locomotive.ETravelState.OnRouteBack)?"列车正在驶离":
   now>=departing?"列车准备离站":
   now>=arrived?"列车已到站 · 发车倒计时 "+TrainTimeRules.Clock(departing-now):
   (now>=Timing(train,Locomotive.ETravelState.OnRouteToDestination)?"列车正在进站 · ":"")+
   "到站倒计时 "+TrainTimeRules.Clock(arrived-now)+" · 发车倒计时 "+TrainTimeRules.Clock(departing-now);
  return (WorldPause.TrainHeld(train)?"列车暂停 · ":WorldPause.Active?"全局暂停 · ":"")+phase;
 }
 internal static CornerGameData.Train? ReadSnapshot(GameWorld world){
  var train=cachedWorld==world.Pointer?cachedTrain:null;
  if(train==null&&ExfiltrationController.Instance is {} controller){
   train=TrainAt(controller.ExfiltrationPoints)??TrainAt(controller.ScavExfiltrationPoints)??TrainAt(controller.SecretExfiltrationPoints);
   if(train!=null){cachedWorld=world.Pointer;cachedTrain=train;}
  }
  if(train==null)return null;
  var times=train._travelStateTiming;
  int a=(int)Locomotive.ETravelState.Arrived,d=(int)Locomotive.ETravelState.Departing;
  if(times==null||(int)Locomotive.ETravelState.Finished>=times.Length||a>=times.Length||d>=times.Length||!float.IsFinite(times[a])||!float.IsFinite(times[d]))
   return new("pending",null,null);
  double now=Elapsed(train),arrival=times[a]-now,departure=times[d]-now;
  return new(WorldPause.TrainHeld(train)||WorldPause.Active?"paused":departure<=0?"departed":arrival<=0?"boarding":"approaching",
   Math.Round(Math.Max(0,arrival),2),Math.Round(Math.Max(0,departure),2));
 }
 static Locomotive? TrainAt<T>(Il2CppReferenceArray<T>? points) where T:ExfiltrationPoint{
  if(points==null)return null;
  foreach(var point in points){
   if(point==null||point.Requirements is not {} requirements)continue;
   foreach(var requirement in requirements)
    if(requirement!=null&&requirement.Requirement==ERequirementState.Train&&
       requirement.TryCast<TrainRequirement>()?.Locomotive is {} train&&train!=null)return train;
  }
  return null;
 }
 static string StatusText(){
  if(!RaidClock.Active){notice="";cachedTrain=null;cachedWorld=IntPtr.Zero;return "进入有装甲列车的战局后使用。";}
  var train=FindTrain(false);if(train==null)return "当前地图没有装甲列车。";
  var times=train._travelStateTiming;int a=(int)Locomotive.ETravelState.Arrived,d=(int)Locomotive.ETravelState.Departing;
  if(!train.Initialized||train._depart.Ticks<=0||times==null||(int)Locomotive.ETravelState.Finished>=times.Length||!float.IsFinite(times[a])||!float.IsFinite(times[d])||!float.IsFinite(times[(int)Locomotive.ETravelState.Finished])||!float.IsFinite(times[(int)Locomotive.ETravelState.OnRouteBack]))return "列车时刻尚未同步。";
  return FormatStatus(train,times[a],times[d]);
 }
 internal static string Status(){var train=Current();return FormatStatus(train,Timing(train,Locomotive.ETravelState.Arrived),Timing(train,Locomotive.ETravelState.Departing));}
 internal static void Command(string[] args){
  if(args.Length==1 && args[0]=="status"){RaidChat.Output(Status());return;}
  if(args.Length==1 && args[0] is "pause" or "resume")Pause(args[0]=="pause");
  else if(args.Length==2 && args[0] is "arrival" or "departure"){
   float seconds=args[1]=="now"?0:Seconds(args[1]);
   if(args[0]=="arrival")Arrival(seconds);else Departure(seconds);
  }else throw new ArgumentException("/train status | pause | resume | arrival|departure <now|HH:MM:SS>");
  nextStatus=0;
  RaidChat.Output(notice);
 }
 static void ReadCurrent(){var train=Current();double now=Elapsed(train);var a=TrainTimeRules.Clock(Timing(train,Locomotive.ETravelState.Arrived)-now).Split(':');var d=TrainTimeRules.Clock(Timing(train,Locomotive.ETravelState.Departing)-now).Split(':');arrivalH=a[0];arrivalM=a[1];arrivalS=a[2];departureH=d[0];departureM=d[1];departureS=d[2];notice="已读取当前倒计时，修改后点击对应按钮应用。";}
 static void TimeFields(float w,ref float y,ref string h,ref string m,ref string s){float col=(w-24)/3,top=y;string Field(int index,string value,string label){float x=index*(col+12);InterfaceMenu.Label(new(x,top,col,22),label,null,12);return InterfaceMenu.Field(new(x,top+27,col,36),value);}h=Field(0,h,"时");m=Field(1,m,"分");s=Field(2,s,"秒");y+=78;}
 internal static void Draw(Rect rect){
  if(cachedStatus.Length==0||(Event.current.type==EventType.Layout&&Time.unscaledTime>=nextStatus)){cachedStatus=StatusText();nextStatus=Time.unscaledTime+.25f;}
  scroll=GUI.BeginScrollView(rect,scroll,new Rect(0,0,rect.width-22,824));try{float w=rect.width-30,y=0;
   InterfaceMenu.Label(new(0,y,w,30),"装甲列车",InterfaceMenu.Accent,20);y+=46;
   InterfaceMenu.Paragraph(new(0,y,w,60),cachedStatus,InterfaceMenu.Accent,14);y+=76;
   if(InterfaceMenu.Button(new(0,y,(w-12)/2,38),"开始进站"))Run(()=>Arrival(0));
   if(InterfaceMenu.Button(new((w+12)/2,y,(w-12)/2,38),"开始离站"))Run(()=>Departure(0));
   y+=50;
   bool held=cachedTrain!=null && WorldPause.TrainHeld(cachedTrain);
   if(InterfaceMenu.Button(new(0,y,w,38),held?"恢复列车":"暂停列车",held))Run(()=>Pause(!held));
   y+=54;
   if(notice.Length>0){
    InterfaceMenu.Paragraph(new(0,y,w,48),notice,InterfaceMenu.Accent,13);
    y+=54;
   }
   if(InterfaceMenu.Button(new(0,y,w,34),"读取当前倒计时"))Run(ReadCurrent);y+=54;
   InterfaceMenu.Label(new(0,y,w,28),"距离到站",null,14);y+=36;TimeFields(w,ref y,ref arrivalH,ref arrivalM,ref arrivalS);if(InterfaceMenu.Button(new(0,y,w,36),"修改到站时间"))Run(()=>Arrival(TrainTimeRules.Parse(arrivalH,arrivalM,arrivalS)));y+=60;
   InterfaceMenu.Label(new(0,y,w,28),"距离发车",null,14);y+=36;TimeFields(w,ref y,ref departureH,ref departureM,ref departureS);if(InterfaceMenu.Button(new(0,y,w,36),"修改发车时间"))Run(()=>Departure(TrainTimeRules.Parse(departureH,departureM,departureS)));y+=60;
   InterfaceMenu.Paragraph(new(0,y,w,100),HelpText,null,13);
  }finally{GUI.EndScrollView();}
 }
}
