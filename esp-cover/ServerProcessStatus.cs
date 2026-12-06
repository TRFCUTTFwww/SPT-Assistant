using System.Diagnostics;
namespace LocalSpt5Esp;

internal static class ServerProcessStatus {
 internal static bool Running(int pid,DateTime writtenUtc){
  if(pid<=0||writtenUtc==default)return false;
  try{
   using var process=Process.GetProcessById(pid);
   return !process.HasExited&&Host(process.ProcessName)&&process.StartTime.ToUniversalTime()<=writtenUtc.ToUniversalTime();
  }catch{return false;}
 }
 internal static bool Host(string name)=>name.Equals("SPT.Server",StringComparison.OrdinalIgnoreCase)||name.Equals("dotnet",StringComparison.OrdinalIgnoreCase);
}
