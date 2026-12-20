using System;
using System.Globalization;
namespace LocalSpt5Esp;
internal sealed record BuffOption(string Type,string Name,string Description,bool WholeBody=true);
internal static class BuffRules {
 internal static readonly BuffOption[] Common={
  new("PainKiller","止痛","抑制疼痛感受。"),
  new("PainSuppressed","疼痛抑制","暂时抑制指定部位的疼痛。",false),
  new("LightBleedingSuppressed","轻出血抑制","暂时抑制指定部位的轻出血。",false),
  new("HeavyBleedingSuppressed","重出血抑制","暂时抑制指定部位的重出血。",false),
  new("FractureSuppressed","骨折抑制","暂时抑制指定部位的骨折影响。",false),
  new("HealthBoost","生命恢复","按游戏规则提供生命恢复。"),
  new("Regeneration","生命再生","施加生命再生增益状态。"),
  new("Berserk","狂暴","施加狂暴增益状态。"),
  new("DamageModifier","伤害倍率","施加伤害倍率调整效果。"),
  new("BodyTemperature","体温变化","施加体温变化效果。"),
  new("Pain","疼痛","施加疼痛状态。",false),
  new("Tremor","手部震颤","施加震颤状态。"),
  new("TunnelVision","管状视野","施加管状／隧道视野干扰。"),
  new("Dehydration","脱水","施加脱水状态，会持续造成伤害与视觉干扰。"),
  new("Exhaustion","精疲力竭","施加能量耗尽／精疲力竭状态。"),
  new("LightBleeding","轻出血","施加轻出血，会持续损血。",false),
  new("HeavyBleeding","重出血","施加重出血，会持续损血。",false),
  new("Fracture","骨折","施加四肢骨折状态。",false),
  new("Wound","新鲜伤口","在指定部位施加新鲜伤口状态。",false),
  new("Contusion","挫伤／耳鸣","施加挫伤与感知干扰。"),
  new("Stun","眩晕","施加震撼弹眩晕效果。"),
  new("Flash","闪光失明","施加闪光弹致盲效果。"),
  new("Disorientation","迷失方向","施加迷失方向与视角干扰。"),
  new("Intoxication","未知毒素","施加未知毒素，会按当前毒素规则持续损血。"),
  new("LethalIntoxication","致命中毒","施加致命毒素状态，持续高额损血。"),
  new("ZombieInfection","感染","施加病毒感染状态。"),
  new("Frostbite","冻伤","施加低温冻伤状态。"),
  new("MildMusclePain","轻度肌肉疼痛","施加轻度肌肉疼痛状态。"),
  new("SevereMusclePain","重度肌肉疼痛","施加重度肌肉疼痛状态。"),
  new("Encumbered","超重","施加超重负面状态。"),
  new("OverEncumbered","严重超重","施加严重超重负面状态。"),
  new("ChronicStaminaFatigue","慢性疲劳","施加慢性体力疲劳状态。"),
  new("StaminaZero","体力耗尽","施加体力耗尽状态。"),
  new("LowEdgeHealth","生命危急","施加濒死／生命危急效果。"),
  new("RadExposure","辐射暴露","施加辐射暴露状态。"),
  new("TearGasWeak","催泪瓦斯（弱）","施加轻度催泪瓦斯效果。"),
  new("TearGasStrong","催泪瓦斯（强）","施加重度催泪瓦斯效果。"),
  new("PanicEffect","恐慌","施加恐慌状态。"),
  new("MisfireEffect","故障影响","施加武器故障负面影响。"),
  new("SandingScreen","视野颗粒","施加视野沙尘／颗粒干扰。")
 };
 internal static float Number(string raw,float minimum,float maximum,string label){if(!float.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out float value)||!float.IsFinite(value))throw new ArgumentException(label+"请输入有限数值。");return value;}
 internal static float NativeDuration(float seconds)=>seconds<0?-1:seconds;
 internal static string Time(float seconds){if(float.IsNaN(seconds))return "未知";if(float.IsInfinity(seconds)||seconds<0||seconds>=float.MaxValue*.5f)return "无固定时限";if(seconds<=0)return "即将结束";if(seconds>long.MaxValue)return seconds.ToString("G5",CultureInfo.InvariantCulture)+" 秒";var s=(long)Math.Ceiling(seconds);return s>=3600?$"{s/3600}:{s/60%60:00}:{s%60:00}":$"{s/60:00}:{s%60:00}";}
 internal static float SubRemaining(float elapsed,float endTime)=>Math.Max(0,endTime-elapsed);
 internal static string SubState(bool active,bool processed,float elapsed,float delay,float endTime)=>active?"生效中":processed?"已结束":elapsed<delay?"待生效":elapsed>=endTime?"已结束":"未触发";
 internal static bool Matches(string value,string query)=>value.Contains(query.Trim(),StringComparison.OrdinalIgnoreCase);
 internal static bool CanRemove(string type)=>type!="Existence";
 internal static string TrackingKey(long world,long health,string profile)=>world.ToString("X")+":"+health.ToString("X")+":"+profile;
 internal static bool SameTarget(long expectedWorld,long expectedHealth,string expectedProfile,long world,long health,string profile)=>expectedWorld!=0&&expectedWorld==world&&expectedHealth!=0&&expectedHealth==health&&expectedProfile==profile;
 internal static string Name(string type)=>type switch{
  "MildMusclePain"=>"轻度肌肉疼痛", "SevereMusclePain"=>"重度肌肉疼痛", "Bleeding"=>"出血", "PerkTimedRatesEffect"=>"专长恢复效果", "PerkHealthRegenerationEffect"=>"专长生命恢复",
  "PerkEnergyRecoveryEffect"=>"专长能量恢复", "PerkHydrationRecoveryEffect"=>"专长水分恢复", "PerkPainKillerEffect"=>"专长止痛",
  "Existence"=>"基础生理进程", "Stimulator"=>"针剂／食品效果", "Regeneration"=>"生命再生", "MedEffect"=>"药物治疗", "DamageModifier"=>"伤害倍率", "Endurance"=>"耐力增益", "Berserk"=>"狂暴", "Dehydration"=>"脱水", "Exhaustion"=>"精疲力竭", "StaminaZero"=>"体力耗尽", "ChronicStaminaFatigue"=>"慢性疲劳", "Encumbered"=>"超重", "OverEncumbered"=>"严重超重", "LowEdgeHealth"=>"生命危急", "Disorientation"=>"迷失方向", "Intoxication"=>"未知毒素", "LethalIntoxication"=>"致命中毒", "ZombieInfection"=>"感染", "Frostbite"=>"冻伤", "BodyTemperature"=>"体温变化", "MusclePain"=>"肌肉疼痛", "Wound"=>"新鲜伤口", "Stun"=>"眩晕", "Flash"=>"闪光失明", "TunnelVision"=>"管状视野", "RadExposure"=>"辐射暴露", "TearGas"=>"催泪瓦斯", "TearGasWeak"=>"催泪瓦斯（弱）", "TearGasStrong"=>"催泪瓦斯（强）", "PanicEffect"=>"恐慌", "MisfireEffect"=>"故障影响", "ScavRegeneration"=>"Scav 生命再生", "FullHealthRegenerationEffect"=>"完整生命再生", "ImmunityPreventedNegativeEffect"=>"免疫抑制负面效果", "HalloweenBuff"=>"节日效果", "SandingScreen"=>"视野颗粒", _=>FindName(type)
 };
 internal static string StimulatorName(string type)=>type switch{
  "HealthRate"=>"生命恢复／秒", "EnergyRate"=>"能量变化／秒", "HydrationRate"=>"水分变化／秒",
  "SkillRate"=>"技能等级", "MaxStamina"=>"最大体力", "StaminaRate"=>"体力恢复",
  "StomachBloodloss"=>"腹部失血", "ContusionBlur"=>"挫伤模糊", "ContusionWiggle"=>"挫伤晃动",
  "Pain"=>"疼痛抑制", "HandsTremor"=>"手部震颤", "QuantumTunnelling"=>"量子隧穿",
  "RemoveNegativeEffects"=>"清除负面状态", "RemoveAllBuffs"=>"清除全部增益", "RemoveAllBloodLosses"=>"清除出血",
  "DamageModifier"=>"伤害倍率", "WeightLimit"=>"负重上限",
  "UnknownToxin"=>"未知毒素", "LethalToxin"=>"致命毒素", "Antidote"=>"解毒", "BodyTemperature"=>"体温变化",
  "LightBleeding"=>"轻出血", "HeavyBleeding"=>"重出血", "Fracture"=>"骨折", "Contusion"=>"挫伤",
  "HalloweenBuff"=>"节日效果", "MisfireEffect"=>"故障影响", "ZombieInfection"=>"感染", "FrostbiteBuff"=>"冻伤", "TearGas"=>"催泪瓦斯",
  _=>type
 };
 static string FindName(string type){foreach(var option in Common)if(option.Type==type)return option.Name;return type;}
}
