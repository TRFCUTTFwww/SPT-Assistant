using System;
using System.Diagnostics;
namespace LocalSpt5Esp;

internal sealed class ProgressiveMenuRows {
 readonly MenuRowLayout layout=new();
 float[] heights=Array.Empty<float>();bool[] measured=Array.Empty<bool>();int next;
 internal float Height=>layout.Height;
 internal float[] Tops=>layout.Tops;
 internal float[] Heights=>layout.Heights;
 internal bool Complete=>next>=heights.Length;
 internal (int First,int End) Visible(float offset,float viewport)=>layout.Visible(offset,viewport);
 internal void Reset(int count){heights=new float[count];Array.Fill(heights,44);measured=new bool[count];next=0;layout.Build(heights);}
 internal float Measure(float offset,float viewport,Func<int,float> measure,TimeSpan budget){
  long start=Stopwatch.GetTimestamp();var range=layout.Visible(offset,viewport);
  float anchor=range.First<layout.Tops.Length?layout.Tops[range.First]:0;bool changed=false;
  void Row(int index){if(measured[index])return;heights[index]=Math.Max(44,measure(index));measured[index]=true;changed=true;}
  // Visible names always get their full wrapped height before drawing.
  for(int i=range.First;i<range.End;i++)Row(i);
  while(next<heights.Length){if(Stopwatch.GetElapsedTime(start)>=budget)break;Row(next++);}
  if(changed)layout.Build(heights);
  return offset+(range.First<layout.Tops.Length?layout.Tops[range.First]-anchor:0);
 }
}
