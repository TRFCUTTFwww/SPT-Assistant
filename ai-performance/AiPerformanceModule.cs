using System.Text.Json;
using Comfort.Common;
using EFT;
using HarmonyLib;
using Local.ModHost;
using UnityEngine;

namespace Local.AiPerformance;

public sealed class AiPerformanceModule : IHotModule {
    sealed class Entry {
        internal IntPtr Owner, Actor;
        internal string Profile = "";
        internal double Created, LastCombat = double.NegativeInfinity;
        internal float Distance;
        internal bool Priority, Special;
        internal readonly SensingGate Gate;
        internal Entry(IntPtr sensor) { Gate = new(unchecked((ulong)sensor.ToInt64())); }
    }
    static AiPerformanceModule? active;
    static readonly JsonSerializerOptions json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    readonly Dictionary<IntPtr, Entry> entries = new();
    readonly HashSet<IntPtr> seen = new(), humanGroups = new();
    readonly List<(IntPtr Sensor, Entry State)> ordered = new();
    readonly List<Player> humans = new();
    readonly List<Vector3> humanPositions = new();
    ModuleContext? context;
    Settings settings = new();
    string configPath = "";
    DateTime configStamp;
    IntPtr world;
    double nextScan, nextConfig, nextStatus, nextWarning, lastTick;
    int botCount;
    long allowed, skipped;
    bool ready, faulted;
    public int ApiVersion => 1;
    public string Version => "1.0.0";
    public bool CanReload => true;

    public void Initialize(ModuleContext context) {
        this.context = context;
        context.OnShutdown(Clear);
        configPath = Path.Combine(context.DataDirectory, "settings.json");
        if (!File.Exists(configPath)) File.WriteAllText(configPath, JsonSerializer.Serialize(settings, json));
        ReadConfig();
        active = this;
        // In 48982 the periodic wrapper calls this method directly. UpdateLook
        // does not change task completion fields or run the bot mover.
        var method = AccessTools.DeclaredMethod(typeof(LookSensor), nameof(LookSensor.UpdateLook), new[] { typeof(float) })
            ?? throw new MissingMethodException("48982 LookSensor.UpdateLook(float) unavailable.");
        if (method.ReturnType != typeof(void) || method.IsAbstract) throw new InvalidOperationException("Unsupported visual sensor entry point.");
        new Harmony(context.PatchId).Patch(method, prefix: new HarmonyMethod(typeof(AiPerformanceModule), nameof(BeforeLook)));
        context.Log(LogLevel.Info, "AI performance ready: visual scans only; nearby, engaged and sniper AI keep native updates.");
    }

    void ReadConfig() {
        try {
            var stamp = File.GetLastWriteTimeUtc(configPath);
            if (stamp == configStamp) return;
            var candidate = JsonSerializer.Deserialize<Settings>(File.ReadAllText(configPath), json)
                ?? throw new ArgumentException("Empty AI performance settings.");
            candidate.Validate();
            settings = candidate;
            configStamp = stamp;
            foreach (var entry in entries.Values) entry.Gate.Reset();
            nextScan = 0;
            nextStatus = 0;
            ready = false;
        } catch (Exception error) { Warn("AI performance settings (keeping last valid configuration): " + error.Message); }
    }

    public void Tick() {
        if (context?.IsActive != true || faulted) return;
        double now = Time.unscaledTime;
        lastTick = now;
        if (now >= nextConfig) { nextConfig = now + 2; ReadConfig(); }
        var game = Singleton<AbstractGame>.Instance;
        var current = Singleton<GameWorld>.Instance;
        if (!settings.Enabled || game == null || !game.InRaid || game.TryCast<HideoutGame>() != null ||
            current?.MainPlayer?.IsYourPlayer != true || current.MainPlayer.HealthController?.IsAlive != true) {
            bool wasInRaid = world != IntPtr.Zero;
            ResetWorld();
            if (wasInRaid || now >= nextStatus) { nextStatus = now + 30; WriteStatus(); }
            return;
        }
        if (world != current.Pointer) { ResetWorld(); world = current.Pointer; }
        if (now >= nextScan) {
            nextScan = now + .5;
            Refresh(current, now);
        }
        // Cache all human positions once per frame; the sensor prefix never
        // enumerates the world or allocates an array for each bot.
        humanPositions.Clear();
        foreach (var human in humans)
            if (human.HealthController?.IsAlive == true) humanPositions.Add(human.Position);
        ready = humanPositions.Count > 0;
        if (now >= nextStatus) { nextStatus = now + 30; WriteStatus(); }
    }

