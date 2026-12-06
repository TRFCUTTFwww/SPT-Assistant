using System;
using System.Collections.Generic;
using System.Text.Json;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Interactive;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 sealed record ItemCopy(string Json,string Root);
 sealed class LootReference {
  static readonly Dictionary<IntPtr,LootItem> live=new();static IntPtr cachedWorld;static int cachedFrame=-1,cachedCount;
  readonly IntPtr world,pointer,item;readonly string id;
  internal LootReference(GameWorld current,LootItem loot){world=current.Pointer;pointer=loot.Pointer;item=loot.Item.Pointer;id=loot.Item.Id.ToString();}
  internal static void ClearCache(){live.Clear();cachedWorld=IntPtr.Zero;cachedFrame=-1;}
  internal LootItem Resolve(){var current=Singleton<GameWorld>.Instance;if(current==null||!RaidClock.Active||current.Pointer!=world)throw new ArgumentException("战局已改变，请重新选择物品。");var all=current.LootItems;if(cachedWorld!=world||cachedFrame!=Time.frameCount||cachedCount!=all.Count){live.Clear();cachedWorld=world;cachedFrame=Time.frameCount;cachedCount=all.Count;for(int i=0;i<all.Count;i++){var value=all.GetByIndex(i);if(value!=null)live[value.Pointer]=value;}}if(live.TryGetValue(pointer,out var loot)&&loot!=null&&loot.Item?.Pointer==item&&loot.Item.Id.ToString()==id)return loot;throw new ArgumentException("物品已被拾取、移除或替换。");}
 }
 static ItemCopy CaptureItem(Item root){var factory=Singleton<ItemFactory>.Instance;var flat=factory.TreeToFlatItems(new Item[]{root});var json=LocalSpt.Shared.RaidStashJson.Normalize(Newtonsoft.Json.JsonConvert.SerializeObject(new Il2CppSystem.Object(flat.Pointer)),out _,out _);return new(json.ToJsonString(),root.Id.ToString());}
 static Item CloneItem(ItemCopy copy)=>ReadContainerItem(copy,true);
 static Item ReadContainerItem(ItemCopy copy,bool fresh){
  var factory=Singleton<ItemFactory>.Instance;string root=copy.Root;var data=fresh?EditorItemRules.Remap(copy.Json,copy.Root,()=>factory.NextId.ToString(),out root):System.Text.Json.Nodes.JsonNode.Parse(copy.Json)!.AsArray();using var doc=JsonDocument.Parse(data.ToJsonString());var flat=new Il2CppReferenceArray<JsonType.FlatItem>(data.Count);int i=0;
  foreach(var entry in doc.RootElement.EnumerateArray()){
   var native=new JsonType.FlatItem{_id=new MongoID(entry.GetProperty("_id").GetString()!),_tpl=new MongoID(entry.GetProperty("_tpl").GetString()!)};
   if(entry.TryGetProperty("parentId",out var parent))native.parentId=new Il2CppSystem.Nullable<MongoID>(new MongoID(parent.GetString()!));
   if(entry.TryGetProperty("slotId",out var slot))native.slotId=slot.GetString();
   if(entry.TryGetProperty("location",out var location)&&location.ValueKind!=JsonValueKind.Null)native.location=new UnparsedData{JToken=JToken.Parse(location.GetRawText())};
   if(entry.TryGetProperty("upd",out var upd)&&upd.ValueKind!=JsonValueKind.Null)native.upd=new UnparsedData{JToken=JToken.Parse(upd.GetRawText())};flat[i++]=native;
  }
  var tree=factory.FlatItemsToTree(flat,false,null);if(tree.DeserializationErrors?.Count>0)throw new ArgumentException("物品副本无法完整读取。");return tree.Items[root];
 }
 static void PlaceItem(Item item)=>PlaceItem(item,point);
 static void PlaceItem(Item item,Vector3 position)=>WorldItemPlacement.Enqueue(Current(),item,position);
}
