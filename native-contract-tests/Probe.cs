using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Local.ModHost;
using UnityEngine;
namespace TextInputProbe;
public sealed class Probe : IHotModule {
 public int ApiVersion=>1;
 public string Version=>"1.0.0";
 public bool CanReload=>true;
 ModuleContext? context; bool done; AssemblyLoadContext? isolated;
 const BindingFlags Flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
 public void Initialize(ModuleContext value){context=value;}
 public void Tick(){} public void LateTick(){}
 public void Shutdown(){isolated?.Unload();isolated=null;}
 public void Draw(){
  if(done||context==null||Event.current.type!=EventType.Repaint)return;done=true;
  var saved=Event.current;var matrix=GUI.matrix;int keyboard=GUIUtility.keyboardControl,hot=GUIUtility.hotControl;bool enabled=GUI.enabled,changed=GUI.changed;
  string coreHash="";var results=new List<object>();var checks=new List<object>();void Check(bool pass,string name){checks.Add(new{name,pass});if(!pass)throw new Exception(name);}
  try{
   GUI.matrix=Matrix4x4.identity;GUI.enabled=true;GUIUtility.hotControl=0;
   isolated=new AssemblyLoadContext("isolated.input."+Guid.NewGuid(),true);
   isolated.Resolving+=(loader,name)=>AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name==name.Name&&a.GetName().Name!="Local.Spt5.ESP.Core");
   var bytes=File.ReadAllBytes(Path.Combine(context.DataDirectory,"core-under-test.module"));
   coreHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
   var core=isolated.LoadFromStream(new MemoryStream(bytes));var compat=core.GetType("LocalSpt5Esp.UnityCompat",true)!;
   Check(!core.GetTypes().Any(type=>type.Name.StartsWith("AiPilot",StringComparison.Ordinal)),"retired AI viewing implementation is absent");
   object? Call(string method,params object?[] args)=>compat.GetMethods(Flags).Single(m=>m.Name==method&&m.GetParameters().Length==args.Length).Invoke(null,args);
   var named=compat.GetMethod("NamedField",Flags)!;var order=(IList)compat.GetField("fieldOrder",Flags)!.GetValue(null)!;
   TextEditor Editor(int id)=>GUIUtility.GetStateObject(Il2CppInterop.Runtime.Il2CppType.Of<TextEditor>(),id).Cast<TextEditor>();
   object State(int id){var ed=Editor(id);return new{ed.text,ed.cursorIndex,ed.selectIndex,ed.stringCursorIndex,ed.stringSelectIndex,ed.focus};}
   var mappings=TextEditingUtilities.s_GlobalKeyMappings;for(int mi=0;mi<mappings.Count;mi++){var pair=mappings[mi];results.Add(new{mapping="edit-global",key=pair.Item1.key.ToString(),modifiers=pair.Item1.modifiers.ToString(),operation=pair.Item2.ToString()});}foreach(bool multiline in new[]{false,true}){
    var rect=new Rect(16,16,multiline?360:350,80);string value="12";int id=0;string name="contract"+multiline;
    void Step(EventType type,KeyCode key=KeyCode.None,char character='\0',bool namedField=true){
     Event.current=new Event{type=type,character=character,button=0,mousePosition=new Vector2(35,30)};if(key!=KeyCode.None){Event.current.keyCode=key;Event.current.modifiers=EventModifiers.FunctionKey;}Call("BeginGuiFrame");
     for(int i=0;i<(type==EventType.Layout?0:17);i++)GUIUtility.GetControlID(FocusType.Passive);
     if(namedField)Call("SetNextControlName",name);string before=value;
     value=(string)named.Invoke(null,new object[]{rect,value,-1,multiline?GUI.skin.textArea:GUI.skin.textField,multiline})!;id=(int)order[order.Count-1]!;
     results.Add(new{multiline,type=type.ToString(),key=key.ToString(),character=(int)character,before,after=value,id,actualKey=Event.current.keyCode.ToString(),modifiers=Event.current.modifiers.ToString(),eventType=Event.current.type.ToString(),keyboard=GUIUtility.keyboardControl,state=State(id)});
    }
    Step(EventType.Layout);int layoutId=id;Step(EventType.Repaint);Check(id==layoutId,"stable named ID "+multiline);Call("FocusControl",name);Step(EventType.Repaint);
    var ed=Editor(id);ed.stringCursorIndex=ed.stringSelectIndex=value.Length;results.Add(new{multiline,operation="place-end",state=State(id)});
    Step(EventType.KeyDown,character:'x');Check(value=="12x","append x "+multiline);Step(EventType.Repaint);Step(EventType.KeyDown,character:'y');Check(value=="12xy","append y "+multiline);Step(EventType.Repaint);
    Step(EventType.KeyDown,KeyCode.Backspace);Check(value=="12x","backspace "+multiline);Step(EventType.Repaint);Step(EventType.KeyDown,KeyCode.LeftArrow);Check(ed.stringCursorIndex==2,"move left "+multiline);Step(EventType.Repaint);Step(EventType.KeyDown,character:'z');Check(value=="12zx","insert at cursor "+multiline);Step(EventType.Repaint);
    ed.stringSelectIndex=0;ed.stringCursorIndex=value.Length;Step(EventType.Repaint);Step(EventType.KeyDown,character:'q');Check(value=="q","replace selection "+multiline);Step(EventType.Repaint);
    ed.stringSelectIndex=ed.stringCursorIndex=value.Length;ed.ReplaceSelection("中文😀");value=ed.text;Step(EventType.Repaint);Step(EventType.KeyDown,character:'a');Check(value=="q中文😀a","append after Unicode replacement "+multiline);Step(EventType.Repaint);
    if(multiline){Step(EventType.KeyDown,KeyCode.Return,'\n');Step(EventType.Repaint);Step(EventType.KeyDown,character:'b');Check(value=="q中文😀a\nb","multiline newline");Step(EventType.Repaint);}
   }
   int unnamedId=0;
   foreach(var type in new[]{EventType.Layout,EventType.Repaint,EventType.MouseDown,EventType.MouseUp}){
    Event.current=new Event{type=type,button=0,mousePosition=new Vector2(40,180)};Call("BeginGuiFrame");
    for(int i=0;i<(type==EventType.Layout?0:31);i++)GUIUtility.GetControlID(FocusType.Passive);
    named.Invoke(null,new object[]{new Rect(16,160,350,35),"unnamed",-1,GUI.skin.textField,false});int id=(int)order[order.Count-1]!;
    if(unnamedId==0)unnamedId=id;Check(id==unnamedId,"stable unnamed ID "+type);if(type==EventType.MouseDown)Check(GUIUtility.keyboardControl==id,"mouse focuses unnamed field");
    results.Add(new{unnamed=true,type=type.ToString(),id,actualKey=Event.current.keyCode.ToString(),modifiers=Event.current.modifiers.ToString(),eventType=Event.current.type.ToString(),keyboard=GUIUtility.keyboardControl,state=State(id)});
   }
   int first=0,second=0;
   void TabFields(EventType type,bool reverse=false){
    Event.current=new Event{type=type,keyCode=type==EventType.KeyDown?KeyCode.Tab:KeyCode.None,modifiers=reverse?EventModifiers.Shift:EventModifiers.None};Call("BeginGuiFrame");
    Call("SetNextControlName","tab-first");named.Invoke(null,new object[]{new Rect(16,220,200,30),"first",-1,GUI.skin.textField,false});first=(int)order[order.Count-1]!;
    Call("SetNextControlName","tab-second");named.Invoke(null,new object[]{new Rect(230,220,200,30),"second",-1,GUI.skin.textField,false});second=(int)order[order.Count-1]!;
   }
   TabFields(EventType.Layout);TabFields(EventType.Repaint);Call("FocusControl","tab-first");TabFields(EventType.KeyDown);Check(GUIUtility.keyboardControl==second,"Tab moves to next field");TabFields(EventType.KeyDown,true);Check(GUIUtility.keyboardControl==first,"Shift Tab moves to previous field");
  }catch(Exception error){results.Add(new{error=error.GetBaseException().ToString()});}
  finally{Event.current=saved;GUI.matrix=matrix;GUIUtility.keyboardControl=keyboard;GUIUtility.hotControl=hot;GUI.enabled=enabled;GUI.changed=changed;}
  File.WriteAllText(Path.Combine(context.DataDirectory,"contract.json"),JsonSerializer.Serialize(new{utc=DateTime.UtcNow,coreHash,checks,results},new JsonSerializerOptions{WriteIndented=true}));
 }
}
