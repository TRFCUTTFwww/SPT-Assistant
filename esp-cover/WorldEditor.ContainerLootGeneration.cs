using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 static Task<HashSet<string>>? containerRarities;
 static ContainerLootCandidate[]? containerRandomCatalog;
 static int containerRandomCatalogVersion=-1;
 static Task<HashSet<string>> ContainerRarities()=>containerRarities??=Task.Run(()=>{
  using var doc=JsonDocument.Parse(File.ReadAllText(ItemCatalog.DatabasePath));
  return doc.RootElement.EnumerateObject().Where(p=>p.Value.TryGetProperty("_props",out var props)&&props.TryGetProperty("RarityPvE",out var rarity)&&rarity.GetString() is "Rare" or "Superrare").Select(p=>p.Name).ToHashSet(StringComparer.Ordinal);
 });
 sealed class ContainerLootBuild:IDisposable {
  internal Item? Root;
  internal long Added,Missing;
  internal string Status="";
  readonly IEnumerator<bool> steps;
  internal bool Ready{get;private set;}
  internal ContainerLootBuild(string template,ContainerLootRecipe recipe,Item? source=null){recipe.Validate();steps=Build(template,recipe,source).GetEnumerator();}
  internal void Tick(){float until=Time.realtimeSinceStartup+.003f;do{if(!steps.MoveNext()){Ready=true;return;}}while(Time.realtimeSinceStartup<until);}
  IEnumerable<bool> Build(string template,ContainerLootRecipe recipe,Item? source){
   var factory=Singleton<ItemFactory>.Instance??throw new ArgumentException("物品工厂尚未就绪。");
   if(source!=null&&(recipe.Supplement||recipe.ProtectReturned)){
    var keep=new HashSet<string>(StringComparer.Ordinal);var storage=source.TryCast<CompoundItem>();
    if(storage?.Grids!=null)foreach(var grid in storage.Grids)foreach(var child in grid.Items)if(recipe.Supplement||ContainerAutoLoot.ProtectEditorItem(child))keep.Add(child.Id.ToString());
    var copy=CaptureItem(source);string id=factory.NextId.ToString();Root=ReadContainerItem(new(ContainerInventoryRules.Retain(copy.Json,copy.Root,keep,id),id),false);
   }else Root=factory.CreateItem(factory.NextId.ToString(),template,null);
   var grids=Root.TryCast<CompoundItem>()?.Grids??throw new ArgumentException("容器没有可用的储物格。");
   var catalog=Array.Empty<ContainerLootCandidate>();
   if(recipe.RandomTypes){
    while(!ItemSpawner.CatalogReady)yield return true;
    var rarities=ContainerRarities();while(!rarities.IsCompleted)yield return true;var rare=rarities.GetAwaiter().GetResult();
    if(containerRandomCatalog==null||containerRandomCatalogVersion!=ItemSpawner.CatalogVersion){
     var list=new List<ContainerLootCandidate>();
     foreach(var item in ItemSpawner.FindTemplates("")){
      string type=ItemCatalog.Category(item.Id).ToString();
      if(ContainerLootRecipe.DefaultTypes.Contains(type)&&!ItemCatalog.IsChildOf(item.Id,"566965d44bdc2d814c8b4571"))list.Add(new(item.Id,type,rare.Contains(item.Id)));
      yield return true;
     }
     containerRandomCatalog=list.ToArray();containerRandomCatalogVersion=ItemSpawner.CatalogVersion;
    }
    catalog=containerRandomCatalog;
   }
   foreach(var draw in ContainerLootSampling.Draw(recipe,catalog,new System.Random())){
    int left=draw.Count;
    while(left>0){
     var item=factory.CreateItem(factory.NextId.ToString(),draw.Template,null);
     ItemAttachments.Apply(item,factory,ItemAttachments.NewNode(draw.Template,0),recipe.FoundInRaid);
     foreach(var child in item.GetAllItems())child.SpawnedInSession=recipe.FoundInRaid;
     int amount=Math.Min(left,Math.Max(1,item.StackMaxSize));item.StackObjectsCount=amount;
     bool added=false;
     foreach(var grid in grids){var location=grid.FindLocationForItem(item);if(location!=null&&grid.Add(item,location.LocationInGrid,false).Succeeded){added=true;break;}}
     if(!added){Missing+=left;break;}
     left-=amount;Added+=amount;yield return true;
    }
    Status=$"已加入 {Added} 件；容量或兼容性不足 {Missing} 件。";yield return true;
   }
   Status=$"已加入 {Added} 件；容量或兼容性不足 {Missing} 件。";
  }
  public void Dispose()=>steps.Dispose();
 }
}
