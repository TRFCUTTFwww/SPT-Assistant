using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using LocalRaidShared;
using UnityEngine;
namespace LocalSpt5Esp;
internal static class NextRaidLoot {
 internal static string Home=>Path.Combine(BepInEx.Paths.GameRootPath,"SPT_Runtime","user","mods","LocalRaidControls");
 static string FilePath=>Path.Combine(Home,"settings.json");
 static string loose="1",containers="1",valuable="1",threshold="100000",notice="";static bool enabled,categoryEnabled,loaded;static Vector2 scroll;
 static readonly Dictionary<string,string> categoryWeights=new();
 static readonly Dictionary<string,string> categoryHighValueWeights=new();
 const float CategoryRowHeight=42;
 static float nextStatus,nextHeartbeat;static string serverStatus="正在检查服务端模块…";
 internal static RaidSettings Read(){if(!File.Exists(FilePath))return new();var value=JsonSerializer.Deserialize<RaidSettings>(File.ReadAllText(FilePath))??new();value.Validate();return value;}
 // Capture the server's generation snapshot, so changing a next-raid preset mid-raid
 // cannot change the client-side natural-spawn guard in the already generated raid.
 internal static bool GeneratedNoAi(string map=""){
  string status=Path.Combine(Home,"server-status.json");if(File.Exists(status)){using var json=JsonDocument.Parse(File.ReadAllText(status));var root=json.RootElement;
   if(root.TryGetProperty("serverPid",out var pid)&&root.TryGetProperty("utc",out var written)&&ServerProcessStatus.Running(pid.GetInt32(),written.GetDateTime())&&root.TryGetProperty("map",out var location)&&(map.Length==0||string.Equals(map,location.GetString(),StringComparison.OrdinalIgnoreCase))&&root.TryGetProperty("settings",out var settings)&&settings.ValueKind==JsonValueKind.Object&&settings.TryGetProperty("NoAi",out var noAi))return noAi.GetBoolean();
  }return Read().NoAi;
 }
 internal static void Save(RaidSettings value){value.Validate();Directory.CreateDirectory(Home);if(File.Exists(FilePath))File.Copy(FilePath,FilePath+".bak",true);File.WriteAllText(FilePath+".tmp",JsonSerializer.Serialize(value,new JsonSerializerOptions{WriteIndented=true}));File.Move(FilePath+".tmp",FilePath,true);}
 static double Number(string raw)=>double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)&&double.IsFinite(value)?value:throw new ArgumentException("请填写有效数字。");
 internal static string ServerStatus {get{if(Time.unscaledTime>=nextStatus){nextStatus=Time.unscaledTime+3;serverStatus="服务端模块尚未加载，需重启服务端一次。";try{using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(Home,"server-status.json")));int pid=json.RootElement.GetProperty("serverPid").GetInt32();if(json.RootElement.GetProperty("version").GetString() is "1.4.0" or "1.4.1" or "1.5.0" or "2.3.0" or "2.3.1" or "2.3.2"&&ServerProcessStatus.Running(pid,json.RootElement.GetProperty("utc").GetDateTime())&&json.RootElement.GetProperty("ready").GetBoolean())serverStatus="服务端模块已就绪；保存后用于下一次生成。";}catch{}}return serverStatus;}}
 internal static void Tick(){if(Time.unscaledTime<nextHeartbeat)return;nextHeartbeat=Time.unscaledTime+2;try{var file=Path.Combine(BepInEx.Paths.PluginPath,"LocalSpt5ESP","runtime","raid-state.json");File.WriteAllText(file+".tmp",JsonSerializer.Serialize(new{inRaid=RaidClock.Active,utc=DateTime.UtcNow}));File.Move(file+".tmp",file,true);}catch{}}
 static void Load(){var value=Read();enabled=value.LootEnabled;loose=value.LooseMultiplier.ToString(CultureInfo.InvariantCulture);containers=value.ContainerMultiplier.ToString(CultureInfo.InvariantCulture);valuable=value.HighValueMultiplier.ToString(CultureInfo.InvariantCulture);threshold=value.ValueThreshold.ToString(CultureInfo.InvariantCulture);categoryEnabled=value.CategoryWeightsEnabled;categoryWeights.Clear();categoryHighValueWeights.Clear();foreach(string key in LootCategoryRules.Categories){categoryWeights[key]=value.CategoryWeights.GetValueOrDefault(key,1).ToString(CultureInfo.InvariantCulture);if(value.CategoryHighValueWeights.TryGetValue(key,out var high))categoryHighValueWeights[key]=high.ToString(CultureInfo.InvariantCulture);}loaded=true;}
 static void Apply(){var value=Read();bool prior=value.LootEnabled;value.LootEnabled=enabled;value.LooseMultiplier=Number(loose);value.ContainerMultiplier=Number(containers);value.HighValueMultiplier=Number(valuable);value.ValueThreshold=Number(threshold);value.CategoryWeightsEnabled=categoryEnabled;value.CategoryWeights=categoryWeights.ToDictionary(pair=>pair.Key,pair=>Number(pair.Value));value.CategoryHighValueWeights=categoryHighValueWeights.Where(pair=>!string.IsNullOrWhiteSpace(pair.Value)).ToDictionary(pair=>pair.Key,pair=>Number(pair.Value));Save(value);if(prior!=enabled)FeatureToasts.Show("下次战局物资设置",enabled);else FeatureToasts.Show("物资设置已保存 · 下次生成生效");notice=(enabled||categoryEnabled)?"已保存，下次战局生效。":"已保存。";}
 static int page;static bool noAi,noLoot,aiEnabled;static readonly System.Collections.Generic.Dictionary<string,string> factions=new();
 static void LoadAdvanced(){var value=Read();noAi=value.NoAi;noLoot=value.NoLoot;aiEnabled=value.AiEnabled;factions.Clear();foreach(string faction in RaidSpawnRules.Factions)factions[faction]=value.FactionMultipliers.GetValueOrDefault(faction,1).ToString(CultureInfo.InvariantCulture);}
 static void ApplyAdvanced(){var value=Read();value.NoAi=noAi;value.NoLoot=noLoot;value.AiEnabled=aiEnabled;value.FactionMultipliers=factions.ToDictionary(pair=>pair.Key,pair=>Number(pair.Value));Save(value);RaidSpawnControl.Configure(value.NoAi);notice="已保存；无 AI 立即生效，其余设置下次战局生效。";FeatureToasts.Show(notice);}
 static void Defaults(){if(page==0){noAi=noLoot=aiEnabled=false;foreach(string faction in RaidSpawnRules.Factions)factions[faction]="1";}else{enabled=false;categoryEnabled=false;loose=containers=valuable="1";threshold="100000";foreach(string key in LootCategoryRules.Categories)categoryWeights[key]="1";categoryHighValueWeights.Clear();}notice="已恢复本页默认值，点击保存后生效。";FeatureToasts.Show(notice);}
 internal static void Draw(Rect rect){try{if(!loaded){Load();LoadAdvanced();}}catch(Exception e){notice=e.Message;loaded=true;}float x=rect.x,y=rect.y,w=rect.width;InterfaceMenu.Label(new Rect(x,y,w,32),"战局高级设置",InterfaceMenu.Accent,21);y+=46;float tab=(w-24)/4;var labels=new[]{"战局与 AI","物资刷新","单物品权重","真实 BTC"};for(int i=0;i<labels.Length;i++)if(InterfaceMenu.Button(new Rect(x+i*(tab+8),y,tab,36),labels[i],page==i)){page=i;scroll=Vector2.zero;}y+=52;if(page is 2 or 3){var viewport=new Rect(x,y,w,Math.Max(100,rect.yMax-y));float height=Math.Max(viewport.height-1,610);scroll=GUI.BeginScrollView(viewport,scroll,new Rect(0,0,w-20,height));var panel=new Rect(0,0,w-20,height);if(page==2)ItemLootWeights.Draw(panel);else BitcoinControl.Draw(panel);GUI.EndScrollView();return;}
  float lootHeight=340+LootCategoryRules.Categories.Length*CategoryRowHeight;
  var area=new Rect(x,y,w,Math.Max(100,rect.yMax-y-142));scroll=GUI.BeginScrollView(area,scroll,new Rect(0,0,w-20,Math.Max(area.height-1,page==0?462:lootHeight)));float left=8,top=8,width=w-38;
  if(page==0){
   float col=(width-12)/2;
   if(InterfaceMenu.Button(new Rect(left,top,col,38),noAi?"无 AI 战局 · 开启":"无 AI 战局 · 关闭",noAi)){noAi=!noAi;FeatureToasts.Show("无 AI 战局："+(noAi?"开启":"关闭")+" · 待保存");}
   if(InterfaceMenu.Button(new Rect(left+col+12,top,col,38),noLoot?"无物资战局 · 开启":"无物资战局 · 关闭",noLoot)){noLoot=!noLoot;FeatureToasts.Show("无物资战局："+(noLoot?"开启":"关闭")+" · 待保存");}top+=50;

   bool wasEnabled=GUI.enabled;GUI.enabled=wasEnabled&&!noAi;if(InterfaceMenu.Button(new Rect(left,top,width,36),aiEnabled?"自定义阵营刷新比例 · 开启":"自定义阵营刷新比例 · 关闭",aiEnabled)){aiEnabled=!aiEnabled;FeatureToasts.Show("阵营刷新比例："+(aiEnabled?"开启":"关闭")+" · 待保存");}top+=48;

   GUI.enabled=wasEnabled&&!noAi&&aiEnabled;int index=0;foreach(string faction in RaidSpawnRules.Factions){float bx=left+index%2*(col+12),by=top+index/2*58;InterfaceMenu.Label(new Rect(bx,by,col-112,32),RaidSpawnRules.Name(faction),null,13);string raw=factions.GetValueOrDefault(faction,"1");factions[faction]=InterfaceMenu.Field(new Rect(bx+col-106,by,106,32),raw);index++;}GUI.enabled=wasEnabled;
  }else{

   if(InterfaceMenu.Button(new Rect(left,top,250,36),enabled?"自定义物资设置 · 开启":"自定义物资设置 · 关闭",enabled)){enabled=!enabled;FeatureToasts.Show("物资自定义："+(enabled?"开启":"关闭")+" · 待保存");}top+=50;
   void Field(string title,ref string value,string hint){InterfaceMenu.Label(new Rect(left,top,width*.45f,30),title,null,13);value=InterfaceMenu.Field(new Rect(left+width*.47f,top,140,32),value);if(hint.Length>0)InterfaceMenu.Label(new Rect(left+width*.47f+150,top,Math.Max(0,width*.53f-150),30),hint,null,11);top+=46;}
   Field("散落物刷新倍率",ref loose,"");Field("容器内物资倍率",ref containers,"");Field("高级／高价值物品概率倍率",ref valuable,"");Field("高级物品估值门槛（卢布）",ref threshold,"");
   top+=8;
   if(InterfaceMenu.Button(new Rect(left,top,270,36),categoryEnabled?"自定义物品种类概率 · 开启":"自定义物品种类概率 · 关闭",categoryEnabled)){categoryEnabled=!categoryEnabled;FeatureToasts.Show("物品种类概率："+(categoryEnabled?"开启":"关闭")+" · 待保存");}
   if(InterfaceMenu.Button(new Rect(left+282,top,140,36),"种类权重全设 1")){foreach(string key in LootCategoryRules.Categories)categoryWeights[key]="1";}
   top+=48;
   float fieldWidth=width*.3f, basicX=left+width-2*fieldWidth-16, highX=left+width-fieldWidth;
   InterfaceMenu.Label(new Rect(left,top,basicX-left-8,30),"物品种类",null,13);
   InterfaceMenu.Label(new Rect(basicX,top,fieldWidth,30),"种类权重",null,13);
   InterfaceMenu.Label(new Rect(highX,top,fieldWidth,30),"高级倍率（留空沿用全局）",null,13);
   top+=34;
   bool wasCat=GUI.enabled;GUI.enabled=wasCat&&categoryEnabled;
   foreach(string key in LootCategoryRules.Categories){
    InterfaceMenu.Label(new Rect(left,top,basicX-left-8,32),LootCategoryRules.Name(key),null,13);
    categoryWeights[key]=InterfaceMenu.Field(new Rect(basicX,top,fieldWidth,32),categoryWeights.GetValueOrDefault(key,"1"));
    categoryHighValueWeights[key]=InterfaceMenu.Field(new Rect(highX,top,fieldWidth,32),categoryHighValueWeights.GetValueOrDefault(key,""));
    top+=CategoryRowHeight;
   }
   GUI.enabled=wasCat;
  }
  GUI.EndScrollView();float bottom=rect.yMax-128;float button=(w-24)/3;if(InterfaceMenu.Button(new Rect(x,bottom,button,36),page==0?"保存 AI／战局设置":"保存到下次战局"))try{if(page==0)ApplyAdvanced();else Apply();}catch(Exception e){notice=e.Message;FeatureToasts.Show(notice);}if(InterfaceMenu.Button(new Rect(x+button+12,bottom,button,36),"重新读取"))try{Load();LoadAdvanced();notice="已读取保存值。";}catch(Exception e){notice=e.Message;}if(InterfaceMenu.Button(new Rect(x+2*(button+12),bottom,button,36),"恢复本页默认"))Defaults();InterfaceMenu.Paragraph(new Rect(x,bottom+50,w,74),notice+"\n"+ServerStatus,InterfaceMenu.Accent,12);
 }
}
