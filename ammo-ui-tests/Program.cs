using System.Text.Json;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;
using LocalSpt5Esp;

int checks = 0;
void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
void Reject(Action action, string message) { try { action(); } catch (ArgumentException) { checks++; return; } throw new Exception(message); }
bool Near(float a, float b) => Math.Abs(a - b) < .0001f;
const string a = "54527a984bdc2d4e668b4567", b = "54527ac44bdc2d36668b4567";
var data = new AmmoRule(a, new(Damage: 80, Penetration: 40, Ricochet: .1f), new(Damage: 125), new(Penetration: 9, Ricochet: .9f));
Check(AmmoTuningRules.Resolve(data, AmmoAudience.Player) == new AmmoValues(Damage: 125, Penetration: 40, Ricochet: .1f), "player overrides only its own fields");
Check(AmmoTuningRules.Resolve(data, AmmoAudience.Ai) == new AmmoValues(Damage: 80, Penetration: 9, Ricochet: .9f), "AI keeps its independent overrides");
Check(AmmoTuningRules.Resolve(data, null) == data.Global, "non-character collision uses global values only");
Check(AmmoTuningRules.Resolve(data with { Player = new(false, 999) }, AmmoAudience.Player).Damage == 80, "paused audience falls back to global");
Check(AmmoTuningRules.Resolve(data with { Global = new(false, 80), Player = new(Damage: 0) }, AmmoAudience.Player).Damage == 0, "zero damage is a real override");
Check(AmmoTuningRules.Resolve(new(a, Ai: new(Damage: 1)), AmmoAudience.Player).HasValues == false, "AI-only rule cannot change a player");
var nativePreview=AmmoTuningRules.Preview(new(a),null,true,50,30,.15f);
Check(nativePreview==new AmmoPreview(50,30,.15f,false),"unmodified readout preserves native data without a warning marker");
Check(new AmmoPreview(123.5f,45.25f,.125f,true).CompactStats=="伤 123.5 / 穿 45.25 / 跳弹 12.5% !","readout preserves fractional values and appends the modified-ammo marker");
Check(!nativePreview.CompactStats.Contains('!')&&new AmmoPreview(0,-.25f,1e30f,true).CompactStats.Contains("1E+32% !"),"native ammo is unmarked and extreme ricochet formatting remains finite");
Check(AmmoTuningRules.Preview(data,AmmoAudience.Player,true,50,30,.15f)==new AmmoPreview(125,40,.1f,true),"player readout uses the same resolved values as collision rules");
Check(AmmoTuningRules.Preview(data,AmmoAudience.Ai,true,50,30,.15f)==new AmmoPreview(80,9,.9f,true),"AI readout remains independent and marked");
Check(AmmoTuningRules.Preview(data,AmmoAudience.Player,false,50,30,.15f)==new AmmoPreview(125,30,.15f,true),"readout inherits native values when global rules are disabled");
Check(AmmoTuningRules.Preview(data with{Global=new(false,999),Player=new(false,888)},AmmoAudience.Player,true,50,30,.15f)==nativePreview,"disabled scopes neither affect readout nor mark it modified");
Check(AmmoTuningRules.Preview(new(a,Ai:new(Damage:0,Penetration:-.25f,Ricochet:1e30f)),AmmoAudience.Ai,false,50,30,.15f)==new AmmoPreview(0,-.25f,1e30f,true),"zero, fractional, negative and large finite configured values are not truncated or clamped for display");
foreach (var invalid in new[] { new AmmoValues(Damage: float.NaN), new AmmoValues(Penetration: float.PositiveInfinity) })
    Reject(() => AmmoTuningRules.Validate([new(a, invalid)]), "invalid ammo value accepted");
