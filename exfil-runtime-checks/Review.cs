using System.Collections;
using System.Reflection;
using System.Text.Json;
using Local.ModHost;
using EFT;
using EFT.Interactive;
using UnityEngine;
namespace ExfilInventoryReview;
public sealed class Review:IHotModule{
 public int ApiVersion=>1;public string Version=>"1.6";public bool CanReload=>true;
 ModuleContext? ctx;float next;int samples;
 const BindingFlags S=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
 const BindingFlags I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 public void Initialize(ModuleContext c){ctx=c;Directory.CreateDirectory(c.DataDirectory);}
 static object Describe(ExfiltrationPoint p,string source){
  try{
   var settings=p.Settings;var pos=p.transform.position;
   return new{source,pointer=p.Pointer.ToInt64(),objectName=p.name,settingsName=settings?.Name,status=p.Status.ToString(),active=p.gameObject.activeInHierarchy,type=p.GetIl2CppType().FullName,scene=p.gameObject.scene.path,position=new[]{pos.x,pos.y,pos.z},entries=p.EligibleEntryPoints?.ToArray(),eventAvailable=settings?.EventAvailable,chance=settings?.Chance,minTime=settings?.MinTime,maxTime=settings?.MaxTime,exfilType=settings?.ExfiltrationType.ToString(),reusable=p.Reusable,rootActive=p._root==null?(bool?)null:p._root.activeSelf,collider=p._collider==null?(bool?)null:p._collider.enabled,extended=p.ExtendedCollider==null?(bool?)null:p.ExtendedCollider.enabled,entered=p.Entered?.Select(a=>new{local=a.IsYourPlayer}).ToArray(),met=p._playersMetAllRequirements?.Count,hasStart=p.OnStartExtraction!=null,hasCancel=p.OnCancelExtraction!=null,distance=p._collider==null?(float?)null:Vector3.Distance(p._collider.ClosestPoint(Comfort.Common.Singleton<GameWorld>.Instance.MainPlayer.Position),Comfort.Common.Singleton<GameWorld>.Instance.MainPlayer.Position),match=p.InfiltrationMatch(Comfort.Common.Singleton<GameWorld>.Instance.MainPlayer),requirements=p.Requirements?.Select(r=>r?.GetIl2CppType().FullName).ToArray()};
  }catch(Exception e){return new{source,pointer=p.Pointer.ToInt64(),error=e.ToString()};}
 }
 public void Tick(){
  if(samples>=120||Time.unscaledTime<next)return;next=Time.unscaledTime+2;
  var world=Comfort.Common.Singleton<GameWorld>.Instance;if(world?.MainPlayer?.HealthController?.IsAlive!=true)return;
  try{
   var c=CommonAssets.Scripts.Game.ExfiltrationController.Instance;if(c==null)return;
   var core=AppDomain.CurrentDomain.GetAssemblies().Last(a=>a.GetName().Name=="Local.Spt5.ESP.Core"&&a.GetType("LocalSpt5Esp.Plugin")?.GetField("Self",S)?.GetValue(null)!=null);
   var exfil=core.GetType("LocalSpt5Esp.ExfilDisplay")!;
   var rowList=(IEnumerable)exfil.GetField("rows",S)!.GetValue(null)!;
   var rows=new List<object>();foreach(var row in rowList){object? P(string name)=>row.GetType().GetProperty(name,I)?.GetValue(row);rows.Add(new{name=P("Name"),kind=P("Kind"),state=P("State"),inPanel=P("InPanel"),available=P("Available"),faction=P("Faction")?.ToString(),pointer=((ExfiltrationPoint)P("Point")!).Pointer.ToInt64()});}
   var points=new List<object>();
   if(c.ExfiltrationPoints!=null)foreach(var p in c.ExfiltrationPoints)if(p!=null)points.Add(Describe(p,"normal"));
   if(c.ScavExfiltrationPoints!=null)foreach(var p in c.ScavExfiltrationPoints)if(p!=null)points.Add(Describe(p,"scav"));
   if(c.SecretExfiltrationPoints!=null)foreach(var p in c.SecretExfiltrationPoints)if(p!=null)points.Add(Describe(p,"secret"));
   var scene=samples>=3?Array.Empty<object>():UnityEngine.Object.FindObjectsByType<ExfiltrationPoint>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(p=>p!=null).Select(p=>Describe(p,"scene")).ToArray();
   object? Value(string name)=>exfil.GetField(name,S)?.GetValue(null);
   var panels=UnityEngine.Object.FindObjectsByType<EFT.UI.ExtractionTimersPanel>(FindObjectsInactive.Include,FindObjectsSortMode.None);var panel=panels.FirstOrDefault(p=>p.ProfileId==world.MainPlayer.ProfileId);var scenario=UnityEngine.Object.FindObjectOfType<CommonAssets.Scripts.Game.EndByExitTrigerScenario>();var summary=new{entry=world.MainPlayer.Profile.Info.EntryPoint,infiltration=world.MainPlayer.Infiltration,side=world.MainPlayer.Profile.Side.ToString(),panels=panels.Select(p=>new{pointer=p.Pointer.ToInt64(),p.name,match=p.ProfileId==world.MainPlayer.ProfileId,active=p.gameObject.activeInHierarchy,count=p._timers?.Count}).ToArray(),nativeTimers=panel?._timers?.Keys.ToArray(),scenarioTriggers=scenario?._exitTriggers?.Length,scenarioEscapes=scenario?._escapes?.Count,map=world.LocationId,normal=c.ExfiltrationPoints?.Length,scav=c.ScavExfiltrationPoints?.Length,secret=c.SecretExfiltrationPoints?.Length,sceneCount=scene.Length,rows,notice=Value("notice"),captions=(Value("captions") as ICollection)?.Count,pages=(Value("pages") as ICollection)?.Count,pageIndex=Value("pageIndex"),points,scene,utc=DateTime.UtcNow};
   var json=JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true});
   File.WriteAllText(Path.Combine(ctx!.DataDirectory,"live.json"),json);
   if(samples<3)File.WriteAllText(Path.Combine(ctx.DataDirectory,"sample-"+samples+".json"),json);
   var yard=c.ExfiltrationPoints?.FirstOrDefault(p=>p.Settings?.Name=="E8_yard");
   File.AppendAllText(Path.Combine(ctx.DataDirectory,"activity.jsonl"),JsonSerializer.Serialize(new{utc=DateTime.UtcNow,map=world.LocationId,escapes=scenario?._escapes?.Count,localEscapes=scenario?._escapes?.Count(e=>e.Player?.IsYourPlayer==true),yard=yard==null?null:Describe(yard,"yard")})+Environment.NewLine);samples++;
  }catch(Exception e){File.WriteAllText(Path.Combine(ctx!.DataDirectory,"error.txt"),e.ToString());samples=120;}
 }
 public void LateTick(){}public void Draw(){}public void Shutdown(){}
}