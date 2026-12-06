using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using LocalSpt.Shared;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
namespace LocalGearMail;

public static class WarehouseGoalsService {
 public static object Handle(CharacterDataRequest request,SptProfile profile,JsonUtil json,TemplateTable templates){
  try{return Read(request,profile,json,templates);}catch(JsonException e){throw new ArgumentException("仓库需求数据无法读取："+e.Message,e);}catch(KeyNotFoundException e){throw new ArgumentException("仓库需求字段缺失："+e.Message,e);}
 }
 static object Read(CharacterDataRequest request,SptProfile profile,JsonUtil json,TemplateTable templates){
  var pmc=profile.CharacterData!.PmcData!;
  string owner=pmc.Id.ToString()??"";
  if(owner.Length!=24||owner.Any(c=>!Uri.IsHexDigit(c)))throw new ArgumentException("角色 ID 无效。");
  if(request.Action=="warehouseGoalSave"&&request.Id!=owner)throw new ArgumentException("角色已切换，请重新读取该角色的物品目标。");
  string home=Path.Combine(AppContext.BaseDirectory,"user","mods","LocalGearMail","warehouse-goals");
  string path=Path.Combine(home,owner+".json");
  byte[] bytes=File.Exists(path)?File.ReadAllBytes(path):"{}"u8.ToArray();
  string revision=Convert.ToHexString(SHA256.HashData(bytes));
  var manual=JsonSerializer.Deserialize<Dictionary<string,long>>(bytes)??new();
  using var inventory=JsonDocument.Parse(json.Serialize(pmc.Inventory)!);
  using var hideout=JsonDocument.Parse(json.Serialize(pmc.Hideout?.Areas??[])!);
  const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
  var host=typeof(ProfileAdminService).GetField("instance",flags)?.GetValue(null);
  var table=host==null?null:typeof(ProfileAdminService).GetField("hideout",flags)?.GetValue(host);
  if(table is not HideoutTable live)throw new ArgumentException("藏身处实时数据尚未就绪，请检查服务端模块。");
  using var definitions=JsonDocument.Parse(json.Serialize(live.Areas??[])!);
  var counts=WarehouseGoals.Count(inventory.RootElement);var requirements=WarehouseGoals.Hideout(hideout.RootElement,definitions.RootElement);
  if(request.Action=="warehouseGoalSave"){
   if(request.Revision!=revision)throw new ArgumentException("物品目标已更新，请刷新后重试。");
   if(!templates.Items.ContainsKey(new MongoId(request.Template)))throw new ArgumentException("请选择有效物品模板。");
   if(request.Target<0)throw new ArgumentException("目标仓库数量须为非负整数；0 删除目标。");
   string template=new MongoId(request.Template).ToString()!;
   if(request.Target==0)manual.Remove(template);else manual[template]=request.Target;
   bytes=JsonSerializer.SerializeToUtf8Bytes(manual);
   Directory.CreateDirectory(home);string stage=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{File.WriteAllBytes(stage,bytes);File.Move(stage,path,true);}finally{if(File.Exists(stage))File.Delete(stage);}
   revision=Convert.ToHexString(SHA256.HashData(bytes));
  }
  var snapshot=new WarehouseSnapshot(owner,revision,counts,manual,requirements,DateTime.UtcNow);
  return new{ok=true,snapshot};
 }
}
