using System.Text.Json;
namespace LocalGearMail;
internal static class FleaLiveFeed {
 internal const string Basis="latest-low";
 internal static readonly string[] PveUrls=["https://json.tarkov.dev/pve/items","https://api.tarkov-stammtisch.de/api/v2/pve/items"];
 internal sealed record Snapshot(Dictionary<string,int> Prices,DateTimeOffset? Observed);
 internal static Snapshot Parse(string json){
  using var document=JsonDocument.Parse(json);
  if(document.RootElement.ValueKind!=JsonValueKind.Object||!document.RootElement.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Object||!data.TryGetProperty("items",out var items)||items.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
   throw new JsonException("Missing live PvE items.");
  var prices=new Dictionary<string,int>(StringComparer.Ordinal);DateTimeOffset? observed=null;
  void Add(JsonElement item){
   if(item.ValueKind!=JsonValueKind.Object||!item.TryGetProperty("id",out var idElement)||idElement.ValueKind!=JsonValueKind.String)return;
   string id=idElement.GetString()??"";
   if(id.Length!=24||!id.All(Uri.IsHexDigit))return;
   if(item.TryGetProperty("types",out var types)&&types.ValueKind==JsonValueKind.Array&&types.EnumerateArray().Any(t=>t.ValueKind==JsonValueKind.String&&t.GetString()=="noFlea"))return;
   if(!item.TryGetProperty("lastLowPrice",out var value)||value.ValueKind!=JsonValueKind.Number||!value.TryGetInt32(out int price)||price<=0)return;
   prices[id]=price;
   if(item.TryGetProperty("updated",out var time)&&time.ValueKind==JsonValueKind.String&&DateTimeOffset.TryParse(time.GetString(),out var stamp)&&(!observed.HasValue||stamp>observed.Value))observed=stamp;
  }
  if(items.ValueKind==JsonValueKind.Object){foreach(var item in items.EnumerateObject())Add(item.Value);}
  else foreach(var item in items.EnumerateArray())Add(item);
  if(prices.Count==0)throw new JsonException("Live PvE feed has no valid market prices.");
  return new(prices,observed);
 }
}
