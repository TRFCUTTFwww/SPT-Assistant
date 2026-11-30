namespace LocalSpt5Esp;
// The shared router only needs its optional diagnostic sink in this server test host.
internal sealed class Plugin {
 internal static Plugin? Self=>null;
 internal Sink Log{get;}=new();
 internal sealed class Sink {internal void LogWarning(string message)=>System.Console.Error.WriteLine(message);}
}