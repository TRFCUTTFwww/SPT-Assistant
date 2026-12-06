using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Utils;

namespace LocalGearMail;

public static class NativeScavBuildRules {
 public static LoadoutSnapshot Capture(EquipmentBuild build,BotBaseInventory fallback,JsonUtil json){
  var items=json.Deserialize<List<Item>>(json.Serialize(build.Items))??throw new ArgumentException("原生套装物品数据为空。");
  if(items.Select(i=>i.Id).Distinct().Count()!=items.Count||!items.Any(i=>i.Id==build.Root))
   throw new ArgumentException("原生套装的装备根节点或物品标识无效。");
  var loadout=ScavLoadoutRules.Capture(new(){Equipment=build.Root,Items=items});
  // Native equipment builds may omit pockets. Keep the current Scav pockets in that case.
  if(!loadout.Items.Any(i=>i.ParentId==loadout.EquipmentRoot&&i.SlotId=="Pockets")){
   string sourceRoot=fallback.Equipment?.ToString()??"";
   var pocket=fallback.Items?.SingleOrDefault(i=>i.ParentId==sourceRoot&&i.SlotId=="Pockets");
   if(pocket!=null){
    var copy=json.Deserialize<List<Item>>(json.Serialize(ScavContentsRules.Tree(fallback.Items!,pocket.Id.ToString())))!;
    if(copy.Any(i=>loadout.Items.Any(existing=>existing.Id==i.Id)))throw new ArgumentException("套装与口袋物品标识重复，请重新保存原生套装。");
    loadout.Items.AddRange(copy.Select(i=>i with{ParentId=i.Id==pocket.Id?loadout.EquipmentRoot:i.ParentId}));
   }
  }
  foreach(var item in loadout.Items){
   var seen=new HashSet<string>();var current=item;
   while(current.ParentId!=loadout.EquipmentRoot){
    if(current.ParentId==null||!seen.Add(current.Id.ToString()))throw new ArgumentException("原生套装包含循环或孤立物品。");
    current=loadout.Items.SingleOrDefault(i=>i.Id.ToString()==current.ParentId)??throw new ArgumentException("原生套装包含孤立物品。");
   }
  }
  return loadout;
 }
}
