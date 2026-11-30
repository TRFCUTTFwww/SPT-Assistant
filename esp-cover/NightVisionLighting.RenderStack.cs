using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using RenderStackStructure.Core;
using Area=RenderStackStructure.Features.CustomLights.AreaLightFeatureRenderer;
using Tube=RenderStackStructure.Features.CustomLights.TubeLightFeatureRenderer;
using Volume=RenderStackStructure.VolumetricsStructure.VolumetricLightRenderer;
namespace LocalSpt5Esp;
internal static partial class NightVisionLighting {
 sealed record RenderStackSource(FeatureContext Context,InjectionPoint Point,CommandBuffer Buffer,Func<bool>? StillAttached);
 static readonly Dictionary<(IntPtr,IntPtr,IntPtr),RenderStackSource> renderStackSources=new();
 static readonly HashSet<(IntPtr,IntPtr,IntPtr)> renderStackDetached=new();
 static long renderStackMaskChanges;
 static void InitializeRenderStack(Plugin plugin){
  void After(Type type,string patch)=>plugin.Patches.Patch(AccessTools.Method(type,"Render"),postfix:new HarmonyMethod(typeof(NightVisionLighting),patch));
  After(typeof(Area),nameof(RenderStackAreaRendered));After(typeof(Tube),nameof(RenderStackTubeRendered));After(typeof(Volume),nameof(RenderStackVolumeRendered));
 }
 static void RenderStackAreaRendered(Area __instance){try{TrackRenderStack(__instance._featureContext,__instance._feature?.Profile?._injectionPoint,__instance._commandBuffer);}catch(Exception e){Fail(e);}}
 static void RenderStackTubeRendered(Tube __instance){try{TrackRenderStack(__instance._featureContext,__instance._feature?.Profile?._injectionPoint,__instance._commandBuffer);}catch(Exception e){Fail(e);}}
 static void RenderStackVolumeRendered(Volume __instance){try{
  TrackRenderStack(__instance._featureContext,__instance._profile?.PreLightPoint,__instance._preLightPass,()=>__instance._buffersAttached);
  TrackRenderStack(__instance._featureContext,__instance._profile?.PostRenderPoint,__instance._postRenderPass,()=>__instance._buffersAttached);
 }catch(Exception e){Fail(e);}}
 static void TrackRenderStack(FeatureContext? context,InjectionPoint? point,CommandBuffer? buffer,Func<bool>? attached=null){
  if(!acceptSources||context==null||point==null||buffer==null||buffer.m_Ptr==IntPtr.Zero)return;
  var key=(context.Pointer,point.Pointer,buffer.Pointer);
  if(!renderStackSources.TryGetValue(key,out var source))renderStackSources[key]=source=new(context,point,buffer,attached);
  if(Suppress(context.Camera))MaskRenderStack(key,source);
 }
 static bool Collection(RenderStackSource source,out OrderedBufferCollection collection){collection=null!;var map=source.Context._renderOrderManager?._map;return map!=null&&map.TryGetValue(source.Point,out collection);}
 static bool Contains(OrderedBufferCollection collection,RenderStackSource source){var entries=collection._containers;if(entries==null)return false;for(int i=0;i<entries.Count;i++){var entry=entries[i];if(entry.Point.Pointer==source.Point.Pointer&&entry.Buffer.Pointer==source.Buffer.Pointer)return true;}return false;}
 static void MaskRenderStack((IntPtr,IntPtr,IntPtr) key,RenderStackSource source){
  if(source.Context.Camera==null||source.Buffer.m_Ptr==IntPtr.Zero||!Collection(source,out var collection)||!Contains(collection,source))return;
  // Remove through the native order manager so rebuilding another feature's
  // buffers cannot silently reattach this light. Keep the feature enabled.
  collection.RemoveCommandBuffer(source.Point,source.Buffer);renderStackDetached.Add(key);renderStackMaskChanges++;
 }
 static void MaskRenderStack(Camera camera){foreach(var pair in renderStackSources)if(pair.Value.Context.Camera?.Pointer==camera.Pointer)MaskRenderStack(pair.Key,pair.Value);}
 static void RestoreRenderStackBuffers(bool onlyInactive=false){
  foreach(var key in renderStackDetached.ToArray()){
   var source=renderStackSources[key];
   if(onlyInactive&&Suppress(source.Context.Camera))continue;
   renderStackDetached.Remove(key);
   try{
    if(source.Context.Camera==null||source.Buffer.m_Ptr==IntPtr.Zero||source.StillAttached?.Invoke()==false||!Collection(source,out var collection))continue;
    if(!Contains(collection,source))collection.AddCommandBuffer(source.Point,source.Buffer);
   }catch(Exception e){Warn(e);nightResetNeeded=true;}
  }
 }
}
