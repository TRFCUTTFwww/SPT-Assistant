using System;
namespace LocalSpt5Esp;

internal static class SkeletonBoneNames {
 internal static readonly string[] Names=["HumanHead","HumanNeck","HumanSpine3","HumanSpine1","HumanPelvis",
  "HumanLCollarbone","HumanLUpperarm","HumanLForearm1","HumanLPalm",
  "HumanRCollarbone","HumanRUpperarm","HumanRForearm1","HumanRPalm",
  "HumanLThigh1","HumanLCalf","HumanLFoot","HumanRThigh1","HumanRCalf","HumanRFoot"];
 // 48982 stores full hierarchy paths, e.g. Root_Joint/Base HumanPelvis/...
 // Compare complete leaf names so twist bones, fingers and toes cannot match.
 internal static int Slot(string path){
  var leaf=path.AsSpan();int slash=leaf.LastIndexOf('/');if(slash>=0)leaf=leaf[(slash+1)..];
  if(leaf.StartsWith("Base ",StringComparison.Ordinal))leaf=leaf[5..];
  for(int i=0;i<Names.Length;i++)if(leaf.Equals(Names[i],StringComparison.Ordinal))return i;
  return -1;
 }
}
