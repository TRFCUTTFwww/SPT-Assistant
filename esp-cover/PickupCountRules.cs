using System;
using System.Collections.Generic;
using System.Globalization;
namespace LocalSpt5Esp;

internal static class PickupCountRules {
 // Evaluate only integer boundaries where a count condition can change. This
 // handles whole stacks without iterating once per bullet or currency unit.
 internal static long Allowance(long picked,IEnumerable<AutoLootCondition> conditions,Func<long,bool> matches){
  if(picked<0)throw new ArgumentOutOfRangeException(nameof(picked));
  if(!matches(picked))return 0;
  var edges=new SortedSet<long>();
  foreach(var condition in conditions){
   if(condition.Property!="$carriedCount"||!decimal.TryParse(condition.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var limit)||limit<0||limit>long.MaxValue)continue;
   decimal floor=decimal.Floor(limit);
   foreach(var edge in new[]{floor,decimal.Ceiling(limit),floor+1})if(edge>picked&&edge<=long.MaxValue)edges.Add((long)edge);
  }
  foreach(long edge in edges)if(!matches(edge))return edge-picked;
  return long.MaxValue-picked;
 }
}
