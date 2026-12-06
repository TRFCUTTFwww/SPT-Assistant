using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace LocalSpt5Esp;

internal sealed class ItemPickupRuleFormState {
 internal ItemPickupRule Draft = new();
 internal ItemPickupCapabilities Capabilities = new();
 internal string Template = "";
 internal bool Dirty;
 internal bool UseMaxCarried, UseMinStack, UseMinValue, UseMaxValue;
 internal bool UseMinDurability, UseMinDurabilityPercent, UseMinMaxDurability, UseMinMaxDurabilityPercent;
 internal bool UseMinMedical, UseMinMedicalPercent;
 internal bool UseMinFoodDrink, UseMinFoodDrinkPercent;
 internal bool UseMinKeyUses;
 internal bool UseMinResource, UseMinResourcePercent;
 internal bool UseMinRepairKit, UseMinRepairKitPercent;
 internal bool UseMinPoison, UseMinLoadedRounds, UseMinDogtagLevel;
 internal string MaxCarriedText = "1", MinStackText = "1", MinValueText = "10000", MaxValueText = "100000";
 internal string MinDurabilityText = "50", MinDurabilityPercentText = "60", MinMaxDurabilityText = "50", MinMaxDurabilityPercentText = "80";
 internal string MinMedicalText = "100", MinMedicalPercentText = "50";
 internal string MinFoodDrinkText = "30", MinFoodDrinkPercentText = "50";
 internal string MinKeyUsesText = "1";
 internal string MinResourceText = "1", MinResourcePercentText = "50";
 internal string MinRepairKitText = "50", MinRepairKitPercentText = "20";
 internal string MinPoisonText = "1", MinLoadedRoundsText = "10", MinDogtagLevelText = "15";
 internal AutoLootCondition? PropertyPicker, ComparisonPicker, TextPicker;
 internal bool CustomExtraProperty;

 static string Num(double? v, double fallback) => (v ?? fallback).ToString("0.##", CultureInfo.InvariantCulture);
 static string Int(long? v, long fallback) => (v ?? fallback).ToString(CultureInfo.InvariantCulture);

 internal void Load(ItemPickupRule source, ItemPickupCapabilities caps) {
  Draft = source.Clone();
  Template = Draft.Template;
  Capabilities = caps;
  Dirty = false;
  PropertyPicker = ComparisonPicker = TextPicker = null;
  CustomExtraProperty = false;

  UseMaxCarried = Draft.MaxCarried.HasValue;
  MaxCarriedText = Int(Draft.MaxCarried, Math.Max(1, caps.StackMaxSize > 1 ? caps.StackMaxSize : 2));

  UseMinStack = Draft.MinStack.HasValue;
  MinStackText = Int(Draft.MinStack, Math.Max(1, caps.StackMaxSize / 2));

  UseMinValue = Draft.MinValue.HasValue;
  MinValueText = Num(Draft.MinValue, 20000);
  UseMaxValue = Draft.MaxValue.HasValue;
  MaxValueText = Num(Draft.MaxValue, 500000);

  UseMinDurability = Draft.MinDurability.HasValue;
  MinDurabilityText = Num(Draft.MinDurability, caps.StandardMaxDurability > 0 ? Math.Round(caps.StandardMaxDurability * 0.6, 1) : 40);
  UseMinDurabilityPercent = Draft.MinDurabilityPercent.HasValue;
  MinDurabilityPercentText = Num(Draft.MinDurabilityPercent, 60);
  UseMinMaxDurability = Draft.MinMaxDurability.HasValue;
  MinMaxDurabilityText = Num(Draft.MinMaxDurability, caps.StandardMaxDurability > 0 ? Math.Round(caps.StandardMaxDurability * 0.8, 1) : 60);
  UseMinMaxDurabilityPercent = Draft.MinMaxDurabilityPercent.HasValue;
  MinMaxDurabilityPercentText = Num(Draft.MinMaxDurabilityPercent, 80);

  UseMinMedical = Draft.MinMedical.HasValue;
  MinMedicalText = Num(Draft.MinMedical, caps.MaxMedical > 0 ? Math.Round(caps.MaxMedical * 0.5, 1) : 100);
  UseMinMedicalPercent = Draft.MinMedicalPercent.HasValue;
  MinMedicalPercentText = Num(Draft.MinMedicalPercent, 50);

  UseMinFoodDrink = Draft.MinFoodDrink.HasValue;
  MinFoodDrinkText = Num(Draft.MinFoodDrink, caps.MaxFoodDrink > 0 ? Math.Round(caps.MaxFoodDrink * 0.5, 1) : 30);
  UseMinFoodDrinkPercent = Draft.MinFoodDrinkPercent.HasValue;
  MinFoodDrinkPercentText = Num(Draft.MinFoodDrinkPercent, 50);

  UseMinKeyUses = Draft.MinKeyUses.HasValue;
  MinKeyUsesText = Int(Draft.MinKeyUses, 1);

  UseMinResource = Draft.MinResource.HasValue;
  MinResourceText = Num(Draft.MinResource, 1);
  UseMinResourcePercent = Draft.MinResourcePercent.HasValue;
  MinResourcePercentText = Num(Draft.MinResourcePercent, 50);

  UseMinRepairKit = Draft.MinRepairKit.HasValue;
  MinRepairKitText = Num(Draft.MinRepairKit, caps.MaxRepairKit > 0 ? Math.Round(caps.MaxRepairKit * 0.25, 1) : 50);
  UseMinRepairKitPercent = Draft.MinRepairKitPercent.HasValue;
  MinRepairKitPercentText = Num(Draft.MinRepairKitPercent, 25);

  UseMinPoison = Draft.MinPoison.HasValue;
  MinPoisonText = Num(Draft.MinPoison, 1);

  UseMinLoadedRounds = Draft.MinLoadedRounds.HasValue;
  MinLoadedRoundsText = Int(Draft.MinLoadedRounds, Math.Max(1, caps.MaxMagazineRounds / 2));

  UseMinDogtagLevel = Draft.MinDogtagLevel.HasValue;
  MinDogtagLevelText = Int(Draft.MinDogtagLevel, 15);
 }

