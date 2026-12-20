using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Weather;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using NativeTask = Il2CppSystem.Threading.Tasks.Task;

namespace LocalSpt5Esp;

internal enum RaidSeason { Automatic, Summer, Autumn, AutumnLate, Winter, SpringEarly, Spring }

internal static class LiveSeasonControl
{
    internal const float PanelHeight = 160;
    const string ReloadKey = "LocalSpt5Esp.RaidSeason.NativeState.v1";
    static ConfigEntry<RaidSeason> selected = null!;
    static SeasonsSettings? settings;
    static bool snowDisabled, applying, seenActive, rollingBack, failed, captured, transition;
    static IntPtr owner;
    static ESeason? natural, applied;
    static ESeason loadingSeason, previousSeason;
    static NativeTask? pending;
    static SeasonsMaterialsGroup[] groups = [];
    sealed record EnvironmentState(SeasonEnvironment Environment, bool Active, bool MatchedNatural);
    static EnvironmentState[] environments = [];
    static string error = "", loadError = "";

    internal static void Initialize(Plugin plugin)
    {
        selected = FeatureConfig.Bind("31. 环境控制", "Raid season", "战局季节", RaidSeason.Automatic);
        selected.SettingChanged += Changed;
        RestoreReload();
        plugin.Patches.Patch(AccessTools.Method(typeof(SeasonsController), nameof(SeasonsController.Run)), prefix: new HarmonyMethod(typeof(LiveSeasonControl), nameof(BeforeRun)));
    }
    static void BeforeRun(SeasonsController __instance, ESeason __0, SeasonsSettings __1, bool __2)
    {
        try
        {
            settings = __1; snowDisabled = __2;
            if (applying) return;
            var level = Singleton<LevelSettings>.Instantiated ? Singleton<LevelSettings>.Instance : null;
            owner = __instance.Pointer; natural = level?._useTimeOfYear == true ? level._timeOfYear : __0;
            applied = null;
        }
        catch (Exception exception) { Plugin.Self.Log.LogWarning("Raid season capture: " + exception); }
    }
    static ESeason Native(RaidSeason season) => Enum.Parse<ESeason>(season.ToString());
    internal static string Name(RaidSeason season) => season switch { RaidSeason.Automatic => "自动季节", RaidSeason.Summer => "夏季", RaidSeason.Autumn => "秋季", RaidSeason.AutumnLate => "深秋", RaidSeason.Winter => "冬季", RaidSeason.SpringEarly => "早春", RaidSeason.Spring => "春季", _ => season.ToString() };
    static void Changed(object? sender, EventArgs args) { failed = false; error = ""; }
    static ESeason Desired => selected.Value == RaidSeason.Automatic ? natural!.Value : Native(selected.Value);

