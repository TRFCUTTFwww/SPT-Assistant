using BepInEx.Configuration;
using UnityEngine;
namespace LocalSpt5Esp;

internal static partial class ContainerAutoLoot {
 enum Page { General,Categories,Properties,ItemRules,Items }
 static Page page;
 static readonly string[] pageLabels={"基础设置","类别名单","属性规则","单品规则","物品名单"};
 static readonly Vector2[] pageScroll=new Vector2[pageLabels.Length];
 static Vector2 statusScroll;
 const string PriorityHelp="命中单品规则、物品名单、类别或属性白名单，或达到价值阈值，即可拾取。单品独立规则可单独接管该种物品；其余情况黑名单优先，任务物品跳过。";
 const string RuleHelp="本页配置跨物品的同类/全局属性规则：同一规则内条件全部满足；多条规则任意命中。针对某一种具体物品的独立条件，请前往「单品规则」页或在库存中直接右键该物品编辑。";
 const string CategoryHelp="按类别快捷设置白名单或黑名单，点击已选按钮可取消。修改立即保存，黑名单优先。";

 internal static void Draw(Rect rect){
  RefreshTemplates();RefreshPolicy();RefreshItemRules();var drawingPage=page;
  InterfaceMenu.Label(new(rect.x,rect.y,rect.width,30),"容器与尸体自动拾取",InterfaceMenu.Accent,20);
  int columns=rect.width>=700?5:rect.width>=480?3:2;float tabWidth=(rect.width-6*(columns-1))/columns,y=rect.y+40;
  for(int i=0;i<pageLabels.Length;i++){
   bool dirty=(i==(int)Page.Properties&&draftDirty)||(i==(int)Page.ItemRules&&pageRuleForm.Dirty);
   string label=I18n.Text(pageLabels[i])+(dirty?" *":"");
   if(InterfaceMenu.Button(new(rect.x+i%columns*(tabWidth+6),y+i/columns*38,tabWidth,32),label,drawingPage==(Page)i)){
    page=(Page)i;UnityCompat.FocusControl(null);
   }
  }
  y+=MathF.Ceiling(pageLabels.Length/(float)columns)*38+10;
  bool wide=rect.width>=620;float footerHeight=wide?60:94,footerY=rect.yMax-footerHeight;
  var body=new Rect(rect.x,y,rect.width,Math.Max(1,footerY-y-10));
  switch(drawingPage){
   case Page.General:DrawGeneralPage(body);break;
   case Page.Categories:DrawCategoryPage(body);break;
   case Page.Properties:DrawPropertyPage(body);break;
   case Page.ItemRules:DrawItemRulesPage(body);break;
   case Page.Items:DrawItemPage(body);break;
  }
  DrawPickupStatus(new(rect.x,footerY,rect.width,footerHeight),wide);
 }
 static void DrawGeneralPage(Rect rect){
  float width=rect.width-28,helpHeight=InterfaceMenu.ParagraphHeight(PriorityHelp,width,13);
  pageScroll[(int)Page.General]=GUI.BeginScrollView(rect,pageScroll[(int)Page.General],new(0,0,rect.width-20,364+helpHeight));
  try{
   float y=4;
   foreach(var entry in new ConfigEntryBase[]{enabled,byValue,minimum,autoPlace}){InterfaceMenu.DrawEntry(entry,new(4,y,width,76));y+=84;}
   InterfaceMenu.Paragraph(new(4,y+8,width,helpHeight),PriorityHelp,null,13);
  }finally{GUI.EndScrollView();}
 }
 static void DrawCategoryPage(Rect rect){
  float helpHeight=InterfaceMenu.ParagraphHeight(CategoryHelp,rect.width,12);
  InterfaceMenu.Paragraph(new(rect.x,rect.y,rect.width,helpHeight),CategoryHelp,null,12);
  var view=new Rect(rect.x,rect.y+helpHeight+12,rect.width,Math.Max(1,rect.height-helpHeight-12));float width=view.width-28,height=CategoryHeight(width);
  pageScroll[(int)Page.Categories]=GUI.BeginScrollView(view,pageScroll[(int)Page.Categories],new(0,0,view.width-20,height+8));
  try{DrawCategories(new(4,4,width,height));}finally{GUI.EndScrollView();}
 }
 static float PropertyIntroHeight(float width)=>InterfaceMenu.ParagraphHeight(RuleHelp,width,12)+RuleActionsHeight(width)+50;
 static void DrawPropertyIntro(Rect rect){
  float helpHeight=InterfaceMenu.ParagraphHeight(RuleHelp,rect.width,12);
  InterfaceMenu.Paragraph(new(rect.x,rect.y,rect.width,helpHeight),RuleHelp,null,12);
  float y=rect.y+helpHeight+10,actionsHeight=RuleActionsHeight(rect.width);DrawRuleActions(new(rect.x,y,rect.width,actionsHeight));y+=actionsHeight+8;
  InterfaceMenu.Label(new(rect.x,y,rect.width,24),draftDirty?"有未保存修改 · 切页保留草稿":"属性规则修改后需点击保存",draftDirty?InterfaceMenu.Accent:null,12);
 }
 static void DrawPropertyPage(Rect rect){
  EnsureDraft();float introHeight=PropertyIntroHeight(rect.width);
  // Short windows scroll the toolbar with the rules so every control stays reachable.
  bool compact=rect.height<introHeight+120;
  var view=compact?rect:new Rect(rect.x,rect.y+introHeight,rect.width,rect.height-introHeight);
  float width=view.width-28,top=compact?PropertyIntroHeight(width):0,height=RulesHeight(width);
  if(!compact)DrawPropertyIntro(new(rect.x,rect.y,rect.width,introHeight));
  pageScroll[(int)Page.Properties]=GUI.BeginScrollView(view,pageScroll[(int)Page.Properties],new(0,0,view.width-20,top+Math.Max(48,height+8)));
  try{
   if(compact)DrawPropertyIntro(new(4,0,width,top));
   if(!VisibleRules().Any())InterfaceMenu.Paragraph(new(4,top+4,width,40),"尚无属性规则，点击上方按钮添加。",null,13);
   DrawRules(new(4,top+4,width,height),pageScroll[(int)Page.Properties].y,view.height);
  }finally{GUI.EndScrollView();}
 }
 static void DrawItemPage(Rect rect){
  bool wide=rect.width>=640;
  if(wide&&rect.height>=240){
   float width=(rect.width-12)/2;DrawSearch(new(rect.x,rect.y,width,rect.height));DrawChosen(new(rect.x+width+12,rect.y,width,rect.height));return;
  }
  // Keep both panes usable on a short or narrow window; lists retain their own scroll.
  float panelHeight=wide?240:Math.Max(240,(rect.height-12)/2),height=wide?panelHeight:panelHeight*2+12,widthAvailable=rect.width-28;
  pageScroll[(int)Page.Items]=GUI.BeginScrollView(rect,pageScroll[(int)Page.Items],new(0,0,rect.width-20,height));
  try{
   if(wide){float width=(widthAvailable-12)/2;DrawSearch(new(4,0,width,panelHeight));DrawChosen(new(4+width+12,0,width,panelHeight));}
   else{DrawSearch(new(4,0,widthAvailable,panelHeight));DrawChosen(new(4,panelHeight+12,widthAvailable,panelHeight));}
  }finally{GUI.EndScrollView();}
 }
 static void DrawPickupStatus(Rect rect,bool wide){
  InterfaceMenu.Surface(rect,new(1,1,1,.025f),8);
  var message=policyError.Length>0?policyError:itemRuleError.Length>0?itemRuleError:byValue.Value&&minimum.Value<0?"价值阈值须为非负整数。":status;
  var view=new Rect(rect.x+8,rect.y+6,wide?rect.width-174:rect.width-16,wide?rect.height-12:42);
  float height=InterfaceMenu.ParagraphHeight(message,view.width-24,12);
  statusScroll=GUI.BeginScrollView(view,statusScroll,new(0,0,view.width-20,Math.Max(view.height,height+4)));
  try{InterfaceMenu.Paragraph(new(0,0,view.width-24,height),message,null,12);}finally{GUI.EndScrollView();}
  var stop=wide?new Rect(rect.xMax-158,rect.y+(rect.height-32)/2,150,32):new Rect(rect.x+8,rect.yMax-38,rect.width-16,32);
  if(Button(stop,"停止本次自动拾取",target!=null&&!stopped)){stopped=true;ForceLoot.CancelAutomatic();status="已停止本次自动拾取；重新打开容器或尸体可再次执行。";}
 }
}
