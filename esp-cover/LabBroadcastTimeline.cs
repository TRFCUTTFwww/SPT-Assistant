using System;
using System.Collections.Generic;
namespace LocalSpt5Esp;

// The original Labs announcer assembles a sentence from separately queued clips.
// Keep the text together while following the audio queue's actual DSP schedule.
internal sealed class LabBroadcastTimeline {
 internal readonly record struct Caption(long Speaker,string Chinese,string English,double Until);
 readonly record struct Scheduled(long Speaker,string Clip,double Start,double End,long Order);
 readonly List<Scheduled> pending=new();
 enum Message { Sector,SecurityProceed,UnauthorizedAction }
 readonly Dictionary<long,(Message Kind,string Sector,double Until)> sentences=new();
 long order;
 internal int PendingCount=>pending.Count;
 internal static bool IsLaboratory(string? location)=>location is "laboratory" or "laboratory_dark" or "laboratory_event";
 internal static bool Recognizes(string? clip)=>clip is "announcer_composite_1_security" or "announcer_composite_1_security3" or "announcer_composite_2_B" or "announcer_composite_2_G" or "announcer_composite_2_Y" or "announcer_composite_3_11" or "announcer_elevators_O" or "announcer_elevators_R";
 internal void Schedule(long speaker,string clip,double start,double duration){
  if(!Recognizes(clip)||!double.IsFinite(start)||!double.IsFinite(duration)||duration<=0||!double.IsFinite(start+duration))return;
  var item=new Scheduled(speaker,clip,start,start+duration,order++);
  int index=pending.BinarySearch(item,ScheduleComparer.Instance);pending.Insert(index<0?~index:index,item);
 }
 sealed class ScheduleComparer:IComparer<Scheduled> {
  internal static readonly ScheduleComparer Instance=new();
  public int Compare(Scheduled a,Scheduled b){int result=a.Start.CompareTo(b.Start);return result!=0?result:a.Order.CompareTo(b.Order);}
 }
 internal bool TryRead(double now,out Caption caption){
  caption=default;bool found=false;int count=0;
  while(count<pending.Count&&pending[count].Start<=now){
   var item=pending[count++];var text=Compose(item);
   // Extra reading time makes the short sector/number clips legible. The next
   // audio segment replaces the text immediately, without delaying the audio.
   if(now>=item.End+2)continue;
   caption=new(item.Speaker,text.Chinese,text.English,item.End+2);found=true;
  }
  if(count>0)pending.RemoveRange(0,count);
  return found;
 }
 (string Chinese,string English) Compose(Scheduled item){
  if(item.Clip is "announcer_elevators_O" or "announcer_elevators_R"){
   sentences.Remove(item.Speaker);string elevatorSector=item.Clip=="announcer_elevators_O"?"O":"R";
   return ($"全体工作人员注意！{elevatorSector} 区电梯已投入运行。",$"Attention to all personnel! Sector {elevatorSector} elevators are now activated.");
  }
  Message kind;string sector;
  if(item.Clip=="announcer_composite_1_security"){
   kind=Message.SecurityProceed;sector="";
  }else if(item.Clip=="announcer_composite_1_security3"){
   kind=Message.UnauthorizedAction;sector="";
  }else{
   bool continuing=sentences.TryGetValue(item.Speaker,out var previous)&&item.Start<=previous.Until;
   kind=continuing?previous.Kind:Message.Sector;
   sector=item.Clip switch{"announcer_composite_2_B"=>"B","announcer_composite_2_G"=>"G","announcer_composite_2_Y"=>"Y",_=>continuing&&previous.Sector.Length>0?previous.Sector+"-11":"11"};
  }
  sentences[item.Speaker]=(kind,sector,item.End+2);
  // Russian transcript and community English translation: https://www.youtube.com/watch?v=fM5qhDhfluk
  return kind switch {
   Message.SecurityProceed=>sector.Length==0
    ?("注意！请设施安保人员前往指定区域：","Attention! Complex security proceed to sector")
    :($"注意！请设施安保人员前往 {sector} 区。",$"Attention! Complex security proceed to sector {sector}."),
   Message.UnauthorizedAction=>sector.Length==0
    ?("安保人员注意！发生未经授权的操作，区域：","Security be advised! Unauthorized action in sector")
    :($"安保人员注意！{sector} 区发生未经授权的操作。",$"Security be advised! Unauthorized action in sector {sector}."),
   _=>($"区域：{sector}",$"Sector: {sector}")
  };
 }
 internal void Cancel(long speaker){pending.RemoveAll(item=>item.Speaker==speaker);sentences.Remove(speaker);}
 internal void Clear(){pending.Clear();sentences.Clear();order=0;}
}
