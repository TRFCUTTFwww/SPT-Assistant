using System.Reflection;
using LocalSpt5Esp;

namespace UnityEngine
{
    internal struct Vector3 { }
    internal static class Time { internal static float unscaledTime = 30; }
    internal sealed class Collider
    {
        internal object? Component;
        internal EFT.Player? Parent;
        internal T? GetComponent<T>() where T : class => Component as T;
        internal T? GetComponentInParent<T>() where T : class => Parent as T;
    }
}
internal class NativeObject
{
    static long next;
    internal IntPtr Pointer = new(Interlocked.Increment(ref next));
    internal T? TryCast<T>() where T : class => this as T;
}
internal class BaseBallistic : NativeObject { internal BodyPartCollider? Body; internal BaseBallistic? Get(UnityEngine.Vector3 point) => Body ?? this; }
internal sealed class BodyPartCollider : BaseBallistic { internal EFT.Player? Player; internal string PlayerProfileID = ""; }
namespace Comfort.Common { internal static class Singleton<T> { internal static T Instance = default!; } }
namespace EFT
{
    internal sealed class GameWorld
    {
        internal IntPtr Pointer = new(1);
        internal Player? MainPlayer;
        internal List<Player> AllAlivePlayersList = new();
        internal Dictionary<UnityEngine.Collider, Player> PlayersColliders = new();
    }
    internal sealed class Player : NativeObject {
        internal int RaidId; internal bool IsAI, IsYourPlayer; internal string ProfileId = "";
        internal Health HealthController = new();
        internal EFT.InventoryLogic.InventoryController InventoryController = new();
        internal sealed class Health { internal bool IsAlive = true; }
        internal sealed class PlayerInventoryController {
            internal sealed class LoadMagazineProcess {
                internal EFT.InventoryLogic.InventoryController? _inventoryController;
                internal float _loadOneAmmoSpeed = 2, _cooldown = 7;
                internal void Start() { }
            }
            internal sealed class UnloadMagazineProcess {
                internal EFT.InventoryLogic.InventoryController? _inventoryController;
                internal float _loadOneAmmoSpeed = 3, _cooldown = 8;
                internal void Start() { }
            }
        }
    }
}
namespace EFT.InventoryLogic
{
    internal class InventoryController : NativeObject { }
    internal class Item
    {
        internal string StringTemplateId = "";
        internal T? TryCast<T>() where T : class => this as T;
    }
    internal sealed class Ammo : Item { internal Template AmmoTemplate = new(); }
    internal sealed class Template { internal bool HasGrenaderComponent; internal float Damage = 50, PenetrationPower = 30, RicochetChance = .15f; }
}
namespace EFT.Ballistics
{
    internal sealed class Shot : NativeObject
    {
        internal EFT.InventoryLogic.Item? Ammo;
        internal Shot? Parent;
        internal int PlayerRaidId;
        internal float Damage, PenetrationPower, RicochetChance;
        internal UnityEngine.Collider? HitCollider;
        internal UnityEngine.Vector3 HitPoint;
        internal void HandleCollision() { }
        internal void PrepareToPool() { }
    }
    internal sealed class BallisticsCalculator
    {
        internal Shot CreateShot(EFT.InventoryLogic.Ammo ammo, UnityEngine.Vector3 origin, UnityEngine.Vector3 direction,
            int fireIndex, UnityEngine.Vector3 abc, int playerRaidId, EFT.InventoryLogic.Item weapon, float speedFactor, int fragmentIndex) => new();
    }
}
namespace HarmonyLib
{
    internal sealed class HarmonyMethod(Type type, string name)
    {
        internal int priority;
        internal MethodInfo Method = type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;
    }
    internal static class Priority { internal const int Last = 0, First = 800; }
    internal static class AccessTools
    {
        internal static MethodInfo? DeclaredMethod(Type type, string name, Type[] signature) => type.GetMethod(name,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, signature);
        internal static MethodInfo? DeclaredMethod(Type type, string name) => type.GetMethod(name,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
        internal static MethodInfo Method(Type type, string name) => type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    }
    internal sealed class Harmony
    {
        static readonly Dictionary<string, MethodInfo> hooks = new();
        internal void Patch(MethodInfo method, HarmonyMethod? postfix = null, HarmonyMethod? prefix = null) { hooks[method.Name] = (postfix ?? prefix)!.Method; hooks[method.DeclaringType!.FullName + "." + method.Name] = (postfix ?? prefix)!.Method; }
        internal static void Starting(object process) => hooks[process.GetType().FullName + ".Start"].Invoke(null, [process]);
        internal static void Created(EFT.Ballistics.Shot shot) => hooks["CreateShot"].Invoke(null, [shot]);
        internal static void Collision(EFT.Ballistics.Shot shot) => hooks["HandleCollision"].Invoke(null, [shot]);
        internal static void Returning(EFT.Ballistics.Shot shot) => hooks["PrepareToPool"].Invoke(null, [shot]);
    }
}
namespace LocalSpt5Esp
{
    internal static class FeatureConfig {
        internal static BepInEx.Configuration.ConfigEntry<T> Bind<T>(string section,string key,string label,T value,string description) => new(value);
    }
    internal static class FikaTeams { internal static bool IsAi(EFT.Player actor) => actor.IsAI; }
    internal sealed class Log { internal List<string> Warnings = new(); internal void LogWarning(string message) => Warnings.Add(message); }
    internal sealed class Plugin
    {
        internal static Plugin Self = new();
        internal HarmonyLib.Harmony Patches = new();
        internal Log Log = new();
    }
    internal static partial class AmmoTuning
    {
        static AmmoTuningRules.Round[]? catalog;
        static AmmoTuningRules.Round[] filtered = [];
        internal static void SaveTest(string id, AmmoAudience scope, AmmoValues? values) => Store(id, scope, values);
        internal static int SavedCount => rules.Count;
        static void ResetDrafts() { }
        static Dictionary<string, AmmoRule> DraftRules() => new(rules);
        internal static void GlobalTest(bool value) => SetGlobal(value);
        internal static void SaveProfileTest(string name) => SaveProfile(name);
        internal static void LoadProfileTest(string name) => LoadProfile(name);
        internal static bool GlobalTestValue => globalEnabled;
        internal static string ProfileTestValue => activeProfile;
    }
}
namespace BepInEx.Configuration {
    internal sealed class ConfigEntry<T>(T value) { internal T Value = value; }
}
