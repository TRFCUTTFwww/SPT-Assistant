using System;
using System.Collections.Generic;
using System.Linq;

namespace LocalSpt5Esp;

internal static class ContainerAutoLootRules {
 internal static HashSet<string> Templates(string text)=>text.Split(new[]{',',';','|','，','；',' ','\r','\n','\t'},StringSplitOptions.RemoveEmptyEntries)
  .Select(id=>id.Length==24&&id.All(Uri.IsHexDigit)?id.ToLowerInvariant():id).ToHashSet(StringComparer.Ordinal);
 internal static bool Matches(string template,double value,bool questItem,bool byValue,int minimum,IReadOnlySet<string> custom)=>
  !questItem&&(custom.Contains(template)||byValue&&minimum>=0&&double.IsFinite(value)&&value>=minimum);
}
