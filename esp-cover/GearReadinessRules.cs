namespace LocalSpt5Esp;

internal static class GearReadinessRules {
 internal enum Advice { None,Repair,Replace }
 internal static Advice Merge(Advice left,Advice right)=>left>right?left:right;
 internal static Advice Evaluate(double current,double maximum,double standard,double warningPercent,double replacePercent){
  if(!double.IsFinite(current)||!double.IsFinite(maximum)||!double.IsFinite(standard)||current<0||maximum<0||standard<=0||!double.IsFinite(warningPercent)||!double.IsFinite(replacePercent)||warningPercent<0||warningPercent>100||replacePercent<0||replacePercent>100)return Advice.None;
  double epsilon=Math.Max(.0001,standard*.000001);
  // Invalid and boosted item instances do not generate a misleading warning.
  if(current>standard+epsilon||maximum>standard+epsilon||current>maximum+epsilon)return Advice.None;
  if(maximum/standard*100<replacePercent||maximum==0)return Advice.Replace;
  if(current/standard*100<warningPercent||current/maximum*100<warningPercent)return Advice.Repair;
  return Advice.None;
 }
 internal static bool Preparing(string phase)=>phase is "SelectLocation" or "KeyAccess" or "MapPoints" or "MatchMakerAccept" or "Insurance" or "TimeHasCome" or "OfflineRaid" or "FinalCountdown";
 internal static bool Active(bool previous,string phase,bool started)=>!started&&(Preparing(phase)||previous&&phase is "None" or "BattleUI");
}