 static long ParseLong(string text, long min, string name) {
  if (!long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) || v < min)
   throw new ArgumentException($"{I18n.Text(name)} {I18n.Text("须为不小于")} {min} {I18n.Text("的整数。")}");
  return v;
 }

 static int ParseInt(string text, int min, string name) {
  if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) || v < min)
   throw new ArgumentException($"{I18n.Text(name)} {I18n.Text("须为不小于")} {min} {I18n.Text("的整数。")}");
  return v;
 }

 static double ParseDouble(string text, double min, string name) {
  if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || !double.IsFinite(v) || v < min)
   throw new ArgumentException($"{I18n.Text(name)} {I18n.Text("须为不小于")} {min:0.##} {I18n.Text("的有限数值。")}");
  return v;
 }

 internal ItemPickupRule BuildValidated() {
  var built = Draft.Clone();
  built.Template = ItemPickupRules.NormalizeTemplate(Template);
  if (built.Mode == ItemPickupMode.Block) {
   built.MaxCarried = null;
   built.MinStack = null;
   built.MinValue = built.MaxValue = null;
   built.MinDurability = built.MinDurabilityPercent = built.MinMaxDurability = built.MinMaxDurabilityPercent = null;
   built.MinMedical = built.MinMedicalPercent = null;
   built.MinFoodDrink = built.MinFoodDrinkPercent = null;
   built.MinKeyUses = null;
   built.MinResource = built.MinResourcePercent = null;
   built.MinRepairKit = built.MinRepairKitPercent = null;
   built.MinPoison = null;
   built.MinLoadedRounds = null;
   built.MinDogtagLevel = null;
   ItemPickupRules.Validate(built);
   return built;
  }
  built.MaxCarried = UseMaxCarried ? ParseLong(MaxCarriedText, 0, "随身携带数量上限") : null;
  built.MinStack = UseMinStack ? ParseInt(MinStackText, 1, "单堆最少数量") : null;
  built.MinValue = UseMinValue ? ParseDouble(MinValueText, 0, "最低估值") : null;
  built.MaxValue = UseMaxValue ? ParseDouble(MaxValueText, 0, "最高估值") : null;
  built.MinDurability = UseMinDurability ? ParseDouble(MinDurabilityText, 0, "最低当前耐久") : null;
  built.MinDurabilityPercent = UseMinDurabilityPercent ? ParseDouble(MinDurabilityPercentText, 0, "最低当前耐久比例") : null;
  built.MinMaxDurability = UseMinMaxDurability ? ParseDouble(MinMaxDurabilityText, 0, "最低最大耐久上限") : null;
  built.MinMaxDurabilityPercent = UseMinMaxDurabilityPercent ? ParseDouble(MinMaxDurabilityPercentText, 0, "最低最大耐久完好率") : null;
  built.MinMedical = UseMinMedical ? ParseDouble(MinMedicalText, 0, "最低剩余医疗量") : null;
  built.MinMedicalPercent = UseMinMedicalPercent ? ParseDouble(MinMedicalPercentText, 0, "最低剩余医疗比例") : null;
  built.MinFoodDrink = UseMinFoodDrink ? ParseDouble(MinFoodDrinkText, 0, "最低剩余饮食量") : null;
  built.MinFoodDrinkPercent = UseMinFoodDrinkPercent ? ParseDouble(MinFoodDrinkPercentText, 0, "最低剩余饮食比例") : null;
  built.MinKeyUses = UseMinKeyUses ? ParseLong(MinKeyUsesText, 0, "最少钥匙剩余次数") : null;
  built.MinResource = UseMinResource ? ParseDouble(MinResourceText, 0, "最低剩余资源量") : null;
  built.MinResourcePercent = UseMinResourcePercent ? ParseDouble(MinResourcePercentText, 0, "最低剩余资源比例") : null;
  built.MinRepairKit = UseMinRepairKit ? ParseDouble(MinRepairKitText, 0, "最低维修包余量") : null;
  built.MinRepairKitPercent = UseMinRepairKitPercent ? ParseDouble(MinRepairKitPercentText, 0, "最低维修包余量比例") : null;
  built.MinPoison = UseMinPoison ? ParseDouble(MinPoisonText, 0, "最低毒素余量") : null;
  built.MinLoadedRounds = UseMinLoadedRounds ? ParseInt(MinLoadedRoundsText, 0, "最少内装弹药数") : null;
  built.MinDogtagLevel = UseMinDogtagLevel ? ParseInt(MinDogtagLevelText, 1, "最低狗牌等级") : null;
  ItemPickupRules.Validate(built);
  return built;
 }
}

internal static partial class ContainerAutoLoot {
 static ConfigEntry<string> itemRuleConfig = null!;
 static List<ItemPickupRule> activeItemRules = new();
 static Dictionary<string, ItemPickupRule> activeItemRuleMap = new(StringComparer.Ordinal);
 static string itemRuleSnapshot = "", itemRuleError = "";
 static readonly Dictionary<string, (int Version, bool HasFactory, ItemPickupCapabilities Caps)> capabilityCache = new(StringComparer.Ordinal);

 // Main-menu Page.ItemRules state
 static string itemRuleSearch = "", itemRuleSearchSnapshot = "";
 static float itemRuleSearchRefresh;
 static (string Id, string Name)[] itemRuleSearchResults = Array.Empty<(string, string)>();
 static Vector2 itemRuleListScroll, itemRuleSearchScroll, itemRuleEditorScroll;
 static bool itemRuleSearchMode;
 static readonly ItemPickupRuleFormState pageRuleForm = new();
 static string pageRuleNotice = "";

 static void InitializeItemRules(string section) {
  itemRuleConfig = FeatureConfig.Bind(
   section,
   "Pickup item rules",
   "自动拾取单品规则",
   "[]",
   "按具体物品模板独立设置的自动拾取规则；支持单品专属接管、耐久/余量/带勾/随身数量上限等条件。");
 }

 static void RefreshItemRules() {
  if (itemRuleSnapshot == itemRuleConfig.Value) return;
  itemRuleSnapshot = itemRuleConfig.Value;
  try {
   activeItemRules = ItemPickupRules.ReadList(itemRuleSnapshot);
   activeItemRuleMap = ItemPickupRules.Index(activeItemRules);
   itemRuleError = "";
  } catch (Exception error) {
   itemRuleError = "单品拾取规则无效：" + error.Message;
  }
 }

 internal static bool HasItemRule(string template) {
  RefreshItemRules();
  return activeItemRuleMap.TryGetValue(ItemPickupRules.NormalizeTemplate(template), out var r) && r.Enabled;
 }

 internal static ItemPickupRule? GetSavedItemRule(string template) {
  RefreshItemRules();
  return activeItemRuleMap.TryGetValue(ItemPickupRules.NormalizeTemplate(template), out var r) ? r.Clone() : null;
 }

 internal static void SaveItemRule(ItemPickupRule rule) {
  RefreshTemplates();
  RefreshPolicy();
  RefreshItemRules();
  ItemPickupRules.Validate(rule);
  var next = activeItemRules.Where(r => r.Template != rule.Template).Select(r => r.Clone()).ToList();
  next.Add(rule.Clone());
  itemRuleConfig.Value = JsonSerializer.Serialize(next);
  RefreshItemRules();
  // Ensure an explicit direct item blacklist does not silently override an active pickup rule.
  if (rule.Enabled && rule.Mode != ItemPickupMode.Block && blockedTemplates.Remove(rule.Template))
   SaveBlocked();
 }

 internal static bool DeleteItemRule(string template) {
  RefreshItemRules();
  string key = ItemPickupRules.NormalizeTemplate(template);
  int before = activeItemRules.Count;
  var next = activeItemRules.Where(r => r.Template != key).ToList();
  if (next.Count == before) return false;
  itemRuleConfig.Value = JsonSerializer.Serialize(next);
  RefreshItemRules();
  return true;
 }

 internal static int LegacyTemplateRuleCount(string template) {
  RefreshPolicy();
  string key = ItemPickupRules.NormalizeTemplate(template);
  return activeRules.Count(r => ItemPickupRules.NormalizeTemplate(r.Template) == key);
 }

 internal static int ClearLegacyTemplateRules(string template) {
  RefreshPolicy();
  string key = ItemPickupRules.NormalizeTemplate(template);
  var kept = activeRules.Where(r => ItemPickupRules.NormalizeTemplate(r.Template) != key).ToList();
  int removed = activeRules.Count - kept.Count;
  if (removed > 0) {
   ruleConfig.Value = JsonSerializer.Serialize(kept);
   draftReady = draftDirty = false;
   RefreshPolicy();
  }
  return removed;
 }

 internal static void EditItemRules(Item item) {
  if (item == null || string.IsNullOrWhiteSpace(item.StringTemplateId))
   throw new ArgumentException("物品类型尚未就绪。");
  ItemPickupRuleModal.Show(item);
 }

 internal static void ShowItemRulesPage(string template = "") {
  RefreshItemRules();
  page = Page.ItemRules;
  pageScroll[(int)Page.ItemRules] = Vector2.zero;
  if (!string.IsNullOrWhiteSpace(template))
   SelectPageItemRule(template);
  InterfaceMenu.ShowPage("战局与物资", "容器自动拾取");
 }

