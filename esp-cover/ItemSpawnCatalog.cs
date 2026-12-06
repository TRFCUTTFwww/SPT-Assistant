using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace LocalSpt5Esp;

// Managed-only catalog construction. Run during host preparation or on a worker.
internal static class ItemSpawnCatalog {
 internal sealed record Entry(string Id,string Name,string SearchText,bool IsAmmo,int StackMax,HashSet<string> Allowed,HashSet<string> Excluded,ItemDetails.Detail[] Details,Dictionary<string,double> Numbers,string Caliber);
 internal sealed record Snapshot(List<Entry> Items,ChatItemSearch Commands,Dictionary<string,string> Parents,Dictionary<string,List<AttachmentSlot>> Slots,Dictionary<string,Entry> ById);
 static Dictionary<string,string> ReadNames(string pluginPath){
  string path=Path.Combine(pluginPath,"LocalSpt5ESP","esp5-names.json");
  return File.Exists(path)?JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path))??new():new();
 }
 static Dictionary<string,string> Locale(string root,string language){
  string path=Path.Combine(root,"SPT_Runtime","SPT_Data","database","locales","global",language+".json");
  return File.Exists(path)?JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path))??new():new();
 }
 internal static Snapshot ReadLocal(string root,string pluginPath){
  using var stream=File.OpenRead(Path.Combine(root,"SPT_Runtime","SPT_Data","database","templates","items.json"));
  using var items=JsonDocument.Parse(stream);
  return Read(items.RootElement,ReadNames(pluginPath),Locale(root,"en"),Locale(root,"ch"));
 }
 static JsonElement Data(JsonDocument document){
  var root=document.RootElement;
  if(root.TryGetProperty("err",out var error)&&error.GetInt32()!=0)throw new InvalidDataException("Server item catalog rejected");
  var data=root.TryGetProperty("data",out var value)?value:root;
  if(data.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid runtime item catalog");
  return data;
 }
 internal static Snapshot ReadRuntime(string itemsJson,string englishJson,string chineseJson,string pluginPath){
  using var items=JsonDocument.Parse(itemsJson);using var english=JsonDocument.Parse(englishJson);using var chinese=JsonDocument.Parse(chineseJson);
  return Read(Data(items),ReadNames(pluginPath),Data(english).Deserialize<Dictionary<string,string>>()??new(),Data(chinese).Deserialize<Dictionary<string,string>>()??new());
 }
 static string Caliber(JsonElement props){
  foreach(string key in new[]{"Caliber","ammoCaliber"})if(props.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.String)return value.GetString()??"";
  return "";
 }
 static Dictionary<string,double> Numbers(JsonElement props){
  var values=new Dictionary<string,double>(StringComparer.Ordinal);
  foreach(var prop in props.EnumerateObject())if(ItemDetails.TryNumber(props,prop.Name,out var number))values[prop.Name]=number;
  if(props.TryGetProperty("Grids",out var grids)&&grids.ValueKind==JsonValueKind.Array){double capacity=0;foreach(var grid in grids.EnumerateArray())if(grid.TryGetProperty("_props",out var settings)&&ItemDetails.TryNumber(settings,"cellsH",out var width)&&ItemDetails.TryNumber(settings,"cellsV",out var height))capacity+=width*height;values["$capacity"]=capacity;}
  return values;
 }
 static Snapshot Read(JsonElement items,Dictionary<string,string> names,Dictionary<string,string> english,Dictionary<string,string> chinese){
  var catalog=new List<Entry>();var parents=new Dictionary<string,string>(StringComparer.Ordinal);var attachmentSlots=new Dictionary<string,List<AttachmentSlot>>(StringComparer.Ordinal);
   foreach(var pair in chinese)if(pair.Key.EndsWith(" Name",StringComparison.Ordinal))names.TryAdd(pair.Key[..^5],pair.Value);
   var commandItems=ChatItemSearch.Read(items,names,english,chinese);
   foreach(var item in items.EnumerateObject()){
    if(item.Value.TryGetProperty("_parent",out var parent))parents[item.Name]=parent.GetString()??"";
    if(!item.Value.TryGetProperty("_type",out var kind)||kind.GetString()!="Item")continue;
    var name=names.TryGetValue(item.Name,out var full)?full:item.Value.TryGetProperty("_name",out var raw)?raw.GetString()??item.Name:item.Name;
    var allowed=new HashSet<string>(StringComparer.Ordinal);var excluded=new HashSet<string>(StringComparer.Ordinal);
    var props=item.Value.GetProperty("_props");
    var slots=new List<AttachmentSlot>();
    foreach(string slotType in new[]{"Slots","Chambers"})if(props.TryGetProperty(slotType,out var definitions)&&definitions.ValueKind==JsonValueKind.Array)foreach(var slot in definitions.EnumerateArray()){
     string id=slot.GetProperty("_name").GetString()!;var settings=slot.GetProperty("_props");var included=new HashSet<string>(StringComparer.Ordinal);var denied=new HashSet<string>(StringComparer.Ordinal);string? defaultTemplate=null;
     if(settings.TryGetProperty("filters",out var slotFilters))foreach(var filter in slotFilters.EnumerateArray()){
      if(filter.TryGetProperty("Filter",out var values))foreach(var value in values.EnumerateArray())included.Add(value.GetString()!);
      if(filter.TryGetProperty("ExcludedFilter",out var values2))foreach(var value in values2.EnumerateArray())denied.Add(value.GetString()!);
      if(filter.TryGetProperty("Plate",out var plate)&&plate.ValueKind==JsonValueKind.String&&!string.IsNullOrWhiteSpace(plate.GetString()))defaultTemplate=plate.GetString();
     }
     bool locked=settings.TryGetProperty("locked",out var lockValue)&&lockValue.ValueKind==JsonValueKind.True;bool required=slot.TryGetProperty("_required",out var requiredValue)&&requiredValue.ValueKind==JsonValueKind.True;
     string lower=id.ToLowerInvariant();string slotName=lower switch{"mod_nvg"=>"夜视仪 / 转接座","mod_mount"=>"安装座","front_plate"=>"前胸防弹板","back_plate"=>"后背防弹板","left_side_plate"=>"左侧防弹板","right_side_plate"=>"右侧防弹板",_=>lower.StartsWith("mod_equipment",StringComparison.Ordinal)?"头盔附加装备 · "+id:id.Replace('_',' ')};
     slots.Add(new(id,slotName,locked,required,defaultTemplate,included,denied));
    }
    if(slots.Count>0)attachmentSlots[item.Name]=slots;
    if(props.TryGetProperty("Cartridges",out var cartridges)&&cartridges.ValueKind==JsonValueKind.Array)
     foreach(var slot in cartridges.EnumerateArray())if(slot.TryGetProperty("_props",out var settings)&&settings.TryGetProperty("filters",out var filters))
      foreach(var filter in filters.EnumerateArray()){
       if(filter.TryGetProperty("Filter",out var list))foreach(var id in list.EnumerateArray())if(id.GetString() is string value)allowed.Add(value);
       if(filter.TryGetProperty("ExcludedFilter",out var blocked))foreach(var id in blocked.EnumerateArray())if(id.GetString() is string value)excluded.Add(value);
      }
    int stackMax=props.TryGetProperty("StackMaxSize",out var stack)?Math.Max(1,(int)stack.GetDouble()):1;
    catalog.Add(new(item.Name,name,ItemSpawnRules.NormalizeSearch(name)+"|"+item.Name,props.TryGetProperty("PenetrationPower",out _),stackMax,allowed,excluded,ItemDetails.Read(props),Numbers(props),Caliber(props)));
   }

  return new(catalog.OrderBy(item=>item.Name,StringComparer.OrdinalIgnoreCase).ToList(),commandItems,parents,attachmentSlots,catalog.ToDictionary(item=>item.Id,StringComparer.Ordinal));
 }
}
