using EFT;
namespace LocalSpt5Esp;

internal static class PlayerLateUpdateGuard {
 internal static bool Ready(Player? __instance){
  if(__instance==null||__instance.Destroyed)return false;
  var movement=__instance.MovementContext;var owner=movement?._player;
  // 48982 ComplexLateUpdate dereferences this chain before emitting animation
  // events. Pool creation and disposal can leave it incomplete for one frame.
  if(owner==null||owner.Destroyed||owner.PlayerAnimator?._eventsDispatcher?._animEventsEmitter==null)return false;
  return !movement!._impostorCCLateUpdRequested||movement.ImpostorCC!=null;
 }
}