 static void SelectPageItemRule(string template, Item? live = null) {
  string key = ItemPickupRules.NormalizeTemplate(template);
  if (key.Length == 0) return;
  var caps = InspectCapabilities(key, live);
  var existing = GetSavedItemRule(key) ?? new ItemPickupRule { Template = key, Enabled = true, Mode = ItemPickupMode.Exclusive };
  pageRuleForm.Load(existing, caps);
  itemRuleEditorScroll = Vector2.zero;
  pageRuleNotice = "";
 }

 internal static ItemPickupCapabilities InspectCapabilities(string template, Item? live = null) {
  string key = ItemPickupRules.NormalizeTemplate(template);
  int version = ItemSpawner.CatalogVersion;
  var factory = Singleton<ItemFactory>.Instance;
  bool hasFactory = factory != null;
  if (live == null && capabilityCache.TryGetValue(key, out var cached) && cached.Version == version && (cached.HasFactory || !hasFactory))
   return cached.Caps;

  Item? sample = live;
  if (sample == null && factory != null) {
   try { sample = factory.CreateItem(factory.NextId.ToString(), key, null); } catch { sample = null; }
  }

  int stackMax = Math.Max(1, (int)Math.Round(ItemSpawner.TemplateNumber(key, "StackMaxSize") ?? (sample?.Template?.StackMaxSize ?? 1)));
  double stdMaxDur = ItemSpawner.TemplateNumber(key, "MaxDurability") ?? 0;
  var repair = sample?.GetItemComponent<RepairableComponent>();
  bool hasRepair = repair != null || stdMaxDur > 0 && (
   AutoLootPolicy.InCategory(key, "weapons", ItemSpawner.ParentTemplate)
   || AutoLootPolicy.InCategory(key, "armor", ItemSpawner.ParentTemplate));
  if (stdMaxDur <= 0 && repair != null) stdMaxDur = repair.MaxDurability;

  var med = sample?.GetItemComponent<MedKitComponent>();
  double maxMed = med?.MaxHpResource ?? (ItemSpawner.TemplateNumber(key, "MaxHpResource") ?? 0);
  bool hasMed = (med != null && med.MaxHpResource > 0) || (maxMed > 0 && AutoLootPolicy.InCategory(key, "meds", ItemSpawner.ParentTemplate));

  var food = sample?.GetItemComponent<FoodDrinkComponent>();
  double maxFood = food?.MaxResource ?? (ItemSpawner.TemplateNumber(key, "MaxResource") ?? 0);
  bool isFoodCat = AutoLootPolicy.InCategory(key, "food", ItemSpawner.ParentTemplate) || AutoLootPolicy.InCategory(key, "drinks", ItemSpawner.ParentTemplate);
  bool hasFood = (food != null && food.MaxResource > 0) || (sample == null && isFoodCat && maxFood > 0);

  var keyComp = sample?.GetItemComponent<KeyComponent>();
  long maxKeys = keyComp?.Template?.MaximumNumberOfUsage ?? (long)Math.Round(ItemSpawner.TemplateNumber(key, "MaximumNumberOfUsage") ?? 0);
  bool hasKey = maxKeys > 0 && (keyComp != null || AutoLootPolicy.InCategory(key, "keys", ItemSpawner.ParentTemplate));

  var resComp = sample?.GetItemComponent<ResourceComponent>();
  double maxRes = resComp?.MaxResource ?? (!isFoodCat ? ItemSpawner.TemplateNumber(key, "MaxResource") ?? 0 : 0);
  bool hasRes = resComp != null || (sample == null && !isFoodCat && !hasMed && maxRes > 0);

  var kitComp = sample?.GetItemComponent<RepairKitComponent>();
  double maxKit = ItemSpawner.TemplateNumber(key, "MaxRepairResource") ?? (kitComp?.Resource ?? 0);
  bool hasKit = kitComp != null || maxKit > 0;

  var poisonComp = sample?.GetItemComponent<SideEffectComponent>();
  double maxPoison = poisonComp?.MaxResource ?? 0;
  bool hasPoison = poisonComp != null;

  var mag = sample?.TryCast<Magazine>();
  var box = sample?.TryCast<AmmoBox>();
  int maxRounds = mag?.MaxCount ?? box?.Cartridges?.MaxCount ?? 0;
  bool hasMag = mag != null || box != null;

  bool hasDogtag = sample?.GetItemComponent<DogtagComponent>() != null || AutoLootPolicy.InCategory(key, "dogtags", ItemSpawner.ParentTemplate);
  bool isWeapon = sample?.TryCast<Weapon>() != null || AutoLootPolicy.InCategory(key, "weapons", ItemSpawner.ParentTemplate);
  bool isArmor = sample?.GetItemComponent<ArmorComponent>() != null || AutoLootPolicy.InCategory(key, "armor", ItemSpawner.ParentTemplate);
  bool hasGrid = sample?.TryCast<CompoundItem>()?.Grids is { Length: > 0 } || (ItemSpawner.TemplateNumber(key, "$capacity") ?? 0) > 0;

  var result = new ItemPickupCapabilities(
   stackMax, hasRepair, stdMaxDur, hasMed, maxMed, hasFood, maxFood,
   hasKey, maxKeys, hasRes, maxRes, hasKit, maxKit, hasPoison, maxPoison,
   hasMag, maxRounds, hasDogtag, isWeapon, isArmor, hasGrid);
  if (live == null)
   capabilityCache[key] = (version, hasFactory, result);
  return result;
 }

 internal static string LiveItemSummary(Item item, ItemPickupCapabilities caps) {
  var parts = new List<string>();
  int stack = Math.Max(1, item.StackObjectsCount);
  if (stack > 1 || caps.StackMaxSize > 1) parts.Add($"当前堆叠 ×{stack}");
  parts.Add($"整件估值 {LootDisplay.Money(LootDisplay.Value(item))}");
  parts.Add(item.SpawnedInSession ? "战局内发现 ✓" : "非战局发现");
  if (RaidClock.Active) parts.Add($"当前随身 {WarehouseTargets.Carried(item.StringTemplateId)}");
  if (item.GetItemComponent<RepairableComponent>() is { } rep)
   parts.Add($"耐久 {rep.Durability:0.#}/{rep.MaxDurability:0.#}");
  if (item.GetItemComponent<MedKitComponent>() is { MaxHpResource: > 0 } med)
   parts.Add($"医疗 {med.HpResource:0.#}/{med.MaxHpResource:0.#}");
  if (item.GetItemComponent<FoodDrinkComponent>() is { MaxResource: > 0 } food)
   parts.Add($"饮食 {food.HpPercent:0.#}/{food.MaxResource:0.#}");
  if (item.GetItemComponent<KeyComponent>() is { Template.MaximumNumberOfUsage: > 0 } key)
   parts.Add($"剩余次数 {Math.Max(0, (long)key.Template.MaximumNumberOfUsage - key.NumberOfUsages)}/{key.Template.MaximumNumberOfUsage}");
  if (item.GetItemComponent<ResourceComponent>() is { } res)
   parts.Add($"资源 {res.Value:0.#}/{(res.MaxResource > 0 ? res.MaxResource : caps.MaxResource):0.#}");
  if (item.GetItemComponent<RepairKitComponent>() is { } kit)
   parts.Add($"维修点 {kit.Resource:0.#}");
  if (item.GetItemComponent<SideEffectComponent>() is { } poison)
   parts.Add($"毒素 {poison.Value:0.#}");
  if (item.TryCast<Magazine>() is { } mag)
   parts.Add($"装弹 {mag.Count}/{mag.MaxCount}");
  if (item.GetItemComponent<DogtagComponent>() is { } tag)
   parts.Add($"Lv.{tag.Level} {AutoLootPolicy.DogtagSide(tag.Side.ToString())}");
  return string.Join(" · ", parts);
 }

