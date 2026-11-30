using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
namespace LocalSpt5Esp.HotReload;

public sealed partial class RuntimeReloader:IHostServices,IDisposable {
 readonly Action refreshMenu;
 public BepInEx.Configuration.ConfigFile Config {get;}
 public ManualLogSource Log {get;}
 public string PluginDirectory {get;}
 public string? CurrentVersion=>module?.Version;
 IRuntimeModule? module;
 PayloadContext? context;
 FileSystemWatcher? watcher;
 byte[]? lastGood;
 string payload="",request="",status="",fallback="",loadedHash="",phase="",failure="";
 DateTime nextPoll,nextError,observedStamp,seenRequest;long observedLength;
 Task<Observation>? observing;
 Task? persistence;
 Prepared? pending,candidate;
 ReloadSequence? sequence;
 ReloadPause? pause;
 volatile bool watcherDirty;
 bool manual,disposed,autoSave,rollingBack,silentSwap;
 double frameBudgetMs;
 long swapStartedTicks;
 int generation,painted,stepCount;
 double peakMs;
 record Prepared(PayloadContext Context,IRuntimeModule Module,byte[] Bytes,string Hash,double FrameBudgetMs,bool SilentFastReload);
 record Observation(DateTime Stamp,long Length,DateTime Request,Prepared? Prepared);
 public RuntimeReloader(BepInEx.Configuration.ConfigFile config,ManualLogSource log,string directory,Action? refresh=null){Config=config;Log=log;PluginDirectory=directory;refreshMenu=refresh??(()=>{});}
 public void Start(){
  string directory=Path.Combine(PluginDirectory,"runtime");Directory.CreateDirectory(directory);
  payload=Path.Combine(directory,"Local.Spt5.ESP.Core.module");request=Path.Combine(directory,"reload.request");status=Path.Combine(directory,"hotreload-status.json");fallback=Path.Combine(directory,"last-good.module");autoSave=Config.SaveOnConfigSet;StartDiagnostics();
  try{
   watcher=new FileSystemWatcher(directory){
    NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size,
    EnableRaisingEvents=true
   };
   FileSystemEventHandler onChanged=(_,e)=>{if(e.Name is "Local.Spt5.ESP.Core.module" or "reload.request")watcherDirty=true;};
   RenamedEventHandler onRenamed=(_,e)=>{if(e.Name is "Local.Spt5.ESP.Core.module" or "reload.request")watcherDirty=true;};
   watcher.Changed+=onChanged;watcher.Created+=onChanged;watcher.Renamed+=onRenamed;
  }catch{}
 }
 public void RequestReload(){manual=true;nextPoll=DateTime.MinValue;}
 public void Update(){if(disposed)return;Diagnostics.Tick();try{if(SafetyBlocked&&sequence==null&&persistence==null)PollAfterReloadFailure();else Poll();}catch(Exception e){Failed(e);}if(pause!=null){pause.Tick();return;}try{module?.Update();}catch(Exception e){Diagnostics.Record("ERROR","Module Update",e.ToString());}}
 public void LateUpdate(){if(pause!=null)return;try{module?.LateUpdate();}catch(Exception e){Diagnostics.Record("ERROR","Module LateUpdate",e.ToString());}}
 public void Draw(){
  if(pause==null){try{module?.OnGUI();}catch(Exception e){Diagnostics.Record("ERROR","Module OnGUI",e.ToString());}return;}
  if(silentSwap&&!SafetyBlocked&&swapStartedTicks!=0&&Stopwatch.GetElapsedTime(swapStartedTicks).TotalMilliseconds<150)return;
  int oldDepth=TryGetGuiDepth();TrySetGuiDepth(-10000);var oldColor=GUI.color;
  try{
   GUI.color=new Color(0,0,0,.8f);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
   var rect=new Rect((Screen.width-580)/2f,(Screen.height-220)/2f,580,220);GUI.Box(rect,"");
   GUI.Label(new Rect(rect.x+24,rect.y+20,532,32),failure.Length==0?LoadingText("正在热更新 · 游戏已暂停","Updating Assistant · game paused"):LoadingText("热更新失败 · 游戏已暂停","Update failed · game paused"));
   GUI.Label(new Rect(rect.x+24,rect.y+64,532,52),LoadingPhase());
   GUI.Label(new Rect(rect.x+24,rect.y+120,532,32),LoadingText($"已执行 {stepCount} 个步骤 · 完成后自动恢复",$"{stepCount} steps complete · resumes automatically"));
   if(SafetyBlocked&&sequence==null&&persistence==null&&rollbackPreparing==null&&!cleanupUnsafe&&(lastGood!=null||previousGood!=null)
      &&GUI.Button(new Rect(rect.x+180,rect.y+165,220,32),LoadingText("回退上一版本","Roll back")))RequestRollback();
   if(Event.current.type==EventType.Repaint)painted++;
   if(Event.current.type is EventType.KeyDown or EventType.KeyUp or EventType.MouseDown or EventType.MouseUp or EventType.ScrollWheel)Event.current.Use();
  }finally{GUI.color=oldColor;TrySetGuiDepth(oldDepth);}
 }
 static bool guiDepthSupported=true;
 static int TryGetGuiDepth(){if(!guiDepthSupported)return 0;try{return GUI.depth;}catch{guiDepthSupported=false;return 0;}}
 static void TrySetGuiDepth(int value){if(!guiDepthSupported)return;try{GUI.depth=value;}catch{guiDepthSupported=false;}}
 string LoadingText(string zh,string en)=>Diagnostics.Language.Value.StartsWith("en",StringComparison.OrdinalIgnoreCase)?en:zh;
 string LoadingPhase()=>LoadingText(phase,phase switch{"正在保存设置并准备切换…"=>"Saving settings and preparing the update…","正在释放旧功能…"=>"Unloading the previous features…","正在启用新功能…"=>"Enabling the updated features…","正在保存更新结果…"=>"Saving the update result…","已恢复上一版本，正在保存结果…"=>"Previous version restored. Saving the result…",_=>failure.Length>0?"The update could not be completed. Review the diagnostic logs.":"Preparing the update…"});
 void Poll(){
  if(pause!=null){
   if(!silentSwap&&painted<2)return;
   if(persistence!=null){if(!persistence.IsCompleted)return;var done=persistence;persistence=null;done.GetAwaiter().GetResult();if(sequence==null){EndPause();return;}}
   if(sequence!=null){
    if(frameBudgetMs>0){
     long sliceStart=Stopwatch.GetTimestamp();
     do{
      if(!sequence.Advance()){sequence.Dispose();sequence=null;Finish();return;}
      stepCount++;
      peakMs=Math.Max(peakMs,sequence.PeakMs);
     }while(Stopwatch.GetElapsedTime(sliceStart).TotalMilliseconds<frameBudgetMs);
     return;
    }
    if(sequence.Advance()){stepCount++;peakMs=Math.Max(peakMs,sequence.PeakMs);return;}
    sequence.Dispose();sequence=null;Finish();
   }
   return;
  }
  if(pending!=null){var ready=module?.GetType().GetMethod("PrepareForReload");if(ready!=null&&ready.Invoke(module,null) is false)return;var selected=pending;pending=null;Begin(selected);return;}
  if(observing!=null){if(!observing.IsCompleted)return;var task=observing;observing=null;var result=task.GetAwaiter().GetResult();observedStamp=result.Stamp;observedLength=result.Length;seenRequest=result.Request;if(result.Prepared!=null)pending=result.Prepared;}
  if(watcherDirty){watcherDirty=false;nextPoll=DateTime.MinValue;}
  if(pending!=null||DateTime.UtcNow<nextPoll)return;nextPoll=DateTime.UtcNow.AddMilliseconds(500);
  bool force=manual;manual=false;var stamp=observedStamp;var length=observedLength;var requestStamp=seenRequest;var hash=loadedHash;
  observing=Task.Run(()=>Observe(force,stamp,length,requestStamp,hash));
 }
 Observation Observe(bool force,DateTime stamp,long length,DateTime requestStamp,string hash){
  var file=new FileInfo(payload);var trigger=File.Exists(request)?File.GetLastWriteTimeUtc(request):requestStamp;
  if(!file.Exists)return new(stamp,length,trigger,null);
  if(!force&&file.LastWriteTimeUtc==stamp&&file.Length==length&&trigger==requestStamp)return new(stamp,length,trigger,null);
  var before=file.LastWriteTimeUtc;long size=file.Length;byte[] bytes=ReadPayload(payload);file.Refresh();if(file.LastWriteTimeUtc!=before||file.Length!=size)throw new IOException("功能文件仍在写入，稍后重试。");
  string incoming=Convert.ToHexString(SHA256.HashData(bytes));if(!force&&trigger==requestStamp&&incoming==hash)return new(before,size,trigger,null);
  return new(before,size,trigger,Prepare(bytes,incoming));
 }
 static byte[] ReadPayload(string path){using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);if(stream.Length<1024||stream.Length>64*1024*1024)throw new InvalidDataException("功能文件不完整");using var buffer=new MemoryStream();stream.CopyTo(buffer);return buffer.ToArray();}
 static T ReadOptionalProperty<T>(object target,string name,T fallbackValue){
  var prop=target.GetType().GetProperty(name,BindingFlags.Public|BindingFlags.Instance);
  return prop!=null&&prop.GetValue(target) is T val?val:fallbackValue;
 }
 Prepared Prepare(byte[] bytes,string? hash=null){
  var loaded=new PayloadContext();
  try{
   using var stream=new MemoryStream(bytes,false);
   var assembly=loaded.LoadFromStream(stream);
   var type=assembly.GetType("LocalSpt5Esp.RuntimeModule",true)!;
   var result=(IRuntimeModule)Activator.CreateInstance(type)!;
   if(result.ApiVersion!=1)throw new InvalidOperationException("热更新接口版本不兼容");
   type.GetMethod("PrepareInBackground")?.Invoke(result,null);
   double budget=ReadOptionalProperty(result,"ReloadFrameBudgetMs",0.0);
   bool silent=ReadOptionalProperty(result,"SilentFastReload",false);
   return new(loaded,result,bytes,hash??Convert.ToHexString(SHA256.HashData(bytes)),budget,silent);
  }catch{loaded.Release();throw;}
 }
 static IEnumerable<Action> Steps(IRuntimeModule target,string name,Action fallback,IHostServices? host=null)=>target.GetType().GetMethod(name)?.Invoke(target,host==null?null:new object[]{host}) as IEnumerable<Action>??new[]{fallback};
 void Begin(Prepared selected){
  candidate=selected;
  autoSave=Config.SaveOnConfigSet;
  frameBudgetMs=selected.FrameBudgetMs;
  silentSwap=selected.SilentFastReload;
  swapStartedTicks=Stopwatch.GetTimestamp();
  pause??=new ReloadPause();
  cleanupUnsafe=false;painted=stepCount=0;peakMs=0;failure="";rollingBack=false;
  phase="正在保存设置并准备切换…";
  if(silentSwap)Config.Save();
  else persistence=Task.Run(()=>Config.Save());
  sequence=new ReloadSequence(Swap(selected));
 }
 IEnumerable<Action> Swap(Prepared selected){
  var previous=module;if(previous!=null)foreach(var step in Steps(previous,"UnloadSteps",previous.Unload))yield return ()=>{swapStage="unloading";phase="正在释放旧功能…";step();};
  yield return ()=>{module=null;context?.Release();context=selected.Context;Config.SaveOnConfigSet=false;Config.Clear();Config.Reload();Diagnostics.Rebind(Config);swapStage="initializing";phase="正在启用新功能…";};
  yield return ()=>module=selected.Module;
  foreach(var step in Steps(selected.Module,"InitializeSteps",()=>selected.Module.Initialize(this),this))yield return step;
  yield return ()=>{if(!rollingBack&&lastGood!=null&&loadedHash!=selected.Hash)previousGood=lastGood;loadedHash=selected.Hash;lastGood=selected.Bytes;generation++;candidate=null;failure="";swapStage="idle";phase="正在保存更新结果…";};
 }
 void Finish(){
  Config.SaveOnConfigSet=autoSave;
  try{refreshMenu();}catch(Exception error){Report(error);}
  byte[]? bytes=lastGood,prevBytes=previousGood;
  byte[] state=StatusBytes(failure.Length==0?null:failure);
  double totalMs=swapStartedTicks!=0?Stopwatch.GetElapsedTime(swapStartedTicks).TotalMilliseconds:0;
  if(silentSwap&&failure.Length==0){
   // Unpause immediately without blocking the game on 16+ MB backup file writes.
   AtomicWrite(status,state);
   EndPause();
   _ = Task.Run(()=>{try{Config.Save();if(bytes!=null)AtomicWrite(fallback,bytes);if(prevBytes!=null)AtomicWrite(Path.Combine(PluginDirectory,"runtime","previous-good.module"),prevBytes);}catch(Exception error){Report(error);}});
  }else{
   persistence=Task.Run(()=>{Config.Save();if(bytes!=null)AtomicWrite(fallback,bytes);if(prevBytes!=null)AtomicWrite(Path.Combine(PluginDirectory,"runtime","previous-good.module"),prevBytes);AtomicWrite(status,state);});
  }
  Log.LogInfo($"热更新切换完成: version={module?.Version}, steps={stepCount}, peakStep={peakMs:F1}ms, total={totalMs:F1}ms, rollback={rollingBack}");
 }
 void Failed(Exception error)=>ReloadFailure(error);
 IEnumerable<Action> Rollback(){
  if(module!=null)foreach(var step in Steps(module,"UnloadSteps",module.Unload))yield return ()=>{try{step();}catch(Exception error){Report(error);}};
  Task<Prepared>? restore=null;
  yield return ()=>{module=null;context?.Release();context=null;candidate?.Context.Release();candidate=null;var bytes=lastGood;restore=Task.Run(()=>Prepare(bytes??ReadPayload(fallback)));};
  while(!restore!.IsCompleted)yield return ()=>{};
  var selected=restore.GetAwaiter().GetResult();yield return ()=>{Config.Clear();Config.Reload();module=selected.Module;context=selected.Context;};
  foreach(var step in Steps(selected.Module,"InitializeSteps",()=>selected.Module.Initialize(this),this))yield return step;
  yield return ()=>{loadedHash=selected.Hash;lastGood=selected.Bytes;phase="已恢复上一版本，正在保存结果…";};
 }
 void EndPause(){var previous=pause;pause=null;swapStartedTicks=0;previous?.Dispose();}
 byte[] StatusBytes(string? error)=>JsonSerializer.SerializeToUtf8Bytes(new{apiVersion=1,hostVersion="1.7.0",coreVersion=module?.Version,generation,sha256=loadedHash,ready=module!=null&&!SafetyBlocked,error,rollback=rollingBack,suspended=SafetyBlocked,cleanupUnsafe,updatedUtc=DateTime.UtcNow,steps=stepCount,peakStepMs=peakMs});
 static void AtomicWrite(string path,byte[] bytes){string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllBytes(temporary,bytes);File.Move(temporary,path,true);}
 void Report(Exception error){if(DateTime.UtcNow<nextError)return;nextError=DateTime.UtcNow.AddSeconds(10);Log.LogWarning(error);}
 public void Dispose(){disposed=true;try{watcher?.Dispose();watcher=null;sequence?.Dispose();module?.Unload();}finally{StopDiagnostics();EndPause();module=null;context?.Release();}}
 sealed class PayloadContext:AssemblyLoadContext {
  // Harmony's native trampolines require non-collectible metadata.
  internal PayloadContext():base("SPT5-"+Guid.NewGuid().ToString("N"),false){}
  internal void Release(){}
  protected override Assembly? Load(AssemblyName name){var shared=Default.Assemblies.FirstOrDefault(a=>a.GetName().Name==name.Name);if(shared!=null)return shared;try{return Default.LoadFromAssemblyName(name);}catch(FileNotFoundException){}foreach(var path in new[]{Path.Combine(BepInEx.Paths.BepInExRootPath,"core",name.Name+".dll"),Path.Combine(BepInEx.Paths.BepInExRootPath,"interop",name.Name+".dll")})if(File.Exists(path))return Default.LoadFromAssemblyPath(path);return null;}
 }
}
