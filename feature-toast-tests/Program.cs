using System.Reflection;
using BepInEx.Configuration;
using LocalSpt5Esp;
using Mono.Cecil;

int checks = 0;
void Check(bool condition, string text) { if (!condition) throw new Exception(text); checks++; Console.WriteLine("PASS " + text); }
Array Pending() {
 var queue = typeof(FeatureToasts).GetField("pending", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
 return (Array)queue.GetType().GetMethod("ToArray")!.Invoke(queue, null)!;
}
string Message(int index) { var value = Pending().GetValue(index)!; return (string)value.GetType().GetProperty("Text")!.GetValue(value)!; }
string home = Path.Combine(Path.GetTempPath(), "spt-feature-toast-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(home);
try {
 string path = Path.Combine(home, "saved.cfg");
 File.WriteAllText(path, "[53. 击杀特效]\nConfirmed firearm kill effects = false\nKill center marker = false\n\n[72. 事件通知]\nEnabled = false\n");
 var config = new ConfigFile(path, false) { SaveOnConfigSet = false };
 int restoreEvents = 0;
 config.SettingChanged += (_, _) => restoreEvents++;
 // Use the real BepInEx config parser to reproduce stored false values overriding true defaults.
 var effect = config.Bind("53. 击杀特效", "Confirmed firearm kill effects", true);
 var center = config.Bind("53. 击杀特效", "Kill center marker", true);
 var raids = config.Bind("72. 事件通知", "Enabled", true);
 Check(!effect.Value && !center.Value && !raids.Value && restoreEvents >= 3, "saved startup values emit BepInEx change events");
 FeatureToasts.Initialize(new Plugin(config));
 Check(Pending().Length == 0, "saved startup values stay silent when notifications start after initialization");
 effect.Value = true;
 Check(Pending().Length == 1 && Message(0) == "Confirmed firearm kill effects · 已开启", "manual enable produces one notification");
 FeatureToasts.Initialize(new Plugin(config));
 center.Value = true;
 Check(Pending().Length == 2, "repeated initialization retains only one subscription");
 var other = new ConfigFile(Path.Combine(home, "other.cfg"), false) { SaveOnConfigSet = false };
 var otherEntry = other.Bind("53. 击杀特效", "Confirmed firearm kill effects", false);
 FeatureToasts.Initialize(new Plugin(other));
 effect.Value = false;
 Check(Pending().Length == 2, "switching config detaches the old subscription");
 otherEntry.Value = true;
 otherEntry.Value = false;
 Check(Pending().Length == 4 && Message(3).EndsWith("已关闭"), "manual disable still notifies on the current config");
 FeatureToasts.Shutdown();
 otherEntry.Value = true;
 Check(Pending().Length == 0, "shutdown clears queued notices and detaches the listener");
 FeatureToasts.Initialize(new Plugin(config));
 center.Value = false;
 Check(Pending().Length == 1, "reload can subscribe again without duplicate notices");
 raids.Value = true;
 Check(Pending().Length == 2 && Message(1) == "事件通知 · 已开启", "generic Enabled key falls back to section heading instead of bare Enabled/启用");
 var generic= config.Bind("99. 任务跟踪", "Show",false,new ConfigDescription("",null,new CnConfig.ConfigurationManagerAttributes{DispName="显示"}));
 generic.Value=true;
 Check(Message(2)=="任务跟踪 · 已开启","generic Chinese display name falls back to its feature heading");
 var named=config.Bind("99. 任务跟踪","Enabled",false,new ConfigDescription("",null,new CnConfig.ConfigurationManagerAttributes{DispName="追踪任务所需物资"}));
 named.Value=true;
 Check(Message(3)=="追踪任务所需物资 · 已开启","specific display name is retained even when the config key is generic");
 var amount=config.Bind("99. 任务跟踪","Maximum",1);amount.Value=2;
 Check(Pending().Length==4,"numeric settings do not produce toggle notifications");
 UnityCompat.Depth=17;UnityEngine.GUI.enabled=false;
 FeatureToasts.Draw();
 Check(Pending().Length==0&&InterfaceMenu.Drawn.Count==4&&InterfaceMenu.Drawn.Contains("Kill center marker · 已关闭"),"disabled modal controls do not defer queued failure messages");
 Check(UnityCompat.Depth==17&&!UnityEngine.GUI.enabled,"toast drawing restores the dialog depth and enabled state");
 InterfaceMenu.FailDraw=true;
 try{FeatureToasts.Draw();}catch(InvalidOperationException){}
 Check(UnityCompat.Depth==17&&!UnityEngine.GUI.enabled,"failed rendering also restores the caller GUI state");
 InterfaceMenu.FailDraw=false;DirectorStage.ModNotifications=false;FeatureToasts.Show("hidden");FeatureToasts.Draw();
 Check(Pending().Length==0&&InterfaceMenu.Drawn.Count==4,"disabled notifications still clear pending messages");
 DirectorStage.ModNotifications=true;
 using var core = AssemblyDefinition.ReadAssembly(args[0]);
 var runtime = core.MainModule.Types.Single(t => t.Name == "RuntimeModule");
 var gui=runtime.Methods.Single(m=>m.Name=="OnGUI");
 var toastCalls=gui.Body.Instructions.Where(i=>i.Operand is MethodReference m&&m.DeclaringType.Name=="FeatureToasts"&&m.Name=="Draw").ToArray();
 Check(toastCalls.Length==1&&gui.Body.ExceptionHandlers.Any(h=>h.HandlerType==Mono.Cecil.Cil.ExceptionHandlerType.Finally&&toastCalls[0].Offset>=h.HandlerStart.Offset&&toastCalls[0].Offset<h.HandlerEnd.Offset),"compiled UI draws notifications in finally, including every modal early return");
 var iterator = runtime.NestedTypes.Single(t => t.Name.StartsWith("<RawInitializeSteps>"));
 var move = iterator.Methods.Single(m => m.Name == "MoveNext");
 string[] calls = move.Body.Instructions.Where(i => i.OpCode.Code == Mono.Cecil.Cil.Code.Ldftn).Select(i => (MethodReference)i.Operand)
  .SelectMany(m => m.Name.StartsWith("<RawInitializeSteps>")
   ? m.Resolve().Body.Instructions.Select(i => i.Operand).OfType<MethodReference>() : new[] { m })
  .Select(m => m.DeclaringType.Name + "." + m.Name).ToArray();
 int subscribe = Array.IndexOf(calls, "FeatureToasts.Initialize");
 string[] before = { "KillEffects.Initialize", "RaidNotifications.Initialize", "I18n.Initialize", "Overlay..ctor" };
 Check(before.All(name => Array.IndexOf(calls, name) >= 0 && subscribe > Array.IndexOf(calls, name)), "compiled startup subscribes only after late config bindings and overlay construction");
 var kill = core.MainModule.Types.Single(t => t.Name == "KillEffects").Methods.Single(m => m.Name == "Initialize");
 var instructions = kill.Body.Instructions;
 foreach (string name in new[] { "枪械击杀特效", "准星击杀反馈" }) {
  var index = Enumerable.Range(0, instructions.Count).Single(i => instructions[i].Operand as string == name);
  Check(instructions[index + 1].OpCode.Code == Mono.Cecil.Cil.Code.Ldc_I4_0, "compiled default is off: " + name);
 }
 FeatureToasts.Shutdown();
 var noclipConfig=new ConfigFile(Path.Combine(home,"noclip.cfg"),false){SaveOnConfigSet=false};
 var noclip=noclipConfig.Bind("20. Movement","Noclip",false,new ConfigDescription("",null,new CnConfig.ConfigurationManagerAttributes{DispName="Noclip 穿墙飞行"}));
 FeatureToasts.Initialize(new Plugin(noclipConfig));
 noclip.Value=true;noclip.Value=false;
 Check(Pending().Length==2&&Message(0)=="Noclip 穿墙飞行 · 已开启"&&Message(1)=="Noclip 穿墙飞行 · 已关闭","noclip configuration emits exactly one notice for each enable and disable");
 Console.WriteLine($"Passed {checks} feature notification checks.");
} finally { FeatureToasts.Shutdown(); Directory.Delete(home, true); }
