using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace LocalSpt5Esp;

internal enum ItemPickupMode {
 Exclusive = 0,
 Restrict = 1,
 Supplement = 2,
 Block = 3
}

internal enum ItemFirRequirement {
 Any = 0,
 FirOnly = 1,
 NonFirOnly = 2
}

internal sealed record ItemPickupCapabilities(
 int StackMaxSize = 1,
 bool HasRepairable = false,
 double StandardMaxDurability = 0,
 bool HasMedKit = false,
 double MaxMedical = 0,
 bool HasFoodDrink = false,
 double MaxFoodDrink = 0,
 bool HasKey = false,
 long MaxKeyUses = 0,
 bool HasResource = false,
 double MaxResource = 0,
 bool HasRepairKit = false,
 double MaxRepairKit = 0,
 bool HasPoison = false,
 double MaxPoison = 0,
 bool HasMagazine = false,
 int MaxMagazineRounds = 0,
 bool HasDogtag = false,
 bool IsWeapon = false,
 bool IsArmor = false,
 bool HasContainerGrid = false);

internal sealed class ItemPickupRule {
 public string Template { get; set; } = "";
 public bool Enabled { get; set; } = true;
 public ItemPickupMode Mode { get; set; } = ItemPickupMode.Exclusive;
 public ItemFirRequirement Fir { get; set; } = ItemFirRequirement.Any;
 public long? MaxCarried { get; set; }
 public int? MinStack { get; set; }
 public double? MinValue { get; set; }
 public double? MaxValue { get; set; }
 public double? MinDurability { get; set; }
 public double? MinDurabilityPercent { get; set; }
 public double? MinMaxDurability { get; set; }
 public double? MinMaxDurabilityPercent { get; set; }
 public double? MinMedical { get; set; }
 public double? MinMedicalPercent { get; set; }
 public double? MinFoodDrink { get; set; }
 public double? MinFoodDrinkPercent { get; set; }
 public long? MinKeyUses { get; set; }
 public double? MinResource { get; set; }
 public double? MinResourcePercent { get; set; }
 public double? MinRepairKit { get; set; }
 public double? MinRepairKitPercent { get; set; }
 public double? MinPoison { get; set; }
 public int? MinLoadedRounds { get; set; }
 public int? MinDogtagLevel { get; set; }
 public List<string> DogtagSides { get; set; } = new();
 public List<AutoLootCondition> ExtraConditions { get; set; } = new();

 internal ItemPickupRule Clone() => new() {
  Template = Template,
  Enabled = Enabled,
  Mode = Mode,
  Fir = Fir,
  MaxCarried = MaxCarried,
  MinStack = MinStack,
  MinValue = MinValue,
  MaxValue = MaxValue,
  MinDurability = MinDurability,
  MinDurabilityPercent = MinDurabilityPercent,
  MinMaxDurability = MinMaxDurability,
  MinMaxDurabilityPercent = MinMaxDurabilityPercent,
  MinMedical = MinMedical,
  MinMedicalPercent = MinMedicalPercent,
  MinFoodDrink = MinFoodDrink,
  MinFoodDrinkPercent = MinFoodDrinkPercent,
  MinKeyUses = MinKeyUses,
  MinResource = MinResource,
  MinResourcePercent = MinResourcePercent,
  MinRepairKit = MinRepairKit,
  MinRepairKitPercent = MinRepairKitPercent,
  MinPoison = MinPoison,
  MinLoadedRounds = MinLoadedRounds,
  MinDogtagLevel = MinDogtagLevel,
  DogtagSides = DogtagSides.ToList(),
  ExtraConditions = ExtraConditions.Select(c => new AutoLootCondition {
   Property = c.Property,
   Comparison = c.Comparison,
   Value = c.Value
  }).ToList()
 };
}

