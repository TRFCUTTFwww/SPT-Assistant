using System;
using System.Globalization;
namespace LocalSpt5Esp;
internal static class TrainTimeRules {
 internal static float Parse(string hours,string minutes,string seconds){
  int Read(string raw,int maximum){if(!int.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out int n)||n<0||n>maximum)throw new ArgumentException("小时须为非负整数，分钟和秒须为 0～59 的整数。");return n;}
  double total=Read(hours,int.MaxValue)*3600d+Read(minutes,59)*60d+Read(seconds,59);return(float)total;
 }
 internal static string Clock(double value){if(!double.IsFinite(value))return "--:--:--";double seconds=Math.Ceiling(Math.Max(0,value));return $"{Math.Floor(seconds/3600):00}:{Math.Floor(seconds/60)%60:00}:{seconds%60:00}";}
}
