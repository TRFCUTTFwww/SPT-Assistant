using System.Collections.Concurrent;
using BepInEx.Configuration;
using EFT;
using HarmonyLib;
using UnityEngine;
using NVector=System.Numerics.Vector3;
namespace LocalSpt5Esp;

internal static class SoundVisualization {
 static ConfigEntry<bool> footsteps=null!,gunshots=null!,labels=null!;
 static ConfigEntry<float> stepRange=null!,shotRange=null!,stepDuration=null!,shotDuration=null!,radius=null!;
 static ConfigEntry<string> stepColor=null!,shotColor=null!;
 static Vector2 settingsScroll;
 static readonly ConcurrentQueue<SoundDirectionFeed.Entry> pending=new();
 static readonly SoundDirectionFeed feed=new();
 static IntPtr worldPointer;static float nextError;static bool ready;
 internal static void Initialize(Plugin plugin){
  const string section="78. 声音可视化";
  footsteps=FeatureConfig.Bind(section,"Visualize footsteps","脚步声方向提示",true);
  gunshots=FeatureConfig.Bind(section,"Visualize gunshots","枪声方向提示",true);
  labels=FeatureConfig.Bind(section,"Show sound distance","显示声音类型与距离",true);
  stepRange=FeatureConfig.Bind(section,"Footstep distance","脚步声显示距离（米）",65f,"正数；距离越近，颜色越深，超过此距离不显示。");
  shotRange=FeatureConfig.Bind(section,"Gunshot distance","枪声显示距离（米）",250f,"正数；可自行扩大显示距离。");
  stepDuration=FeatureConfig.Bind(section,"Footstep duration","脚步声提示时间（秒）",1.5f);
  shotDuration=FeatureConfig.Bind(section,"Gunshot duration","枪声提示时间（秒）",2.5f);
  radius=FeatureConfig.Bind(section,"Sound indicator radius","声音方向距准星（像素）",145f);
  stepColor=FeatureConfig.Bind(section,"Footstep color","脚步声近距颜色","#1480F0","颜色格式 #RRGGBB 或 #RRGGBBAA；远处自动淡化。");
  shotColor=FeatureConfig.Bind(section,"Gunshot color","枪声近距颜色","#F2500F","颜色格式 #RRGGBB 或 #RRGGBBAA；远处自动淡化。");
  plugin.Patches.Patch(AccessTools.Method(typeof(Player),nameof(Player.PlayStepSound),Type.EmptyTypes),postfix:new HarmonyMethod(typeof(SoundVisualization),nameof(Step)));
  var shot=typeof(Player).GetMethods().Single(m=>m.DeclaringType==typeof(Player)&&m.Name=="OnMakingShot"&&m.GetParameters().Length==2);
  plugin.Patches.Patch(shot,postfix:new HarmonyMethod(typeof(SoundVisualization),nameof(Shot)));
  ready=true;
 }
 static float Positive(float value,float fallback)=>float.IsFinite(value)&&value>0?value:fallback;
 static void Capture(Player source,VisualSoundKind kind){
  try{
   if(!ready||!RaidClock.Active||source==null||source.IsYourPlayer||source.HealthController?.IsAlive!=true)return;
   if(kind==VisualSoundKind.Footstep?!footsteps.Value:!gunshots.Value)return;
   var origin=source.Position;
   pending.Enqueue(new(source.Pointer.ToInt64(),kind,new NVector(origin.x,origin.y,origin.z),Time.unscaledTime));
  }catch(Exception error){if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+15;Plugin.Self.Error(error);}}
 }
 static void Step(Player __instance)=>Capture(__instance,VisualSoundKind.Footstep);
 static void Shot(Player __instance)=>Capture(__instance,VisualSoundKind.Gunshot);
 internal static void Reset(){pending.Clear();feed.Clear();worldPointer=IntPtr.Zero;}
 internal static void Tick(GameWorld? world){
  var pointer=world?.Pointer??IntPtr.Zero;if(pointer!=worldPointer){Reset();worldPointer=pointer;}
  if(pointer==IntPtr.Zero||!RaidClock.Active){pending.Clear();feed.Clear();return;}
  while(pending.TryDequeue(out var entry))feed.Add(entry);
  if(!footsteps.Value&&!gunshots.Value){feed.Clear();return;}
  feed.Prune(Time.unscaledTime,Positive(stepDuration.Value,1.5f),Positive(shotDuration.Value,2.5f));
 }
 internal static void Draw(Camera camera,Player player){
  if(!ready||feed.Count==0)return;
  var center=new Vector2(Screen.width*.5f,Screen.height*.5f);
  foreach(var entry in feed.Entries){
   bool step=entry.Kind==VisualSoundKind.Footstep;if(step?!footsteps.Value:!gunshots.Value)continue;
   var direction=new Vector3(entry.Origin.X,entry.Origin.Y,entry.Origin.Z)-player.Position;
   float distance=direction.magnitude,range=Positive(step?stepRange.Value:shotRange.Value,step?65:250);
   if(!SoundDirectionFeed.Within(distance,range))continue;
   float angle=DamageDirection.Angle(new NVector(direction.x,direction.y,direction.z),new NVector(camera.transform.forward.x,camera.transform.forward.y,camera.transform.forward.z));if(!float.IsFinite(angle))continue;
   float near=SoundDirectionFeed.Nearness(distance,range),life=Positive(step?stepDuration.Value:shotDuration.Value,step?1.5f:2.5f);
   float age=Time.unscaledTime-entry.Time,fade=Math.Clamp((life-age)/Math.Min(.5f,life),0,1);
   Color basis=ColorUtility.TryParseHtmlString(step?stepColor.Value:shotColor.Value,out var configured)?configured:step?new Color(.08f,.5f,.94f,1):new Color(.95f,.31f,.06f,1);
   Color color=Color.Lerp(basis,Color.white,(1-near)*.75f);
   color.a=basis.a*fade*(.4f+.6f*near);float r=Positive(radius.Value,145)+(step?0:30);
   Vector2 Point(float degrees,float length){float a=degrees*Mathf.Deg2Rad;return center+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*length;}
   for(int i=0;i<12;i++)RaidLoot.Line(Point(angle-12+i*2,r),Point(angle-10+i*2,r),color,3+near*2);
   RaidLoot.Line(Point(angle-4,r-8),Point(angle,r-17),color,2);RaidLoot.Line(Point(angle+4,r-8),Point(angle,r-17),color,2);
   if(labels.Value){var p=Point(angle,r+28);InterfaceMenu.Label(new(p.x-80,p.y-13,160,26),I18n.Text(step?"脚步":"枪声")+$" {distance:F0} m",color,12);}
  }
 }
 internal static void DrawSettings(Rect rect){
  settingsScroll=GUI.BeginScrollView(rect,settingsScroll,new(0,0,rect.width-20,1040));
  try{
   float width=rect.width-32,y=4;
   InterfaceMenu.Paragraph(new(4,y,width,54),"脚步和枪声使用与受击来源相同的方向指示。距离越近，颜色越深；距离越远，颜色越浅。",null,13);y+=64;
   foreach(var entry in new ConfigEntryBase[]{footsteps,gunshots,labels,stepRange,shotRange,stepDuration,shotDuration,radius,stepColor,shotColor}){
    InterfaceMenu.DrawEntry(entry,new(4,y,width,76));y+=84;
    if(ReferenceEquals(entry,stepColor)||ReferenceEquals(entry,shotColor)){
     var setting=ReferenceEquals(entry,stepColor)?stepColor:shotColor;string[] palette={"#1480F0","#F2500F","#22C55E","#A855F7","#F43F5E","#FACC15","#FFFFFF"};
     for(int i=0;i<palette.Length;i++){var swatch=new Rect(12+i*38,y,30,24);if(ColorUtility.TryParseHtmlString(palette[i],out var color))InterfaceMenu.Surface(swatch,color,0);if(InterfaceMenu.Button(swatch,""))setting.Value=palette[i];}y+=34;
    }
   }
  }finally{GUI.EndScrollView();}
 }
}