 internal static (bool Allowed, string Text) PreviewItemDecision(Item item, ItemPickupRule? previewRule) {
  if (!Pickable(item)) return (false, "容器壳体不整包拾取（仅逐件筛选内部物品）");
  RefreshTemplates();
  RefreshPolicy();
  RefreshItemRules();
  if (policyError.Length > 0) return (false, policyError);

  var values = new Dictionary<string, double?>(StringComparer.Ordinal);
  double? Value(string prop) {
   if (!values.TryGetValue(prop, out var v)) values[prop] = v = RuleNumber(item, prop);
   return v;
  }
  long held = RaidClock.Active ? WarehouseTargets.Carried(item.StringTemplateId) : 0;
  var map = new Dictionary<string, ItemPickupRule>(activeItemRuleMap, StringComparer.Ordinal);
  string key = ItemPickupRules.NormalizeTemplate(item.StringTemplateId);
  if (previewRule != null) map[key] = previewRule;
  else map.Remove(key);

  var effectiveBlack = blockedTemplates;
  if (previewRule is { Enabled: true } && previewRule.Mode != ItemPickupMode.Block && effectiveBlack.Contains(key)) {
   var copy = new HashSet<string>(effectiveBlack, StringComparer.Ordinal);
   copy.Remove(key);
   effectiveBlack = copy;
  }

  var white = templates;
  if (WarehouseTargets.Whitelist(item.StringTemplateId, item.SpawnedInSession) && !white.Contains(item.StringTemplateId))
   white = new HashSet<string>(templates, StringComparer.Ordinal) { item.StringTemplateId };

  bool ok = ItemPickupRules.Evaluate(
   item.StringTemplateId,
   item.QuestItem,
   item.SpawnedInSession,
   byValue.Value,
   minimum.Value,
   white,
   effectiveBlack,
   whiteCategories,
   blackCategories,
   activeRules,
   map,
   ItemSpawner.ParentTemplate,
   Value,
   prop => prop == "$dogtagSide" ? item.GetItemComponent<DogtagComponent>()?.Side.ToString() : ItemSpawner.TemplateCaliber(item.StringTemplateId),
   () => held,
   out string reason);

  if (ok && RaidClock.Active) {
   var countConds = ItemPickupRules.CountConditions(item.StringTemplateId, previewRule, activeRules, ItemSpawner.ParentTemplate).ToArray();
   long allow = countConds.Length == 0
    ? long.MaxValue
    : PickupCountRules.Allowance(held, countConds, c => ItemPickupRules.Matches(
     item.StringTemplateId, item.QuestItem, item.SpawnedInSession, byValue.Value, minimum.Value,
     white, effectiveBlack, whiteCategories, blackCategories, activeRules, map,
     ItemSpawner.ParentTemplate, Value,
     prop => prop == "$dogtagSide" ? item.GetItemComponent<DogtagComponent>()?.Side.ToString() : ItemSpawner.TemplateCaliber(item.StringTemplateId),
     () => c));
   allow = Math.Min(allow, WarehouseTargets.Allowance(item.StringTemplateId, item.SpawnedInSession));
   if (allow <= 0) return (false, "已达仓库目标或随身数量上限");
   if (allow < Math.Max(1, item.StackObjectsCount))
    reason += $"（将自动拆分拾取 {allow} 件）";
  }
  return (ok, reason);
 }

 internal static float MeasureItemRuleForm(ItemPickupRuleFormState state, float width, Item? live) {
  bool wide = width >= 500;
  float y = 0;
  if (live != null) {
   string summary = LiveItemSummary(live, state.Capabilities);
   y += Math.Max(24, InterfaceMenu.ParagraphHeight(summary, width - 20, 12)) + 36;
  }
  // Enable row + 4 mode buttons + mode description
  y += 40 + (wide ? 38 : 80) + Math.Max(26, InterfaceMenu.ParagraphHeight(ItemPickupRules.ModeDescription(state.Draft.Mode), width, 12)) + 10;
  if (state.Draft.Mode == ItemPickupMode.Block)
   return y + 48;

  int rows = 1; // MaxCarried
  y += 38; // FIR buttons row
  if (state.Capabilities.StackMaxSize > 1 || state.UseMinStack) rows++;
  rows += 2; // MinValue, MaxValue
  var c = state.Capabilities;
  if (c.HasRepairable || state.UseMinDurability || state.UseMinDurabilityPercent || state.UseMinMaxDurability || state.UseMinMaxDurabilityPercent) {
   y += 28;
   rows += 4;
  }
  if (c.HasMedKit || state.UseMinMedical || state.UseMinMedicalPercent) {
   y += 28;
   rows += 2;
  }
  if (c.HasFoodDrink || state.UseMinFoodDrink || state.UseMinFoodDrinkPercent) {
   y += 28;
   rows += 2;
  }
  if (c.HasKey || state.UseMinKeyUses) {
   y += 28;
   rows += 1;
  }
  if (c.HasResource || state.UseMinResource || state.UseMinResourcePercent) {
   y += 28;
   rows += 2;
  }
  if (c.HasRepairKit || state.UseMinRepairKit || state.UseMinRepairKitPercent) {
   y += 28;
   rows += 2;
  }
  if (c.HasPoison || state.UseMinPoison) rows += 1;
  if (c.HasMagazine || state.UseMinLoadedRounds) rows += 1;
  if (c.HasDogtag || state.UseMinDogtagLevel || state.Draft.DogtagSides.Count > 0) {
   y += 28 + 38;
   rows += 1;
  }
  y += rows * 38 + 36; // Extra section header + Add button
  y += state.Draft.ExtraConditions.Count * (wide ? 40 : 80) + 40;
  var extraChoices = ItemPickupRules.ApplicableExtraProperties(c);
  if (state.Draft.ExtraConditions.Any(cond => ReferenceEquals(state.PropertyPicker, cond)))
   y += ChoiceHeight(extraChoices.Length, width) + 44;
  if (state.ComparisonPicker != null && state.Draft.ExtraConditions.Any(cond => ReferenceEquals(state.ComparisonPicker, cond)))
   y += ChoiceHeight(AutoLootPolicy.ComparisonsFor(state.ComparisonPicker.Property).Length, width);
  if (state.TextPicker != null && state.Draft.ExtraConditions.Any(cond => ReferenceEquals(state.TextPicker, cond)))
   y += ChoiceHeight(TextOptions(state.TextPicker).Length, width);
  if (LegacyTemplateRuleCount(state.Template) > 0)
   y += 44;
  return y + 16;
 }

