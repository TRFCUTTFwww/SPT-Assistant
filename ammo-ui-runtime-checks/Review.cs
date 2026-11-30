using System.Collections;
using System.Reflection;
using System.Text.Json;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using Local.ModHost;
using UnityEngine;

namespace AmmoUiReview;

// Temporary runtime review module. Disable its manifest after reading report.json.
public sealed class ReviewModule : IHotModule
{
    public int ApiVersion => 1;
    public string Version => "1.0.0";
    public bool CanReload => true;
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    ModuleContext? context;
    Assembly? core;
    bool done, showing, wasOpen;
    string previousCategory = "", previousPage = "", lastRequest = "";
    readonly List<object> results = new();
    Type Core(string name) => core!.GetType("LocalSpt5Esp." + name, true)!;
    object? Call(string type, string name, params object?[] args) => Core(type).GetMethod(name, Flags)!.Invoke(null, args);
    FieldInfo Field(string type, string name) => Core(type).GetField(name, Flags)!;
    void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    void Test(string name, Func<object?> action)
    {
        try { results.Add(new { name, passed = true, details = action() }); }
        catch (Exception error) { results.Add(new { name, passed = false, error = error.GetBaseException().ToString() }); }
    }
    IDisposable Scale(float scale) => (IDisposable)Core("UiScale").GetMethod("Begin", Flags, null, [typeof(float)], null)!.Invoke(null, [scale])!;
    public void Initialize(ModuleContext value) { context = value; Directory.CreateDirectory(value.DataDirectory); value.OnShutdown(RestoreMenu); }
    public void Tick()
    {
        if (context?.IsActive != true) return;
        core = AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "Local.Spt5.ESP.Core" &&
            a.GetType("LocalSpt5Esp.Plugin")?.GetField("Self", Flags)?.GetValue(null) != null);
        if (core == null) return;
        string path = Path.Combine(context.DataDirectory, "view.request");
        if (!File.Exists(path)) return;
        string request = File.ReadAllText(path);
        if (request == lastRequest) return; lastRequest = request;
        if (request.StartsWith("show", StringComparison.Ordinal))
        {
            if (!showing)
            {
                previousCategory = (string)Field("InterfaceMenu", "category").GetValue(null)!;
                previousPage = (string)Field("InterfaceMenu", "otherPage").GetValue(null)!;
                wasOpen = (bool)Core("InterfaceMenu").GetProperty("Open", Flags)!.GetValue(null)!;
                showing = true;
            }
            Call("InterfaceMenu", "Navigate", "数据", "子弹"); Call("InterfaceMenu", "SetOpen", true);
        }
        else if (request.StartsWith("restore", StringComparison.Ordinal)) RestoreMenu();
    }
    public void LateTick() { }
    public void Draw()
    {
        if (done || core == null || context?.IsActive != true || Event.current.type != EventType.Repaint) return;
        done = true;
        var matrix = GUI.matrix; int keyboard = GUIUtility.keyboardControl;
        try
        {
            Test("native-ui-scale-and-pointer", () =>
            {
                Call("UnityCompat", "BeginGuiFrame");
                var original = Event.current.mousePosition;
                var expected = (Vector2)Call("UnityCompat", "GuiToScreenPoint", new Vector2(80, 120))!;
                using (Scale(2))
                {
                    var actual = (Vector2)Call("UnityCompat", "GuiToScreenPoint", new Vector2(40, 60))!;
                    Assert((actual - expected).magnitude < 1, "Scaled GUI coordinates mismatch: " + actual + " expected " + expected);
                    Assert((Event.current.mousePosition - original / 2).magnitude < 1, "Manual hit tests did not receive logical mouse coordinates");
                    int logical = (int)Core("InterfaceScreen").GetProperty("width", Flags)!.GetValue(null)!;
                    Assert(Math.Abs(logical - Screen.width / 2f) <= 1, "Logical screen width mismatch");
                    using (Scale(1.5f)) Assert(Math.Abs(GUI.matrix.m00 - matrix.m00 * 1.5f) < .001f, "Nested scale compounded unexpectedly");
                    Assert(Math.Abs(GUI.matrix.m00 - matrix.m00 * 2) < .001f, "Nested scope failed to restore scale");
                }
                Assert(Math.Abs(GUI.matrix.m00 - matrix.m00) < .001f, "Scale leaked into scene overlays");
                return new { resolution = $"{Screen.width}x{Screen.height}", automaticScale = Core("UiScale").GetProperty("Resolved", Flags)!.GetValue(null) };
            });
            Test("scaled-dropdown-selection", () =>
            {
                var type = Core("ClickSelect"); var fields = type.GetFields(Flags).Where(f => !f.IsLiteral && !f.IsInitOnly).ToArray();
                var saved = fields.ToDictionary(f => f, f => f.GetValue(null));
                try
                {
                    Call("UnityCompat", "BeginGuiFrame");
                    Field("ClickSelect", "open").SetValue(null, "ammo-review");
                    using (Scale(4f / 3))
                    {
                        GUI.BeginGroup(new Rect(50, 80, 500, 400));
                        try { Call("ClickSelect", "Draw", new Rect(10, 10, 240, 32), "ammo-review", "one", new[] { "one", "two", "three" }, 0); }
                        finally { GUI.EndGroup(); }
                    }
                    var popup = (Rect)Field("ClickSelect", "popup").GetValue(null)!;
                    float factor = (float)Field("ClickSelect", "popupScale").GetValue(null)!;
                    Call("ClickSelect", "SelectAt", new Vector2(popup.x + 10 * factor, popup.y + (4 + 2 * 30 + 5) * factor), 0);
                    int result = (int)Call("ClickSelect", "Draw", new Rect(0, 0, 240, 32), "ammo-review", "one", new[] { "one", "two", "three" }, 0)!;
                    Assert(result == 2 && Math.Abs(factor - 4f / 3) < .001f, "Scaled popup selected a different row");
                    return new { selected = result, factor };
                }
                finally { foreach (var pair in saved) pair.Key.SetValue(null, pair.Value); }
            });
            Test("ammo-page-native-render", () =>
            {
                using (Scale(4f / 3))
                {
                    GUI.BeginGroup(new Rect(-8000, -8000, 1100, 750));
                    try { Call("AmmoTuning", "Draw", new Rect(0, 0, 1050, 680)); }
                    finally { GUI.EndGroup(); }
                }
                var catalog = (Array)Field("AmmoTuning", "catalog").GetValue(null)!;
                Assert(catalog.Length > 100, "Incomplete ammunition catalog");
                return new { rounds = catalog.Length, perBullet = true };
            });
            Test("native-shot-fields-without-template-mutation", () =>
            {
                var factory = Singleton<ItemFactory>.Instance ?? throw new InvalidOperationException("Item factory unavailable");
                const string id = "54527a984bdc2d4e668b4567";
                var ammo = factory.CreateItem(factory.NextId.ToString(), id, null).TryCast<Ammo>()!;
                Assert(ammo != null, "Ammo creation failed");
                int damage = ammo.AmmoTemplate.Damage, penetration = ammo.AmmoTemplate.PenetrationPower;
                float ricochet = ammo.AmmoTemplate.RicochetChance;
                var rules = (IDictionary)Field("AmmoTuning", "rules").GetValue(null)!;
                bool had = rules.Contains(id); var previous = rules[id];
                bool previousGlobal = (bool)Field("AmmoTuning", "globalEnabled").GetValue(null)!;
                Shot? shot = null;
                object? Number(string value) => Call("AmmoNumber", "Parse", value, 0);
                var values = Activator.CreateInstance(Core("AmmoValues"), [true, Number("123"), Number("47"), Number("0.25")]);
                var player = Activator.CreateInstance(Core("AmmoValues"), [true, Number("246"), null, null]);
                var ai = Activator.CreateInstance(Core("AmmoValues"), [true, null, Number("94"), Number("0.5")]);
                var rule = Activator.CreateInstance(Core("AmmoRule"), [id, values, player, ai]);
                var audience = Core("AmmoAudience");
                try
                {
                    Field("AmmoTuning", "globalEnabled").SetValue(null, true);
                    rules[id] = rule;
                    shot = new Shot { Ammo = ammo, PlayerRaidId = -12345, Damage = damage, PenetrationPower = penetration, RicochetChance = ricochet };
                    Call("AmmoTuning", "CreatedShot", shot);
                    Assert(shot.Damage == 123 && shot.PenetrationPower == 47 && shot.RicochetChance == .25f, "Native shot fields were not updated");
                    shot.Damage *= .5f; shot.PenetrationPower *= .5f;
                    Call("AmmoTuning", "ApplyTarget", shot, Enum.Parse(audience, "Player"));
                    Assert(shot.Damage == 123 && shot.PenetrationPower == 23.5f, "Player victim values or attenuation were lost");
                    Call("AmmoTuning", "ApplyTarget", shot, Enum.Parse(audience, "Ai"));
                    Assert(shot.Damage == 61.5f && shot.PenetrationPower == 47 && shot.RicochetChance == .5f, "AI target values leaked from player target");
                    Call("AmmoTuning", "ApplyTarget", shot, null);
                    Assert(shot.Damage == 61.5f && shot.PenetrationPower == 23.5f && shot.RicochetChance == .25f, "World hit did not return to global");
                    Field("AmmoTuning", "globalEnabled").SetValue(null, false);
                    shot.Damage = damage; shot.PenetrationPower = penetration; shot.RicochetChance = ricochet;
                    Call("AmmoTuning", "CreatedShot", shot);
                    Assert(shot.Damage == damage && shot.PenetrationPower == penetration, "Global off still changed spawn");
                    Call("AmmoTuning", "ApplyTarget", shot, Enum.Parse(audience, "Player"));
                    Assert(shot.Damage == 246 && shot.PenetrationPower == penetration, "Global switch also disabled player override");
                    Assert(ammo.AmmoTemplate.Damage == damage && ammo.AmmoTemplate.PenetrationPower == penetration && ammo.AmmoTemplate.RicochetChance == ricochet,
                        "Shared ammo template changed");
                    Field("AmmoTuning", "globalEnabled").SetValue(null, true);
                    var large = Activator.CreateInstance(Core("AmmoValues"), [true, Number("9223372036854775807"), Number("-9223372036854775808"), Number("2.5")]);
                    rules[id] = Activator.CreateInstance(Core("AmmoRule"), [id, large, null, null]);
                    Call("AmmoTuning", "CreatedShot", shot);
                    Assert(shot.Damage == (float)long.MaxValue && shot.PenetrationPower == (float)long.MinValue && shot.RicochetChance == 2.5f, "Int64 or unrestricted probability was capped");
                    return new { shotDamage = shot.Damage, shotPenetration = shot.PenetrationPower, shotRicochet = shot.RicochetChance, int64Applied = true, targetIsolation = true, globalSwitch = true, templateUnchanged = true };
                }
                finally
                {
                    if (shot != null) Call("AmmoTuning", "Returning", shot);
                    Field("AmmoTuning", "globalEnabled").SetValue(null, previousGlobal);
                    if (had) rules[id] = previous; else rules.Remove(id);
                }
            });
            Test("sqlite-native-profile-store", () =>
            {
                Assert((string)Field("AmmoTuning", "problem").GetValue(null)! == "", "Active SQLite store failed initialization");
                var type = Core("AmmoProfileStore");
                const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                object store = Activator.CreateInstance(type, instance, null, [Path.Combine(context.DataDirectory, "review-profiles.sqlite")], null)!;
                object? Invoke(string name, params object?[] args) => type.GetMethod(name, instance)!.Invoke(store, args);
                var list = Activator.CreateInstance(typeof(List<>).MakeGenericType(Core("AmmoRule")))!;
                var enabled = Activator.CreateInstance(Core("AmmoPlan"), [true, list]);
                var disabled = Activator.CreateInstance(Core("AmmoPlan"), [false, list]);
                Invoke("SaveNamed", "运行验证 A", enabled); Invoke("SaveNamed", "运行验证 B", disabled);
                var names = (string[])Invoke("Names")!;
                Assert(names.Contains("运行验证 A") && names.Contains("运行验证 B"), "Named profiles not retained independently");
                object first = Invoke("Read", "运行验证 A")!, second = Invoke("Read", "运行验证 B")!;
                Assert((bool)Core("AmmoPlan").GetProperty("GlobalEnabled")!.GetValue(first)! && !(bool)Core("AmmoPlan").GetProperty("GlobalEnabled")!.GetValue(second)!, "Profile-specific global switches did not round-trip");
                return new { profiles = names.Length, independentSwitches = true, isolatedReviewDatabase = true };
            });
        }
        finally
        {
            GUI.matrix = matrix; GUIUtility.keyboardControl = keyboard;
            File.WriteAllText(Path.Combine(context.DataDirectory, "report.json"), JsonSerializer.Serialize(new { utc = DateTime.UtcNow, tests = results }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
    void RestoreMenu()
    {
        if (!showing || core == null) return; showing = false;
        Call("InterfaceMenu", "Navigate", previousCategory, previousPage); Call("InterfaceMenu", "SetOpen", wasOpen);
    }
    public void Shutdown() { RestoreMenu(); context = null; }
}
