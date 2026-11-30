using System.Reflection;
using System.Text.Json;
using Local.ModHost;
using UnityEngine;
namespace EditorReview;
public sealed class Review:IHotModule {
 public int ApiVersion=>1;public string Version=>"1.2";public bool CanReload=>true;
 const BindingFlags Flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
 ModuleContext? context;Assembly? core;bool done;int snapshots;float next;
 public void Initialize(ModuleContext value){context=value;Directory.CreateDirectory(value.DataDirectory);}
 public void Tick(){
  core=AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a=>a.GetName().Name=="Local.Spt5.ESP.Core"&&a.GetType("LocalSpt5Esp.Plugin")?.GetField("Self",Flags)?.GetValue(null)!=null);
  if(core!=null)CheckCorpse();if(core==null||Time.unscaledTime<next||snapshots>=30)return;next=Time.unscaledTime+1;
  var world=Comfort.Common.Singleton<EFT.GameWorld>.Instance;var player=world?.MainPlayer;if(player?.HealthController?.IsAlive!=true)return;CommonAssets.Scripts.Game.ExfiltrationController? controller;try{controller=CommonAssets.Scripts.Game.ExfiltrationController.Instance;}catch{return;}
  if(player?.HealthController?.IsAlive!=true||controller==null)return;
  try{
   var exits=core.GetType("LocalSpt5Esp.ExfilDisplay")!;
   for(int i=0;i<10;i++)exits.GetMethod("EligibleForPlayer",Flags)!.Invoke(null,new object[]{controller,player});
   snapshots++;
   File.WriteAllText(Path.Combine(context!.DataDirectory,"snapshots.json"),JsonSerializer.Serialize(new{passed=true,reads=snapshots*10,utc=DateTime.UtcNow}));
  }catch(Exception e){File.WriteAllText(Path.Combine(context!.DataDirectory,"snapshots-error.txt"),e.ToString());snapshots=30;}
 }
  void CheckCorpse(){
  string request=Path.Combine(context!.DataDirectory,"corpse-check.request");
  if(!File.Exists(request))return;
  var world=Comfort.Common.Singleton<EFT.GameWorld>.Instance;if(world?.MainPlayer?.HealthController?.IsAlive!=true)return;
  var before=new HashSet<IntPtr>();
  EFT.Interactive.Corpse? source=null;
  for(int i=0;i<world.LootItems.Count;i++){var body=world.LootItems.GetByIndex(i)?.TryCast<EFT.Interactive.Corpse>();if(body==null)continue;before.Add(body.Pointer);if(body.gameObject.activeInHierarchy&&body.PlayerProfileID!=world.MainPlayer.ProfileId)source??=body;}
  if(source==null)return;
  if(core!.GetType("LocalSpt5Esp.WorldEditor")!.GetProperty("Active",Flags)?.GetValue(null) is not true)return;
  File.Delete(request);
  var editor=core!.GetType("LocalSpt5Esp.WorldEditor")!;
  var removal=core.GetType("LocalSpt5Esp.CorpseRemoval")!.GetMethod("Remove",Flags)!;
  var clones=new List<EFT.Interactive.Corpse>();
  try{
   var copy=editor.GetMethod("CaptureCorpse",Flags)!.Invoke(null,new object[]{source})!;
   editor.GetMethod("PlaceCorpse",Flags)!.Invoke(null,new object[]{copy,world.MainPlayer.Position+Vector3.up*2});
   for(int i=0;i<world.LootItems.Count;i++){var body=world.LootItems.GetByIndex(i)?.TryCast<EFT.Interactive.Corpse>();if(body!=null&&!before.Contains(body.Pointer)&&body.PlayerProfileID.StartsWith("editor-corpse-"))clones.Add(body);}
   if(clones.Count!=1)throw new Exception("Expected one temporary corpse copy");
   var temporary=clones[0];var pointer=temporary.Pointer;var root=temporary.gameObject;
   var colliders=temporary.GetComponentsInChildren<Collider>(true).ToArray();
   var owner=temporary.ItemOwner.Cast<EFT.InventoryLogic.IItemOwner>();
   removal.Invoke(null,new object[]{world,temporary,true});
   bool listed=false;for(int i=0;i<world.LootItems.Count;i++)listed|=world.LootItems.GetByIndex(i)?.Pointer==pointer;
   bool active=colliders.Any(c=>c!=null&&c.enabled&&c.gameObject.activeInHierarchy);
   bool passed=!listed&&!active&&(root==null||!root.activeSelf)&&!world.ItemOwners.ContainsKey(owner)&&source!=null&&source.gameObject.activeInHierarchy;
   if(!passed)throw new Exception("Temporary corpse retained a registry, active collider or root, or changed the source");
   File.WriteAllText(Path.Combine(context.DataDirectory,"corpse.json"),JsonSerializer.Serialize(new{passed,colliders=colliders.Length,worldRegistrationRemoved=true,itemOwnerRemoved=true,interactionDisabled=true,sourcePreserved=true,utc=DateTime.UtcNow}));
   clones.Clear();
  }catch(Exception e){File.WriteAllText(Path.Combine(context.DataDirectory,"corpse-error.txt"),e.ToString());}
  finally{foreach(var body in clones)if(body!=null)try{removal.Invoke(null,new object[]{world,body,false});}catch{body.gameObject.SetActive(false);UnityEngine.Object.Destroy(body.gameObject);}}
 }
 public void LateTick(){}
 public void Draw(){
  if(done||core==null||Event.current.type!=EventType.Repaint)return;done=true;
  var node=new GameObject("SPT temporary material restoration check"){hideFlags=HideFlags.HideAndDontSave};node.SetActive(false);
  var highlight=core.GetType("LocalSpt5Esp.EditorTargetHighlight")!;
  Material? first=null,second=null,external=null;
  try{
   var shader=Shader.Find("Hidden/Internal-Colored")??throw new Exception("Test shader unavailable");
   first=new Material(shader);second=new Material(shader);external=new Material(shader);
   var source=node.AddComponent<MeshRenderer>();source.sharedMaterials=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Material>(new[]{first,second});
   void Call(string name,params object[] args)=>highlight.GetMethod(name,Flags)!.Invoke(null,args);
   void Check(bool value,string message){if(!value)throw new Exception(message);}
   Call("Apply",source);var applied=source.sharedMaterials;
   Check(applied.Length==2&&applied[0].Pointer==applied[1].Pointer&&applied[0].Pointer!=first.Pointer,"Highlight covers every original material slot");
   Check(node.GetComponentsInChildren<Renderer>(true).Length==1,"Highlight cloned an additional renderer");
   Call("Clear");var restored=source.sharedMaterials;
   Check(restored[0].Pointer==first.Pointer&&restored[1].Pointer==second.Pointer,"Normal material restoration failed");
   Call("Apply",source);var mixed=source.sharedMaterials;mixed[1]=external;source.sharedMaterials=mixed;
   Call("Clear");restored=source.sharedMaterials;
   Check(restored[0].Pointer==first.Pointer&&restored[1].Pointer==external.Pointer,"Cleanup overwrote an external material change");
   Check(source.gameObject.activeSelf==false&&source!=null,"Cleanup changed or destroyed the source object");
   File.WriteAllText(Path.Combine(context!.DataDirectory,"materials.json"),JsonSerializer.Serialize(new{passed=true,checks=5,originalRenderer=true,slotRestore=true,externalUpdatePreserved=true,utc=DateTime.UtcNow}));
  }catch(Exception e){File.WriteAllText(Path.Combine(context!.DataDirectory,"materials-error.txt"),e.ToString());}
  finally{highlight.GetMethod("Clear",Flags)!.Invoke(null,null);UnityEngine.Object.Destroy(node);if(first!=null)UnityEngine.Object.Destroy(first);if(second!=null)UnityEngine.Object.Destroy(second);if(external!=null)UnityEngine.Object.Destroy(external);}
 }
 public void Shutdown(){}
}