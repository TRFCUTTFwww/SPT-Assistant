using System;
using System.Collections.Generic;
using System.Linq;
namespace LocalSpt5Esp;

internal static class OpenedLootRules {
 internal sealed record Slot(string Name,bool Pickable=true);
 internal static readonly Slot[] CorpseSlots={
  new("Dogtag"),new("Backpack",false),new("TacticalVest",false),new("Pockets",false),
  new("FirstPrimaryWeapon"),new("SecondPrimaryWeapon"),new("Holster"),new("Headwear"),
  new("ArmorVest"),new("FaceCover"),new("Earpiece"),new("Eyewear"),new("ArmBand")
 };
 // Pickability affects emission only: searched storage must still expose its contents.
 // Null steps spread traversal across frames, including empty or unsearched branches.
 internal static IEnumerable<T?> VisibleItems<T>(IEnumerable<(T Item,bool Pickable)> roots,Func<T,string> identity,Func<T,bool> searched,Func<T,IEnumerable<T>> contents,Func<T,bool>? pickable=null) where T:class {
  var seen=new HashSet<string>(StringComparer.Ordinal);
  var stack=new Stack<(T Item,bool Pickable,IEnumerator<T> Children)>();
  IEnumerator<T> Children(T item)=>(searched(item)?contents(item):Enumerable.Empty<T>()).GetEnumerator();
  try{
   foreach(var root in roots){
    if(!seen.Add(identity(root.Item))){yield return null;continue;}
    stack.Push((root.Item,root.Pickable,Children(root.Item)));yield return null;
    while(stack.Count>0){
     var frame=stack.Peek();
     if(frame.Children.MoveNext()){
      var child=frame.Children.Current;
      if(child!=null&&seen.Add(identity(child)))stack.Push((child,true,Children(child)));
      yield return null;
     }else{stack.Pop();frame.Children.Dispose();yield return frame.Pickable&&(pickable?.Invoke(frame.Item)??true)?frame.Item:null;}
    }
   }
  }finally{while(stack.Count>0)stack.Pop().Children.Dispose();}
 }
}
