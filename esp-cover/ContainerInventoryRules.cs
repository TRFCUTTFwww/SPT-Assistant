using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
namespace LocalSpt5Esp;
internal static class ContainerInventoryRules {
 static JsonNode? Canonical(JsonNode? node)=>node switch{
  JsonObject obj=>new JsonObject(obj.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new KeyValuePair<string,JsonNode?>(p.Key,Canonical(p.Value)))),
  JsonArray array=>new JsonArray(array.Select(Canonical).ToArray()),_=>node?.DeepClone()};
 internal static string Revision(string json){
  var items=JsonNode.Parse(json) as JsonArray??throw new ArgumentException("无效的容器库存快照。");
  var sorted=new JsonArray(items.OrderBy(n=>n?["_id"]?.GetValue<string>(),StringComparer.Ordinal).Select(Canonical).ToArray());
  return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sorted.ToJsonString())));
 }
 internal static string Retain(string json,string root,ISet<string> keep,string newRoot){
  var data=JsonNode.Parse(json) as JsonArray??throw new ArgumentException("无效的容器库存快照。");
  var nodes=data.ToDictionary(n=>n!["_id"]!.GetValue<string>(),n=>(JsonObject)n!,StringComparer.Ordinal);
  if(!nodes.TryGetValue(root,out var shell))throw new ArgumentException("容器库存缺少根物品。");
  bool Keep(string id){var seen=new HashSet<string>();while(id!=root){if(!seen.Add(id)||!nodes.TryGetValue(id,out var n))throw new ArgumentException("容器库存父链无效。");string parent=n["parentId"]?.GetValue<string>()??"";if(parent==root)return keep.Contains(id);id=parent;}return true;}
  var result=new JsonArray();
  foreach(var pair in nodes){if(!Keep(pair.Key))continue;var copy=(JsonObject)pair.Value.DeepClone();if(pair.Key==root){copy["_id"]=newRoot;copy.Remove("parentId");copy.Remove("slotId");copy.Remove("location");}else if(copy["parentId"]?.GetValue<string>()==root)copy["parentId"]=newRoot;result.Add(copy);}
  return result.ToJsonString();
 }
}