 internal static void DrawItemRuleForm(Rect rect, ItemPickupRuleFormState state, Item? live) {
  float x = rect.x, y = rect.y, w = rect.width;
  bool wide = w >= 500;

  if (live != null) {
   string summary = LiveItemSummary(live, state.Capabilities);
   float sh = Math.Max(22, InterfaceMenu.ParagraphHeight(summary, w - 20, 12));
   var card = new Rect(x, y, w, sh + 30);
   InterfaceMenu.Surface(card, new Color(1, 1, 1, .035f), 8);
   InterfaceMenu.Paragraph(new Rect(x + 10, y + 6, w - 20, sh), summary, null, 12);
   ItemPickupRule? preview = null;
   string verdictText;
   Color verdictColor;
   try {
    preview = state.BuildValidated();
    var decision = PreviewItemDecision(live, preview.Enabled ? preview : null);
    verdictText = (decision.Allowed ? I18n.Text("当前草稿判定：会拾取 · ") : I18n.Text("当前草稿判定：跳过 · ")) + I18n.Text(decision.Text);
    verdictColor = decision.Allowed ? InterfaceMenu.Accent : new Color(1f, .76f, .36f);
   } catch (Exception err) {
    verdictText = I18n.Text("草稿待完善：") + err.Message;
    verdictColor = new Color(1f, .48f, .42f);
   }
   InterfaceMenu.Label(new Rect(x + 10, y + sh + 6, w - 20, 22), verdictText, verdictColor, 12, translate: false);
   y += card.height + 8;
  }

  if (InterfaceMenu.Button(new Rect(x, y, 130, 32), state.Draft.Enabled ? "单品规则：已启用" : "单品规则：已停用", state.Draft.Enabled)) {
   state.Draft.Enabled = !state.Draft.Enabled;
   state.Dirty = true;
  }
  long heldNow = RaidClock.Active ? WarehouseTargets.Carried(state.Template) : 0;
  double tplPrice = LootDisplay.TemplatePrice(state.Template);
  string refInfo = (tplPrice > 0 ? $"{I18n.Text("参考单价")} {LootDisplay.Money(tplPrice)}" : I18n.Text("参考单价 未知"))
   + (RaidClock.Active ? $"  ·  {I18n.Text("当前随身")} {heldNow}" : "");
  InterfaceMenu.Label(new Rect(x + 140, y, Math.Max(60, w - 140), 32), refInfo, null, 12, translate: false);
  y += 40;

  var modes = new[] { ItemPickupMode.Exclusive, ItemPickupMode.Restrict, ItemPickupMode.Supplement, ItemPickupMode.Block };
  int cols = wide ? 4 : 2;
  float mw = (w - 6 * (cols - 1)) / cols;
  for (int i = 0; i < modes.Length; i++) {
   var m = modes[i];
   if (InterfaceMenu.Button(new Rect(x + i % cols * (mw + 6), y + i / cols * 38, mw, 32), ItemPickupRules.ModeName(m), state.Draft.Mode == m)) {
    state.Draft.Mode = m;
    state.Dirty = true;
   }
  }
  y += (wide ? 38 : 76) + 4;
  string modeDesc = ItemPickupRules.ModeDescription(state.Draft.Mode);
  float descH = Math.Max(22, InterfaceMenu.ParagraphHeight(modeDesc, w, 12));
  InterfaceMenu.Paragraph(new Rect(x, y, w, descH), modeDesc, Color.Lerp(InterfaceMenu.Text, InterfaceMenu.Background, .28f), 12);
  y += descH + 8;

  int legacyCount = LegacyTemplateRuleCount(state.Template);
  if (legacyCount > 0) {
   if (InterfaceMenu.Button(new Rect(x, y, w, 32), string.Format(I18n.Text("检测到 {0} 条旧版属性页单品规则 · 点击清理归并"), legacyCount))) {
    ClearLegacyTemplateRules(state.Template);
   }
   y += 40;
  }

  if (state.Draft.Mode == ItemPickupMode.Block) {
   InterfaceMenu.Paragraph(new Rect(x, y, w, 40), "已选择「始终不捡」：保存后将无视价值、类别和白名单，始终跳过该种物品。", InterfaceMenu.Accent, 12);
   return;
  }

  void ToggleNumberRow(string label, ref bool on, ref string val, string hint = "") {
   float inputW = wide ? 130 : 104;
   string full = I18n.Text(label) + (hint.Length > 0 ? "  (" + hint + ")" : "");
   if (InterfaceMenu.Button(new Rect(x, y, w - inputW - 8, 32), (on ? "✓ " : "○ ") + full, on)) {
    on = !on;
    state.Dirty = true;
   }
   bool prev = GUI.enabled;
   GUI.enabled = prev && on;
   string next = InterfaceMenu.Field(new Rect(x + w - inputW, y, inputW, 32), val);
   GUI.enabled = prev;
   if (next != val) { val = next; state.Dirty = true; }
   y += 38;
  }

  void SectionHeader(string title, string detail = "") {
   string text = detail.Length > 0 ? $"{I18n.Text(title)}  ·  {detail}" : I18n.Text(title);
   InterfaceMenu.Label(new Rect(x, y + 4, w, 22), text, InterfaceMenu.Accent, 13, translate: false);
   y += 28;
  }

  // FIR requirement row
  var firModes = new[] { ItemFirRequirement.Any, ItemFirRequirement.FirOnly, ItemFirRequirement.NonFirOnly };
  float fw = (w - 12) / 3;
  for (int i = 0; i < firModes.Length; i++) {
   if (InterfaceMenu.Button(new Rect(x + i * (fw + 6), y, fw, 32), ItemPickupRules.FirName(firModes[i]), state.Draft.Fir == firModes[i])) {
    state.Draft.Fir = firModes[i];
    state.Dirty = true;
   }
  }
  y += 38;

  var caps = state.Capabilities;
  ToggleNumberRow("随身携带数量上限", ref state.UseMaxCarried, ref state.MaxCarriedText, I18n.Text("超限自动拆堆叠"));
  if (caps.StackMaxSize > 1 || state.UseMinStack)
   ToggleNumberRow("单堆最少数量", ref state.UseMinStack, ref state.MinStackText, $"{I18n.Text("最大堆叠")} {caps.StackMaxSize}");
  ToggleNumberRow("最低整件估值（卢布）", ref state.UseMinValue, ref state.MinValueText);
  ToggleNumberRow("最高整件估值（卢布）", ref state.UseMaxValue, ref state.MaxValueText);

  if (caps.HasRepairable || state.UseMinDurability || state.UseMinDurabilityPercent || state.UseMinMaxDurability || state.UseMinMaxDurabilityPercent) {
   SectionHeader("耐久与完好度条件", caps.StandardMaxDurability > 0 ? $"{I18n.Text("标准满耐久")} {caps.StandardMaxDurability:0.##}" : "");
   ToggleNumberRow("最低当前耐久", ref state.UseMinDurability, ref state.MinDurabilityText);
   ToggleNumberRow("最低当前耐久比例 (%)", ref state.UseMinDurabilityPercent, ref state.MinDurabilityPercentText, I18n.Text("相对当前上限"));
   ToggleNumberRow("最低最大耐久上限", ref state.UseMinMaxDurability, ref state.MinMaxDurabilityText);
   ToggleNumberRow("最低最大耐久完好率 (%)", ref state.UseMinMaxDurabilityPercent, ref state.MinMaxDurabilityPercentText, I18n.Text("相对标准满值"));
  }

  if (caps.HasMedKit || state.UseMinMedical || state.UseMinMedicalPercent) {
   SectionHeader("医疗资源条件", caps.MaxMedical > 0 ? $"{I18n.Text("标准满值")} {caps.MaxMedical:0.##}" : "");
   ToggleNumberRow("最低剩余医疗量", ref state.UseMinMedical, ref state.MinMedicalText);
   ToggleNumberRow("最低剩余医疗比例 (%)", ref state.UseMinMedicalPercent, ref state.MinMedicalPercentText);
  }

  if (caps.HasFoodDrink || state.UseMinFoodDrink || state.UseMinFoodDrinkPercent) {
   SectionHeader("饮食资源条件", caps.MaxFoodDrink > 0 ? $"{I18n.Text("标准满值")} {caps.MaxFoodDrink:0.##}" : "");
   ToggleNumberRow("最低剩余饮食量", ref state.UseMinFoodDrink, ref state.MinFoodDrinkText);
   ToggleNumberRow("最低剩余饮食比例 (%)", ref state.UseMinFoodDrinkPercent, ref state.MinFoodDrinkPercentText);
  }

  if (caps.HasKey || state.UseMinKeyUses) {
   SectionHeader("钥匙与门禁卡条件", caps.MaxKeyUses > 0 ? $"{I18n.Text("标准满次数")} {caps.MaxKeyUses}" : "");
   ToggleNumberRow("最少剩余使用次数", ref state.UseMinKeyUses, ref state.MinKeyUsesText);
  }

  if (caps.HasResource || state.UseMinResource || state.UseMinResourcePercent) {
   SectionHeader("容器资源余量条件", caps.MaxResource > 0 ? $"{I18n.Text("标准满值")} {caps.MaxResource:0.##}" : "");
   ToggleNumberRow("最低剩余资源量", ref state.UseMinResource, ref state.MinResourceText, I18n.Text("可过滤空油桶/空滤芯"));
   ToggleNumberRow("最低剩余资源比例 (%)", ref state.UseMinResourcePercent, ref state.MinResourcePercentText);
  }

  if (caps.HasRepairKit || state.UseMinRepairKit || state.UseMinRepairKitPercent) {
   SectionHeader("维修包余量条件", caps.MaxRepairKit > 0 ? $"{I18n.Text("标准满值")} {caps.MaxRepairKit:0.##}" : "");
   ToggleNumberRow("最低维修包余量", ref state.UseMinRepairKit, ref state.MinRepairKitText);
   ToggleNumberRow("最低维修包余量比例 (%)", ref state.UseMinRepairKitPercent, ref state.MinRepairKitPercentText);
  }

  if (caps.HasPoison || state.UseMinPoison)
   ToggleNumberRow("最低毒素余量", ref state.UseMinPoison, ref state.MinPoisonText);

  if (caps.HasMagazine || state.UseMinLoadedRounds)
   ToggleNumberRow("最少内装弹药数", ref state.UseMinLoadedRounds, ref state.MinLoadedRoundsText, caps.MaxMagazineRounds > 0 ? $"{I18n.Text("容量")} {caps.MaxMagazineRounds}" : "");

  if (caps.HasDogtag || state.UseMinDogtagLevel || state.Draft.DogtagSides.Count > 0) {
   SectionHeader("狗牌专属条件");
   ToggleNumberRow("最低狗牌等级", ref state.UseMinDogtagLevel, ref state.MinDogtagLevelText);
   float sideW = (w - 18) / 4;
   InterfaceMenu.Label(new Rect(x, y, sideW, 32), "允许阵营（空=不限）", null, 12);
   for (int i = 0; i < AutoLootPolicy.DogtagSides.Length; i++) {
    string side = AutoLootPolicy.DogtagSides[i];
    bool has = state.Draft.DogtagSides.Contains(side, StringComparer.Ordinal);
    if (InterfaceMenu.Button(new Rect(x + (i + 1) * (sideW + 6), y, sideW, 32), side, has)) {
     if (has) state.Draft.DogtagSides.RemoveAll(s => s == side);
     else state.Draft.DogtagSides.Add(side);
     state.Dirty = true;
    }
   }
   y += 38;
  }

  SectionHeader("进阶自定义条件", I18n.Text("仅针对此物品的适用属性，多条同时满足"));
  var applicable = ItemPickupRules.ApplicableExtraProperties(caps);
  AutoLootCondition? removeCond = null;
  foreach (var condition in state.Draft.ExtraConditions.ToArray()) {
   bool isText = AutoLootPolicy.IsText(condition.Property);
   float inputY = wide ? y : y + 40;
   float compX = wide ? x + w - 274 : x;
   float compW = wide ? 110 : (w - 8) / 2;
   float valX = wide ? x + w - 158 : x + compW + 8;
   float valW = wide ? 114 : w - compW - 8;
   var propRect = new Rect(x, y, wide ? w - 280 : w - 44, 32);
   if (InterfaceMenu.Button(propRect, I18n.Text(ItemPickupRules.PropertyLabel(condition.Property)) + " ▾")) {
    state.PropertyPicker = ReferenceEquals(state.PropertyPicker, condition) ? null : condition;
    state.ComparisonPicker = state.TextPicker = null;
    state.CustomExtraProperty = false;
   }
   if (InterfaceMenu.Button(new Rect(compX, inputY, compW, 32), I18n.Text(AutoLootPolicy.ComparisonName(condition.Comparison)) + " ▾")) {
    state.ComparisonPicker = ReferenceEquals(state.ComparisonPicker, condition) ? null : condition;
    state.PropertyPicker = state.TextPicker = null;
   }
   string editedVal = InterfaceMenu.Field(new Rect(valX, inputY, isText ? valW - 36 : valW, 32), condition.Value);
   if (editedVal != condition.Value) { condition.Value = editedVal; state.Dirty = true; }
   if (isText && InterfaceMenu.Button(new Rect(valX + valW - 32, inputY, 32, 32), "▾")) {
    state.TextPicker = ReferenceEquals(state.TextPicker, condition) ? null : condition;
    state.ComparisonPicker = null;
   }
   if (InterfaceMenu.Button(new Rect(x + w - 38, y, 38, 32), "×")) removeCond = condition;
   y += wide ? 40 : 80;

   if (ReferenceEquals(state.ComparisonPicker, condition)) {
    var choices = AutoLootPolicy.ComparisonsFor(condition.Property);
    int n = ChoiceColumns(w);
    float cw = (w - 6 * (n - 1)) / n;
    for (int i = 0; i < choices.Length; i++) {
     if (InterfaceMenu.Button(new Rect(x + i % n * (cw + 6), y + i / n * 38, cw, 32), AutoLootPolicy.ComparisonName(choices[i]), condition.Comparison == choices[i])) {
      condition.Comparison = choices[i];
      state.ComparisonPicker = null;
      state.Dirty = true;
     }
    }
    y += ChoiceHeight(choices.Length, w);
   }
   if (ReferenceEquals(state.PropertyPicker, condition)) {
    int n = ChoiceColumns(w);
    float cw = (w - 6 * (n - 1)) / n;
    for (int i = 0; i < applicable.Length; i++) {
     if (InterfaceMenu.Button(new Rect(x + i % n * (cw + 6), y + i / n * 38, cw, 32), applicable[i].Name, condition.Property == applicable[i].Key)) {
      bool wasText = AutoLootPolicy.IsText(condition.Property);
      condition.Property = applicable[i].Key;
      if (AutoLootPolicy.IsText(condition.Property)) {
       condition.Comparison = "=";
       condition.Value = TextOptions(condition).FirstOrDefault() ?? "";
      } else if (wasText) {
       condition.Comparison = ">=";
       condition.Value = "0";
      }
      state.PropertyPicker = state.TextPicker = null;
      state.Dirty = true;
     }
    }
    y += ChoiceHeight(applicable.Length, w);
    if (InterfaceMenu.Button(new Rect(x, y, 136, 32), "自定义数值属性", state.CustomExtraProperty))
     state.CustomExtraProperty = !state.CustomExtraProperty;
    if (state.CustomExtraProperty) {
     string customProp = InterfaceMenu.Field(new Rect(x + 144, y, w - 144, 32), condition.Property);
     if (customProp != condition.Property) { condition.Property = customProp; state.Dirty = true; }
    }
    y += 44;
   }
   if (ReferenceEquals(state.TextPicker, condition)) {
    var choices = TextOptions(condition);
    int n = ChoiceColumns(w);
    float cw = (w - 6 * (n - 1)) / n;
    for (int i = 0; i < choices.Length; i++) {
     if (InterfaceMenu.Button(new Rect(x + i % n * (cw + 6), y + i / n * 38, cw, 32), TextLabel(condition, choices[i]), condition.Value == choices[i])) {
      condition.Value = choices[i];
      state.TextPicker = null;
      state.Dirty = true;
     }
    }
    y += ChoiceHeight(choices.Length, w);
   }
  }
  if (removeCond != null) {
   state.Draft.ExtraConditions.Remove(removeCond);
   if (ReferenceEquals(state.PropertyPicker, removeCond)) state.PropertyPicker = null;
   if (ReferenceEquals(state.ComparisonPicker, removeCond)) state.ComparisonPicker = null;
   state.Dirty = true;
  }
  if (InterfaceMenu.Button(new Rect(x, y, w, 32), "+ 添加进阶属性条件")) {
   string defaultProp = applicable.FirstOrDefault()?.Key ?? "$value";
   state.Draft.ExtraConditions.Add(new AutoLootCondition { Property = defaultProp, Comparison = ">=", Value = "0" });
   state.Dirty = true;
  }
 }

