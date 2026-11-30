using System;
using System.IO;
using BepInEx.Configuration;
using Comfort.Common;
using EFT.Settings;
using EFT.Settings.Graphics;
using UnityEngine;
namespace LocalSpt5Esp;

// Apply the clear-image profile through the native settings provider so the
// active renderer and saved settings agree. Leave unrelated quality untouched.
internal static class GraphicsRepair {
 internal static ConfigEntry<bool> KeepClear=null!;
 internal static void Initialize()=>KeepClear=FeatureConfig.Bind("1. ESP","Keep clear graphics","保持清晰画面",true,"保持原生渲染、TAA 高，关闭 FSR/DLSS、噪点和色差。使用其他抗锯齿设置前可关闭。");
 static float next;static Il2CppSystem.Threading.Tasks.Task? saving;static int failures;
 static string Request=>Path.Combine(BepInEx.Paths.PluginPath,"LocalSpt5ESP","runtime","repair-graphics.request");
 internal static Il2CppSystem.Threading.Tasks.Task MaximumQuality(){
  var provider=Singleton<SettingsManager>.Instance?.Graphics??throw new InvalidOperationException("画面设置尚未就绪。");
  var settings=provider.Settings;
  KeepClear.Value=false;Plugin.Self.Config.Save();
  settings.TextureQuality.Value=2;settings.ShadowsQuality.Value=3;settings.CloudsQuality.Value=CloudsMode.High;
  settings.OverallVisibility.Value=3000;settings.LodBias.Value=4;
  settings.Ssao.Value=ESSAOMode.ColoredHighestQuality;settings.SSR.Value=ESSRMode.Ultra;settings.VolumetricLight.Value=ESSRMode.Ultra;
  settings.HighQualityFog.Value=true;settings.GrassShadow.Value=true;settings.HighQualityColor.Value=true;settings.SdTarkovStreets.Value=false;
  settings.AnisotropicFiltering.Value=AnisotropicFiltering.Enable;
  settings.DLSSMode.Value=EDLSSMode.Off;settings.FSR2Mode.Value=EFSR2Mode.Off;settings.FSR3Mode.Value=EFSR3Mode.Off;settings.SuperSampling.Value=ESamplingMode.Off;
  settings.AntiAliasing.Value=EAntialiasingMode.TAA_High;settings.Noise.Value=false;settings.ChromaticAberrations.Value=false;
  return provider.Save();
 }
 internal static object Diagnostics(){var settings=Singleton<SettingsManager>.Instance?.Graphics?.Settings;return new{keepClear=KeepClear.Value,repairRequested=File.Exists(Request),dlss=settings?.DLSSMode.Value.ToString(),dlssQualityAllowed=settings?.IsDLSSModeAllowed(EDLSSMode.Quality),antiAliasing=settings?.AntiAliasing.Value.ToString(),textureQuality=settings?.TextureQuality.Value,shadowQuality=settings?.ShadowsQuality.Value,clouds=settings?.CloudsQuality.Value.ToString(),visibility=settings?.OverallVisibility.Value,lod=settings?.LodBias.Value,ssao=settings?.Ssao.Value.ToString(),ssr=settings?.SSR.Value.ToString(),volumetrics=settings?.VolumetricLight.Value.ToString(),highQualityFog=settings?.HighQualityFog.Value,grassShadow=settings?.GrassShadow.Value,highQualityColor=settings?.HighQualityColor.Value};}
 internal static void Tick(){
  if(Time.unscaledTime<next)return;next=Time.unscaledTime+1;
  try{
   if(saving!=null){
    if(!saving.IsCompleted)return;
    if(saving.IsFaulted||saving.IsCanceled)throw new IOException("Native graphics settings save failed");
    File.Delete(Request);saving=null;failures=0;
    Plugin.Self.Log.LogInfo("Graphics repair saved: native rendering, TAA High, FSR/DLSS off, noise/chromatic aberration off");return;
   }
   bool requested=File.Exists(Request);if(!requested&&!KeepClear.Value)return;
   var provider=Singleton<SettingsManager>.Instance?.Graphics;var settings=provider?.Settings;if(settings==null)return;
   bool changed=settings.DLSSMode.Value!=EDLSSMode.Off||settings.FSR2Mode.Value!=EFSR2Mode.Off||settings.FSR3Mode.Value!=EFSR3Mode.Off||settings.SuperSampling.Value!=ESamplingMode.Off||settings.AntiAliasing.Value!=EAntialiasingMode.TAA_High||settings.Noise.Value||settings.ChromaticAberrations.Value||settings.AnisotropicFiltering.Value!=AnisotropicFiltering.Enable;
   if(!changed&&!requested)return;
   settings.DLSSMode.Value=EDLSSMode.Off;settings.FSR2Mode.Value=EFSR2Mode.Off;settings.FSR3Mode.Value=EFSR3Mode.Off;
   settings.SuperSampling.Value=ESamplingMode.Off;settings.AntiAliasing.Value=EAntialiasingMode.TAA_High;
   settings.Noise.Value=false;settings.ChromaticAberrations.Value=false;
   settings.AnisotropicFiltering.Value=AnisotropicFiltering.Enable;
   saving=provider!.Save();
  }catch(Exception e){saving=null;next=Time.unscaledTime+Math.Min(60,5*++failures);Plugin.Self.Log.LogError("Graphics repair failed (will retry): "+e);}
 }
}