    static NativeTask Run(SeasonsController controller, ESeason season)
    {
        var level = Singleton<LevelSettings>.Instantiated ? Singleton<LevelSettings>.Instance : null;
        bool useTimeOfYear = level?._useTimeOfYear == true;
        applying = true;
        try
        {
            if (level != null) level._useTimeOfYear = false;
            var backend = Singleton<TarkovApplication>.Instance?.GetClientBackEndSession();
            return controller.Run(season, settings ?? backend?.SeasonsSettings ?? SeasonsSettings.Default, snowDisabled);
        }
        finally { if (level != null) level._useTimeOfYear = useTimeOfYear; applying = false; }
    }
    static NativeTask Load(SeasonsMaterialsGroup group, ESeason season) => season switch
    {
        ESeason.Summer => group.LoadSummer(), ESeason.Autumn => group.LoadAutumn(),
        ESeason.AutumnLate => group.LoadAutumnLate(), ESeason.Winter => group.LoadWinter(),
        ESeason.SpringEarly => group.LoadSpringEarly(), ESeason.Spring => group.LoadSpring(),
        _ => throw new ArgumentOutOfRangeException(nameof(season))
    };
    static void LoadMaterials(ESeason season)
    {
        loadingSeason = season;
        loadError = "";
        var tasks = new List<NativeTask>();
        try { foreach (var group in groups) if (group != null) tasks.Add(Load(group, season)); }
        catch (Exception exception) { loadError = exception.ToString(); }
        finally
        {
            // Wait for every loader already started, including when a later
            // loader throws, before restoring or requesting another season.
            pending = NativeTask.WhenAll(new Il2CppReferenceArray<NativeTask>(tasks.ToArray()));
        }
    }
    static void Capture(SeasonsController controller)
    {
        if (owner != controller.Pointer) { Forget(); owner = controller.Pointer; natural = controller.Season; }
    }
    static void CaptureEnvironments()
    {
        if (captured) return;
        var values = new List<EnvironmentState>();
        foreach (var environment in LocationScene.GetAllObjects<SeasonEnvironment>(true))
            if (environment != null) values.Add(new(environment, environment.gameObject.activeSelf, environment.IsMatch(natural!.Value)));
        environments = values.ToArray(); captured = true;
    }
    static void Begin(SeasonsController controller, ESeason target)
    {
        previousSeason = controller.Season;
        CaptureEnvironments();
        // Groups hold live material/prototype registrations. Ignore cached map
        // definitions whose groups contain no registered scene materials.
        groups = UnityEngine.Resources.FindObjectsOfTypeAll<SeasonsMaterialsGroup>().Where(g => g != null && g._materials?.Count > 0).GroupBy(g => g.Pointer).Select(g => g.First()).ToArray();
        rollingBack = false; transition = true;
        LoadMaterials(target);
    }
    static void ApplyEnvironments(ESeason season)
    {
        foreach (var state in environments)
        {
            if (state.Environment == null) continue;
            bool active = season == natural ? state.Active : state.Environment.IsMatch(season) && (state.Active || !state.MatchedNatural);
            var go = state.Environment.gameObject;
            if (go.activeSelf != active) go.SetActive(active);
        }
    }
    static void Commit(SeasonsController controller)
    {
        foreach (var group in groups) if (group != null) group.Fix();
        var run = Run(controller, loadingSeason);
        if (run.IsFaulted || run.IsCanceled) throw new InvalidOperationException(run.Exception?.ToString() ?? "Native season switch failed");
        ApplyEnvironments(loadingSeason); applied = loadingSeason;
    }
    static void Rollback(Exception exception)
    {
        error = "季节切换失败，请重新选择季节。";
        Plugin.Self.Log.LogWarning("Raid season: " + exception);
        if (rollingBack) { pending = null; failed = true; return; }
        rollingBack = true;
        try { LoadMaterials(previousSeason); }
        catch (Exception restoreError) { failed = true; Plugin.Self.Log.LogWarning("Raid season restore: " + restoreError); }
    }
    internal static void Tick()
    {
        try
        {
            if (!RaidClock.Active) { if (seenActive) Forget(); return; }
            seenActive = true;
            var controller = Singleton<GameWorld>.Instance?.SeasonsController?.TryCast<SeasonsController>();
            if (controller == null) return;
            Capture(controller);
            if (pending != null)
            {
                if (!pending.IsCompleted) return;
                var completed = pending; pending = null;
                if (completed.IsFaulted || completed.IsCanceled || loadError.Length > 0) { Rollback(new InvalidOperationException(loadError.Length > 0 ? loadError : completed.Exception?.ToString() ?? "Native season material load failed")); return; }
                if (failed) return;
                if (!rollingBack && Desired != loadingSeason) { LoadMaterials(Desired); return; }
                Commit(controller);
                transition = false;
                if (rollingBack) { rollingBack = false; failed = true; }
                return;
            }
            if (failed || controller.Season == Desired) return;
            Begin(controller, Desired); error = "";
        }
        catch (Exception exception)
        {
            if (transition) Rollback(exception);
            else { failed = true; error = "季节切换失败，请重新选择季节。"; Plugin.Self.Log.LogWarning("Raid season: " + exception); }
        }
    }
    static void Forget()
    {
        owner = IntPtr.Zero; natural = applied = null; pending = null; groups = []; environments = [];
        settings = null; snowDisabled = seenActive = rollingBack = failed = captured = transition = false; loadError = "";
    }
    static void RestoreReload()
    {
        if (AppDomain.CurrentDomain.GetData(ReloadKey) is not object?[] state || state.Length != 20) return;
        AppDomain.CurrentDomain.SetData(ReloadKey, null);
        owner = (IntPtr)state[0]!; natural = (ESeason?)state[1]; applied = (ESeason?)state[2];
        settings = (SeasonsSettings?)state[3]; snowDisabled = (bool)state[4]!; seenActive = (bool)state[5]!;
        pending = (NativeTask?)state[6]; groups = (SeasonsMaterialsGroup[])state[7]!;
        var objects = (SeasonEnvironment[])state[8]!; var active = (bool[])state[9]!; var matches = (bool[])state[10]!;
        environments = objects.Select((e, i) => new EnvironmentState(e, active[i], matches[i])).ToArray();
        loadingSeason = (ESeason)state[11]!; previousSeason = (ESeason)state[12]!;
        rollingBack = (bool)state[13]!; failed = (bool)state[14]!; captured = (bool)state[15]!; error = (string)state[16]!;
        transition = (bool)state[18]!; loadError = (string)state[19]!;
        if (!RaidClock.Active || Singleton<GameWorld>.Instance?.Pointer != (IntPtr)state[17]!) Forget();
    }
    internal static void Shutdown()
    {
        // Only native wrappers and BCL containers cross generations. Pending
        // native loads continue without callbacks into an unloaded core.
        if (RaidClock.Active)
            AppDomain.CurrentDomain.SetData(ReloadKey, new object?[] { owner, natural, applied, settings, snowDisabled, seenActive, pending, groups,
                environments.Select(e => e.Environment).ToArray(), environments.Select(e => e.Active).ToArray(), environments.Select(e => e.MatchedNatural).ToArray(),
                loadingSeason, previousSeason, rollingBack, failed, captured, error, Singleton<GameWorld>.Instance.Pointer, transition, loadError });
        else AppDomain.CurrentDomain.SetData(ReloadKey, null);
        selected.SettingChanged -= Changed; Forget();
    }
    internal static object Diagnostics() => new { selected = selected.Value.ToString(), natural = natural?.ToString(), current = Seasons.Controller?.Season.ToString(), applied = applied?.ToString(), pending = pending?.Status.ToString(), materialGroups = groups.Length, environments = environments.Length, rollingBack, failed, error };
    internal static void Draw(Rect rect)
    {
        InterfaceMenu.Label(new Rect(rect.x, rect.y, rect.width, 26), "战局季节", InterfaceMenu.Accent, 16);
        var values = Enum.GetValues<RaidSeason>();
        int columns = rect.width >= 440 ? 4 : 3;
        float width = (rect.width - (columns - 1) * 6) / columns;
        for (int i = 0; i < values.Length; i++)
        {
            var value = values[i];
            if (InterfaceMenu.Button(new Rect(rect.x + i % columns * (width + 6), rect.y + 32 + i / columns * 34, width, 28), Name(value), selected.Value == value))
            { selected.Value = value; Changed(null, EventArgs.Empty); }
        }
        string text = error.Length > 0 ? error : pending?.IsCompleted == false ? "正在切换季节…" : "";
        if (text.Length > 0) InterfaceMenu.Label(new Rect(rect.x, rect.y + 32 + MathF.Ceiling(values.Length / (float)columns) * 34, rect.width, 24), text, error.Length > 0 ? Color.yellow : null, 11);
    }
}
