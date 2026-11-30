using UnityEngine;

namespace LocalSpt5Esp;

// The popup is drawn after every panel, outside any list's scroll clip. Input is
// consumed before panels draw so a selection cannot click a control underneath.
internal static class ClickSelect {
 const float Row=30;
 static string open="",pending="";
 static string[] labels=[];
 static int result=-1,top,highlight;
 static bool seen;
 static float popupScale=1;
 static Rect anchor,popup;
 internal static bool IsOpen=>open.Length>0;

 internal static void Begin(){
  seen=false;
  if(open.Length==0)return;
  var e=Event.current;
  if(e.type==EventType.ScrollWheel){
   if(popup.Contains(e.mousePosition))top=Math.Clamp(top+(int)Math.Sign(e.delta.y)*3,0,Math.Max(0,labels.Length-Visible));
   else Close();
   e.Use();return;
  }
  if(e.type==EventType.KeyDown){
   if(e.keyCode==KeyCode.Escape)Close();
   else if(e.keyCode is KeyCode.Return or KeyCode.KeypadEnter){pending=open;result=highlight;Close();}
   else if(e.keyCode is KeyCode.UpArrow or KeyCode.DownArrow){
    highlight=Math.Clamp(highlight+(e.keyCode==KeyCode.UpArrow?-1:1),0,Math.Max(0,labels.Length-1));
    top=Math.Clamp(highlight<top?highlight:highlight>=top+Visible?highlight-Visible+1:top,0,Math.Max(0,labels.Length-Visible));
   }
   e.Use();return;
  }
  if(e.type==EventType.MouseDown){
   SelectAt(e.mousePosition,e.button);e.Use();return;
  }
  if(e.isMouse)e.Use();
 }
 internal static void SelectAt(Vector2 point,int button){
  if(button==0&&popup.Contains(point)){
   int index=top+(int)((point.y-popup.y-4*popupScale)/(Row*popupScale));
   if(index>=top&&index<Math.Min(labels.Length,top+Visible)&&point.y>=popup.y+4*popupScale){pending=open;result=index;}
  }
  Close();
 }
 static int Visible=>Math.Min(labels.Length,Math.Max(1,Math.Min(10,(int)((UnityEngine.Screen.height-24*popupScale)/(Row*popupScale)))));
 internal static void Close(){open="";labels=[];}

 internal static int Draw(Rect rect,string id,string caption,string[] choices,int selected=-1){
  int chosen=-1;
  if(pending==id){chosen=result>=0&&result<choices.Length?result:-1;pending="";result=-1;}
  if(open==id&&choices.Length==0)Close();
  if(!GUI.enabled){if(open==id)Close();chosen=-1;}
  bool clicked=InterfaceMenu.Button(rect,"",open==id);
  InterfaceMenu.Label(new(rect.x+8,rect.y,Math.Max(1,rect.width-32),rect.height),caption,null,12);
  InterfaceMenu.Label(new(rect.xMax-24,rect.y,20,rect.height),open==id?"▴":"▾",InterfaceMenu.Accent,13,false,false);
  if(clicked&&choices.Length>0){
   if(open==id)Close();
   else{open=id;labels=choices;highlight=Math.Clamp(selected,0,choices.Length-1);top=Math.Max(0,highlight-4);UnityCompat.FocusControl("");}
  }
  if(open==id){
   seen=true;labels=choices;
   // GUIToScreenPoint includes the current scroll view's transform. Convert to
   // the root OnGUI coordinate space, whose origin is captured by BeginFrame.
   var position=LocalSpt5Esp.UnityCompat.GuiToScreenPoint(rect.position)-rootOrigin;
   popupScale=UiScale.Current;
   anchor=new(position.x,position.y,rect.width*popupScale,rect.height*popupScale);
   float width=Math.Min(Math.Max(220,rect.width)*popupScale,UnityEngine.Screen.width-16*popupScale),height=(Visible*Row+8)*popupScale;
   float y=anchor.yMax+4*popupScale;
   if(y+height>UnityEngine.Screen.height-8*popupScale)y=Math.Max(8*popupScale,anchor.y-height-4*popupScale);
   popup=new(Math.Clamp(anchor.x,8*popupScale,Math.Max(8*popupScale,UnityEngine.Screen.width-width-8*popupScale)),y,width,height);
   top=Math.Clamp(top,0,Math.Max(0,labels.Length-Visible));
  }
  return chosen;
 }
 static Vector2 rootOrigin;
 internal static void BeginFrame(){UnityCompat.BeginGuiFrame();rootOrigin=LocalSpt5Esp.UnityCompat.GuiToScreenPoint(Vector2.zero);Begin();}
 internal static void EndFrame(){
  pending="";result=-1;
  if(open.Length==0)return;
  if(!seen){Close();return;}
  bool enabled=GUI.enabled;int depth=LocalSpt5Esp.UnityCompat.GetGuiDepth();GUI.enabled=true;LocalSpt5Esp.UnityCompat.SetGuiDepth(-20000);
  using var uiScale=UiScale.Begin(popupScale);
  var bounds=new Rect(popup.position/popupScale,popup.size/popupScale);
  try{
   InterfaceMenu.Surface(new(bounds.x+2,bounds.y+4,bounds.width,bounds.height),new Color(0,0,0,.6f),7);
   var background=InterfaceMenu.Background;background.a=1;
   InterfaceMenu.Surface(bounds,background,7);
   for(int i=0;i<Visible;i++){
    int index=top+i;var r=new Rect(bounds.x+4,bounds.y+4+i*Row,bounds.width-12,Row-2);
    bool hover=r.Contains(Event.current.mousePosition);
    if(hover||index==highlight)InterfaceMenu.Surface(r,new(InterfaceMenu.Accent.r,InterfaceMenu.Accent.g,InterfaceMenu.Accent.b,.18f),4);
    InterfaceMenu.Label(new(r.x+6,r.y,r.width-12,r.height),labels[index],hover?InterfaceMenu.Accent:InterfaceMenu.Text,12);
   }
   if(labels.Length>Visible){
    float track=bounds.height-8,thumb=track*Visible/labels.Length;
    InterfaceMenu.Surface(new(bounds.xMax-5,bounds.y+4+top*(track-thumb)/(labels.Length-Visible),3,thumb),InterfaceMenu.Accent,1);
   }
  }finally{GUI.enabled=enabled;LocalSpt5Esp.UnityCompat.SetGuiDepth(depth);}
 }
}
