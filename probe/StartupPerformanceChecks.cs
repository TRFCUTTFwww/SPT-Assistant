using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

internal static class StartupPerformanceChecks {
 internal static void Run(string sourceRoot){
  using var core=AssemblyDefinition.ReadAssembly(Path.Combine(sourceRoot,"esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll"));
  int checks=0;
  void Check(bool value,string reason){if(!value)throw new Exception(reason);checks++;Console.WriteLine("PASS "+reason);}
  var buffs=core.MainModule.Types.Single(t=>t.Name=="CharacterBuffs");
  MethodReference[] Calls(MethodDefinition method)=>method.HasBody?method.Body.Instructions.Select(i=>i.Operand).OfType<MethodReference>().ToArray():Array.Empty<MethodReference>();
  HashSet<MethodDefinition> Reachable(params string[] names){
   var found=new HashSet<MethodDefinition>();
   void Visit(MethodDefinition method){if(!found.Add(method))return;foreach(var call in Calls(method))if(call.DeclaringType.FullName==buffs.FullName){var target=buffs.Methods.FirstOrDefault(m=>m.FullName==call.FullName);if(target!=null)Visit(target);}}
   foreach(var name in names)Visit(buffs.Methods.Single(m=>m.Name==name));return found;
  }
  var readers=Reachable("ReadAiHud","Scan","PresetName");
  var readerCalls=readers.SelectMany(Calls).ToArray();
  Check(!readers.Any(m=>m.Name=="LoadNames")&&!readerCalls.Any(m=>m.DeclaringType.Namespace.StartsWith("System.IO",StringComparison.Ordinal)||m.DeclaringType.FullName=="System.Threading.Monitor"),"AI HUD and Buff editor never read template files or wait on the name loader");
  var loading=Reachable("PrepareNames");
  var loadCalls=loading.SelectMany(Calls).ToArray();
  Check(!loadCalls.Any(m=>m.DeclaringType.Namespace.StartsWith("UnityEngine",StringComparison.Ordinal)||m.DeclaringType.Name=="Plugin"),"background name loading and failure handling do not access Unity or an uninitialized plugin");
  Check(loadCalls.Any(m=>m.DeclaringType.Name=="Volatile"&&m.Name=="Write")&&readerCalls.Any(m=>m.DeclaringType.Name=="Volatile"&&m.Name=="Read"),"name loading publishes a complete snapshot to concurrent UI readers");
  var runtime=core.MainModule.Types.Single(t=>t.Name=="RuntimeModule");
  Check(Calls(runtime.Methods.Single(m=>m.Name=="PrepareInBackground")).Any(m=>m.DeclaringType.Name=="CharacterBuffs"&&m.Name=="PrepareNames"),"the host prepares stimulator names before activating the core");
  var config=core.MainModule.Types.Single(t=>t.Name=="CnConfig");
  var initializer=config.Methods.Single(m=>m.IsConstructor&&m.IsStatic);
  var strings=initializer.Body.Instructions.Select(i=>i.Operand).OfType<string>().ToArray();
  string[] labels={"玩家无敌（不保护 AI）","敌人忽略（AI 不攻击你）","人物阵营轮廓上色","无限火箭筒连发","命中与击杀伤害提示","尸体定位显示","局内存活人数统计","撤离点标记与状态窗","地图过图点标记","全屏夜视增强","免钥匙破门与强制开门","撤离窗显示 BTR 动态","自身血量与水能常驻窗","体力与移动增强","弹夹子弹信息窗","准星弹道与护甲分析","AI 仇恨与锁定追踪"};
  Check(labels.All(strings.Contains),"the deployed config contains all 17 explicit legacy toggle names");
  Console.WriteLine($"Passed {checks} startup performance checks.");
 }
}
