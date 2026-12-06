using System;
using System.Diagnostics;
using System.Text;
namespace LocalSpt5Esp;

internal enum CostStage { General, Heartbeat, Bitcoin, Loot, Weapons, Containers, Combat, Exits, Navigation, AiTools, World, Tint, Scan, Chat, Inventory, AIProtection, Market, FunItems, EditorUpdate, ProfileUpdate, EffectsUpdate, MenuUpdate, OverlayGUI, EditorGUI, MenuGUI, OtherGUI, DifficultyUpdate, QuestUpdate, CraftUpdate, CultistUpdate, ScavUpdate,CornerUpdate, BackupUpdate, StashUpdate, HomeUpdate, MiscUpdate, SniperUpdate, ScanSetup, ScanPopulation, ScanPeople, ScanTint, ScanCorpses, ScanLoot, ScanContainers, GeneralPickup, GeneralPoints, GeneralQuest, GeneralHazards, GeneralCabinets, GeneralRaid, CornerSnapshot, CornerLiveScript, NightVisionLighting, NightVisionLightScan, Nw11Render, WorldBuffs, WorldTransit, WorldStatus, ScopeBoxes, WorldWeapons, RaidStashUpdate, BtrTransferUpdate, ItemPoolUpdate, WeaponGuardUpdate, PictureUpdate, AmmoCompatibilityUpdate, EditorInputUpdate, EditorLibraryUpdate, EditorContainersUpdate, EditorRenderingUpdate, HudPicture, HudWarehouse, HudStatus, HudVitals, HudMagazine, HudArmor, HudOther, HudNavigation, HudHits, HudIncoming, HudPopulation, HudExfil, HudChat, HudRaidClock, HudAggro, HudDamagePreview, WorldOverlayGui, RaidClockUpdate }
// Fixed counters; no delegates, closures or per-frame formatting on the hot path.
internal static class RuntimeCosts {
 static readonly long[] ticks=new long[Enum.GetValues<CostStage>().Length],peaks=new long[ticks.Length];
 internal static void Mark(ref long stamp,CostStage stage){long now=Stopwatch.GetTimestamp(),elapsed=now-stamp;int i=(int)stage;ticks[i]+=elapsed;peaks[i]=Math.Max(peaks[i],elapsed);stamp=now;}
 internal static object[] Snapshot(){double scale=1000d/System.Diagnostics.Stopwatch.Frequency;var result=new object[ticks.Length];for(int i=0;i<ticks.Length;i++)result[i]=new{name=((CostStage)i).ToString(),totalMs=ticks[i]*scale,peakMs=peaks[i]*scale};return result;}
 internal static void Report(int frames){
  if(frames>=30){double scale=1000d/Stopwatch.Frequency;var text=new StringBuilder("CPU stages per frame (average/peak ms): ");
   for(int i=0;i<ticks.Length;i++)if(ticks[i]>0)text.Append((CostStage)i).Append('=').Append((ticks[i]*scale/frames).ToString("F3")).Append('/').Append((peaks[i]*scale).ToString("F3")).Append(' ');
   Plugin.Self.Log.LogInfo(text.ToString());
  }
  Array.Clear(ticks);Array.Clear(peaks);
 }
}
