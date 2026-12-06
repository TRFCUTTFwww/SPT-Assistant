using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;

namespace LocalSpt5Esp;

internal static partial class AmmoTuning
{
    static Dictionary<string, AmmoRule> rules = new(StringComparer.Ordinal);
    static readonly Dictionary<IntPtr, Flight> flights = new();
    static AmmoProfileStore? profileStore;
    static bool globalEnabled = true;
    static string activeProfile = "", problem = "";
    static string[] profileNames = [];
    static float nextError;
    static bool unreadable;
    static readonly AmmoRule missing = new("");

    sealed class Flight(AmmoRule rule, bool global, float damage, float penetration, float ricochet)
    {
        internal readonly AmmoRule Rule = rule;
        internal readonly bool Global = global;
        internal readonly float NativeDamage = damage, NativePenetration = penetration, NativeRicochet = ricochet;
        internal float ReferenceDamage = damage, ReferencePenetration = penetration, ReferenceRicochet = ricochet;
        internal float DamageRatio = 1, PenetrationRatio = 1;
    }

    internal static void Initialize(Plugin plugin, string pluginDirectory)
    {
        try
        {
            profileStore = new(Path.Combine(pluginDirectory, "ammo-configs.sqlite"));
            if (profileStore.Working() is { } working) SetPlan(working.Name, working.Plan);
            else
            {
                string legacy = Path.Combine(pluginDirectory, "ammo-tuning.json");
                var plan = new AmmoPlan(true, PresetStorage.Load<AmmoRule>(legacy));
                string name = File.Exists(legacy) ? "迁移配置" : "默认";
                profileStore.SaveNamed(name, plan); SetPlan(name, plan);
            }
            profileNames = profileStore.Names();
        }
        catch (Exception error) { unreadable = true; problem = "子弹方案读取失败：" + error.Message; }
        var signature = new[] { typeof(Ammo), typeof(UnityEngine.Vector3), typeof(UnityEngine.Vector3), typeof(int),
            typeof(UnityEngine.Vector3), typeof(int), typeof(Item), typeof(float), typeof(int) };
        var create = AccessTools.DeclaredMethod(typeof(BallisticsCalculator), "CreateShot", signature)
            ?? throw new MissingMethodException(typeof(BallisticsCalculator).FullName, "CreateShot");
        plugin.Patches.Patch(create, postfix: new HarmonyMethod(typeof(AmmoTuning), nameof(CreatedShot)) { priority = Priority.Last });
        plugin.Patches.Patch(AccessTools.Method(typeof(Shot), "HandleCollision"),
            prefix: new HarmonyMethod(typeof(AmmoTuning), nameof(BeforeCollision)) { priority = Priority.First });
        plugin.Patches.Patch(AccessTools.Method(typeof(Shot), "PrepareToPool"), prefix: new HarmonyMethod(typeof(AmmoTuning), nameof(Returning)));
    }

    static bool Configured(Shot shot, out AmmoRule rule)
    {
        rule = missing;
        return shot.Ammo?.TryCast<Ammo>() is { } ammo && ammo.AmmoTemplate?.HasGrenaderComponent == false &&
            rules.TryGetValue(ammo.StringTemplateId, out rule!);
    }

    static void CreatedShot(Shot __result)
    {
        if (__result == null) return;
        flights.Remove(__result.Pointer);
        if (__result.Parent != null || !Configured(__result, out var rule)) return;
        try
        {
            var state = new Flight(rule, globalEnabled, __result.Damage, __result.PenetrationPower, __result.RicochetChance);
            var values = AmmoTuningRules.Resolve(rule, null, globalEnabled);
            if (values.Damage is { } damage) __result.Damage = damage.Native;
            if (values.Penetration is { } penetration) __result.PenetrationPower = penetration.Native;
            if (values.Ricochet is { } ricochet) __result.RicochetChance = ricochet.Native;
            state.ReferenceDamage = __result.Damage; state.ReferencePenetration = __result.PenetrationPower; state.ReferenceRicochet = __result.RicochetChance;
            flights[__result.Pointer] = state;
        }
        catch (Exception error) { Failed(error); }
    }

    static Flight? State(Shot shot)
    {
        if (flights.TryGetValue(shot.Pointer, out var state)) return state;
        var parent = shot.Parent;
        for (int depth = 0; parent != null && depth < 64; depth++, parent = parent.Parent)
            if (flights.TryGetValue(parent.Pointer, out var source))
                return flights[shot.Pointer] = new Flight(source.Rule, source.Global, source.NativeDamage, source.NativePenetration, source.NativeRicochet)
                {
                    ReferenceDamage = source.ReferenceDamage, ReferencePenetration = source.ReferencePenetration,
                    ReferenceRicochet = source.ReferenceRicochet, DamageRatio = source.DamageRatio, PenetrationRatio = source.PenetrationRatio
                };
        if (!Configured(shot, out var rule)) return null;
        var template = shot.Ammo!.TryCast<Ammo>()!.AmmoTemplate;
        var values = AmmoTuningRules.Resolve(rule, null, globalEnabled);
        return flights[shot.Pointer] = new Flight(rule, globalEnabled, template.Damage, template.PenetrationPower, template.RicochetChance)
        {
            ReferenceDamage = values.Damage?.Native ?? template.Damage,
            ReferencePenetration = values.Penetration?.Native ?? template.PenetrationPower,
            ReferenceRicochet = values.Ricochet?.Native ?? template.RicochetChance
        };
    }

