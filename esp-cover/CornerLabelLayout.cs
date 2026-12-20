using System;
using TMPro;
using UnityEngine;
namespace LocalSpt5Esp;

// The native corner label ignores its parent's layout group and is anchored at the bottom.
internal sealed class CornerLabelLayout {
 internal readonly TextMeshProUGUI Label;
 readonly bool rich,autoSize;
 readonly float fontSize;
 readonly TextOverflowModes overflow;
 readonly Vector2 size,position;
 float singleLineHeight;
 internal CornerLabelLayout(TextMeshProUGUI label){
  Label=label;rich=label.richText;autoSize=label.enableAutoSizing;fontSize=label.fontSize;overflow=label.overflowMode;
  size=label.rectTransform.sizeDelta;position=label.rectTransform.anchoredPosition;
 }
 internal void Prepare(){
  Label.richText=false;Label.enableAutoSizing=false;Label.fontSize=fontSize;Label.overflowMode=TextOverflowModes.Overflow;
 }
 internal void Resize(string value){
  var rect=Label.rectTransform;
  if(singleLineHeight<=0)singleLineHeight=Label.GetPreferredValues("Mg",rect.rect.width,float.PositiveInfinity).y;
  float preferred=Label.GetPreferredValues(CornerTextRules.Measure(value),rect.rect.width,float.PositiveInfinity).y;
  float extra=Math.Max(0,MathF.Ceiling(preferred-singleLineHeight));
  var targetSize=new Vector2(size.x,size.y+extra);
  var targetPosition=new Vector2(position.x,position.y+extra*rect.pivot.y);
  if(rect.sizeDelta!=targetSize)rect.sizeDelta=targetSize;
  if(rect.anchoredPosition!=targetPosition)rect.anchoredPosition=targetPosition;
  Label.ComputeMarginSize();
 }
 internal void Restore(){
  if(Label==null)return;
  Label.richText=rich;Label.enableAutoSizing=autoSize;Label.fontSize=fontSize;Label.overflowMode=overflow;
  Label.rectTransform.sizeDelta=size;Label.rectTransform.anchoredPosition=position;
  Label.ComputeMarginSize();
 }
}