 static void DrawItemRulesPage(Rect rect) {
  RefreshItemRules();
  bool wide = rect.width >= 680;
  float leftW = wide ? Math.Clamp(rect.width * 0.42f, 250, 380) : rect.width;
  if (wide && rect.height >= 260) {
   DrawItemRulesSidebar(new Rect(rect.x, rect.y, leftW, rect.height));
   DrawItemRulesDetailPane(new Rect(rect.x + leftW + 12, rect.y, rect.width - leftW - 12, rect.height));
   return;
  }
  float sideH = 260, detailH = 420;
  pageScroll[(int)Page.ItemRules] = GUI.BeginScrollView(rect, pageScroll[(int)Page.ItemRules], new Rect(0, 0, rect.width - 20, sideH + detailH + 16));
  try {
   float w = rect.width - 28;
   DrawItemRulesSidebar(new Rect(4, 0, w, sideH));
   DrawItemRulesDetailPane(new Rect(4, sideH + 12, w, detailH));
  } finally { GUI.EndScrollView(); }
 }

 static void DrawItemRulesSidebar(Rect rect) {
  InterfaceMenu.Surface(rect, new Color(1, 1, 1, .025f), 8);
  float x = rect.x + 10, y = rect.y + 8, w = rect.width - 20;
  float half = (w - 6) / 2;
  if (InterfaceMenu.Button(new Rect(x, y, half, 30), $"已配单品 · {activeItemRules.Count}", !itemRuleSearchMode))
   itemRuleSearchMode = false;
  if (InterfaceMenu.Button(new Rect(x + half + 6, y, half, 30), "搜索添加单品", itemRuleSearchMode))
   itemRuleSearchMode = true;
  y += 38;

  if (itemRuleSearchMode) {
   itemRuleSearch = InterfaceMenu.Field(new Rect(x, y, w - 62, 30), itemRuleSearch);
   if (Button(new Rect(x + w - 56, y, 56, 30), "清除", itemRuleSearch.Length > 0)) itemRuleSearch = "";
   y += 36;
   if (itemRuleSearchSnapshot != itemRuleSearch || Time.realtimeSinceStartup >= itemRuleSearchRefresh) {
    if (itemRuleSearchSnapshot != itemRuleSearch) itemRuleSearchScroll = Vector2.zero;
    itemRuleSearchSnapshot = itemRuleSearch;
    itemRuleSearchRefresh = Time.realtimeSinceStartup + 2f;
    itemRuleSearchResults = ItemSpawner.FindTemplates(itemRuleSearch).ToArray();
   }
   var view = new Rect(x, y, w, Math.Max(40, rect.yMax - y - 28));
   int count = itemRuleSearchResults.Length;
   itemRuleSearchScroll = GUI.BeginScrollView(view, itemRuleSearchScroll, new Rect(0, 0, w - 20, Math.Max(40, count * 56f)));
   var visible = VisibleListRows.At(itemRuleSearchScroll.y, view.height, 56, count);
   try {
    for (int i = visible.First; i < visible.End; i++) {
     var entry = itemRuleSearchResults[i];
     float cy = i * 56, cw = w - 24;
     bool configured = activeItemRuleMap.ContainsKey(entry.Id);
     if (InterfaceMenu.Button(new Rect(0, cy, cw, 48), entry.Name + (configured ? "  [已配置]" : ""), pageRuleForm.Template == entry.Id)) {
      SelectPageItemRule(entry.Id);
     }
    }
   } finally { GUI.EndScrollView(); }
   InterfaceMenu.Label(new Rect(x, rect.yMax - 24, w, 22), $"共 {count} 项 · 点击右侧编辑专属规则", null, 11);
   return;
  }

  var listView = new Rect(x, y, w, Math.Max(40, rect.yMax - y - 10));
  itemRuleListScroll = GUI.BeginScrollView(listView, itemRuleListScroll, new Rect(0, 0, w - 20, Math.Max(56, activeItemRules.Count * 76f)));
  var rows = VisibleListRows.At(itemRuleListScroll.y, listView.height, 76, activeItemRules.Count);
  try {
   if (activeItemRules.Count == 0) {
    InterfaceMenu.Paragraph(new Rect(0, 4, w - 24, 60), "尚无单品专属规则。可在库存/容器中右键任意物品点击「编辑自动拾取规则」，或点击上方「搜索添加单品」。", null, 12);
   }
   for (int i = rows.First; i < rows.End; i++) {
    var rule = activeItemRules[i];
    float cy = i * 76, cw = w - 24;
    bool selected = pageRuleForm.Template == rule.Template;
    InterfaceMenu.Surface(new Rect(0, cy, cw, 68), selected ? new Color(InterfaceMenu.Accent.r, InterfaceMenu.Accent.g, InterfaceMenu.Accent.b, .14f) : new Color(1, 1, 1, .03f), 6);
    InterfaceMenu.Label(new Rect(8, cy + 4, cw - 82, 24), Name(rule.Template), selected ? InterfaceMenu.Accent : null, 13, translate: false);
    InterfaceMenu.Paragraph(new Rect(8, cy + 28, cw - 82, 36), ItemPickupRules.Summarize(rule), null, 11);
    if (InterfaceMenu.Button(new Rect(cw - 68, cy + 18, 62, 30), "编辑", selected))
     SelectPageItemRule(rule.Template);
   }
  } finally { GUI.EndScrollView(); }
 }

