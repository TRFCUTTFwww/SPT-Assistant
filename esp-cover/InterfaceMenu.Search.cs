using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class InterfaceMenu {
 sealed record SearchItem(string Section,string Page,string Title,string Terms,ConfigEntryBase? Entry=null,bool Scav=false);
 static string globalQuery="",cachedQuery="";
 static bool cachedEnglish;
 static SearchItem[]? searchIndex;
 static SearchItem[] searchResults=Array.Empty<SearchItem>();
 static Vector2 searchScroll;
 static void ResetGlobalSearch(){searchIndex=null;searchResults=Array.Empty<SearchItem>();globalQuery=cachedQuery="";searchScroll=Vector2.zero;visibleEntries=null;}
 static string Bilingual(params string[] values)=>string.Join(" ",values.SelectMany(value=>new[]{value,I18n.EnglishText(value)}));
 static void BuildSearchIndex(){
  var items=new List<SearchItem>();
  foreach(string section in MenuSections.Names)foreach(string page in MenuSections.Pages(section)){
   string extra=(section,page) switch{
    ("镜头与画面","声音可视化")=>"脚步 枪声 音源 方向 颜色 距离 footsteps gunshots sound direction color distance",
    ("镜头与画面","夜视")=>"全屏 开镜 镜内 光源 屏蔽 自定义 颜色 噪点 Nw11 绿 蓝 Nw11昼 night vision optic ADS green blue day gain contrast",
    ("镜头与画面","渲染")=>"黑暗 补光 反色 颜色反转 曝光 伽马 亮度 对比度 色温 色调 饱和度 暗部 黑场 白场 RGB rendering fill light inversion exposure gamma brightness contrast temperature saturation shadows",
    ("战局与物资","时间与环境")=>"季节 夏 秋 深秋 冬 早春 春 season summer autumn winter spring time weather",
    ("镜头与画面","瞄准镜贴纸")=>"倍镜 贴纸 图片 倍率 变倍 测距 归零 optic scope sticker image zoom rangefinder zeroing",
    ("趣味功能","像素剑")=>"格挡 子弹 减伤 大小 AllTheModium sword blocking bullets damage reduction size",
    ("趣味功能","ProjectE")=>"转换桌 EMC 卢布 暗物质 红物质 拳剑 MC 生命 饱食度 水分 经验 等级 快捷栏 transmutation minecraft HUD hotbar",
    ("杂项",_)=>MiscPanel.SearchTerms,
    ("服务端","配置参数")=>"保险 投保 回保 藏身处 制作 修理 交易 跳蚤 市场 insurance hideout crafting repair trading flea",
    ("服务端","业力与信誉")=>"Fence 声望 好感 信誉 业力 reputation standing karma",
    ("服务端","JSON 编辑")=>"配置 文件 字段 说明 手雷 AI 数据库 搜索 JSON config database grenade field editor",
    ("数据","子弹")=>"弹头 弹药 口径 等级 伤害 穿甲 穿透 跳弹 全局 玩家 AI bullet ammunition caliber damage penetration ricochet",
    ("数据","角色管理")=>"藏身处 等级 经验 名称 阵营 一键解锁全地图 一键商人99好感 一键藏身处满级 hideout level experience profile unlock maps traders standing max",
    ("数据","JSON 编辑")=>"存档 JSON 编辑器 字段 说明 路径 树 节点 导入 导出 修改 profile json editor field schema tree node import export",
    ("战局与物资","本局物资")=>"仓库 战局仓库 stash inventory loot",
    ("战局与物资","结算经验")=>"战后 经验 等级 结算 修改 保存 PMC Scav raid settlement earned experience XP level",
    ("载具与空投","BTR 控制")=>"下一站 设置下一站 立即发车 停留 路线 免费 物品转移 秒转移 叫车 扩展 转移仓 destination next stop route departure free delivery call expanded container",
    ("剧情","等待时间")=>"跳过 支线 主线 商人任务 冷却 skip quest wait cooldown",
    (MenuSections.Personalization,"主题与布局")=>"界面布局 主题 配色 字体 缩放 透明度 图片 theme appearance layout font scale opacity pictures",
    (MenuSections.Personalization,"匹配文字")=>"PVE 区域 选图 保险 准备 开始 顶部 加载 进度条 阶段 十秒 倒计时 自定义 matchmaking preparation map selection progress stage countdown text",
    (MenuSections.Personalization,"左下角文字")=>"版本号 自定义 左下角 文字 corner version custom text",
    (MenuSections.Personalization,"JavaScript")=>"动态 左下角 版本文字 脚本 显示表达式 变量 联网 API HTTP JavaScript corner version script expression",
    _=>""
   };
   items.Add(new(section,page,page,Bilingual(section,MenuSections.DisplayName(section),page,MenuSections.Subtitle(section),extra)));
  }
  items.Add(new("数据","角色管理","Scav 装备",Bilingual("Scav 装备","近战武器 弹挂 胸挂 背包 内容物 装备修改 安全箱 scav equipment melee rig backpack contents secure container"),Scav:true));
  foreach(var pair in config){
   var entry=pair.Value;if(PlayerEspSecondary(entry))continue;var attributes=Metadata(entry);var source=attributes!=null?I18n.Source(attributes):(entry.Definition.Key,entry.Definition.Section,entry.Description.Description);
   string section=MenuSections.Group(entry.Definition.Section,entry.Definition.Key);string page=MenuSections.Pages(section).FirstOrDefault(candidate=>MenuSections.OnPage(section,candidate,entry.Definition.Section,entry.Definition.Key))??MenuSections.Pages(section)[0];
   if(MenuSections.PersonalizationPage(entry.Definition.Section,entry.Definition.Key) is {} personalPage){section=MenuSections.Personalization;page=personalPage;}
   if(entry.Definition.Section=="24. Interface"&&entry.Definition.Key=="Cycle profile shortcut")page="配置方案";
   items.Add(new(section,page,source.Item1,Bilingual(source.Item1,source.Item2,source.Item3,entry.Definition.Section,entry.Definition.Key,section,page),entry));
  }
  searchIndex=items.ToArray();cachedEnglish=I18n.English;cachedQuery="";
 }
 static void FindGlobalResults(){
  if(searchIndex==null||cachedEnglish!=I18n.English)BuildSearchIndex();
  string query=globalQuery.Trim();if(query==cachedQuery)return;cachedQuery=query;
  var terms=MenuSearchRules.Terms(query);searchResults=searchIndex!.Where(item=>MenuSearchRules.Matches(terms,item.Terms)).OrderBy(item=>item.Entry!=null).ThenByDescending(item=>item.Title.Equals(query,StringComparison.OrdinalIgnoreCase)).ToArray();
 }
 static void DrawGlobalSearchBar(ref Rect content){
  Label(new Rect(content.x,content.y,76,32),"全局搜索",Accent,13);
  string next=Field(new Rect(content.x+84,content.y,Math.Max(40,content.width-158),32),globalQuery);
  if(next!=globalQuery){globalQuery=next;searchScroll=Vector2.zero;capture=null;}
  if(globalQuery.Length==0)Label(new Rect(content.x+96,content.y,Math.Max(20,content.width-182),32),"搜索全部功能、说明或页面…",Color.Lerp(Text,Background,.55f),12);
  if(Button(new Rect(content.xMax-66,content.y,66,32),"清空")){globalQuery="";capture=null;UnityCompat.FocusControl(null);}
  content.y+=46;content.height-=46;
 }
 static void DrawGlobalResults(Rect content){
  FindGlobalResults();Label(new Rect(content.x,content.y,content.width,28),$"全局搜索 · {searchResults.Length} 项结果",Accent,16);
  var view=new Rect(content.x,content.y+38,content.width,Math.Max(30,content.height-38));int columns=view.width>=760?2:1;float width=(view.width-24-12*(columns-1))/columns;const float rowHeight=136;
  var playerEsp=searchResults.FirstOrDefault(item=>item.Entry!=null&&PlayerEspPrimary(item.Entry));
  var grid=searchResults.Where(item=>item!=playerEsp).ToArray();float top=playerEsp!=null?PlayerEspHeight(view.width-28)+12:0;
  searchScroll=GUI.BeginScrollView(view,searchScroll,new Rect(0,0,view.width-20,Math.Max(view.height-1,top+MathF.Ceiling(grid.Length/(float)columns)*rowHeight)));
  if(playerEsp?.Entry!=null)DrawPlayerEspViews(playerEsp.Entry,new Rect(4,0,view.width-28,top-12));
  SearchItem? navigate=null;
  if(searchResults.Length==0)Paragraph(new Rect(8,8,view.width-36,70),"没有匹配的功能。试试更短的关键词，或清空搜索返回当前页面。",null,13);
  int first=Math.Max(0,(int)(Math.Max(0,searchScroll.y-top)/rowHeight)*columns-columns),last=Math.Min(grid.Length,((int)(Math.Max(0,searchScroll.y+view.height-top)/rowHeight)+2)*columns);
  for(int i=first;i<last;i++){
   var item=grid[i];var rect=new Rect(4+i%columns*(width+12),top+i/columns*rowHeight,width,124);
   if(item.Entry!=null){DrawEntry(item.Entry,new Rect(rect.x,rect.y,rect.width,92));Label(new Rect(rect.x+8,rect.y+96,rect.width-16,24),MenuSections.DisplayName(item.Section)+" / "+I18n.Text(Category(item.Entry)),Color.Lerp(Text,Background,.4f),11);}
   else if(WrappedButton(rect,I18n.Text(item.Title)+"\n"+I18n.Text(MenuSections.DisplayName(item.Section))+" / "+I18n.Text(item.Page)+"  ›"))navigate=item;
  }
  GUI.EndScrollView();if(navigate!=null){if(navigate.Scav)ProfileAdminPanel.OpenScav();Navigate(navigate.Section,navigate.Page);UnityCompat.FocusControl(null);}
 }
 internal static object SearchDiagnostics(){
  if(searchIndex==null||cachedEnglish!=I18n.English)BuildSearchIndex();
  var queries=new[]{"仓库","BTR","Scav 装备","违禁品","信誉","制作","无敌","opacity"};
  var index=searchIndex!;return new{settings=index.Count(item=>item.Entry!=null),pages=index.Count(item=>item.Entry==null),queries=queries.Select(query=>new{query,matches=index.Where(item=>MenuSearchRules.Matches(MenuSearchRules.Terms(query),item.Terms)).Select(item=>item.Title).Take(12).ToArray()})};
 }
}