    static Player? Victim(Shot shot)
    {
        var collider = shot.HitCollider;
        if (collider == null) return null;
        var body = collider.GetComponent<BodyPartCollider>() ?? collider.GetComponent<BaseBallistic>()?.Get(shot.HitPoint)?.TryCast<BodyPartCollider>();
        var actor = body?.Player?.TryCast<Player>();
        var world = Singleton<GameWorld>.Instance;
        if (actor == null && world?.PlayersColliders?.TryGetValue(collider, out var registered) == true) actor = registered.TryCast<Player>();
        actor ??= collider.GetComponentInParent<Player>();
        if (actor == null && body?.PlayerProfileID is { Length: > 0 } id && world?.AllAlivePlayersList is { } players)
            foreach (var player in players) if (player?.ProfileId == id) { actor = player; break; }
        return actor;
    }

    static void BeforeCollision(Shot __instance)
    {
        if (__instance == null || rules.Count == 0 && flights.Count == 0) return;
        try
        {
            var victim = Victim(__instance);
            ApplyTarget(__instance, victim == null ? null : FikaTeams.IsAi(victim) ? AmmoAudience.Ai : AmmoAudience.Player);
        }
        catch (Exception error) { Failed(error); }
    }

    static void ApplyTarget(Shot shot, AmmoAudience? target)
    {
        var state = State(shot);
        if (state == null) return;
        var values = AmmoTuningRules.Resolve(state.Rule, target, state.Global);
        float damage = values.Damage?.Native ?? state.NativeDamage, penetration = values.Penetration?.Native ?? state.NativePenetration,
            ricochet = values.Ricochet?.Native ?? state.NativeRicochet;
        float damageRatio = Ratio(shot.Damage, state.ReferenceDamage, state.DamageRatio);
        float penetrationRatio = Ratio(shot.PenetrationPower, state.ReferencePenetration, state.PenetrationRatio);
        if (state.ReferenceDamage == 0 && state.ReferencePenetration != 0) damageRatio = penetrationRatio;
        if (state.ReferencePenetration == 0 && state.ReferenceDamage != 0) penetrationRatio = damageRatio;
        shot.Damage = AmmoTuningRules.Retarget(shot.Damage, state.ReferenceDamage, damage, damageRatio);
        shot.PenetrationPower = AmmoTuningRules.Retarget(shot.PenetrationPower, state.ReferencePenetration, penetration, penetrationRatio);
        shot.RicochetChance = AmmoTuningRules.Retarget(shot.RicochetChance, state.ReferenceRicochet, ricochet);
        state.ReferenceDamage = damage; state.ReferencePenetration = penetration; state.ReferenceRicochet = ricochet;
        state.DamageRatio = damageRatio; state.PenetrationRatio = penetrationRatio;
    }
    static float Ratio(float value, float reference, float fallback)
    {
        double result = reference == 0 ? fallback : (double)value / reference;
        return double.IsFinite(result) && result >= -float.MaxValue && result <= float.MaxValue ? (float)result : fallback;
    }
    static void Returning(Shot __instance) => flights.Remove(__instance.Pointer);
    static void Failed(Exception error)
    {
        if (UnityEngine.Time.unscaledTime < nextError) return;
        nextError = UnityEngine.Time.unscaledTime + 10;
        Plugin.Self.Log.LogWarning("Ammo tuning: " + error.Message);
    }

    static AmmoRule Rule(string id) => rules.GetValueOrDefault(id) ?? missing with { Id = id };

    internal static AmmoPreview Preview(string id, float damage, float penetration, float ricochet, AmmoAudience? target = null) =>
        rules.TryGetValue(id, out var rule) ? AmmoTuningRules.Preview(rule, target, globalEnabled, damage, penetration, ricochet)
            : new(damage, penetration, ricochet, false);

    static void Store(string id, AmmoAudience scope, AmmoValues? values)
    {
        Writable();
        if (!AmmoTuningRules.TemplateId(id) || values != null && !AmmoTuningRules.Valid(values))
            throw new ArgumentException("子弹模板或数值无效。");
        var updated = new Dictionary<string, AmmoRule>(rules, StringComparer.Ordinal);
        var row = Rule(id).With(scope, values);
        if (row.Empty) updated.Remove(id); else updated[id] = row;
        profileStore!.SaveWorking(activeProfile, Plan(updated)); rules = updated;
    }

    static AmmoPlan Plan(Dictionary<string, AmmoRule>? values = null, bool? global = null) =>
        new(global ?? globalEnabled, (values ?? rules).Values.OrderBy(row => row.Id, StringComparer.Ordinal).ToList());
    static void Writable() { if (unreadable || profileStore == null) throw new InvalidOperationException("请先修复子弹方案数据库，避免覆盖现有设置。"); }
    static void SetGlobal(bool enabled)
    {
        Writable(); profileStore!.SaveWorking(activeProfile, Plan(global: enabled)); globalEnabled = enabled;
    }
    static void SaveProfile(string name)
    {
        Writable(); name = name.Trim(); var updated = DraftRules();
        profileStore!.SaveNamed(name, Plan(updated)); rules = updated; activeProfile = name; profileNames = profileStore.Names();
    }
    static void LoadProfile(string name)
    {
        Writable(); var plan = profileStore!.Read(name); _ = plan.Validate();
        profileStore.SaveWorking(name, plan); SetPlan(name, plan); ResetDrafts();
    }
    static void SetPlan(string name, AmmoPlan plan) { rules = plan.Validate(); globalEnabled = plan.GlobalEnabled; activeProfile = name; }

    internal static void Reset()
    {
        rules.Clear(); flights.Clear(); profileStore = null; globalEnabled = true;
        activeProfile = problem = ""; profileNames = []; unreadable = false;
        catalog = null; filtered = []; ResetDrafts();
    }
}