internal static class ItemPickupRules {
 internal static readonly AutoLootPolicy.Property[] ExtraProperties = {
  new("$value", "整件估值 (卢布)"),
  new("$stack", "当前堆叠数量"),
  new("$carriedCount", "已拾取数量（当前随身）"),
  new("$durability", "当前耐久", "repair"),
  new("$maxDurability", "当前最大耐久", "repair"),
  new("$durabilityPercent", "当前耐久比例 (%)", "repair"),
  new("$maxDurabilityStandardPercent", "最大耐久完好率 (%)", "repair"),
  new("$medical", "医疗剩余量", "med"),
  new("$medicalPercent", "医疗剩余比例 (%)", "med"),
  new("$food", "饮食剩余量", "food"),
  new("$foodPercent", "饮食剩余比例 (%)", "food"),
  new("$keyUses", "钥匙剩余次数", "key"),
  new("$resource", "容器/滤芯剩余资源", "resource"),
  new("$resourcePercent", "容器/滤芯剩余比例 (%)", "resource"),
  new("$repairKit", "维修包剩余点数", "repairKit"),
  new("$repairKitPercent", "维修包剩余比例 (%)", "repairKit"),
  new("$poison", "毒素剩余量", "poison"),
  new("$loadedRounds", "弹匣/弹盒内装弹数", "magazine"),
  new("$dogtagLevel", "狗牌等级", "dogtag"),
  new("$dogtagSide", "狗牌阵营", "dogtag"),
  new("Ergonomics", "人体工学", "weapon"),
  new("RecoilForceUp", "垂直后坐力", "weapon"),
  new("armorClass", "防护等级", "armor"),
  new("$capacity", "容纳格数", "container"),
  new("Weight", "单件重量 (kg)")
 };

 internal static AutoLootPolicy.Property[] ApplicableExtraProperties(ItemPickupCapabilities caps) {
  bool Supports(string tag) => tag switch {
   "repair" => caps.HasRepairable,
   "med" => caps.HasMedKit,
   "food" => caps.HasFoodDrink,
   "key" => caps.HasKey,
   "resource" => caps.HasResource,
   "repairKit" => caps.HasRepairKit,
   "poison" => caps.HasPoison,
   "magazine" => caps.HasMagazine,
   "dogtag" => caps.HasDogtag,
   "weapon" => caps.IsWeapon,
   "armor" => caps.IsArmor,
   "container" => caps.HasContainerGrid,
   _ => true
  };
  return ExtraProperties
   .Where(p => p.Categories.Length == 0 || p.Categories.Any(Supports))
   .ToArray();
 }

 internal static string PropertyLabel(string key) =>
  ExtraProperties.FirstOrDefault(p => p.Key == key)?.Name ?? AutoLootPolicy.PropertyName(key);

 internal static string ModeName(ItemPickupMode mode) => mode switch {
  ItemPickupMode.Exclusive => "独立接管",
  ItemPickupMode.Restrict => "附加限制",
  ItemPickupMode.Supplement => "额外拾取",
  ItemPickupMode.Block => "始终不捡",
  _ => mode.ToString()
 };

 internal static string ModeDescription(ItemPickupMode mode) => mode switch {
  ItemPickupMode.Exclusive => "满足下方已勾选条件即自动拾取，不满足则跳过；忽略类别黑白名单与全局价值阈值。",
  ItemPickupMode.Restrict => "在全局价值、类别或属性规则允许拾取的前提下，还须满足下方已勾选条件，否则跳过。",
  ItemPickupMode.Supplement => "满足下方已勾选条件时直接作为白名单拾取；不满足时仍交由全局与类别规则判断。",
  ItemPickupMode.Block => "始终跳过此种物品，不自动拾取。",
  _ => ""
 };

 internal static string FirName(ItemFirRequirement fir) => fir switch {
  ItemFirRequirement.FirOnly => "仅战局内发现 ✓",
  ItemFirRequirement.NonFirOnly => "仅非战局发现",
  _ => "不限标记"
 };

 internal static string NormalizeTemplate(string template) {
  if (string.IsNullOrWhiteSpace(template)) return "";
  string trimmed = template.Trim();
  return trimmed.Length == 24 && trimmed.All(Uri.IsHexDigit) ? trimmed.ToLowerInvariant() : trimmed;
 }

