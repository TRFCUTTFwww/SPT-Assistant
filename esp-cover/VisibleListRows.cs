using System;
namespace LocalSpt5Esp;
internal static class VisibleListRows {
 internal static (int First,int End) At(float scroll,float viewport,float rowHeight,int count){
  if(count<=0||!float.IsFinite(scroll)||!float.IsFinite(viewport)||!float.IsFinite(rowHeight)||rowHeight<=0)return(0,0);
  int first=(int)Math.Clamp(Math.Floor(Math.Max(0,scroll)/(double)rowHeight)-1,0,count);
  int end=(int)Math.Clamp(Math.Ceiling((Math.Max(0,(double)scroll)+Math.Max(0,viewport))/rowHeight)+1,first,count);
  return(first,end);
 }
}
