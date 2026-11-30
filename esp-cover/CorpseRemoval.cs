using System;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using UnityEngine;
namespace LocalSpt5Esp;

// Corpse.Kill in 48982 disposes PlayerBody without destroying its GameObject.
// Keep native world/inventory notifications, then remove the interaction shell.
internal static class CorpseRemoval {
 internal static void Remove(GameWorld current,Corpse body,bool requireRegistered=true){
  if(Singleton<GameWorld>.Instance?.Pointer!=current.Pointer)throw new ArgumentException("战局已改变，请重新选择尸体。");
  if(body==null)return;
  if(requireRegistered&&!CorpseReference.Read(current).Any(value=>value.Pointer==body.Pointer))throw new ArgumentException("尸体已被清除或替换。");
  string profile=body.PlayerProfileID??"";
  if(profile.Length>0&&(current.MainPlayer?.ProfileId==profile||current.AllAlivePlayersList?.Any(player=>player!=null&&player.ProfileId==profile&&player.HealthController?.IsAlive==true)==true))
   throw new ArgumentException("不能清除本机玩家或仍然存活的人物。");
  var root=body.gameObject;
  var colliders=body.GetComponentsInChildren<Collider>(true).ToArray();
  var registered=profile.Length==0?Array.Empty<Player>():current.RegisteredPlayers?.Select(player=>player?.TryCast<Player>()).Where(player=>player!=null&&player.ProfileId==profile).ToArray();
  if(registered!=null)foreach(var player in registered){if(player!.IsYourPlayer||player.HealthController?.IsAlive==true)throw new ArgumentException("不能清除仍然存活的人物。");current.UnregisterPlayer(player.Cast<IPlayer>());}
  current.DestroyLoot(body.Cast<IKillable>());
  foreach(var collider in colliders)if(collider!=null){
   collider.enabled=false;
   current.PlayersColliders?.Remove(collider);
   current.LootItemBoundColliderMapping?.Remove(collider);
  }
  if(root!=null){root.SetActive(false);UnityEngine.Object.Destroy(root);}
  EditorTargetHighlight.Clear();CrosshairProbe.Reset();CorpseDisplay.Reset();RaidLoot.Invalidate();
 }
}