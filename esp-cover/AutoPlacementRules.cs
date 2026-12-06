namespace LocalSpt5Esp;

// Postorder keeps inner cases ahead of their outer bag. Only the secure root
// itself is omitted: its loose cells are not an automatic pickup destination.
internal static class AutoPlacementRules {
 internal static IEnumerable<T> Destinations<T>(T? secure,T? backpack,T? vest,T? pockets,Func<T,IEnumerable<T>> children,Func<T,string> id,Func<T,bool> storage,Func<T,(int Depth,int Width)>? specificity=null) where T:class {
  var seen=new HashSet<string>(StringComparer.Ordinal);
  foreach(var (root,includeRoot) in new[]{(secure,false),(backpack,true),(vest,true),(pockets,true)}){
   if(root==null)continue;
   var nested=new List<T>();T? outer=null;
   var stack=new Stack<(T Item,bool Exit,bool Include)>();stack.Push((root,false,includeRoot));
   while(stack.TryPop(out var node)){
    if(node.Exit){if(node.Include&&storage(node.Item)){if(ReferenceEquals(node.Item,root))outer=node.Item;else nested.Add(node.Item);}continue;}
    if(!seen.Add(id(node.Item)))continue;
    stack.Push((node.Item,true,node.Include));
    var next=children(node.Item).ToArray();for(int i=next.Length-1;i>=0;i--)stack.Push((next[i],false,true));
   }
   foreach(var item in nested.OrderBy(item=>specificity?.Invoke(item)??(0,0)))yield return item;
   if(outer!=null)yield return outer;
  }
 }
 internal static (int Depth,int Width) Specificity(IEnumerable<IEnumerable<string>> filters,IReadOnlyDictionary<string,int> ancestry){
  var best=(Depth:int.MaxValue,Width:int.MaxValue);
  foreach(var filter in filters){int depth=int.MaxValue,width=0;foreach(var id in filter){width++;if(ancestry.TryGetValue(id,out int match))depth=Math.Min(depth,match);}var candidate=(Depth:depth,Width:width);if(depth!=int.MaxValue&&candidate.CompareTo(best)<0)best=candidate;}
  return best;
 }
}