 static void DrawItemRulesDetailPane(Rect rect) {
  InterfaceMenu.Surface(rect, new Color(1, 1, 1, .025f), 8);
  float x = rect.x + 12, y = rect.y + 10, w = rect.width - 24;
  if (pageRuleForm.Template.Length == 0 && activeItemRules.Count > 0)
   SelectPageItemRule(activeItemRules[0].Template);
  if (pageRuleForm.Template.Length == 0) {
   InterfaceMenu.Paragraph(new Rect(x, y + 10, w, 80), "从左侧选择一件已配置物品，或切换「搜索添加单品」选择任意物品，即可为其单独设置自动拾取规则（无需复合同类品规则）。", null, 13);
   return;
  }

  InterfaceMenu.Label(new Rect(x, y, w, 26), Name(pageRuleForm.Template), InterfaceMenu.Accent, 16, translate: false);
  InterfaceMenu.Label(new Rect(x, y + 24, w, 20), pageRuleForm.Template, Color.Lerp(InterfaceMenu.Text, InterfaceMenu.Background, .4f), 11, translate: false);
  y += 48;

  bool hasSaved = activeItemRuleMap.ContainsKey(pageRuleForm.Template);
  float btnW = hasSaved ? (w - 16) / 3 : (w - 8) / 2;
  if (InterfaceMenu.Button(new Rect(x, y, btnW, 32), "保存此物品规则", pageRuleForm.Dirty)) {
   try {
    var built = pageRuleForm.BuildValidated();
    SaveItemRule(built);
    pageRuleForm.Load(built, pageRuleForm.Capabilities);
    pageRuleNotice = "单品自动拾取规则已保存。";
    status = pageRuleNotice;
   } catch (Exception err) { pageRuleNotice = err.Message; }
  }
  if (InterfaceMenu.Button(new Rect(x + btnW + 8, y, btnW, 32), "重置未保存修改")) {
   SelectPageItemRule(pageRuleForm.Template);
   pageRuleNotice = "已恢复至上次保存状态。";
  }
  if (hasSaved && InterfaceMenu.Button(new Rect(x + 2 * (btnW + 8), y, btnW, 32), "删除此单品规则")) {
   DeleteItemRule(pageRuleForm.Template);
   pageRuleForm.Load(new ItemPickupRule { Template = pageRuleForm.Template }, pageRuleForm.Capabilities);
   pageRuleNotice = "已删除该物品专属规则，恢复按全局/同类规则处理。";
   status = pageRuleNotice;
  }
  y += 38;
  if (pageRuleNotice.Length > 0) {
   InterfaceMenu.Label(new Rect(x, y, w, 22), pageRuleNotice, InterfaceMenu.Accent, 12);
   y += 24;
  }

  var view = new Rect(x, y, w, Math.Max(40, rect.yMax - y - 8));
  float contentW = view.width - 22;
  float contentH = MeasureItemRuleForm(pageRuleForm, contentW, null);
  itemRuleEditorScroll = GUI.BeginScrollView(view, itemRuleEditorScroll, new Rect(0, 0, view.width - 18, Math.Max(view.height, contentH)));
  try {
   DrawItemRuleForm(new Rect(0, 0, contentW, contentH), pageRuleForm, null);
  } finally { GUI.EndScrollView(); }
 }
}