    void Refresh(GameWorld current, double now) {
        ready = false;
        seen.Clear(); ordered.Clear(); humans.Clear(); humanGroups.Clear();
        var all = current.AllAlivePlayersList;
        if (all == null) return;
        for (int i = 0; i < all.Count; i++) {
            var player = all[i];
            if (player?.HealthController?.IsAlive != true || player.IsAI || player.AIData?.BotOwner != null) continue;
            humans.Add(player);
            var group = player.BotsGroup;
            if (group != null) humanGroups.Add(group.Pointer);
        }
        if (!humans.Any(p => p.Pointer == current.MainPlayer.Pointer)) humans.Add(current.MainPlayer);
        botCount = 0;
        for (int i = 0; i < all.Count; i++) {
            var player = all[i];
            if (player == null || player.IsYourPlayer || player.HealthController?.IsAlive != true) continue;
            var owner = player.AIData?.BotOwner;
            if (owner == null || owner.BotState != EBotState.Active || owner.LookSensor == null) continue;
            botCount++;
            var sensor = owner.LookSensor.Pointer;
            seen.Add(sensor);
            var profile = player.ProfileId;
            if (!entries.TryGetValue(sensor, out var entry) || entry.Owner != owner.Pointer ||
                entry.Actor != player.Pointer || entry.Profile != profile) {
                entry = new(sensor) { Owner = owner.Pointer, Actor = player.Pointer, Profile = profile, Created = now };
                entries[sensor] = entry;
            }
            entry.Distance = float.PositiveInfinity;
            var position = player.Position;
            foreach (var human in humans) entry.Distance = Math.Min(entry.Distance, (position - human.Position).sqrMagnitude);
            entry.Special = owner.Role is WildSpawnType.marksman or WildSpawnType.shooterBTR ||
                owner.BotsGroup is { } botGroup && humanGroups.Contains(botGroup.Pointer);
            entry.Priority = false;
            ordered.Add((sensor, entry));
        }
        foreach (var key in entries.Keys.Where(key => !seen.Contains(key)).ToArray()) entries.Remove(key);
        ordered.Sort((a, b) => {
            int order = a.State.Distance.CompareTo(b.State.Distance);
            return order != 0 ? order : a.Sensor.ToInt64().CompareTo(b.Sensor.ToInt64());
        });
        for (int i = 0; i < Math.Min(settings.FullSpeedBots, ordered.Count); i++) ordered[i].State.Priority = true;
    }

    static bool BeforeLook(LookSensor __instance, ref float __0) {
        var module = active;
        if (module?.context?.IsActive != true || !module.ready || module.faulted || !module.settings.Enabled) return true;
        try { return module.Allow(__instance, ref __0); }
        catch (Exception error) {
            module.faulted = true;
            module.ready = false;
            module.context.Log(LogLevel.Warning, "AI performance disabled after sensor error; native updates restored: " + error.Message);
            module.WriteStatus();
            return true;
        }
    }

    bool Allow(LookSensor sensor, ref float deltaTime) {
        double now = Time.unscaledTime;
        if (now - lastTick > 1 || !entries.TryGetValue(sensor.Pointer, out var entry)) return true;
        // The usual small-raid / protected-bot path needs only the managed
        // lookup. Validate native identity only when gating or flushing debt.
        if (!entry.Gate.HasPending && (botCount <= settings.FullSpeedBots || entry.Priority || entry.Special)) {
            allowed++;
            return true;
        }
        var owner = sensor._botOwner;
        if (owner == null || owner.Pointer != entry.Owner || owner.BotState != EBotState.Active) return true;
        var player = owner.GetPlayer;
        if (player == null || player.Pointer != entry.Actor || player.ProfileId != entry.Profile || player.HealthController?.IsAlive != true) return true;
        var enemy = owner.Memory?.GoalEnemy;
        bool fighting = enemy != null && (enemy.IsVisible || enemy.CanShoot);
        if (fighting) entry.LastCombat = now;
        float distance = float.PositiveInfinity;
        var position = player.Position;
        foreach (var human in humanPositions) distance = Math.Min(distance, (position - human).sqrMagnitude);
        float interval = SensingPolicy.Interval(settings, botCount, entry.Priority, entry.Special,
            fighting, now, entry.Created, entry.LastCombat, distance);
        bool run = entry.Gate.Allow(now, interval, ref deltaTime);
        if (run) allowed++; else skipped++;
        return run;
    }

    void ResetWorld() {
        ready = false; world = IntPtr.Zero; botCount = 0; nextScan = 0;
        entries.Clear(); humans.Clear(); humanPositions.Clear(); ordered.Clear(); seen.Clear(); humanGroups.Clear();
    }
    void Warn(string message) {
        if (Time.unscaledTime < nextWarning) return;
        nextWarning = Time.unscaledTime + 30;
        context?.Log(LogLevel.Warning, message);
    }
    void WriteStatus() {
        try {
            File.WriteAllText(Path.Combine(context!.DataDirectory, "sensing-status.json"), JsonSerializer.Serialize(new {
                processId = Environment.ProcessId, updatedUtc = DateTime.UtcNow,
                ready, faulted, enabled = settings.Enabled, botCount, trackedSensors = entries.Count,
                fullSpeedBots = settings.FullSpeedBots, protectedDistance = settings.ProtectedDistance,
                visualScansAllowed = allowed, visualScansSkipped = skipped,
                scope = "visual sensing only; not a frame-rate measurement"
            }, json));
        } catch (Exception error) { Warn("AI performance status: " + error.Message); }
    }
    void Clear() {
        if (ReferenceEquals(active, this)) active = null;
        ResetWorld();
        if (context != null) WriteStatus();
        context = null;
    }
    public void Shutdown() => Clear();
    public void LateTick() { }
    public void Draw() { }
}