 internal static void Validate(ItemPickupRule rule) {
  if (rule == null) throw new ArgumentException("单品规则不能为空。");
  rule.Template = NormalizeTemplate(rule.Template);
  if (rule.Template.Length == 0) throw new ArgumentException("请选择有效的物品模板。");
  if (!Enum.IsDefined(rule.Mode)) throw new ArgumentException("请选择有效的单品规则模式。");
  if (!Enum.IsDefined(rule.Fir)) throw new ArgumentException("请选择有效的战局发现标记要求。");
  if (rule.MaxCarried is < 0) throw new ArgumentException("随身数量上限须为非负整数。");
  if (rule.MinStack is < 1) throw new ArgumentException("单堆最少数量须为正整数。");
  CheckNonNegative(rule.MinValue, "最低估值");
  CheckNonNegative(rule.MaxValue, "最高估值");
  if (rule.MinValue is double minV && rule.MaxValue is double maxV && minV > maxV)
   throw new ArgumentException("最低估值不能高于最高估值。");
  CheckNonNegative(rule.MinDurability, "最低当前耐久");
  CheckNonNegative(rule.MinDurabilityPercent, "最低当前耐久比例");
  CheckNonNegative(rule.MinMaxDurability, "最低最大耐久上限");
  CheckNonNegative(rule.MinMaxDurabilityPercent, "最低最大耐久完好率");
  CheckNonNegative(rule.MinMedical, "最低医疗剩余量");
  CheckNonNegative(rule.MinMedicalPercent, "最低医疗剩余比例");
  CheckNonNegative(rule.MinFoodDrink, "最低饮食剩余量");
  CheckNonNegative(rule.MinFoodDrinkPercent, "最低饮食剩余比例");
  if (rule.MinKeyUses is < 0) throw new ArgumentException("最少钥匙剩余次数须为非负整数。");
  CheckNonNegative(rule.MinResource, "最低剩余资源量");
  CheckNonNegative(rule.MinResourcePercent, "最低剩余资源比例");
  CheckNonNegative(rule.MinRepairKit, "最低维修包余量");
  CheckNonNegative(rule.MinRepairKitPercent, "最低维修包余量比例");
  CheckNonNegative(rule.MinPoison, "最低毒素余量");
  if (rule.MinLoadedRounds is < 0) throw new ArgumentException("最少内装弹数须为非负整数。");
  if (rule.MinDogtagLevel is < 1) throw new ArgumentException("最低狗牌等级须为正整数。");

  rule.DogtagSides ??= new();
  var normalizedSides = new List<string>();
  foreach (string raw in rule.DogtagSides) {
   if (string.IsNullOrWhiteSpace(raw)) continue;
   string side = AutoLootPolicy.DogtagSide(raw);
   if (!AutoLootPolicy.DogtagSides.Contains(side, StringComparer.Ordinal))
    throw new ArgumentException("狗牌阵营仅支持 USEC / BEAR / SCAV。");
   if (!normalizedSides.Contains(side, StringComparer.Ordinal))
    normalizedSides.Add(side);
  }
  rule.DogtagSides = normalizedSides;

  rule.ExtraConditions ??= new();
  foreach (var c in rule.ExtraConditions) {
   if (c == null || string.IsNullOrWhiteSpace(c.Property))
    throw new ArgumentException("进阶条件必须选择属性。");
   if (c.Property == "$dogtagSide") {
    if (!AutoLootPolicy.ComparisonsFor(c.Property).Contains(c.Comparison, StringComparer.Ordinal)
     || string.IsNullOrWhiteSpace(c.Value)
     || !AutoLootPolicy.DogtagSides.Contains(AutoLootPolicy.DogtagSide(c.Value), StringComparer.Ordinal))
     throw new ArgumentException("进阶条件请选择有效的狗牌阵营（USEC / BEAR / SCAV）。");
   } else if (c.Property == "$caliber") {
    if (!AutoLootPolicy.ComparisonsFor(c.Property).Contains(c.Comparison, StringComparer.Ordinal)
     || string.IsNullOrWhiteSpace(c.Value))
     throw new ArgumentException("进阶条件请填写有效的口径。");
   } else if (!AutoLootPolicy.ComparisonsFor(c.Property).Contains(c.Comparison, StringComparer.Ordinal)
    || !double.TryParse(c.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
    || !double.IsFinite(number)) {
    throw new ArgumentException("进阶条件请填写有效比较符与有限数值。");
   }
  }
 }

 static void CheckNonNegative(double? value, string label) {
  if (value is double number && (!double.IsFinite(number) || number < 0))
   throw new ArgumentException($"{label}须为有限非负数。");
 }

 internal static List<ItemPickupRule> ReadList(string json) {
  if (string.IsNullOrWhiteSpace(json)) return new();
  var list = JsonSerializer.Deserialize<List<ItemPickupRule>>(json)
   ?? throw new ArgumentException("单品拾取规则配置必须是列表。");
  var byTemplate = new Dictionary<string, ItemPickupRule>(StringComparer.Ordinal);
  var ordered = new List<ItemPickupRule>(list.Count);
  foreach (var entry in list) {
   if (entry == null) throw new ArgumentException("单品拾取规则项不能为空。");
   Validate(entry);
   if (byTemplate.TryGetValue(entry.Template, out var existing)) {
    int index = ordered.IndexOf(existing);
    ordered[index] = entry;
   } else {
    ordered.Add(entry);
   }
   byTemplate[entry.Template] = entry;
  }
  return ordered;
 }

 internal static Dictionary<string, ItemPickupRule> Index(IEnumerable<ItemPickupRule> rules) {
  var map = new Dictionary<string, ItemPickupRule>(StringComparer.Ordinal);
  foreach (var rule in rules) {
   string key = NormalizeTemplate(rule.Template);
   if (key.Length > 0) map[key] = rule;
  }
  return map;
 }

 internal static bool EvaluateRequirements(
  ItemPickupRule rule,
  bool spawnedInSession,
  Func<string, double?> value,
  Func<string, string?>? text,
  Func<long>? carried,
  out string failureReason) {
  failureReason = "";
  if (rule.MaxCarried is long maxCarried) {
   long held = carried?.Invoke() ?? 0;
   if (held >= maxCarried) {
    failureReason = $"随身已有 {held}，已达上限 {maxCarried}";
    return false;
   }
  }
  if (rule.Fir == ItemFirRequirement.FirOnly && !spawnedInSession) {
   failureReason = "非战局内发现物品（要求带勾 ✓）";
   return false;
  }
  if (rule.Fir == ItemFirRequirement.NonFirOnly && spawnedInSession) {
   failureReason = "战局内发现物品（要求非带勾）";
   return false;
  }
  if (rule.MinStack is int minStack && !RequireAtLeast(value("$stack"), minStack, "当前堆叠", out failureReason))
   return false;
  if (rule.MinValue is double minVal && !RequireAtLeast(value("$value"), minVal, "整件估值", out failureReason))
   return false;
  if (rule.MaxValue is double maxVal) {
   double? actual = value("$value");
   if (!actual.HasValue || !double.IsFinite(actual.Value) || actual.Value > maxVal) {
    failureReason = $"整件估值超过上限 {maxVal:0.##}";
    return false;
   }
  }
  if (rule.MinDurability is double minDur && !RequireAtLeast(value("$durability"), minDur, "当前耐久", out failureReason))
   return false;
  if (rule.MinDurabilityPercent is double minDurPct && !RequireAtLeast(value("$durabilityPercent"), minDurPct, "当前耐久比例%", out failureReason))
   return false;
  if (rule.MinMaxDurability is double minMaxDur && !RequireAtLeast(value("$maxDurability"), minMaxDur, "最大耐久上限", out failureReason))
   return false;
  if (rule.MinMaxDurabilityPercent is double minMaxDurPct && !RequireAtLeast(value("$maxDurabilityStandardPercent"), minMaxDurPct, "最大耐久完好率%", out failureReason))
   return false;
  if (rule.MinMedical is double minMed && !RequireAtLeast(value("$medical"), minMed, "医疗余量", out failureReason))
   return false;
  if (rule.MinMedicalPercent is double minMedPct && !RequireAtLeast(value("$medicalPercent"), minMedPct, "医疗余量比例%", out failureReason))
   return false;
  if (rule.MinFoodDrink is double minFood && !RequireAtLeast(value("$food"), minFood, "饮食余量", out failureReason))
   return false;
  if (rule.MinFoodDrinkPercent is double minFoodPct && !RequireAtLeast(value("$foodPercent"), minFoodPct, "饮食余量比例%", out failureReason))
   return false;
  if (rule.MinKeyUses is long minKeys && !RequireAtLeast(value("$keyUses"), minKeys, "钥匙剩余次数", out failureReason))
   return false;
  if (rule.MinResource is double minRes && !RequireAtLeast(value("$resource"), minRes, "剩余资源量", out failureReason))
   return false;
  if (rule.MinResourcePercent is double minResPct && !RequireAtLeast(value("$resourcePercent"), minResPct, "剩余资源比例%", out failureReason))
   return false;
  if (rule.MinRepairKit is double minKit && !RequireAtLeast(value("$repairKit"), minKit, "维修包余量", out failureReason))
   return false;
  if (rule.MinRepairKitPercent is double minKitPct && !RequireAtLeast(value("$repairKitPercent"), minKitPct, "维修包比例%", out failureReason))
   return false;
  if (rule.MinPoison is double minPoison && !RequireAtLeast(value("$poison"), minPoison, "毒素余量", out failureReason))
   return false;
  if (rule.MinLoadedRounds is int minRounds && !RequireAtLeast(value("$loadedRounds"), minRounds, "内装弹数", out failureReason))
   return false;
  if (rule.MinDogtagLevel is int minLevel && !RequireAtLeast(value("$dogtagLevel"), minLevel, "狗牌等级", out failureReason))
   return false;
  if (rule.DogtagSides is { Count: > 0 }) {
   string? actualSide = text?.Invoke("$dogtagSide");
   string normalized = string.IsNullOrWhiteSpace(actualSide) ? "" : AutoLootPolicy.DogtagSide(actualSide);
   if (normalized.Length == 0 || !rule.DogtagSides.Any(s => AutoLootPolicy.DogtagSide(s) == normalized)) {
    failureReason = $"狗牌阵营不在允许范围（{string.Join("/", rule.DogtagSides)}）";
    return false;
   }
  }
  if (rule.ExtraConditions is { Count: > 0 }) {
   foreach (var condition in rule.ExtraConditions) {
    bool ok = condition.Property switch {
     "$caliber" => AutoLootPolicy.CompareCaliber(text?.Invoke(condition.Property), condition),
     "$dogtagSide" => AutoLootPolicy.CompareDogtagSide(text?.Invoke(condition.Property), condition),
     "$carriedCount" when carried != null => AutoLootPolicy.CompareCount(carried(), condition),
     _ => AutoLootPolicy.Compare(value(condition.Property), condition)
    };
    if (!ok) {
     failureReason = $"未满足进阶条件：{PropertyLabel(condition.Property)} {AutoLootPolicy.ComparisonName(condition.Comparison)} {condition.Value}";
     return false;
    }
   }
  }
  return true;
 }

 static bool RequireAtLeast(double? actual, double minimum, string name, out string reason) {
  if (!actual.HasValue || !double.IsFinite(actual.Value)) {
   reason = $"物品不具备「{name}」属性";
   return false;
  }
  if (actual.Value + 1e-6 < minimum) {
   reason = $"{name} {actual.Value:0.##} < 要求 {minimum:0.##}";
   return false;
  }
  reason = "";
  return true;
 }

 internal static bool Matches(
  string template,
  bool questItem,
  bool spawnedInSession,
  bool byValue,
  int minimum,
  IReadOnlySet<string> white,
  IReadOnlySet<string> black,
  IReadOnlySet<string> whiteCategories,
  IReadOnlySet<string> blackCategories,
  IReadOnlyList<AutoLootRule> categoryRules,
  IReadOnlyDictionary<string, ItemPickupRule> itemRules,
  Func<string, string?> parent,
  Func<string, double?> value,
  Func<string, string?>? text = null,
  Func<long>? carried = null) {
  return Evaluate(
   template, questItem, spawnedInSession, byValue, minimum,
   white, black, whiteCategories, blackCategories, categoryRules, itemRules,
   parent, value, text, carried, out _);
 }

 internal static bool Evaluate(
  string template,
  bool questItem,
  bool spawnedInSession,
  bool byValue,
  int minimum,
  IReadOnlySet<string> white,
  IReadOnlySet<string> black,
  IReadOnlySet<string> whiteCategories,
  IReadOnlySet<string> blackCategories,
  IReadOnlyList<AutoLootRule> categoryRules,
  IReadOnlyDictionary<string, ItemPickupRule> itemRules,
  Func<string, string?> parent,
  Func<string, double?> value,
  Func<string, string?>? text,
  Func<long>? carried,
  out string reason) {
  string normalized = NormalizeTemplate(template);
  if (questItem) {
   reason = "任务专用物品始终跳过";
   return false;
  }
  if (black.Contains(template) || black.Contains(normalized)) {
   reason = "位于物品黑名单";
   return false;
  }
  if (itemRules.TryGetValue(normalized, out var itemRule) && itemRule.Enabled) {
   switch (itemRule.Mode) {
    case ItemPickupMode.Block:
     reason = "单品规则设为始终不捡";
     return false;
    case ItemPickupMode.Exclusive: {
     bool ok = EvaluateRequirements(itemRule, spawnedInSession, value, text, carried, out string fail);
     reason = ok ? "命中单品独立规则" : "单品规则未通过：" + fail;
     return ok;
    }
    case ItemPickupMode.Restrict: {
     if (!EvaluateRequirements(itemRule, spawnedInSession, value, text, carried, out string fail)) {
      reason = "单品附加限制未通过：" + fail;
      return false;
     }
     bool globalOk = AutoLootPolicy.Matches(template, false, byValue, minimum, white, black, whiteCategories, blackCategories, categoryRules, parent, value, text, carried);
     reason = globalOk ? "满足全局规则与单品附加限制" : "单品附加限制已通过，但未命中全局/同类拾取规则";
     return globalOk;
    }
    case ItemPickupMode.Supplement: {
     if (itemRule.MaxCarried is long cap && (carried?.Invoke() ?? 0) >= cap) {
      reason = $"随身数量已达单品上限 {cap}";
      return false;
     }
     if (AutoLootPolicy.InCategories(template, blackCategories, parent)
      || categoryRules.Any(r => r.Blacklist && AutoLootPolicy.RuleMatches(r, template, parent, value, text, carried))) {
      reason = "命中类别或属性黑名单";
      return false;
     }
     if (EvaluateRequirements(itemRule, spawnedInSession, value, text, carried, out _)) {
      reason = "命中单品额外拾取规则";
      return true;
     }
     bool fallback = AutoLootPolicy.Matches(template, false, byValue, minimum, white, black, whiteCategories, blackCategories, categoryRules, parent, value, text, carried);
     reason = fallback ? "单品额外条件未命中，按全局/同类规则拾取" : "未命中单品额外条件或全局规则";
     return fallback;
    }
   }
  }
  bool matched = AutoLootPolicy.Matches(template, false, byValue, minimum, white, black, whiteCategories, blackCategories, categoryRules, parent, value, text, carried);
  reason = matched ? "无专属单品规则 · 按全局/同类规则拾取" : "无专属单品规则 · 按全局/同类规则跳过";
  return matched;
 }

 internal static IEnumerable<AutoLootCondition> CountConditions(
  string template,
  ItemPickupRule? itemRule,
  IEnumerable<AutoLootRule> categoryRules,
  Func<string, string?> parent) {
  if (itemRule is { Enabled: true }) {
   if (itemRule.MaxCarried is long cap) {
    yield return new AutoLootCondition {
     Property = "$carriedCount",
     Comparison = "<",
     Value = cap.ToString(CultureInfo.InvariantCulture)
    };
   }
   if (itemRule.ExtraConditions != null) {
    foreach (var extra in itemRule.ExtraConditions)
     if (extra.Property == "$carriedCount") yield return extra;
   }
   if (itemRule.Mode is ItemPickupMode.Exclusive or ItemPickupMode.Block)
    yield break;
  }
  foreach (var rule in categoryRules) {
   if (!rule.Enabled) continue;
   if (!string.IsNullOrEmpty(rule.Template) && rule.Template != template) continue;
   if (!AutoLootPolicy.InCategory(template, rule.Category, parent)) continue;
   foreach (var condition in rule.Conditions)
    if (condition.Property == "$carriedCount") yield return condition;
  }
 }

 internal static string Summarize(ItemPickupRule rule) {
  if (!rule.Enabled) return "已停用（按全局/同类规则）";
  if (rule.Mode == ItemPickupMode.Block) return "始终不捡（单品黑名单）";
  var parts = new List<string> { ModeName(rule.Mode) };
  if (rule.MaxCarried is long cap) parts.Add($"上限 {cap}");
  if (rule.Fir != ItemFirRequirement.Any) parts.Add(FirName(rule.Fir));
  if (rule.MinStack is int stack) parts.Add($"单堆≥{stack}");
  if (rule.MinValue is double minV) parts.Add($"估值≥₽{minV:N0}");
  if (rule.MaxValue is double maxV) parts.Add($"估值≤₽{maxV:N0}");
  if (rule.MinDurability is double dur) parts.Add($"耐久≥{dur:0.##}");
  if (rule.MinDurabilityPercent is double durP) parts.Add($"耐久≥{durP:0.##}%");
  if (rule.MinMaxDurability is double maxD) parts.Add($"最大耐久≥{maxD:0.##}");
  if (rule.MinMaxDurabilityPercent is double maxDP) parts.Add($"完好率≥{maxDP:0.##}%");
  if (rule.MinMedical is double med) parts.Add($"医疗≥{med:0.##}");
  if (rule.MinMedicalPercent is double medP) parts.Add($"医疗≥{medP:0.##}%");
  if (rule.MinFoodDrink is double food) parts.Add($"饮食≥{food:0.##}");
  if (rule.MinFoodDrinkPercent is double foodP) parts.Add($"饮食≥{foodP:0.##}%");
  if (rule.MinKeyUses is long key) parts.Add($"次数≥{key}");
  if (rule.MinResource is double res) parts.Add($"余量≥{res:0.##}");
  if (rule.MinResourcePercent is double resP) parts.Add($"余量≥{resP:0.##}%");
  if (rule.MinRepairKit is double kit) parts.Add($"维修点≥{kit:0.##}");
  if (rule.MinRepairKitPercent is double kitP) parts.Add($"维修点≥{kitP:0.##}%");
  if (rule.MinPoison is double poison) parts.Add($"毒素≥{poison:0.##}");
  if (rule.MinLoadedRounds is int rounds) parts.Add($"装弹≥{rounds}");
  if (rule.MinDogtagLevel is int lvl) parts.Add($"等级≥{lvl}");
  if (rule.DogtagSides is { Count: > 0 }) parts.Add(string.Join("/", rule.DogtagSides));
  if (rule.ExtraConditions is { Count: > 0 }) parts.Add($"+{rule.ExtraConditions.Count} 项进阶条件");
  if (parts.Count == 1) parts.Add("无额外门槛（直接满足）");
  return string.Join(" · ", parts);
 }
}
