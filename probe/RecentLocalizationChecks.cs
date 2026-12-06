using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using LocalSpt5Esp;
internal static class RecentLocalizationChecks {
 internal static void Run(string sourceRoot){
  Dictionary<string,string> Read(string name)=>JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(sourceRoot,"esp-cover/Locales/"+name)))!;
  var catalog=new LocalizationCatalog(Read("en.json"),Read("en-formats.json"),JsonSerializer.Deserialize<Dictionary<string,int[]>>(File.ReadAllText(Path.Combine(sourceRoot,"esp-cover/Locales/en-verbatim.json"))));
  var samples=new[]{
   "物品池","随机类型","生成规则","整柜预设","生成预览","预览当前分区","预览全部分区（各自配置）","应用本次预览结果","取消预览","重新抽取本次范围","随机抽取次数","随机部分为空的概率（%）","使用随机类型物资池","高级／稀有概率（%）","随机类型每次最少件数","随机类型每次最多件数","新生成物品标记为战局中找到","保留全部原物品，只补充空位","保护玩家主动放回的物品","保存／覆盖同名整柜预设","载入整柜预设","删除此物资预设","✓ 必出物品（仍受容量限制）","○ 随机候选","必出项不参与随机权重","占格","容器库存已改变，请重新预览后操作。","物资配置已修改，请重新预览。","预览后原库存发生变化，请重新预览。","重刷后的物品已改变或被转移，无法恢复此次库存。","已加入 8 件；容量或兼容性不足 2 件。","普通候选 300 · 高级候选 60","正在生成预览 2/4 · 18",
   "当前分区抽取","每个分区分别保存物品、抽取次数、概率与战局标记；分区按从上到下、从左到右排序。","当前为 0 次：生成当前分区会清空其中的物资。","清空当前分区","只生成当前分区","当前配置复制到全部分区","没有可编辑的容器分区。",
   "已选 2 个容器，共 8 个分区；可分别配置与生成。","当前分区 · 3 种物品 · 抽取 12 次 · Found in raid","按各自配置生成全部 8 个分区","分区 4","容器 2 · 分区 3",
   "大于","大于等于","小于","小于等于","等于","不等于","不包含",
   "基础设置","类别名单","物品名单","按类别快捷设置白名单或黑名单，点击已选按钮可取消。修改立即保存，黑名单优先。","有未保存修改 · 切页保留草稿","属性规则修改后需点击保存","尚无属性规则，点击上方按钮添加。",
   "自动拾取：设为白名单","自动拾取：设为黑名单","自动拾取：从物品名单删除","已将该种物品加入自动拾取白名单。","已将该种物品加入自动拾取黑名单。","已将该种物品从自动拾取物品名单删除；类别、属性及价值规则仍适用。","物品类型尚未就绪。",
   "无限注射器","无限食品与饮料","仅本地玩家使用的注射器不消耗剩余使用量；食品与饮料由独立开关控制。","仅本地玩家使用的食品与饮料不消耗剩余使用量；保留正常进食、饮用效果，独立于无限注射器。",
   "狗牌","狗牌等级","狗牌阵营","容器与尸体自动拾取","打开容器或尸体自动拾取","请选择有效的狗牌阵营（USEC / BEAR / SCAV）。","打开容器或尸体后，自动拾取符合规则的可见物品；包内物品等待搜索完成。","等待尸体可见物品；包内物品搜索完成后继续拾取…","已停止本次自动拾取；重新打开容器或尸体可再次执行。",
   "保留与清理","本页全选","清空选择","删除所选","跨页已选 26 场","保留全部","保留最近场数","保留最近天数","保留场数","保留天数","结算后自动清理：开启","结算后自动清理：关闭","保存保留范围","预览范围清理","仅压缩数据库","确认删除并压缩","取消删除","已取消删除。","已删除 26 场战局记录。","数据库已压缩。","待删除 26 场记录，记录内容约 5.72 MiB。确认后删除并压缩数据库，实际释放空间以压缩结果为准。","所有角色共用数据库：15.00 MiB · WAL：0.00 MiB · 可回收页：2.00 MiB",
   "历史战局","战局列表","入场装备","带出与保留","新增物品","击杀名单","成功撤离","进行中／未结算","每秒自动同步 O 键时间","保存并立即刷新","动态 JavaScript · 开启","已更新 · 00:04:20","执行失败，保留上次文字：请使用 return 返回要显示的文字。","日志与诊断","调试","部位血量","像素剑","右键菜单","⚠ 调试专用 · 错误保护测试","物理警告调用栈采集","热更新失败与回退（受控模拟）","行动前设置地图游戏时刻","已停用 · 启用","列车已到站 · 发车倒计时 00:03:20","到站倒计时 00:01:10 · 发车倒计时 00:05:00","到站倒计时已设为 00:01:00；原停站时长保持 00:04:00。","发车倒计时已设为 00:02:00。","日志已导出：D:/logs/test.zip","✓  暂停／恢复活动","○  删除所有武器","已同步 3 项制作，可前往领取。","当前地图匹配 2 / 5 个地点目标；其他目标可能位于别的地图，或没有原生坐标。",
   "清除 BTR 对玩家的敌对状态","BTR 始终友好（忽略误伤）","已清除 BTR 对玩家的敌对状态。",
   "动态颜色变化","变色 · 关","彩虹渐变","双色渐变","呼吸脉冲","变色速度","精确速度","着色方式 · 纯色剪影（适合黑线稿）","着色方式 · 原图叠色（保留明暗）",
   "在此格添加物品…","在此格用 JSON 添加…","粘贴剪贴板 JSON 到此格","目录选择添加","JSON / 预设添加","空格位 (2, 4)","在格位 (2, 4) 添加物品","已向格位 (2, 4) 添加 3 件物品。","展开完整文本","整树带钩","整树满耐久"
  };
  foreach(string source in samples){string text=catalog.Text(source);if(text==source||text.Any(c=>c is >= '\u3400' and <= '\u9fff'))throw new Exception("Untranslated recent UI: "+source+" => "+text);}
  if(catalog.Text("物资预设：开启 · 4 个分区")!="Loot preset: 开启 · 4 compartments")throw new Exception("Loot preset names were translated");
  if(catalog.Text("当前显示：开启")!="Current text: 开启")throw new Exception("User script text was translated");
  string preview=catalog.Text("来源：开启 → 当前角色：取消\n还原后 PMC 物品总数：42。还原将替换所选类别，执行前自动备份当前存档。");
  if(!preview.StartsWith("Source: 开启 → Current character: 取消\nPMC items after restore: 42."))throw new Exception("Backup preview translated character names or lost counts");
  if(catalog.Text("BTR 站点 · 搜索")!="BTR stop · 搜索"||catalog.Text("已添加武器：开启")!="Added weapon: 开启")throw new Exception("Named arguments were translated");
  const string build="20261120-155930.1303744Z";
  var additions=new Dictionary<string,string>{
   ["开发版 "+build]="Dev "+build,
   ["开发版本 "+build]="Development build "+build,
   ["统计：4 场 · 撤离 3（75%）· 累计击杀 10"]="Raids: 4 · Extractions: 3 (75%) · Kills: 10",
   ["估值：入场 ₽2,000 · 带出 ₽3,500 · 新增 ₽1,500"]="Estimated value: Starting ₽2,000 · Extracted ₽3,500 · Gained ₽1,500",
   ["门正在交互或被封锁，请等待后重试。"]="The door is in use or blocked. Wait and try again.",
   ["测试成功 · 15 ms · 12:00:01.234"]="Test passed · 15 ms · 12:00:01.234",
   ["已载入预设：开启"]="Preset loaded: 开启",
   ["所有文件"]="All files",
   ["JSON 编辑"]="JSON editor",
   ["准星测距悬浮窗"]="Crosshair rangefinder",
   ["物品树 JSON 必须是数组。"]="Item tree JSON must be an array.",
   ["不能在此添加或删除物品。"]="Items cannot be added or removed here.",
   ["物品树包含重复编号或循环引用。"]="The item tree contains duplicate IDs or a cycle.",
   ["存档 JSON 编辑器 · 开启 · 803 KB · 修订 A1B2C3D4"]="Profile JSON editor · 开启 · 803 KB · Rev A1B2C3D4",
   ["层级（数值越大越靠前）"]="Layer (higher values appear in front)",
   ["置顶（允许覆盖原生 Tab 页面）"]="Pin above the native Tab screen",
   ["自动分类放入随身收纳包"]="Automatically place loot in carried cases",
   ["入场前装备耐久提醒"]="Pre-raid equipment condition reminder",
   ["6B13 armor 耐久偏低，建议修复。"]="Low durability: 6B13 armor. Repair recommended.",
   ["6B13 armor 耐久损耗较大，建议更换。"]="Worn equipment: 6B13 armor. Replacement recommended.",
   ["60 / 100 · 标准 100 · Repair recommended"]="60 / 100 · Standard 100 · Repair recommended",
   ["市场规则"]="Market rules",
   ["全物品解禁"]="Unban all items",
   ["解除等级限制"]="Remove level locks",
   ["跳蚤购买带战局勾"]="Found-in-raid purchases",
   ["纯卢布市场"]="Rouble-only market",
   ["屏蔽以物易物单"]="Hide barter offers",
   ["直购到背包"]="Buy to bag",
   ["商人最高：Therapist ₽42,500  |  税后净得：₽51,200（+₽8,700）"]="Best trader: Therapist ₽42,500  |  Flea net: ₽51,200 (+₽8,700)",
   ["已直购到背包：M995 ×60（-₽48,000）"]="Bought to bag: M995 ×60 (-₽48,000)"
  };
  foreach(var pair in additions)if(catalog.Text(pair.Key)!=pair.Value)throw new Exception("Incorrect translation: "+pair.Key);
  Console.WriteLine("PASS recent panel English, train/status formats, checked actions and verbatim backup/stop/item names");
 }
}
