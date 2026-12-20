using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using HarmonyLib;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Generators.Bot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Utils;
namespace LocalGearMail;

public static class ScavEquipmentService {
 const string PresetKey="localEspScavPreset";
 static PlayerScavGenerator? generator;
 static readonly FieldInfo GeneratorField=AccessTools.Field(typeof(ProfileController),"<playerScavGenerator>P")??throw new MissingFieldException("ProfileController playerScavGenerator");
 public static void Install(){
  var harmony=new Harmony("local.spt5.scav-equipment");harmony.UnpatchSelf();
  harmony.Patch(AccessTools.Method(typeof(ProfileController),nameof(ProfileController.GetCompleteProfile)),prefix:new HarmonyMethod(typeof(ScavEquipmentService),nameof(CaptureGenerator)));
 }
 static void CaptureGenerator(ProfileController __instance)=>generator=GeneratorField.GetValue(__instance) as PlayerScavGenerator;
 public static string Status(SptProfile profile,MongoId session){
  const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
  var host=typeof(ProfileAdminService).GetField("instance",flags)?.GetValue(null)??throw new ArgumentException("角色装备服务尚未就绪，请刷新。");
  var status=typeof(ProfileAdminService).GetMethod("Status",flags)??throw new MissingMethodException("ProfileAdminService.Status");
  var root=JsonNode.Parse((string)status.Invoke(host,[profile,session,null,""])!)!;
  var data=root["data"] as JsonObject??root.AsObject();data["scavRandomize"]=generator!=null;
  return root.ToJsonString();
 }
 public static void Randomize(MongoId session,SptProfile profile,JsonUtil json,string revision)=>Randomize(profile,json,revision,()=>
  (generator??throw new ArgumentException("Scav 装备生成器尚未就绪，请刷新后重试。")).Generate(session));
 internal static string Revision(SptProfile profile,JsonUtil json){
  var loadout=profile.ExtensionData?.TryGetValue(PresetKey,out var saved)==true?json.Deserialize<ScavPreset>(json.Serialize(saved))?.Loadout:null;
  loadout??=ScavLoadoutRules.Capture(profile.CharacterData?.ScavData?.Inventory??throw new ArgumentException("Scav 装备尚未生成。"));
  return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json.Serialize(loadout)!)));
 }
 internal static void Randomize(SptProfile profile,JsonUtil json,string revision,Func<PmcData> generate){
  if(string.IsNullOrEmpty(revision)||revision!=Revision(profile,json))throw new ArgumentException("Scav 装备已变化，请刷新后重新分配。");
  var characters=profile.CharacterData!;var current=characters.ScavData??throw new ArgumentException("Scav 尚未生成。");
  var inventory=current.Inventory??throw new ArgumentException("Scav 装备尚未生成。");
  object? preset=null;bool hadPreset=profile.ExtensionData?.TryGetValue(PresetKey,out preset)==true;
  profile.ExtensionData?.Remove(PresetKey);
  try{
   PmcData fresh;
   try{fresh=generate();}finally{profile.CharacterData=characters;characters.ScavData=current;}
   var generated=ScavLoadoutRules.Capture(fresh.Inventory??throw new ArgumentException("Scav 装备生成失败。"));
   var copied=json.Deserialize<LoadoutSnapshot>(json.Serialize(generated))??throw new ArgumentException("Scav 装备生成失败。");
   ScavLoadoutRules.Apply(inventory,copied);
  }catch{if(hadPreset)profile.ExtensionData![PresetKey]=preset!;throw;}
 }
}