Reject(() => AmmoTuningRules.Validate([new("not-a-template")]), "invalid template accepted");
Reject(() => AmmoTuningRules.Validate([new(a), new(a)]), "duplicate template accepted");
Check(AmmoTuningRules.Valid(new(Damage: long.MaxValue, Penetration: long.MinValue, Ricochet: 1000)), "Int64 extremes and probabilities outside native defaults are accepted");
foreach (long value in new[] { (long)int.MinValue, int.MaxValue, long.MinValue, long.MaxValue })
{
    var number = AmmoNumber.Parse(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    Check(number.Text == value.ToString(System.Globalization.CultureInfo.InvariantCulture) && number.Native == (float)value, "Int32/Int64 input is retained exactly and converted only for native application");
    var probability = AmmoNumber.Parse(number.Text, -2);
    Check(probability.ShiftedText(2) == number.Text, "percentage conversion preserves Int64 digits");
}
var signedValues = new AmmoValues(Damage: -1, Penetration: 1000000000000L, Ricochet: -1000);
Check(AmmoTuningRules.Valid(signedValues), "finite signed values have no artificial bounds");
var exactJson = JsonSerializer.Serialize(new AmmoRule(a, new(Damage: long.MaxValue, Penetration: long.MinValue)));
Check(exactJson.Contains("9223372036854775807") && exactJson.Contains("-9223372036854775808"), "JSON preserves all Int64 digits");
Check(JsonSerializer.Deserialize<AmmoRule>(exactJson)!.Global!.Damage!.Value.Text == "9223372036854775807", "Int64 values survive JSON round-trip without rounding");
Check(JsonSerializer.Deserialize<AmmoValues>("{\"Damage\":50,\"Penetration\":40,\"Ricochet\":0.25}")!.Ricochet!.Value.Native == .25f, "previous numeric configuration files remain compatible");
Check(AmmoTuningRules.Grade(9) == 0 && AmmoTuningRules.Grade(10) == 1 && AmmoTuningRules.Grade(59) == 5 && AmmoTuningRules.Grade(60) == 6 && AmmoTuningRules.Grade(400) == 6, "penetration grades have stable boundaries");
using (var json = JsonDocument.Parse($$$"""
{
 "{{{a}}}":{"_type":"Item","_props":{"Caliber":"Caliber556x45NATO","ammoType":"bullet","Damage":50,"PenetrationPower":30,"RicochetChance":0.15}},
 "{{{b}}}":{"_type":"Item","_props":{"Caliber":"Caliber556x45NATO","ammoType":"bullet","Damage":60,"PenetrationPower":40,"RicochetChance":0.1}},
 "111111111111111111111111":{"_type":"Item","_props":{"Caliber":"Caliber12g","ammoType":"buckshot","Damage":25,"PenetrationPower":3,"buckshotBullets":8}},
 "222222222222222222222222":{"_type":"Item","_props":{"Caliber":"Caliber40x46","ammoType":"grenade","Damage":400,"PenetrationPower":1}},
 "333333333333333333333333":{"_type":"Node","_props":{"Caliber":"Caliber556x45NATO","Damage":99,"PenetrationPower":99}}
}
"""))
{
    var rounds = AmmoTuningRules.ReadCatalog(json.RootElement);
    Check(rounds.Length == 3 && rounds.Count(r => r.Caliber == "Caliber556x45NATO") == 2, "same caliber retains every distinct bullet");
    Check(rounds.Single(r => r.Kind == "buckshot").Projectiles == 8, "buckshot damage is listed per pellet");
    Check(rounds.Where(r => r.Caliber == "Caliber556x45NATO").First().Id == b, "catalog sorts by original penetration");
}

string temp = Path.Combine(Path.GetTempPath(), "spt-ammo-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
try
{
    var player = new Player { RaidId = 1, ProfileId = "human" };
    var ai = new Player { RaidId = 2, IsAI = true, ProfileId = "bot" };
    Singleton<GameWorld>.Instance = new() { MainPlayer = player, AllAlivePlayersList = [player, ai] };
    AmmoTuning.Initialize(Plugin.Self, temp);
    var ammo = new Ammo { StringTemplateId = a };
    Shot Shot(int shooter, string id = a) => new() { Ammo = id == a ? ammo : new Ammo { StringTemplateId = id }, PlayerRaidId = shooter,
        Damage = 50, PenetrationPower = 30, RicochetChance = .15f };
    void Hit(Shot shot, Player? victim)
    {
        shot.HitCollider = victim == null ? null : new() { Component = new BodyPartCollider { Player = victim } };
        Harmony.Collision(shot);
    }
    var shot = Shot(1); Harmony.Created(shot);
    Check(shot.Damage == 50 && shot.PenetrationPower == 30, "no settings preserve native ballistics");
    AmmoTuning.SaveTest(a, AmmoAudience.Global, data.Global);
    AmmoTuning.SaveTest(a, AmmoAudience.Player, data.Player);
    AmmoTuning.SaveTest(a, AmmoAudience.Ai, data.Ai);
    foreach (int shooter in new[] { 1, 2, 3, 99 })
    {
        shot = Shot(shooter); Harmony.Created(shot);
        Check(shot.Damage == 80 && shot.PenetrationPower == 40, "spawn applies global regardless of shooter");
        Hit(shot, player);
        Check(shot.Damage == 125 && shot.PenetrationPower == 40 && Near(shot.RicochetChance, .1f), "human victim chooses player values regardless of shooter");
        Check(AmmoTuning.Preview(a,50,30,.15f,AmmoAudience.Player)==new AmmoPreview(shot.Damage,shot.PenetrationPower,shot.RicochetChance,true),"live player preview agrees with a fresh collision");
        Hit(shot, ai);
        Check(shot.Damage == 80 && shot.PenetrationPower == 9 && Near(shot.RicochetChance, .9f), "AI victim chooses independent values");
        Check(AmmoTuning.Preview(a,50,30,.15f,AmmoAudience.Ai)==new AmmoPreview(shot.Damage,shot.PenetrationPower,shot.RicochetChance,true),"live AI preview agrees with a fresh collision");
        Hit(shot, null);
        Check(shot.Damage == 80 && shot.PenetrationPower == 40 && Near(shot.RicochetChance, .1f), "world hit restores global without carrying target overrides");
    }
    shot = Shot(2); Harmony.Created(shot); shot.Damage *= .5f; shot.PenetrationPower *= .25f;
    Hit(shot, player); Check(shot.Damage == 62.5f && shot.PenetrationPower == 10, "flight attenuation survives retargeting");
    Hit(shot, player); Check(shot.Damage == 62.5f && shot.PenetrationPower == 10, "repeated hits do not compound overrides");
    var child = Shot(2); child.Parent = shot; child.Damage = shot.Damage / 2; child.PenetrationPower = shot.PenetrationPower / 2; child.RicochetChance = shot.RicochetChance;
    Hit(child, ai); Check(child.Damage == 20 && Near(child.PenetrationPower, 1.125f), "native fragments inherit parent references and preserve fragmentation penalties");
    Hit(shot, ai); Check(shot.Damage == 40 && Near(shot.PenetrationPower, 2.25f), "penetrating shot can switch victim types without leaking values");
    Harmony.Returning(shot); shot.Damage = 50; shot.PenetrationPower = 30; shot.RicochetChance = .15f; Harmony.Created(shot);
    Hit(shot, player); Check(shot.Damage == 125 && shot.PenetrationPower == 40, "pooled shot has no stale attenuation");
    shot = Shot(1, b); Harmony.Created(shot); Hit(shot, ai);
    Check(shot.Damage == 50 && shot.PenetrationPower == 30, "same caliber distinct bullet stays native");
    Check(ammo.AmmoTemplate.Damage == 50 && ammo.AmmoTemplate.PenetrationPower == 30 && Near(ammo.AmmoTemplate.RicochetChance, .15f), "shared template remains unchanged");
    AmmoTuning.SaveProfileTest("常规 ' A");
    AmmoTuning.GlobalTest(false);
    shot = Shot(2); Harmony.Created(shot); Check(shot.Damage == 50 && shot.PenetrationPower == 30, "independent global switch disables spawn changes");
    Hit(shot, player); Check(shot.Damage == 125 && shot.PenetrationPower == 30 && Near(shot.RicochetChance, .15f), "player overrides remain enabled without inheriting disabled global");
    Hit(shot, ai); Check(shot.Damage == 50 && shot.PenetrationPower == 9 && Near(shot.RicochetChance, .9f), "AI settings independent of player and disabled global");
    Hit(shot, null); Check(shot.Damage == 50 && shot.PenetrationPower == 30 && Near(shot.RicochetChance, .15f), "world returns to native when global disabled");
    AmmoTuning.SaveTest(a, AmmoAudience.Player, new(Damage: long.MaxValue, Penetration: long.MinValue, Ricochet: -1000));
    AmmoTuning.SaveProfileTest("Int64方案 B");
    var database = Path.Combine(temp, "ammo-configs.sqlite");
    var store = new AmmoProfileStore(database);
    Check(store.Names().Contains("常规 ' A") && store.Names().Contains("Int64方案 B"), "SQLite keeps multiple Unicode and quoted names safely");
    var exact = store.Read("Int64方案 B");
    Check(!exact.GlobalEnabled && exact.Items.Single().Player!.Damage!.Value.Text == "9223372036854775807" && exact.Items.Single().Player!.Penetration!.Value.Text == "-9223372036854775808", "SQLite retains exact Int64 and independent switch");
    AmmoTuning.LoadProfileTest("常规 ' A");
    shot = Shot(2); Harmony.Created(shot); Hit(shot, player);
    Check(AmmoTuning.GlobalTestValue && shot.Damage == 125 && shot.PenetrationPower == 40, "loading restores full earlier snapshot and global switch");
    AmmoTuning.SaveTest(a, AmmoAudience.Player, new(Damage: 200));
    Check(store.Read("常规 ' A").Items.Single().Player!.Damage == 125, "working edits do not overwrite named snapshot implicitly");
    AmmoTuning.Reset(); AmmoTuning.Initialize(Plugin.Self, temp);
    shot = Shot(1); Harmony.Created(shot); Hit(shot, player);
    Check(AmmoTuning.ProfileTestValue == "常规 ' A" && shot.Damage == 200, "working changes and active name survive restart");
    AmmoTuning.SaveProfileTest("常规 ' A");
    Check(store.Read("常规 ' A").Items.Single().Player!.Damage == 200 && store.Read("Int64方案 B").Items.Single().Player!.Damage!.Value.Text == "9223372036854775807", "same-name save replaces only selected snapshot");
    AmmoTuning.LoadProfileTest("Int64方案 B");
    shot = Shot(2); Harmony.Created(shot); Hit(shot, player);
    Check(shot.Damage == (float)long.MaxValue && shot.PenetrationPower == (float)long.MinValue && shot.RicochetChance == -1000, "native application accepts full signed Int64 and unrestricted ricochet");
    Reject(() => store.SaveNamed("  ", exact), "blank profile name accepted");
    Reject(() => store.SaveNamed("bad\0name", exact), "null profile name accepted");
    var zero = data with { Global = new(Damage: 0, Penetration: 40), Player = new(Damage: 125) };
    AmmoTuning.GlobalTest(true); AmmoTuning.SaveTest(a, AmmoAudience.Global, zero.Global); AmmoTuning.SaveTest(a, AmmoAudience.Player, zero.Player);
    shot = Shot(1); Harmony.Created(shot); shot.PenetrationPower *= .5f; Hit(shot, player);
    Check(shot.Damage == 62.5f, "zero global damage can be restored by target override with attenuation");
    // All supported victim lookup paths resolve the same target, before native armor calculations.
    foreach (var collider in new UnityEngine.Collider[] {
        new() { Component = new BaseBallistic { Body = new() { Player = ai } } },
        new() { Parent = ai }, new() { Component = new BodyPartCollider { PlayerProfileID = "bot" } }, new() })
    {
        if (collider.Component == null && collider.Parent == null) Singleton<GameWorld>.Instance.PlayersColliders[collider] = ai;
        shot = Shot(1); Harmony.Created(shot); shot.HitCollider = collider; Harmony.Collision(shot);
        Check(shot.PenetrationPower == 9, "victim collider lookup supports wrapped, registered and parent objects");
        Singleton<GameWorld>.Instance.PlayersColliders.Remove(collider);
    }
    shot = Shot(1); Harmony.Created(shot);
    foreach (var audience in Enum.GetValues<AmmoAudience>()) AmmoTuning.SaveTest(a, audience, null);
    Hit(shot, ai); Check(shot.PenetrationPower == 9, "clearing current configuration does not change captured in-flight rules");
    Check(Plugin.Self.Log.Warnings.Count == 0, "collision hooks emit no errors");
    AmmoTuning.Reset();
    string legacyDir = Path.Combine(temp, "legacy"); Directory.CreateDirectory(legacyDir);
    string legacyPath = Path.Combine(legacyDir, "ammo-tuning.json");
    PresetStorage.Save(legacyPath, new List<AmmoRule> { data }); string legacyText = File.ReadAllText(legacyPath);
    AmmoTuning.Initialize(Plugin.Self, legacyDir);
    Check(AmmoTuning.SavedCount == 1 && File.ReadAllText(legacyPath) == legacyText && new AmmoProfileStore(Path.Combine(legacyDir, "ammo-configs.sqlite")).Names().Contains("迁移配置"), "legacy JSON migrates once without changing original");
    AmmoTuning.SaveTest(a, AmmoAudience.Player, new(Damage: 333)); AmmoTuning.Reset(); AmmoTuning.Initialize(Plugin.Self, legacyDir);
    shot = Shot(1); Harmony.Created(shot); Hit(shot, player); Check(shot.Damage == 333, "SQLite takes precedence over unchanged legacy JSON");
    AmmoTuning.Reset();
    string brokenDir = Path.Combine(temp, "broken"); Directory.CreateDirectory(brokenDir);
    File.WriteAllText(Path.Combine(brokenDir, "ammo-tuning.json"), "broken"); AmmoTuning.Initialize(Plugin.Self, brokenDir);
    try { AmmoTuning.SaveTest(a, AmmoAudience.Player, new(Damage: 3)); throw new Exception("corrupt settings overwritten"); }
    catch (InvalidOperationException) { checks++; }
    Check(File.ReadAllText(Path.Combine(brokenDir, "ammo-tuning.json")) == "broken", "failed migration protects existing settings");
}
finally { AmmoTuning.Reset(); Directory.Delete(temp, true); }

foreach (var item in new[] { (1920, 1080, 1f), (2560, 1440, 4f / 3), (3840, 2160, 2f), (3440, 1440, 4f / 3) })
    Check(Near(UiScaleRules.Resolve(item.Item1, item.Item2, true, 100), item.Item3), "automatic scale follows height and preserves ultrawide readability");
Check(UiScaleRules.Resolve(2560, 1440, false, 150) == 1.5f, "manual percentage overrides auto scale");
Check(UiScaleRules.Resolve(1920, 1080, false, float.NaN) == 1, "invalid manual scale falls back safely");
Check(UiScaleRules.Resolve(1280, 720, false, 250) <= 720f / 640, "small displays retain a usable logical viewport");
Check(MenuSections.Pages("数据").Contains("子弹"), "ammo editor is reachable from Data");
var handlingWorld=new GameWorld();var handlingPlayer=new Player{IsYourPlayer=true};handlingWorld.MainPlayer=handlingPlayer;Singleton<GameWorld>.Instance=handlingWorld;
MagazineHandling.Initialize(Plugin.Self);
var loadProcess=new Player.PlayerInventoryController.LoadMagazineProcess{_inventoryController=handlingPlayer.InventoryController};
var unloadProcess=new Player.PlayerInventoryController.UnloadMagazineProcess{_inventoryController=handlingPlayer.InventoryController};
Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==0&&unloadProcess._loadOneAmmoSpeed==0,"owned magazine operations remove their per-round waits");
Check(loadProcess._cooldown==0&&unloadProcess._cooldown==0,"instant operations remove the initial native cooldown as well as subsequent per-round waits");
MagazineHandling.InstantLoad.Value=false;loadProcess._loadOneAmmoSpeed=2;unloadProcess._loadOneAmmoSpeed=3;loadProcess._cooldown=7;unloadProcess._cooldown=8;Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==2&&unloadProcess._loadOneAmmoSpeed==0,"loading and unloading switches are independent");
Check(loadProcess._cooldown==7&&unloadProcess._cooldown==0,"disabled instant loading retains its initial cooldown");
MagazineHandling.InstantLoad.Value=true;MagazineHandling.InstantUnload.Value=false;loadProcess._loadOneAmmoSpeed=2;unloadProcess._loadOneAmmoSpeed=3;loadProcess._cooldown=7;unloadProcess._cooldown=8;Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==0&&unloadProcess._loadOneAmmoSpeed==3,"unloading can retain native timing independently");
Check(loadProcess._cooldown==0&&unloadProcess._cooldown==8,"disabled instant unloading retains its initial cooldown");
MagazineHandling.InstantUnload.Value=true;
var foreignInventory=new InventoryController();loadProcess._inventoryController=foreignInventory;unloadProcess._inventoryController=foreignInventory;loadProcess._loadOneAmmoSpeed=2;unloadProcess._loadOneAmmoSpeed=3;Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==2&&unloadProcess._loadOneAmmoSpeed==3,"foreign inventory operations preserve their timing");
loadProcess._inventoryController=handlingPlayer.InventoryController;unloadProcess._inventoryController=handlingPlayer.InventoryController;handlingPlayer.IsYourPlayer=false;Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==2&&unloadProcess._loadOneAmmoSpeed==3,"observed players cannot acquire instant magazine timing");
handlingPlayer.IsYourPlayer=true;handlingPlayer.HealthController.IsAlive=false;Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==2&&unloadProcess._loadOneAmmoSpeed==3,"dead player operations preserve native timing");
handlingWorld.MainPlayer=null;Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==2&&unloadProcess._loadOneAmmoSpeed==3,"missing local player retains native behavior");
handlingWorld.MainPlayer=handlingPlayer;handlingPlayer.HealthController.IsAlive=true;loadProcess._inventoryController=null;unloadProcess._inventoryController=null;Harmony.Starting(loadProcess);Harmony.Starting(unloadProcess);
Check(loadProcess._loadOneAmmoSpeed==2&&unloadProcess._loadOneAmmoSpeed==3,"missing controllers retain native behavior");
foreach(var mailId in new[]{"insurance.storage","quest.mail","quest.mailUnheard"})
 Check(ServerEditRules.PermanentMail(mailId),"permanent action is available for "+mailId);
Check(!ServerEditRules.PermanentMail("insurance.return")&&!ServerEditRules.PermanentMail("hideout.craft"),"unrelated negative defaults cannot be mislabeled permanent mail");
Check(ServerEditRules.Number("-1",1,100000,true)==-1&&ServerEditRules.Number("-999",0,int.MaxValue,true)==-999,"mail controls accept negative integer permanence without clamping");
Console.WriteLine($"PASS {checks} ammo readout, victim isolation, collision attenuation, magazine timing, permanent-mail controls, SQLite and scale checks");