internal static class ItemPickupRuleModal {
 static readonly MenuInputGate input = new();
 static readonly ItemPickupRuleFormState form = new();
 static Item? targetItem;
 static string targetTemplate = "", targetName = "", notice = "";
 static IntPtr openedRaid, openedScreen;
 static Vector2 scroll;

 internal static bool Open => targetTemplate.Length > 0;
 internal static bool InputBlocked => input.Blocked;

 static IntPtr CurrentRaid() {
  var game = Singleton<AbstractGame>.Instance;
  return game != null && game.InRaid && game.TryCast<HideoutGame>() == null ? game.Pointer : IntPtr.Zero;
 }

 static IntPtr CurrentScreen() => EFT.UI.Screens.EftScreenManager.Instance?.CurrentScreenController?.Pointer ?? IntPtr.Zero;

 internal static void Show(Item item) {
  string template = ItemPickupRules.NormalizeTemplate(item.StringTemplateId);
  if (template.Length == 0) throw new ArgumentException("物品类型尚未就绪。");
  InterfaceMenu.CloseForExternalPanel();
  targetItem = item;
  targetTemplate = template;
  targetName = LootDisplay.ItemName(item, false);
  openedRaid = CurrentRaid();
  openedScreen = CurrentScreen();
  var caps = ContainerAutoLoot.InspectCapabilities(template, item);
  var existing = ContainerAutoLoot.GetSavedItemRule(template)
   ?? new ItemPickupRule { Template = template, Enabled = true, Mode = ItemPickupMode.Exclusive };
  form.Load(existing, caps);
  notice = "";
  scroll = Vector2.zero;
  input.SetOpen(true, Time.frameCount);
 }

 internal static void Tick() {
  input.Tick(Time.frameCount, Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2));
  if (!Open) return;
  Cursor.lockState = CursorLockMode.None;
  Cursor.visible = true;
  if (openedRaid != CurrentRaid() || openedScreen != CurrentScreen() || Input.GetKeyDown(KeyCode.Escape))
   Close();
 }

 internal static void KeepCursor() {
  if (Open) {
   Cursor.lockState = CursorLockMode.None;
   Cursor.visible = true;
  }
 }

 internal static void Draw() {
  if (!Open) return;
  var prevColor = GUI.color;
  var prevEnabled = GUI.enabled;
  try {
   GUI.color = new Color(0, 0, 0, .56f);
   GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
   GUI.color = prevColor;

   float width = Math.Min(640, Screen.width - 20);
   float height = Math.Min(740, Screen.height - 20);
   var bounds = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
   InterfaceMenu.Panel(bounds);

   float left = bounds.x + 18, top = bounds.y + 14, inner = width - 36;
   bool hasSaved = ContainerAutoLoot.GetSavedItemRule(targetTemplate) != null;
   InterfaceMenu.Label(new Rect(left, top, inner - 148, 28), "编辑单品自动拾取规则", InterfaceMenu.Accent, 18);
   if (InterfaceMenu.Button(new Rect(left + inner - 144, top, 144, 28), "全部单品规则…")) {
    string tpl = targetTemplate;
    Close();
    ContainerAutoLoot.ShowItemRulesPage(tpl);
    return;
   }
   InterfaceMenu.Label(new Rect(left, top + 30, inner, 24), $"{targetName}  [{targetTemplate}]", null, 13, translate: false);

   Item? live = null;
   try {
    if (targetItem != null && targetItem.StringTemplateId == targetTemplate) live = targetItem;
   } catch { live = null; }

   float footerTop = bounds.yMax - (notice.Length > 0 ? 84 : 54);
   var viewport = new Rect(left, top + 60, inner, Math.Max(80, footerTop - (top + 60) - 8));
   float contentW = inner - 22;
   float contentH = ContainerAutoLoot.MeasureItemRuleForm(form, contentW, live);
   scroll = GUI.BeginScrollView(viewport, scroll, new Rect(0, 0, inner - 18, Math.Max(viewport.height, contentH)));
   try {
    ContainerAutoLoot.DrawItemRuleForm(new Rect(0, 0, contentW, contentH), form, live);
   } finally { GUI.EndScrollView(); }

   if (notice.Length > 0)
    InterfaceMenu.Label(new Rect(left, bounds.yMax - 80, inner, 24), notice, new Color(1f, .48f, .42f), 12);

   float btnY = bounds.yMax - 46;
   if (hasSaved) {
    float third = (inner - 16) / 3;
    if (InterfaceMenu.Button(new Rect(left, btnY, third, 32), "关闭")) Close();
    else if (InterfaceMenu.Button(new Rect(left + third + 8, btnY, third, 32), "删除单品规则")) {
     ContainerAutoLoot.DeleteItemRule(targetTemplate);
     Close();
     FeatureToasts.Show("已删除此物品专属拾取规则，恢复全局/同类规则。");
    } else if (InterfaceMenu.Button(new Rect(left + 2 * (third + 8), btnY, third, 32), "保存单品规则", true)) {
     SaveAndClose();
    }
   } else {
    float half = (inner - 10) / 2;
    if (InterfaceMenu.Button(new Rect(left, btnY, half, 32), "取消")) Close();
    else if (InterfaceMenu.Button(new Rect(left + half + 10, btnY, half, 32), "保存单品规则", true)) {
     SaveAndClose();
    }
   }
  } finally {
   GUI.enabled = prevEnabled;
   GUI.color = prevColor;
   var ev = Event.current;
   if (ev != null && (ev.isMouse || ev.type == EventType.ScrollWheel)) ev.Use();
  }
 }

 static void SaveAndClose() {
  try {
   var built = form.BuildValidated();
   ContainerAutoLoot.SaveItemRule(built);
   string summary = ItemPickupRules.Summarize(built);
   Close();
   FeatureToasts.Show($"已保存单品拾取规则：{summary}");
  } catch (Exception error) {
   notice = error.Message;
  }
 }

 internal static void Close() {
  targetItem = null;
  targetTemplate = targetName = notice = "";
  form.PropertyPicker = form.ComparisonPicker = form.TextPicker = null;
  input.SetOpen(false, Time.frameCount);
 }

 internal static void Reset() {
  targetItem = null;
  targetTemplate = targetName = notice = "";
  form.PropertyPicker = form.ComparisonPicker = form.TextPicker = null;
  input.Reset();
 }
}
