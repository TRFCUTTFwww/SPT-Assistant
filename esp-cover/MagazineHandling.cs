using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;
using LoadProcess = EFT.Player.PlayerInventoryController.LoadMagazineProcess;
using UnloadProcess = EFT.Player.PlayerInventoryController.UnloadMagazineProcess;

namespace LocalSpt5Esp;

internal static class MagazineHandling
{
    internal static ConfigEntry<bool> InstantLoad = null!, InstantUnload = null!;
    static float nextWarning;
    internal static void Initialize(Plugin plugin)
    {
        const string section = "28. 武器便利";
        InstantLoad = FeatureConfig.Bind(section, "Instant magazine loading", "秒装弹", true, "取消自己的弹匣逐发装弹等待，保留原生弹药转移与库存校验。");
        InstantUnload = FeatureConfig.Bind(section, "Instant magazine unloading", "秒卸弹", true, "取消自己的弹匣逐发卸弹等待，保留原生弹药转移与库存校验。");
        var load = AccessTools.DeclaredMethod(typeof(LoadProcess), nameof(LoadProcess.Start)) ?? throw new MissingMethodException(typeof(LoadProcess).FullName, nameof(LoadProcess.Start));
        var unload = AccessTools.DeclaredMethod(typeof(UnloadProcess), nameof(UnloadProcess.Start)) ?? throw new MissingMethodException(typeof(UnloadProcess).FullName, nameof(UnloadProcess.Start));
        plugin.Patches.Patch(load, prefix: new HarmonyMethod(typeof(MagazineHandling), nameof(BeforeLoad)));
        plugin.Patches.Patch(unload, prefix: new HarmonyMethod(typeof(MagazineHandling), nameof(BeforeUnload)));
    }
    static bool Owned(InventoryController? controller)
    {
        var local = Singleton<GameWorld>.Instance?.MainPlayer;
        return controller != null && local?.IsYourPlayer == true && local.HealthController?.IsAlive == true &&
            local.InventoryController?.Pointer == controller.Pointer;
    }
    static void BeforeLoad(LoadProcess __instance)
    {
        try
        {
            if (!InstantLoad.Value || !Owned(__instance._inventoryController)) return;
            __instance._loadOneAmmoSpeed = 0;
            __instance._cooldown = 0;
        }
        catch (Exception error) { Warn(error); }
    }
    static void BeforeUnload(UnloadProcess __instance)
    {
        try
        {
            if (!InstantUnload.Value || !Owned(__instance._inventoryController)) return;
            __instance._loadOneAmmoSpeed = 0;
            __instance._cooldown = 0;
        }
        catch (Exception error) { Warn(error); }
    }
    static void Warn(Exception error)
    {
        if (Time.unscaledTime < nextWarning) return;
        nextWarning = Time.unscaledTime + 10;
        Plugin.Self.Log.LogWarning("Magazine handling: " + error.Message);
    }
}
