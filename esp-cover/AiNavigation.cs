using System;
using UnityEngine;
using UnityEngine.AI;
namespace LocalSpt5Esp;

internal static class AiNavigation {
 // In EFT 48982 (Unity 6 IL2CPP), SamplePositionFilter / GetSettingsCount /
 // GetSettingsByIndex / CalculatePathFilterInternal are stripped ICalls, while
 // NavMesh.SamplePosition and NavMesh.CalculatePath are native token-backed.
 internal static bool TrySample(Vector3 point,out NavMeshHit hit,float radius,float vertical=2f)=>TrySample(point,out hit,radius,vertical,out _);
 internal static bool TrySample(Vector3 point,out NavMeshHit hit,float radius,float vertical,out int agentType){
  hit=default;agentType=0;
  if(!float.IsFinite(point.x)||!float.IsFinite(point.y)||!float.IsFinite(point.z)||!float.IsFinite(radius)||radius<=0||!float.IsFinite(vertical)||vertical<0)return false;
  if(!NavMesh.SamplePosition(point,out var candidate,radius,NavMesh.AllAreas))return false;
  var position=candidate.position;
  if(!float.IsFinite(position.x)||!float.IsFinite(position.y)||!float.IsFinite(position.z)||Math.Abs(position.y-point.y)>vertical)return false;
  if((position-point).sqrMagnitude>radius*radius)return false;
  hit=candidate;return true;
 }
 internal static bool CalculatePath(Vector3 from,Vector3 to,NavMeshPath path){
  if(!TrySample(from,out var origin,2.5f,1.8f))return false;
  if(!TrySample(to,out var goal,3f,2f))return false;
  return NavMesh.CalculatePath(origin.position,goal.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete;
 }
}
