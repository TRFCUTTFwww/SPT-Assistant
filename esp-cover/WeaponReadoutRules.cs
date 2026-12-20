using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
namespace LocalSpt5Esp;

internal sealed record WeaponRound(string Id,string Name,long Count,double Damage,double Penetration,double ArmorDamage,double Speed,int Projectiles,bool Used=false);
internal sealed record WeaponChamber(int Index,WeaponRound? Round);
internal sealed record WeaponFacts(string Template,string Name,string Caliber,double? Durability,double? MaximumDurability,double FactoryDurability,
 double FireRate,double SingleFireRate,double SightingRange,string SelectedMode,string[] Modes,double Weight,double Ergonomics,double Recoil,double MuzzleVelocity,
 bool MagazineInstalled,bool Cylinder,string MagazineName,int MagazineCount,int MagazineCapacity,WeaponRound[] Rounds,WeaponChamber[] Chambers);
internal sealed record WeaponDetailRow(string Text,string[]? Flags=null);
internal static class WeaponReadoutRules {
 internal static string Number(double value)=>double.IsFinite(value)?value.ToString("0.##",CultureInfo.InvariantCulture):"—";
 internal static WeaponRound[] Group(IEnumerable<WeaponRound> rounds)=>rounds.GroupBy(r=>(r.Id,r.Used)).Select(g=>g.First() with {Count=g.Sum(r=>r.Count)}).ToArray();
 internal static List<WeaponDetailRow> Rows(WeaponFacts gun,WeaponOrigin? origin,Func<string,string> text){
  string T(string key)=>text(key);string N(double value)=>Number(value);
  var rows=new List<WeaponDetailRow>();void Add(string value)=>rows.Add(new(value));
  Add(gun.Name);Add(T("口径")+" · "+gun.Caliber);
  if(gun.Durability is {} durability&&gun.MaximumDurability is {} maximum)
   Add(T("耐久")+" · "+N(durability)+" / "+N(maximum)+"   ·   "+T("出厂上限")+" "+N(gun.FactoryDurability));
  Add(T("射速")+" · "+N(gun.FireRate)+" "+T("发/分钟")+"   ·   "+T("单发射速")+" "+N(gun.SingleFireRate)+" "+T("发/分钟"));
  Add(T("瞄准射程")+" · "+N(gun.SightingRange)+" m");
  Add(T("当前击发模式")+" · "+T(gun.SelectedMode));
  Add(T("支持击发模式")+" · "+string.Join(" / ",gun.Modes.Select(T)));
  Add(T("重量")+" · "+N(gun.Weight)+" kg   ·   "+T("人机工效")+" "+N(gun.Ergonomics));
  Add(T("总后坐力")+" · "+N(gun.Recoil));
  if(gun.MuzzleVelocity>0)Add(T("枪口初速")+" · "+N(gun.MuzzleVelocity)+" m/s");
  void Round(WeaponRound round,string prefix=""){
   Add(prefix+round.Name+" ×"+round.Count+(round.Used?" · "+T("已击发"):""));
   if(round.Used)return;
   Add(T("伤害")+" "+N(round.Damage)+(round.Projectiles>1?" ×"+round.Projectiles:"")+"   ·   "+T("穿透力")+" "+N(round.Penetration));
   Add(T("护甲伤害")+" "+N(round.ArmorDamage)+"%   ·   "+T("初速")+" "+N(round.Speed)+" m/s");
  }
  if(gun.MagazineInstalled){
   Add(T(gun.Cylinder?"弹巢":"弹匣")+" · "+gun.MagazineCount+" / "+gun.MagazineCapacity+" · "+gun.MagazineName);
   if(gun.Rounds.Length==0)Add(T("弹匣为空"));
   foreach(var round in gun.Rounds)Round(round);
  }else Add(T("未装弹匣"));
  foreach(var chamber in gun.Chambers){
   string prefix=T("枪膛")+" "+(chamber.Index+1)+" · ";
   if(chamber.Round is {} round)Round(round,prefix);else Add(prefix+T("空膛"));
  }
  // These metadata fields always follow all weapon and ammunition rows.
  if(origin?.Fictional==false){
   if(origin.Nato)rows.Add(new(T("制式采用")+" · "+T("北约成员国"),["other/nato"]));
   if(origin.Countries.Length>0)rows.Add(new(T("生产国")+" · "+string.Join(" / ",origin.Countries.Select(c=>T(WeaponOriginCatalog.Country(c)))),origin.Countries));
  }
  return rows;
 }
 internal static int Pages(float contentHeight,float viewportHeight)=>Math.Max(1,(int)Math.Ceiling(contentHeight/Math.Max(1,viewportHeight)));
}
