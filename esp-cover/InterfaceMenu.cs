using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using EFT;
using EFT.InputSystem;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LocalSpt5Esp;
internal static partial class InterfaceMenu {
 static ConfigFile config=null!;
 static ConfigEntry<string> background=null!,text=null!,accent=null!;
 static ConfigEntry<float> opacity=null!;
 static float windowAlpha=1;
 static ConfigEntry<KeyCode> menuKey=null!;
 static readonly Dictionary<string,Slot> slots=new();
 static readonly Dictionary<ConfigEntryBase,string> drafts=new();
 static GUIStyle? label,button,field,wrappedButton,wrappedLabel;
 static GUIContent? measureContent;
 static GUIContent TempContent(string text){var c=measureContent??=new GUIContent();c.text=text;return c;}
 static Rect window;
 static Vector2 scroll,dragOffset,resizeOrigin;
 static Vector2 sidebarScroll;
 static string category="主页面",otherPage="存档概览",filter="",drag="",hex="";
 static int colorRole;
 static bool oldVisible,editing,windowDrag;
 static CursorLockMode oldLock;
 static float nextError;
 static readonly MenuInputGate inputGate=new();
 internal static bool Open=>inputGate.Open;
 internal static bool HomePage=>Open&&category=="主页面"&&!contextKeys&&!editing;
 internal static bool FunModulesPage=>Open&&category=="趣味功能"&&!contextKeys&&!editing;
 internal static bool QuestLocationsPage=>Open&&category=="传送与导航"&&otherPage=="任务定位";
 internal static bool TeleportPage=>Open&&(category=="传送与导航"&&otherPage=="角色传送"||category=="AI 工作台"&&otherPage=="位置传送");
 internal static bool LootDataPage=>TeleportPage||Open&&(category=="战局与物资"&&otherPage=="本局物资"||category=="传送与导航"&&otherPage=="路面导航");
 internal static void ShowTeleport(){Navigate(category=="AI 工作台"?"AI 工作台":"传送与导航",category=="AI 工作台"?"位置传送":"角色传送");}
 internal static void ShowWarehouseTargets(){TaskNeeds.TargetPage=true;ShowPage("战局与物资","任务物资");}
 internal static bool CoordinatesPage=>Open&&category=="开发工具"&&otherPage=="坐标读取";
 internal static bool AiPage=>Open&&category=="AI 工作台";
 internal static bool AirdropPage=>Open&&category=="载具与空投"&&otherPage=="空投控制";
 internal static bool BuffPage=>Open&&category=="人物与移动"&&otherPage=="Buff 状态";
 static bool ModalInputBlocked=>inputGate.Blocked||RaidChat.InputBlocked||FloatingStatus.Capturing||WorldEditor.InputBlocked||FleaOfferEditor.InputBlocked||ItemInventoryEditor.InputBlocked||ItemPickupRuleModal.InputBlocked||GridCellItemCreator.InputBlocked||ScopeSticker.InputBlocked;
 internal static bool InputBlocked=>ModalInputBlocked;
 internal static bool NativeInputBlocked=>ModalInputBlocked;
 internal static bool Editing=>Open&&editing;
 sealed class Slot {
  internal string Name="";
  internal ConfigEntry<float> X=null!,Y=null!,Width=null!,Height=null!,Opacity=null!;
  internal ConfigEntry<bool>? AutoSize;
  internal ConfigEntry<int> Layer=null!;
  internal ConfigEntry<bool> Topmost=null!;
  internal Rect Bounds;
  internal Rect Initial;
 }
 static readonly Dictionary<string,Color> parsedColors=new();
 internal static Color Background=>Theme(background.Value,new Color(.05f,.07f,.1f));
 internal static Color Text=>Theme(text.Value,Color.white);
 internal static Color Accent=>Theme(accent.Value,Color.cyan);
 static Color Theme(string value,Color fallback){if(parsedColors.TryGetValue(value,out var color))return color;if(parsedColors.Count>32)parsedColors.Clear();return parsedColors[value]=Parse(value,fallback);}
 static Color Parse(string value,Color fallback)=>ColorUtility.TryParseHtmlString(value,out var color)?color:fallback;
 static ConfigEntry<T> Bind<T>(string key,string name,T value,AcceptableValueBase? range=null)=>config.Bind("24. Interface",key,value,new ConfigDescription("",range,new CnConfig.ConfigurationManagerAttributes{DispName=name,Category="24. 界面与主题"}));
 internal static void Initialize(Plugin plugin,string pluginDirectory){
  MatchmakingTextControl.Initialize(plugin);
  RaidExperiencePanel.Initialize(plugin);
  config=plugin.Config;UiScale.Initialize(config);ResetGlobalSearch();MemoryEditor.Initialize(config);InitializeBackgrounds(pluginDirectory);
  menuKey=Bind("Menu key","主菜单按键",KeyCode.RightShift);
  background=Bind("Panel background","面板背景色","#121826");
  text=Bind("Panel text","面板文字色","#E5EDF5");
  accent=Bind("Panel accent","主题强调色","#77D9C7");
  opacity=Bind("Panel opacity","面板不透明度",.94f,new AcceptableValueRange<float>(.15f,1f));
  if(background.Value=="#111827")background.Value="#121826";if(accent.Value=="#38BDF8")accent.Value="#77D9C7";if(Math.Abs(opacity.Value-.86f)<.001f)opacity.Value=.94f;
  AddSlot("noclip","穿墙速度",new Rect(UiScale.LogicalWidth*.5f-130,UiScale.LogicalHeight-110,260,32));
  AddSlot("damagepreview","准星伤害",new Rect(UiScale.LogicalWidth*.5f-240,UiScale.LogicalHeight*.5f+22,480,48));
  AddSlot("performance","性能监测",new Rect(12,Math.Max(12,UiScale.LogicalHeight-240),354,165));
  AddSlot("status","功能状态",new Rect(Math.Max(12,UiScale.LogicalWidth-622),12,610,132));
  AddSlot("raidclock","战局时间",RaidClock.DefaultBounds());
  AddSlot("navigation","路面导航",new Rect(Math.Max(12,UiScale.LogicalWidth/2-190),Math.Max(12,UiScale.LogicalHeight-172),380,72));
  AddSlot("vitals","生存状态",new Rect(12,110,382,28));
  AddSlot("magazine","弹夹信息",new Rect(12,145,310,130));
  AddSlot(WeaponDetailsHud.Slot,"枪械详情",WeaponDetailsHud.DefaultBounds());
  AddSlot("aggro","仇恨追踪",new Rect(12,UiScale.LogicalHeight/2-70,340,140));
  AddSlot("armor","弹道与防护分析",new Rect(UiScale.LogicalWidth-632,165,620,283));
  AddSlot("exfil","撤离信息",new Rect(UiScale.LogicalWidth-452,UiScale.LogicalHeight-300,440,280));
  AddSlot("population","局内人数",new Rect(12,12,Math.Min(880,Math.Max(350,UiScale.LogicalWidth-660)),48));
  AddSlot("incoming","受击来源",new Rect(12,UiScale.LogicalHeight*.65f,720,288));
  AddSlot("hits","命中提示",new Rect(UiScale.LogicalWidth-672,UiScale.LogicalHeight*.26f,660,160));
  AddSlot("allkills","全战局击杀",new Rect(UiScale.LogicalWidth-652,UiScale.LogicalHeight*.49f,640,180));
  AddSlot("chat","聊天框",RaidChat.DefaultBounds());
  AddSlot(RaidNotifications.Slot,"事件通知",RaidNotifications.DefaultBounds());
  try{
   var type=typeof(GamePlayerOwner);
   plugin.Patches.Patch(type.GetMethod("TranslateAxes"),prefix:new HarmonyMethod(typeof(InterfaceMenu),nameof(BlockAxes)));
   plugin.Patches.Patch(type.GetMethod("TranslateCommand"),prefix:new HarmonyMethod(typeof(InterfaceMenu),nameof(BlockCommand)));
   plugin.Patches.Patch(typeof(InputManager).GetMethod("Update"),prefix:new HarmonyMethod(typeof(InterfaceMenu),nameof(AllowGameInput)));
   plugin.Patches.Patch(AccessTools.Method(typeof(EventSystem),"Update"),prefix:new HarmonyMethod(typeof(InterfaceMenu),nameof(AllowGameInput)));
   plugin.Patches.Patch(typeof(Player.FirearmController).GetMethod("SetTriggerPressed",new[]{typeof(bool)}),prefix:new HarmonyMethod(typeof(InterfaceMenu),nameof(AllowTrigger)));
  }catch(Exception error){plugin.Log.LogError("Main menu input hooks unavailable: "+error);}
  plugin.Log.LogInfo("Main menu initialized: key="+menuKey.Value+", layout slots="+slots.Count);
 }
 internal static void AddSlot(string id,string name,Rect bounds){slots[id]=new Slot{Name=name,Bounds=bounds,Initial=bounds,Width=Bind(id+" width",name+"宽度",-1f),Height=Bind(id+" height",name+"高度",-1f),X=Bind(id+" position x",name+"横向位置",-1f,new AcceptableValueRange<float>(-1,1)),Y=Bind(id+" position y",name+"纵向位置",-1f,new AcceptableValueRange<float>(-1,1)),Opacity=Bind(id+" opacity",name+"窗口不透明度",1f,new AcceptableValueRange<float>(0,1)),Layer=Bind(id+" layer",name+"层级",0),Topmost=Bind(id+" topmost",name+"置顶",false),AutoSize=id is "armor" or WeaponDetailsHud.Slot?Bind(id+" auto size",id==WeaponDetailsHud.Slot?"枪械窗自适应大小":"分析窗自适应大小",true):null};}
 internal static void RemoveSlot(string id){if(!slots.Remove(id,out var slot))return;foreach(var entry in new ConfigEntryBase[]{slot.X,slot.Y,slot.Width,slot.Height,slot.Opacity,slot.Layer,slot.Topmost})config.Remove(entry.Definition);config.Save();}
 internal static float SlotOpacity(string id)=>slots.TryGetValue(id,out var slot)?slot.Opacity.Value:1;
 internal static void SetSlotOpacity(string id,float value){if(slots.TryGetValue(id,out var slot))slot.Opacity.Value=value;}
 static bool IsLocal(PlayerOwner owner)=>owner!=null&&owner.Player!=null&&owner.Player.IsYourPlayer;
 static bool BlockAxes(GamePlayerOwner __instance)=>(!NativeInputBlocked&&!DirectorStage.FreeActive)||!IsLocal(__instance);
 static bool BlockCommand(GamePlayerOwner __instance,ECommand __0,ref InputNode.ETranslateResult __result){if(!IsLocal(__instance))return true;if(!NativeInputBlocked&&!DirectorStage.FreeActive&&(!WorldEditor.Active||WorldEditor.MovementCommand(__0)))return true;__result=InputNode.ETranslateResult.BlockAll;return false;}
 static bool AllowGameInput(){ScopeSticker.CaptureInput();RaidChat.CaptureInput();WorldEditor.CaptureInput();return !NativeInputBlocked;}
 static bool AllowTrigger(Player.FirearmController __instance,bool __0)=>(!InputBlocked&&!DirectorStage.FreeActive&&!WorldEditor.Active)||!__0||__instance._player==null||!__instance._player.IsYourPlayer;
 internal static void KeepCursor(){ScopeSticker.KeepCursor();WorldEditor.KeepCursor();RaidChat.KeepCursor();ItemPickupRuleModal.KeepCursor();if(Open){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}}
 internal static void Update(){
  if(!FleaOfferEditor.InputBlocked&&!ItemInventoryEditor.InputBlocked&&!ItemPickupRuleModal.InputBlocked&&!GridCellItemCreator.InputBlocked&&!RaidChat.Open&&capture==null&&Input.GetKeyDown(menuKey.Value)){
   if(!Open&&FleaMarketShortcut.Expanded)Navigate(MenuSections.FleaMarket);
   SetOpen(!Open);
  }
  else if(Open&&Input.GetKeyDown(KeyCode.Escape))SetOpen(false);
  inputGate.Tick(Time.frameCount,Input.GetMouseButton(0)||Input.GetMouseButton(1)||Input.GetMouseButton(2));
  MemoryEditor.Tick();
  MatchmakingTextControl.Tick();
  RaidExperiencePanel.Tick();
  KeepCursor();
 }
 static void SetOpen(bool value){
  if(!value)MemoryEditor.CloseRowMenu();
  if(Open==value)return;
  if(value){ScopeSticker.CancelEdit();WorldEditor.Suspend();oldLock=Cursor.lockState;oldVisible=Cursor.visible;inputGate.SetOpen(true,Time.frameCount);
   try{Comfort.Common.Singleton<GameWorld>.Instance?.MainPlayer?.HandsController?.TryCast<Player.FirearmController>()?.SetTriggerPressed(false);}catch(Exception error){Plugin.Self.Log.LogWarning("Unable to release trigger for menu: "+error.Message);}
  }
  else{RaidEnd.CancelConfirmation();ResetBackgroundTransition();inputGate.SetOpen(false,Time.frameCount);editing=false;capture=null;drag="";windowDrag=false;Cursor.lockState=oldLock;Cursor.visible=oldVisible;config.Save();}
  Plugin.Self.Log.LogInfo("Main menu "+(value?"opened":"closed"));
 }
 internal static void CloseForExternalPanel()=>SetOpen(false);
 internal static void ShowPage(string section,string page){Navigate(section,page);editing=false;SetOpen(true);}
 internal static void Shutdown(){RaidExperiencePanel.Shutdown();MatchmakingTextControl.Shutdown();MemoryEditor.Reset();SetOpen(false);inputGate.Reset();MenuIcons.Shutdown();ClearBackgrounds();ClearSurfaces();hudWindows.Clear();layoutSelection="";slots.Clear();drafts.Clear();ResetGlobalSearch();}
 internal static Rect Place(string id,Rect initial){
  if(!slots.TryGetValue(id,out var slot))return initial;
  slot.Initial=initial;if(id!=RaidNotifications.Slot&&slot.AutoSize?.Value!=true){if(slot.Width.Value>0)initial.width=Math.Clamp(slot.Width.Value,60,Math.Max(60,Screen.width));if(slot.Height.Value>0)initial.height=Math.Clamp(slot.Height.Value,24,Math.Max(24,Screen.height));}
  if(id=="raidclock"){initial.width=Math.Max(180,initial.width);initial.height=Math.Max(70,initial.height);}
  if(id=="chat"){initial.width=Math.Clamp(initial.width,Math.Min(420,Screen.width),Screen.width);initial.height=Math.Clamp(initial.height,Math.Min(320,Screen.height),Screen.height);}
  var position=new Vector2(slot.X.Value,slot.Y.Value);
  if(position.x>=0&&position.y>=0){initial.x=position.x*Math.Max(0,Screen.width-initial.width);initial.y=position.y*Math.Max(0,Screen.height-initial.height);}
  initial.x=Math.Clamp(initial.x,0,Math.Max(0,Screen.width-initial.width));initial.y=Math.Clamp(initial.y,0,Math.Max(0,Screen.height-initial.height));
  slot.Bounds=initial;return initial;
 }
 internal static Color Tint(Color semantic){
  if(semantic.r>.9f&&semantic.g>.9f&&semantic.b>.9f)return Text;
  if(semantic.g>.7f&&semantic.b>.7f&&semantic.r<.6f)return Accent;
  return semantic;
 }
 internal static WindowOpacity BeginWindow(string id)=>new(slots.TryGetValue(id,out var slot)?slot.Opacity.Value:1);
 internal readonly struct WindowOpacity:IDisposable {
  readonly Color previousBackground;
  readonly float previousAlpha;
  internal WindowOpacity(float alpha){alpha=Math.Clamp(alpha,0,1);previousBackground=GUI.backgroundColor;previousAlpha=windowAlpha;windowAlpha*=alpha;var backdrop=previousBackground;backdrop.a*=alpha;GUI.backgroundColor=backdrop;}
  public void Dispose(){GUI.backgroundColor=previousBackground;windowAlpha=previousAlpha;}
 }
 internal static Color WindowTint(Color color){color.a*=windowAlpha;return color;}
 static readonly Dictionary<int,GUIStyle> surfaces=new();
 static readonly List<Texture2D> surfaceTextures=new();
 internal static void Surface(Rect rect,Color color,float radius=8){
  if(Event.current.type!=EventType.Repaint)return;
  int r=Math.Clamp((int)radius,0,12);
  if(!surfaces.TryGetValue(r,out var style)){
   const int size=32;var pixels=new Color32[size*size];
   for(int y=0;y<size;y++)for(int x=0;x<size;x++){float dx=Math.Max(0,Math.Max(r-x-.5f,x+.5f-(size-r))),dy=Math.Max(0,Math.Max(r-y-.5f,y+.5f-(size-r)));byte alpha=(byte)(Math.Clamp(r+.5f-MathF.Sqrt(dx*dx+dy*dy),0,1)*255);pixels[y*size+x]=new Color32(255,255,255,r==0?(byte)255:alpha);}
   var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};texture.SetPixels32(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32>(pixels));texture.Apply(false,true);
   style=new GUIStyle{border=new RectOffset(r,r,r,r)};style.normal.background=texture;surfaces[r]=style;surfaceTextures.Add(texture);
  }
  var old=GUI.color;try{GUI.color=WindowTint(color);style.Draw(rect,false,false,false,false);}finally{GUI.color=old;}
 }
 static void ClearSurfaces(){foreach(var texture in surfaceTextures)if(texture!=null)UnityEngine.Object.Destroy(texture);surfaceTextures.Clear();surfaces.Clear();parsedColors.Clear();}
 internal static void Panel(Rect rect,float alpha=1){var shadow=new Rect(rect.x+2,rect.y+5,rect.width,rect.height);Surface(shadow,new Color(0,0,0,.2f*alpha),12);var border=Color.Lerp(Background,Text,.14f);border.a=opacity.Value*alpha;Surface(rect,border,12);var color=Background;color.a=opacity.Value*alpha;Surface(new Rect(rect.x+1,rect.y+1,rect.width-2,rect.height-2),color,11);}
 internal static void MoveSlot(string id,Vector2 position,Rect bounds){if(!slots.TryGetValue(id,out var slot))return;slot.X.Value=Math.Clamp(position.x/Math.Max(1,Screen.width-bounds.width),0,1);slot.Y.Value=Math.Clamp(position.y/Math.Max(1,Screen.height-bounds.height),0,1);}
 internal static void Close()=>SetOpen(false);
 internal static void BeginLayout(){editing=true;drag="";}
 internal static void Save()=>config.Save();
 internal static void ClearDrafts()=>drafts.Clear();
 internal static void ClearDraft(ConfigEntryBase entry)=>drafts.Remove(entry);
 static void Styles(){
  if(label!=null)return;
  label=new GUIStyle(GUI.skin.label){fontSize=14,alignment=TextAnchor.MiddleLeft,richText=false,wordWrap=false,clipping=TextClipping.Clip};label.normal.textColor=Color.white;
  button=new GUIStyle(label){alignment=TextAnchor.MiddleCenter};button.hover.textColor=Color.white;button.active.textColor=Color.white;
  wrappedButton=new GUIStyle(button){alignment=TextAnchor.MiddleLeft,wordWrap=true,padding=new RectOffset(12,12,7,7)};
  wrappedLabel=new GUIStyle(label){alignment=TextAnchor.UpperLeft,wordWrap=true,clipping=TextClipping.Clip};
  field=new GUIStyle(GUI.skin.textField){fontSize=14,padding=new RectOffset(8,8,5,5)};field.normal.textColor=Color.white;field.focused.textColor=Color.white;
  field.normal.background=null;field.focused.background=null;field.hover.background=null;field.active.background=null;
 }
 static void Fill(Rect rect,Color color){if(Event.current.type!=EventType.Repaint)return;var old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;}
 internal static void Label(Rect rect,string value,Color? color=null,int size=14,bool outline=false,bool translate=true){if(Event.current.type!=EventType.Repaint)return;if(translate)value=I18n.Text(value);Styles();var old=GUI.color;GUI.color=color??Text;label!.fontSize=size;label.wordWrap=I18n.English&&rect.height>=30;
  if(I18n.English){var content=TempContent(value);while(label.fontSize>10&&(label.wordWrap?label.CalcHeight(content,Math.Max(1,rect.width))>rect.height:label.CalcSize(content).x>rect.width))label.fontSize--;}
  if(outline&&Event.current.type==EventType.Repaint){
   // Snap the glyph baseline to physical pixels, including resized HUD rows.
   float scale=Math.Max(.01f,GUIUtility.pixelsPerPoint*UiScale.Current);rect.x=(float)Math.Round(rect.x*scale)/scale;rect.y=(float)Math.Round(rect.y*scale)/scale;rect.height=(float)Math.Round(rect.height*scale)/scale;float pixel=1/scale;
   GUI.color=new Color(0,0,0,.95f);var edge=rect;edge.x-=pixel;GUI.Label(edge,value,label);edge.x+=2*pixel;GUI.Label(edge,value,label);edge=rect;edge.y-=pixel;GUI.Label(edge,value,label);edge.y+=2*pixel;GUI.Label(edge,value,label);GUI.color=color??Text;
  }
  GUI.Label(rect,value,label);GUI.color=old;}
 internal static bool Button(Rect rect,string value,bool selected=false){value=I18n.Text(value);
  Styles();Surface(rect,selected?new Color(Accent.r,Accent.g,Accent.b,.19f):new Color(1,1,1,rect.Contains(Event.current.mousePosition)?.10f:.055f),7);
  var old=GUI.color;GUI.color=selected?Accent:Text;button!.wordWrap=I18n.English;button.fontSize=14;if(I18n.English){var content=TempContent(value);while(button.fontSize>10&&button.CalcHeight(content,Math.Max(1,rect.width))>rect.height)button.fontSize--;}
  bool clicked=GUI.Button(rect,value,button);GUI.color=old;return clicked;
 }
 internal static string PasswordField(Rect rect,string value){Styles();Surface(rect,Color.Lerp(Background,Text,.085f),6);var old=GUI.color;GUI.color=Text;var result=GUI.PasswordField(rect,value,'●',field);GUI.color=old;return result;}
 internal static string Field(Rect rect,string value){Styles();Surface(rect,Color.Lerp(Background,Text,.085f),6);var old=GUI.color;GUI.color=Text;var result=UnityCompat.TextField(rect,value,field!);GUI.color=old;return result;}
 internal static float ButtonHeight(string value,float width,float minimum=44){value=I18n.Text(value);Styles();return Math.Max(minimum,wrappedButton!.CalcHeight(TempContent(value),Math.Max(1,width)));}
 internal static float TextWidth(string value,int size){Styles();label!.fontSize=size;label.wordWrap=false;return label.CalcSize(TempContent(value)).x;}
 internal static float ParagraphHeight(string value,float width,int size=14){value=I18n.Text(value);Styles();wrappedLabel!.fontSize=size;return wrappedLabel.CalcHeight(TempContent(value),Math.Max(1,width));}
 internal static void Paragraph(Rect rect,string value,Color? color=null,int size=14){if(Event.current.type!=EventType.Repaint)return;value=I18n.Text(value);Styles();wrappedLabel!.fontSize=size;var old=GUI.color;GUI.color=color??Text;GUI.Label(rect,value,wrappedLabel);GUI.color=old;}
 internal static bool WrappedButton(Rect rect,string value,bool selected=false){value=I18n.Text(value);Styles();Fill(rect,selected?new Color(Accent.r,Accent.g,Accent.b,.24f):new Color(1,1,1,rect.Contains(Event.current.mousePosition)?.1f:.045f));var old=GUI.color;GUI.color=selected?Accent:Text;bool clicked=GUI.Button(rect,value,wrappedButton);GUI.color=old;return clicked;}
 internal static float Slider(Rect rect,float value,float min,float max){
  var old=GUI.color;GUI.color=Accent;value=GUI.HorizontalSlider(rect,value,min,max);GUI.color=old;return value;
 }
 static readonly Dictionary<string,string> rememberedPages=new();static readonly Dictionary<string,(Vector2 Scroll,string Filter)> pageState=new();static bool contextKeys;static ConfigEntryBase[]? visibleEntries;
 static string PageKey=>category+"/"+otherPage;
 internal static string TextControlScope=>Open?PageKey:"modal";
 internal static bool FleaMarketOpen=>Open&&!editing&&!contextKeys&&category==MenuSections.FleaMarket&&string.IsNullOrWhiteSpace(globalQuery);
 internal static void Navigate(string section,string? page=null){
  if(section=="设置与热键"&&page is "主题与布局" or "JavaScript" or "事件通知")section=MenuSections.Personalization;
  if(section=="镜头与画面"&&page=="界面布局"){section=MenuSections.Personalization;page="主题与布局";}
  MemoryEditor.CloseRowMenu();
  if(section=="镜头与画面"&&page is "倍镜贴纸" or "倍镜变倍" or "瞄准镜")page="瞄准镜贴纸";
  if(section=="模型与镜头"&&page is "黑墙脉冲" or "趣味能力" or "趣味功能"){section="趣味功能";page=page=="黑墙脉冲"?"黑墙脉冲":"镭射眼";}
  (section,page)=(section,page) switch{("开发工具","内存编辑")=>("内存编辑","内存扫描"),("战斗与枪械","枪械参数")=>("枪械编辑","枪械参数"),("人物与移动","模型与动作")=>("模型与镜头","人物模型"),("人物与移动","动作锁定")=>("模型与镜头","动作锁定"),("人物与移动","角色管理")=>("数据","角色管理"),("开发工具","角色管理")=>("数据","角色管理"),("镜头与画面","界面布局")=>("设置与热键","主题与布局"),("镜头与画面","镜头控制")=>("模型与镜头","自由镜头"),("设置与热键","命令控制台")=>("开发工具","命令控制台"),("传送与导航","撤离与过图")=>("传送与导航","撤离定位"),_=>(section,page)};
  if(section=="服务端"&&page=="业力")page="业力与信誉";
  if(page=="刷新规则"&&(section=="服务端"||section=="AI 工作台"))section="战局与物资";if(section=="服务端"&&page=="Scav 装备"){ProfileAdminPanel.OpenScav();section="数据";page="角色管理";}
  pageState[PageKey]=(scroll,filter);rememberedPages[category]=otherPage;if(category=="AI 工作台"&&(section!=category||page!=otherPage))AiWorkspace.CloseEditors();category=section;var choices=MenuSections.Pages(section);otherPage=page??(rememberedPages.TryGetValue(section,out var previous)&&choices.Contains(previous)?previous:choices[0]);if(!choices.Contains(otherPage))otherPage=choices[0];var state=pageState.GetValueOrDefault(PageKey);scroll=state.Scroll;filter=state.Filter??"";contextKeys=false;globalQuery="";
 }
 internal static string Tabs(Rect rect,string[] choices,string selected,out float height){int columns=Math.Min(choices.Length,MenuWorkspaceLayout.Columns(rect.width));float width=(rect.width-8*(columns-1))/columns;height=MenuWorkspaceLayout.Height(choices.Length,rect.width)+10;for(int i=0;i<choices.Length;i++)if(Button(new Rect(rect.x+i%columns*(width+8),rect.y+i/columns*40,width,32),choices[i],selected==choices[i]))selected=choices[i];return selected;}
 internal static void Draw(){
  if(!Open)return;KeepCursor();try{
   using var uiScale=UiScale.Begin();
   if(editing){int previousDepth=LocalSpt5Esp.UnityCompat.GetGuiDepth();try{LocalSpt5Esp.UnityCompat.SetGuiDepth(-10000);DrawLayout();}finally{LocalSpt5Esp.UnityCompat.SetGuiDepth(previousDepth);}return;}
   float width=Math.Min(1320,Screen.width-32),height=Math.Min(900,Screen.height-32);if(window.width!=width||window.height!=height)window=new Rect((Screen.width-width)/2,(Screen.height-height)/2,width,height);
   var e=Event.current;if(e.type==EventType.MouseDrag&&windowDrag){window.position=e.mousePosition-dragOffset;window.x=Math.Clamp(window.x,0,Math.Max(0,Screen.width-window.width));window.y=Math.Clamp(window.y,0,Math.Max(0,Screen.height-window.height));e.Use();}if(e.type==EventType.MouseUp)windowDrag=false;
   Panel(window);Surface(new Rect(window.x+10,window.y+10,202,window.height-20),Color.Lerp(Background,Color.black,.18f),10);Surface(new Rect(window.x+28,window.y+28,34,34),new Color(Accent.r,Accent.g,Accent.b,.14f),9);MenuIcons.Draw(new Rect(window.x+34,window.y+34,22,22),"战局",Accent);Label(new Rect(window.x+68,window.y+22,132,28),"SPT Assistant",Text,15);Label(new Rect(window.x+73,window.y+49,122,19),"v"+RuntimeModule.ReleaseVersion,Color.Lerp(Text,Background,.5f),11);
   Label(new Rect(window.x+30,window.y+70,172,14),"构建时间（北京时间）",Color.Lerp(Text,Background,.4f),10);
   Label(new Rect(window.x+30,window.y+84,172,14),RuntimeModule.BuildNumber.Replace(" UTC+08:00",""),Color.Lerp(Text,Background,.4f),10);
   if(Button(new Rect(window.xMax-224,window.y+55,202,27),I18n.English?"English · 中文":"中文 · English"))I18n.Toggle();if(Button(new Rect(window.xMax-70,window.y+20,48,30),"关闭")){SetOpen(false);return;}if(Button(new Rect(window.xMax-224,window.y+20,68,30),"布局")){editing=true;drag="";}if(Button(new Rect(window.xMax-148,window.y+20,68,30),contextKeys?"返回":"热键"))contextKeys=!contextKeys;
   var header=new Rect(window.x,window.y,window.width-250,74);if(e.type==EventType.MouseDown&&e.button==0&&header.Contains(e.mousePosition)){windowDrag=true;dragOffset=e.mousePosition-window.position;e.Use();}
   Label(new Rect(window.x+236,window.y+18,Math.Max(100,window.width-500),31),MenuSections.DisplayName(category),Text,23);
   if(category!=MenuSections.FleaMarket)Label(new Rect(window.x+236,window.y+53,window.width-490,22),MenuSections.Subtitle(category),Color.Lerp(Text,Background,.4f),12);
   var sidebar=new Rect(window.x+22,window.y+100,184,Math.Max(140,window.height-210));sidebarScroll.x=0;float sideWidth=sidebar.width-8;sidebarScroll=GUI.BeginScrollView(sidebar,sidebarScroll,new Rect(0,0,sideWidth,MenuSections.Names.Length*49+84),false,false,GUIStyle.none,GUIStyle.none);sidebarScroll.x=0;
   float sideY=0;string lastLane="";
   foreach(string name in MenuSections.Names){string lane=MenuSections.Lane(name);if(lane!=lastLane){Label(new Rect(8,sideY,sideWidth-16,22),lane,Color.Lerp(Accent,Text,.4f),11);sideY+=28;lastLane=lane;}var row=new Rect(0,sideY,sideWidth-4,41);sideY+=49;if(Button(row,"",category==name))Navigate(name);if(category==name)Surface(new Rect(row.x+1,row.y+10,3,21),Accent,1);MenuIcons.Draw(new Rect(row.x+12,row.y+10,21,21),name,category==name?Accent:Color.Lerp(Text,Background,.35f));Label(new Rect(row.x+43,row.y,row.width-46,row.height),MenuSections.DisplayName(name),category==name?Accent:Text,14);}GUI.EndScrollView();Label(new Rect(window.x+30,window.yMax-82,165,22),RaidClock.Active?"●  战局进行中":"●  待命",RaidClock.Active?Accent:Color.Lerp(Text,Background,.4f),12);Label(new Rect(window.x+30,window.yMax-52,165,22),"右 Shift 开关菜单",Color.Lerp(Text,Background,.5f),11);
   var content=new Rect(window.x+236,window.y+99,window.width-260,window.height-123);
   DrawGlobalSearchBar(ref content);if(!string.IsNullOrWhiteSpace(globalQuery)){ResetBackgroundTransition();DrawGlobalResults(content);return;}
   if(contextKeys){ResetBackgroundTransition();HotkeyPage.Draw(content,category);return;}
   bool hasBackground=DrawCategoryBackground(content);
   if(category=="历史战局"){RaidHistoryPanel.Draw(content);return;}
   bool home=category=="主页面",misc=category=="杂项";
   if(!home&&!misc&&category!=MenuSections.FleaMarket){
    var pages=MenuSections.Pages(category);if(!pages.Contains(otherPage))otherPage=pages[0];string next=Tabs(content,pages,otherPage,out float tabsHeight);if(next!=otherPage)Navigate(category,next);content.y+=tabsHeight;content.height-=tabsHeight;
   }
   using WindowOpacity? artworkOpacity=hasBackground?new WindowOpacity(.82f):null;
   if(home)HomeDashboard.Draw(content);
   else if(misc)MiscPanel.Draw(content);
   else DrawCategoryBody(content);
  }catch(Exception error){if(Time.unscaledTime>=nextError){nextError=Time.unscaledTime+10;Plugin.Self.Error(error);}}finally{var e=Event.current;if(InputBlocked&&e!=null&&(e.isMouse||e.type==EventType.ScrollWheel))e.Use();}
 }
 static void DrawCategoryBody(Rect content){
   if(category=="趣味功能"){FunModuleManager.Draw(content,DrawFunFeatures);return;}
   if(category==MenuSections.FleaMarket){FleaMarketPanel.Draw(content,showShortcutSetting:true);return;}
   if(category=="服务端"){ServerControlPanel.Draw(content,otherPage);return;}if(category=="剧情"){StoryPanel.Draw(content,otherPage);return;}if(category=="数据"&&otherPage is "技能" or "成就" or "钱包"){CharacterDataPanel.Draw(content,otherPage);return;}if(category=="AI 工作台"){AiWorkspace.Draw(content,otherPage);return;}if(category=="玩具枪工具"){ToyDeveloper.DrawWorkspace(content,otherPage);return;}if(category=="战局与物资"&&otherPage=="活动控制"){SeasonalEventControls.Draw(content);return;}
   if(category=="战局与物资"&&otherPage=="地图模式"){EventRaidLauncher.Draw(content);return;}
   switch((category,otherPage)){
    case ("数据","子弹"):AmmoTuning.Draw(content);break;
    case ("枪械编辑","枪械参数"):WeaponEditor.Draw(content);break;
    case ("枪械编辑","游戏枪械预设"):PlayerWeaponPresets.Draw(content);break;
    case ("战斗与枪械","微自瞄"):SoftAimControl.Draw(content);break;
    case ("战斗与枪械","瞄准排除"):AimTargetFilter.Draw(content);break;
    case ("战斗与枪械","命中音效"):HitSounds.Draw(content);break;
    case ("战斗与枪械","击杀特效"):KillEffects.DrawSettings(content);break;
    case ("人物与移动","Buff 状态"):CharacterBuffs.Draw(content);break;
    case ("人物与移动","部位血量"):PlayerBodyHealth.Draw(content);break;
    case ("模型与镜头","动作锁定"):ModelPoseLock.Draw(content);break;
    case ("人物与移动","死亡保留"):DeathInventory.Draw(content);break;
    case ("开发工具","编辑模式"):WorldEditor.DrawSettings(content);break;
    case ("开发工具","右键菜单"):WorldEditor.DrawContextSettings(content);break;
    case ("开发工具","聊天与命令"):RaidChat.DrawSettings(content);break;
    case ("开发工具","坐标读取"):CoordinateReader.Draw(content);break;
    case ("内存编辑",_):MemoryEditor.Draw(content,otherPage);break;
    case ("数据","角色管理"):ProfileAdminPanel.Draw(content);break;
    case ("模型与镜头","自由镜头"):DirectorStage.Draw(content);break;
    case ("镜头与画面","夜视"):NightVisionAssist.DrawPage(content);break;
    case ("镜头与画面","渲染"):RenderingControl.Draw(content);break;
    case ("镜头与画面","瞄准镜贴纸"):ScopeSticker.DrawSettings(content);break;
    case ("镜头与画面","声音可视化"):SoundVisualization.DrawSettings(content);break;
    case ("战局与物资","时间与环境"):RaidClock.DrawPage(content);break;
    case ("战局与物资","战局信息"):RaidParameterPanel.DrawRaid(content);break;
    case ("战局与物资","本局物资"):RaidLoot.Draw(content);break;
    case ("战局与物资","范围拾取"):ForceLoot.Draw(content);break;
    case ("战局与物资","容器自动拾取"):ContainerAutoLoot.Draw(content);break;
    case ("物品与装备","修理与耐久"):ArmorCare.Draw(content);break;
    case ("战局与物资","AI 难度"):AiDifficultyPanel.Draw(content);break;
    case ("战局与物资","刷新规则"):NextRaidLoot.Draw(content);break;
    case ("战局与物资","任务物资"):TaskNeeds.Draw(content);break;
    case ("传送与导航","任务定位"):QuestLocations.Draw(content);break;
    case ("载具与空投","BTR 控制"):BtrControl.Draw(content);break;
    case ("载具与空投","装甲列车"):TrainControl.Draw(content);break;
    case ("载具与空投","空投控制"):AirdropControl.Draw(content);break;
    case ("传送与导航","角色传送"):TeleportControl.Draw(content);break;
    case ("传送与导航","路面导航"):GroundNavigation.Draw(content);break;
    case ("传送与导航","撤离定位"):ExfilDisplay.DrawQuickActions(new Rect(content.x,content.y,content.width,46));DrawSettings(new Rect(content.x,content.y+58,content.width,content.height-58));break;
    case ("传送与导航","撤离控制"):ExfilControl.Draw(content);break;
    case ("传送与导航","地图过图"):TransitDisplay.DrawPage(content);break;
    case ("人物与移动","交互能力"):InteractionAbilities.Draw(content);break;
    case ("物品与装备","添加物品"):ItemSpawner.Draw(content);break;
    case ("物品与装备","玩家枪械预设"):PlayerWeaponPresets.Draw(content);break;
    case ("物品与装备","整套装备"):LoadoutPlans.Draw(content);break;
    case ("数据","仪式圈"):CultistCircleControl.Draw(content);break;
    case ("数据","存档备份"):ProfileBackupPanel.Draw(content);break;
    case ("数据","JSON 编辑"):ProfileJsonEditorPanel.Draw(content);break;
    case ("设置与热键","全部热键"):HotkeyPage.Draw(content);break;
    case ("设置与热键","版本更新"):UpdateChecker.Draw(content);break;
    case (MenuSections.Personalization,"JavaScript"):CornerVersionControl.DrawScript(content);break;
    case (MenuSections.Personalization,"左下角文字"):CornerVersionControl.Draw(content);break;
    case (MenuSections.Personalization,"匹配文字"):MatchmakingTextControl.Draw(content);break;
    case ("战局与物资","结算经验"):RaidExperiencePanel.Draw(content);break;
    case ("设置与热键","配置方案"):ConfigProfiles.Draw(content);break;
    case ("设置与热键","日志与诊断"):DiagnosticsPanel.DrawLogs(content);break;
    case (MenuSections.Personalization,"事件通知"):RaidNotifications.DrawSettings(content);break;
     case (MenuSections.Personalization,"主题与布局"):DrawAppearance(content);break;
    case ("开发工具","命令控制台"):CommandoConsole.Draw(content);break;
    default:DrawSettings(content);break;
   }
  }
 static void DrawAppearance(Rect content){float height=1200+slots.Values.Count(slot=>slot.AutoSize!=null)*48+slots.Count*65;scroll=GUI.BeginScrollView(content,scroll,new Rect(0,0,content.width-20,height));Appearance(new Rect(0,0,content.width-26,height));GUI.EndScrollView();}
 static Vector2 funScroll;
 static void DrawFunFeatures(Rect content){
  var entries=config.Select(pair=>pair.Value).Where(e=>MenuSections.Number(e.Definition.Section)==61).ToArray();
  funScroll=GUI.BeginScrollView(content,funScroll,new Rect(0,0,content.width-22,entries.Length*102));try{for(int i=0;i<entries.Length;i++)DrawEntry(entries[i],new Rect(0,i*102,content.width-28,92));}finally{GUI.EndScrollView();}
 }
 static void DrawSettings(Rect content){
  filter=Field(new Rect(content.x,content.y,content.width,30),filter);if(filter.Length==0)Label(new Rect(content.x+12,content.y,content.width-24,30),"搜索本页功能名称…",Color.Lerp(Text,Background,.55f),12);
  visibleEntries??=config.Select(pair=>pair.Value).Where(e=>e.Definition.Section!="24. Interface"&&e.Definition.Section!="25. Aim exclusions"&&e.Definition.Section!="32. 状态悬浮窗"&&!PlayerEspSecondary(e)).ToArray();
  var groups=visibleEntries.Where(e=>MenuSections.OnPage(category,otherPage,e.Definition.Section,e.Definition.Key)&&(filter.Length==0||Name(e).Contains(filter,StringComparison.OrdinalIgnoreCase)||e.Definition.Key.Contains(filter,StringComparison.OrdinalIgnoreCase))).GroupBy(Category).OrderBy(g=>MenuSections.Number(g.Key)).ToArray();
  var view=new Rect(content.x,content.y+44,content.width,content.height-44);int columns=view.width>=660?2:1;float cardWidth=(view.width-24-12*(columns-1))/columns;float total=groups.Sum(g=>MathF.Ceiling(g.Count(e=>!PlayerEspPrimary(e))/(float)columns)*102+44+(g.Any(PlayerEspPrimary)?PlayerEspHeight(view.width-28)+12:0))+76;
  scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,view.width-20,Math.Max(view.height-1,total)));float y=0;foreach(var group in groups){Label(new Rect(4,y,view.width-28,28),MenuSections.Heading(group.Key),Accent,14);y+=38;var playerEsp=group.FirstOrDefault(PlayerEspPrimary);if(playerEsp!=null){float height=PlayerEspHeight(view.width-28);DrawPlayerEspViews(playerEsp,new Rect(4,y,view.width-28,height));y+=height+12;}int n=0;foreach(var entry in group.Where(e=>!PlayerEspPrimary(e))){DrawEntry(entry,new Rect(4+n%columns*(cardWidth+12),y+n/columns*102,cardWidth,92));n++;}y+=MathF.Ceiling(n/(float)columns)*102+6;}
  if(groups.Length==0)Paragraph(new Rect(8,8,view.width-36,60),"没有匹配的功能。可清空搜索，或用右上角“热键”查看本类快捷键。",null,13);
  if(category=="镜头与画面"&&otherPage=="战斗信息"&&Button(new Rect(4,y,240,32),"预览受击方向（不损血）")){IncomingDamage.Preview();Close();}if(category=="人物与移动"&&otherPage=="生存防护")SurvivalAssist.DrawActions(new Rect(4,y,view.width-28,56));GUI.EndScrollView();
 }
 static CnConfig.ConfigurationManagerAttributes? Metadata(ConfigEntryBase entry)=>entry.Description.Tags.OfType<CnConfig.ConfigurationManagerAttributes>().FirstOrDefault();
 internal static ConfigEntryBase[] EntriesForPage(string pageCategory,string pageName){
  visibleEntries??=config.Select(pair=>pair.Value).Where(e=>e.Definition.Section!="24. Interface"&&e.Definition.Section!="25. Aim exclusions"&&e.Definition.Section!="32. 状态悬浮窗"&&!PlayerEspSecondary(e)).ToArray();
  return visibleEntries.Where(e=>MenuSections.OnPage(pageCategory,pageName,e.Definition.Section,e.Definition.Key)).ToArray();
 }
 static string Category(ConfigEntryBase entry)=>Metadata(entry)?.Category??entry.Definition.Section;
 static string Name(ConfigEntryBase entry)=>I18n.Text(Metadata(entry)?.DispName??entry.Definition.Key);
 internal static void DrawEntry(ConfigEntryBase entry,Rect rect,string? displayName=null){
  if(DrawPlayerEspViews(entry,rect))return;
  Surface(rect,Color.Lerp(Background,Text,.035f),9);rect=new Rect(rect.x+13,rect.y+9,rect.width-26,rect.height-18);
  Label(new Rect(rect.x,rect.y,rect.width,25),displayName??Name(entry),null,13);
  rect.y+=34;rect.height=30;
  var value=entry.BoxedValue;
  if(value is bool flag){if(Button(new Rect(rect.x,rect.y,108,28),flag?"●  已开启":"○  已关闭",flag))entry.BoxedValue=!flag;}
  else if(value is BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut shortcut){
   if(Button(rect,ShortcutBindings.Label(shortcut)+"  · 点击后按键",capture==entry))capture=entry;
   if(capture==entry&&Event.current.type==EventType.KeyDown){var key=Event.current.keyCode;if(key==KeyCode.Escape)capture=null;else if(key!=KeyCode.None&&!ShortcutBindings.IsModifier(key)){entry.BoxedValue=ShortcutBindings.Capture(key);capture=null;}Event.current.Use();}
   if(capture==entry)for(int button=1;button<=6;button++)if(Input.GetMouseButtonDown(button)){entry.BoxedValue=ShortcutBindings.Capture((KeyCode)((int)KeyCode.Mouse0+button));capture=null;if(Event.current.type is not (EventType.Repaint or EventType.Layout))Event.current.Use();break;}
  }
  else if(value is KeyCode key){
   if(Button(rect,ShortcutBindings.Label(entry)+"  · 点击后按键",capture==entry)){capture=entry;}
   if(capture==entry&&Event.current.type==EventType.KeyDown){var pressed=Event.current.keyCode;if(pressed==KeyCode.Escape)capture=null;else if(pressed!=KeyCode.None&&(!ShortcutBindings.LegacyControl(entry)||!ShortcutBindings.IsModifier(pressed))){entry.BoxedValue=pressed;capture=null;}Event.current.Use();}
   if(capture==entry)for(int button=1;button<=6;button++)if(Input.GetMouseButtonDown(button)){entry.BoxedValue=(KeyCode)((int)KeyCode.Mouse0+button);capture=null;if(Event.current.type is not (EventType.Repaint or EventType.Layout))Event.current.Use();break;}
  }
  else if(value is NightVisionStyle or NightVisionMask){var options=Enum.GetValues(value.GetType()).Cast<object>().ToArray();string LabelFor(object option)=>I18n.Text(option is NightVisionStyle style?NightVisionRules.Name(style):NightVisionRules.Name((NightVisionMask)option));int selected=Array.IndexOf(options,value);int choice=ClickSelect.Draw(rect,"night-vision:"+entry.Definition.Key,LabelFor(value),options.Select(LabelFor).ToArray(),selected);if(choice>=0)entry.BoxedValue=options[choice];}
  else if(value.GetType().IsEnum){var values=value is AimMode?(Array)AimModes.All:Enum.GetValues(value.GetType());int current=Array.IndexOf(values.Cast<object>().ToArray(),value);if(Button(rect,EnumName(value)+"   ›"))entry.BoxedValue=values.GetValue((current+1)%values.Length)!;}
  else if(value is int||value is float||value is double){
   double low=0,high=value is int?100:5;
   var range=entry.Description.AcceptableValues;
   if(range!=null){var type=range.GetType();var min=type.GetProperty("MinValue")?.GetValue(range);var max=type.GetProperty("MaxValue")?.GetValue(range);if(min!=null&&max!=null){low=Convert.ToDouble(min);high=Convert.ToDouble(max);}}
   var sliderBounds=entry.Description.Tags.OfType<ConfigLimits.SliderBounds>().FirstOrDefault();if(sliderBounds!=null){low=sliderBounds.Minimum;high=sliderBounds.Maximum;}
   double number=Convert.ToDouble(value);string prior=drafts.TryGetValue(entry,out var draft)?draft:number.ToString("0.##",CultureInfo.InvariantCulture);
   string raw=Field(new Rect(rect.x,rect.y,100,30),prior);
   if(raw!=prior){
    drafts[entry]=raw;
    object? requested=null;
    if(value is int&&int.TryParse(raw,NumberStyles.Integer,CultureInfo.InvariantCulture,out int integer))requested=integer;
    else if(value is float&&float.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out float real)&&float.IsFinite(real))requested=real;
    else if(value is double&&double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out double precise)&&double.IsFinite(precise))requested=precise;
    if(requested!=null&&(range==null||range.IsValid(requested)))entry.BoxedValue=requested;
   }
   float chosen=Slider(new Rect(rect.x+112,rect.y+8,Math.Max(30,rect.width-112),20),(float)Math.Clamp(number,low,high),(float)low,(float)high);
   if(Math.Abs(chosen-Math.Clamp(number,low,high))>Math.Max(.0001,(high-low)/2000)){entry.BoxedValue=value is int?(object)(int)Math.Round(chosen):value is double?(object)(double)chosen:chosen;drafts.Remove(entry);}
  }else if(value is string str){var raw=(entry.Definition.Key=="Update proxy password"?(Func<Rect,string,string>)PasswordField:Field)(new Rect(rect.x,rect.y,rect.width,30),str);if(raw!=str)entry.BoxedValue=raw;}
  else Label(rect,value.ToString()??"");
 }
 static ConfigEntryBase? capture;
 internal static void SetKeyBinding(ConfigEntryBase entry,object value){if(capture==entry)capture=null;entry.BoxedValue=value;}
 static string EnumName(object value)=>value switch{RaidSeason season=>LiveSeasonControl.Name(season),KillEffectStyle effect=>effect switch{KillEffectStyle.Pulse=>"脉冲环",KillEffectStyle.Sparks=>"碎光",_=>"脉冲环与碎光"},BossNameLanguage language=>language==BossNameLanguage.English?"英文":"俄文",AimMode mode=>CnConfig.AimName(mode),ExfilPanelMode mode=>mode==ExfilPanelMode.Off?"关闭":mode==ExfilPanelMode.Hold?"按住显示":"常开",ExfilMarkerMode mode=>mode==ExfilMarkerMode.Off?"关闭":mode==ExfilMarkerMode.Nearest?"最近":"全部",AimTargetPart part=>new[]{"头部","胸部","腹部","左臂","右臂","左腿","右腿"}[(int)part],_=>value.ToString()??""};
 static void Appearance(Rect rect){
  UiScale.DrawControls(new Rect(rect.x,rect.y,rect.width,122));rect.y+=140;
  Label(new Rect(rect.x,rect.y,rect.width,30),"选择主题",Text,18);
  var names=new[]{"深海蓝","石墨绿","暖琥珀","浅色","纯黑极客","暗夜赤焰","午夜极光","曜石紫"};
  var colors=new[]{new[]{"#111827","#E5EDF5","#38BDF8"},new[]{"#171C19","#E8EEE9","#86CFA5"},new[]{"#221B17","#F4E9DB","#F0B866"},new[]{"#E5EAF1","#192536","#1672B8"},new[]{"#060709","#ECF2F8","#00E5FF"},new[]{"#080709","#F5ECEC","#FF4D6D"},new[]{"#0D131F","#E6F1F8","#4FE3C1"},new[]{"#16131F","#ECE8F8","#B58CFF"}};
  float themeW=rect.width/4;
  for(int i=0;i<names.Length;i++)if(Button(new Rect(rect.x+(i%4)*themeW,rect.y+40+(i/4)*42,themeW-6,36),names[i])){background.Value=colors[i][0];text.Value=colors[i][1];accent.Value=colors[i][2];hex="";}
  rect.y+=44;
  Label(new Rect(rect.x,rect.y+98,rect.width,24),"自定义颜色");
  var roles=new[]{"背景","文字","强调色"};var entries=new[]{background,text,accent};
  for(int i=0;i<3;i++)if(Button(new Rect(rect.x+i*100,rect.y+130,92,30),roles[i],colorRole==i)){colorRole=i;hex="";}
  if(hex.Length==0)hex=entries[colorRole].Value;
  string nextHex=Field(new Rect(rect.x,rect.y+174,180,30),hex);
  if(nextHex!=hex){hex=nextHex;if(ColorUtility.TryParseHtmlString(hex,out _))entries[colorRole].Value=hex;}
  var swatches=new[]{"#38BDF8","#86CFA5","#F0B866","#C4A6FF","#F58AA7","#FFFFFF","#111827","#E5EAF1"};
  for(int i=0;i<swatches.Length;i++){var r=new Rect(rect.x+i*42,rect.y+220,34,30);Fill(r,Parse(swatches[i],Color.white));if(GUI.Button(r,I18n.Text(""),GUIStyle.none)){entries[colorRole].Value=swatches[i];hex=swatches[i];}}
  Label(new Rect(rect.x,rect.y+272,rect.width,24),$"面板不透明度  {opacity.Value:P0}");
  float next=Slider(new Rect(rect.x,rect.y+306,rect.width,22),opacity.Value,.15f,1f);if(Math.Abs(next-opacity.Value)>.005f)opacity.Value=next;
  var preview=new Rect(rect.x,rect.y+350,rect.width,80);Panel(preview);Label(new Rect(preview.x+15,preview.y+8,preview.width-30,24),"实时预览  /  弹夹信息",Accent,16);Label(new Rect(preview.x+15,preview.y+39,preview.width-30,25),"5.56×45 mm  ·  30 / 30  ·  穿透 40");
  DrawEntry(animeBackgrounds,new Rect(rect.x,rect.y+450,Math.Min(270,rect.width),80));
  rect.y+=96;
  if(Button(new Rect(rect.x,rect.y+450,170,36),"拖动布局")){editing=true;drag="";}
  if(Button(new Rect(rect.x+180,rect.y+450,170,36),"恢复默认位置"))ResetPositions();
  Label(new Rect(rect.x,rect.y+500,rect.width,22),"设置自动保存 · 右 Shift / Esc 关闭",Text,12);
  DrawEntry(menuKey,new Rect(rect.x,rect.y+540,rect.width,92));
  FloatingStatus.DrawSettings(new Rect(rect.x,rect.y+658,rect.width,160));
  float top=rect.y+840;Label(new Rect(rect.x,top,rect.width,28),"各悬浮窗不透明度",Accent,17);
  Label(new Rect(rect.x,top+30,rect.width,24),"仅调整底板与装饰；0% 底板透明，文字始终清晰可见。",Text,12);
  top+=65;
  foreach(var pair in slots.Where(p=>p.Value.AutoSize!=null)){var automatic=pair.Value.AutoSize!;if(Button(new Rect(rect.x,top,Math.Min(390,rect.width),32),AutoSizeLabel(pair.Key,automatic.Value),automatic.Value))automatic.Value=!automatic.Value;top+=48;}
  foreach(var slot in slots.Values){Label(new Rect(rect.x,top,rect.width,26),$"{slot.Name} · 不透明度 {slot.Opacity.Value:P0}");float chosen=Slider(new Rect(rect.x,top+32,Math.Max(60,rect.width-140),20),slot.Opacity.Value,0,1);if(Math.Abs(chosen-slot.Opacity.Value)>.001f)slot.Opacity.Value=chosen;if(Button(new Rect(rect.xMax-128,top+23,128,30),"恢复 100%"))slot.Opacity.Value=1;top+=65;}
 }
 static void DrawLayout(){
  var e=Event.current;bool released=e.type==EventType.MouseUp;
  var toolbar=new Rect(Math.Max(12,Screen.width-392),12,380,Math.Min(470,Screen.height-24));
  var ordered=OrderedSlots().ToArray();
  foreach(var pair in ordered){var slot=pair.Value;var initial=pair.Key=="raidclock"?RaidClock.DefaultBounds():pair.Key=="chat"?RaidChat.DefaultBounds():pair.Key==RaidNotifications.Slot?RaidNotifications.DefaultBounds():pair.Key==WeaponDetailsHud.Slot?WeaponDetailsHud.DefaultBounds():slot.Initial;Place(pair.Key,initial);}
  // Hit test in reverse paint order so an overlap always selects the front window.
  if(e.type==EventType.MouseDown&&e.button==0&&!toolbar.Contains(e.mousePosition)){
   foreach(var pair in ordered.Reverse()){
    var bounds=pair.Value.Bounds;if(!bounds.Contains(e.mousePosition))continue;
    SelectLayoutSlot(pair.Key);bool resize=pair.Key!=RaidNotifications.Slot&&new Rect(bounds.xMax-21,bounds.yMax-21,21,21).Contains(e.mousePosition);
    drag=resize?"resize:"+pair.Key:pair.Key;resizeOrigin=bounds.position;dragOffset=resize?bounds.size-(e.mousePosition-bounds.position):e.mousePosition-bounds.position;e.Use();break;
   }
  }
  if(e.type==EventType.MouseDrag&&drag.Length>0){
   bool resize=drag.StartsWith("resize:",StringComparison.Ordinal);string id=resize?drag[7..]:drag;
   if(slots.TryGetValue(id,out var slot)){
    if(resize){if(slot.AutoSize!=null)slot.AutoSize.Value=false;var size=e.mousePosition-resizeOrigin+dragOffset;slot.Width.Value=Math.Clamp(size.x,60,Math.Max(60,Screen.width));slot.Height.Value=Math.Clamp(size.y,24,Math.Max(24,Screen.height));MoveSlot(id,resizeOrigin,new Rect(resizeOrigin,new Vector2(slot.Width.Value,slot.Height.Value)));}
    else MoveSlot(id,e.mousePosition-dragOffset,slot.Bounds);
    Place(id,slot.Initial);e.Use();
   }
  }
  foreach(var pair in ordered){var slot=pair.Value;var bounds=slot.Bounds;PictureWindows.DrawPreview(pair.Key);Panel(bounds,PictureWindows.Contains(pair.Key)?.12f:.7f);Label(new Rect(bounds.x+8,bounds.y,Math.Max(40,bounds.width-16),26),slot.Name+" · 拖动",Accent);
   if(pair.Key==layoutSelection)BoxSelection(bounds);
   if(pair.Key!=RaidNotifications.Slot){
    var grip=new Rect(bounds.xMax-21,bounds.yMax-21,21,21);for(int i=0;i<3;i++)RaidLoot.Line(new Vector2(grip.x+7+i*4,grip.yMax-3),new Vector2(grip.xMax-3,grip.y+7+i*4),Accent,1.5f);
    Label(new Rect(bounds.x+8,bounds.y+25,Math.Max(30,bounds.width-34),22),$"{bounds.width:F0} × {bounds.height:F0}",Text,11);
   }
  }
  // The slot hit tests exclude toolbar bounds, so drawing its controls last
  // keeps both control IDs and visual stacking consistent on every GUI event.
  DrawLayoutToolbar(toolbar);
  if(released){drag="";config.Save();}
 }
 static bool DrawLayoutToolbar(Rect toolbar){
  Panel(toolbar);Label(new Rect(toolbar.x+14,toolbar.y+5,350,26),"布局编辑 · 拖动信息框",Accent,17);
  if(Button(new Rect(toolbar.x+14,toolbar.y+42,160,30),"完成并返回")){editing=false;drag="";config.Save();return true;}
  if(Button(new Rect(toolbar.x+186,toolbar.y+42,178,30),"恢复默认位置"))ResetPositions();
  Label(new Rect(toolbar.x+14,toolbar.y+78,350,24),"各信息框：拖动右下角调整大小",Text,12);
  layoutScroll=GUI.BeginScrollView(new Rect(toolbar.x+8,toolbar.y+108,toolbar.width-16,Math.Max(1,toolbar.height-116)),layoutScroll,new Rect(0,0,toolbar.width-36,390));
  try{DrawLayerControls(new Rect(6,0,toolbar.width-48,190));PictureWindows.Toolbar(new Rect(6,206,toolbar.width-48,184));}finally{GUI.EndScrollView();}
  var e=Event.current;if(toolbar.Contains(e.mousePosition)&&(e.isMouse||e.type==EventType.ScrollWheel))e.Use();
  return false;
 }
 static string AutoSizeLabel(string id,bool automatic)=>id==WeaponDetailsHud.Slot?(automatic?"枪械窗大小 · 自适应":"枪械窗大小 · 手动"):(automatic?"分析窗大小 · 自适应":"分析窗大小 · 手动");
 static void ResetPositions(){foreach(var slot in slots.Values){slot.X.Value=-1;slot.Y.Value=-1;slot.Width.Value=-1;slot.Height.Value=-1;if(slot.AutoSize!=null)slot.AutoSize.Value=true;}}
}
