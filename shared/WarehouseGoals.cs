using System.Text.Json;
namespace LocalSpt.Shared;

public sealed record WarehouseCount(long All,long Fir);
public sealed record WarehouseNeed(string Source,string Template,long Target,bool Fir);
public sealed record WarehouseSnapshot(string Profile,string Revision,Dictionary<string,WarehouseCount> Counts,Dictionary<string,long> Manual,WarehouseNeed[] Hideout,DateTime UpdatedUtc);
public static class WarehouseGoals {
 public static Dictionary<string,WarehouseCount> Count(JsonElement inventory){
  var result=new Dictionary<string,WarehouseCount>(StringComparer.Ordinal);
  string root=inventory.GetProperty("stash").GetString()??"";
  if(root.Length==0)return result;
  var children=new Dictionary<string,List<JsonElement>>(StringComparer.Ordinal);
  foreach(var item in inventory.GetProperty("items").EnumerateArray()){
   if(!item.TryGetProperty("parentId",out var p)||p.GetString() is not {} parent)continue;
   if(!children.TryGetValue(parent,out var list))children[parent]=list=[];
   list.Add(item);
  }
  var seen=new HashSet<string>(StringComparer.Ordinal){root};var queue=new Queue<string>();queue.Enqueue(root);
  while(queue.TryDequeue(out var parent)){
   if(!children.TryGetValue(parent,out var list))continue;
   foreach(var item in list){
    string id=item.GetProperty("_id").GetString()!;if(!seen.Add(id))continue;
    queue.Enqueue(id);string template=item.GetProperty("_tpl").GetString()!;
    long count=1;bool fir=false;
    if(item.TryGetProperty("upd",out var upd)&&upd.ValueKind==JsonValueKind.Object){
     if(upd.TryGetProperty("StackObjectsCount",out var stack))count=stack.GetInt64();
     fir=upd.TryGetProperty("SpawnedInSession",out var flag)&&flag.ValueKind==JsonValueKind.True;
    }
    if(count<=0)continue;
    var old=result.GetValueOrDefault(template)??new(0,0);
    result[template]=new(checked(old.All+count),checked(old.Fir+(fir?count:0)));
   }
  }
  return result;
 }
 public static WarehouseNeed[] Hideout(JsonElement areas,JsonElement definitions){
  var stages=definitions.EnumerateArray().ToDictionary(a=>a.GetProperty("type").GetInt32());
  var result=new List<WarehouseNeed>();
  foreach(var area in areas.EnumerateArray()){
   if(area.TryGetProperty("constructing",out var building)&&building.ValueKind==JsonValueKind.True)continue;
   int type=area.GetProperty("type").GetInt32(),level=area.GetProperty("level").GetInt32()+1;
   if(!stages.TryGetValue(type,out var definition)||!definition.GetProperty("stages").TryGetProperty(level.ToString(System.Globalization.CultureInfo.InvariantCulture),out var stage))continue;
   foreach(var need in stage.GetProperty("requirements").EnumerateArray()){
    if(need.GetProperty("type").GetString()!="Item")continue;
    decimal number=need.GetProperty("count").GetDecimal();
    if(number==0)continue;
    if(number<0||decimal.Ceiling(number)>long.MaxValue)throw new ArgumentException("藏身处需求数量超出非负 Int64 范围。");
    bool fir=need.TryGetProperty("isSpawnedInSession",out var flag)&&flag.ValueKind==JsonValueKind.True;
    result.Add(new(type.ToString(System.Globalization.CultureInfo.InvariantCulture)+" / Lv."+level,need.GetProperty("templateId").GetString()!,(long)decimal.Ceiling(number),fir));
   }
  }
  return result.ToArray();
 }
 public static long Missing(long target,long warehouse,long pending)=>target<=warehouse?0:Math.Max(0,target-warehouse-Math.Min(target-warehouse,Math.Max(0,pending)));
 public static long Allowance(long target,long firTarget,WarehouseCount held,long pending,long pendingFir,bool foundInRaid)=>Math.Max(Missing(target,held.All,pending),foundInRaid?Missing(firTarget,held.Fir,pendingFir):0);
}
