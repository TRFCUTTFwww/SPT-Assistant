using System;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class WorldEditor {
 internal static object Diagnostics(){
  var current=Singleton<GameWorld>.Instance;var local=current?.MainPlayer;
  return new{active=Active,moving,notice,selectionCount=SelectionCount,selectionKind=selectionKind.ToString(),moveIgnored=moveIgnored?.Value,moveInvincible=moveInvincible?.Value,selectedAirdrops=selectedAirdrops.Count,airdrops=current==null?0:AirdropControl.EditorDrops(current).Length,sniperBlind=MiscPanel.Options.SniperBlind,sniperProtected=MiscPanel.SniperProtected(local),sniperDamageBlocked=local?.ActiveHealthController is {} health&&MiscPanel.SniperDamage(health,EDamageType.Sniper),ordinaryBulletBlocked=local?.ActiveHealthController is {} h&&MiscPanel.SniperDamage(h,EDamageType.Bullet)};
 }
 internal static object CheckAirdrop(){
  var current=Current();if(moving||HasSelection||dialog.Length>0)throw new ArgumentException("请先结束编辑操作。");
  var source=AirdropControl.EditorDrops(current).FirstOrDefault()??throw new ArgumentException("本局没有已落地且准备好物资的空投箱。");
  var snapshot=CaptureAirdrop(source);var origin=source.transform.position;var before=CaptureItem(AirdropControl.EditorContainer(source).ItemOwner.RootItem);
  EFT.SynchronizableObjects.AirdropSynchronizableObject? copy=null;
  try{
   copy=AirdropControl.EditorCreate(current,CloneItem(snapshot.Contents),snapshot.Type,snapshot.View,origin+Vector3.up*30,snapshot.Rotation);
   var reference=new AirdropReference(current,copy);var move=CaptureAirdropMove(reference);FreezeAirdrop(move);MoveAirdrop(move,origin+Vector3.up*32);FinishAirdropMove(move,origin+Vector3.up*32,false);
   var clone=CaptureItem(AirdropControl.EditorContainer(copy).ItemOwner.RootItem);var after=CaptureItem(AirdropControl.EditorContainer(source).ItemOwner.RootItem);
   bool sourceUnchanged=before==after&&source.transform.position==origin;bool newRoot=clone.Root!=before.Root;bool moved=Vector3.Distance(copy.transform.position,origin+Vector3.up*32)<.01f;
   AirdropControl.EditorRemove(current,copy);bool removed=!copy.IsActive||!copy.gameObject.activeInHierarchy;copy=null;
   if(!sourceUnchanged||!newRoot||!moved||!removed)throw new InvalidOperationException("空投编辑诊断不通过。");
   return new{sourceUnchanged,newRoot,moved,removed};
  }finally{if(copy!=null)AirdropControl.EditorRemove(current,copy);}
 }
 internal static object CheckContainerLoot(){
  // Detached inventories exercise the production builder without registering scene objects.
  const string template="578f87b7245977356274f2cd",medical="544fb45d4bdc2dee738b4568";
  var recipe=new ContainerLootRecipe{Rolls=0,FoundInRaid=false,ProtectReturned=false,Entries=new(){new(){Template=medical,Fixed=true}}};
  using var first=new ContainerLootBuild(template,recipe);while(!first.Ready)first.Tick();
  var source=first.Root!;var original=source.GetAllItems().Single(i=>i.StringTemplateId==medical);
  var before=CaptureItem(source);var position=original.CurrentAddress!.TryCast<EFT.InventoryLogic.GridItemAddress>()!.LocationInGrid;
  recipe.Supplement=true;recipe.FoundInRaid=true;
  using var refill=new ContainerLootBuild(template,recipe,source);while(!refill.Ready)refill.Tick();
  var result=refill.Root!;var items=result.GetAllItems().Where(i=>i.StringTemplateId==medical).ToArray();
  var retained=items.Single(i=>i.Id==original.Id);var address=retained.CurrentAddress!.TryCast<EFT.InventoryLogic.GridItemAddress>()!.LocationInGrid;
  bool sourceUnchanged=ContainerInventoryRules.Revision(before.Json)==ContainerInventoryRules.Revision(CaptureItem(source).Json);
  bool stateRetained=!retained.SpawnedInSession&&address.x==position.x&&address.y==position.y&&address.r==position.r;
  bool nativePlacement=items.Length==2&&items.Single(i=>i.Id!=original.Id).SpawnedInSession;
  bool independent=source.Id!=result.Id&&source.Pointer!=result.Pointer;
  if(!sourceUnchanged||!stateRetained||!nativePlacement||!independent)throw new InvalidOperationException("Detached container generation contract failed.");
  return new{sourceUnchanged,stateRetained,nativePlacement,independent,items=items.Length,added=refill.Added,missing=refill.Missing};
 }
}
