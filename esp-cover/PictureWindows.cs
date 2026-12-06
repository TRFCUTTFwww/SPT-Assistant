using System.Text.Json;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class PictureWindows {
 internal sealed class Saved {public string Id{get;set;}="";public string File{get;set;}="";public string Name{get;set;}="";public bool Enabled{get;set;}=true;}
 sealed class Window(Saved saved){internal Saved Saved=saved;internal readonly string Key="picture-"+saved.Id;internal DecodedPicture? Image;internal Task<DecodedPicture>? Loading;internal Texture2D? Texture;internal int Frame=-1;internal double Started;internal string Error="";}
 static readonly List<Window> windows=[];
 static readonly Dictionary<string,Window> byKey=new(StringComparer.Ordinal);
 static CancellationTokenSource cancel=new();
 static Task<string?>? picking;static string home="";static int selected,uploadCursor;static string notice="";
 static string ListPath=>Path.Combine(home,"windows.json");
 internal static bool CanReload=>picking==null;
 internal static bool Contains(string id)=>byKey.ContainsKey(id);
 internal static void SelectForLayout(string id){if(byKey.TryGetValue(id,out var w))selected=windows.IndexOf(w);}
 static string Key(Window w)=>w.Key;
 internal static void Initialize(string directory){
  home=Path.Combine(directory,"picture-windows");Directory.CreateDirectory(home);cancel=new();
  try{foreach(var saved in JsonSerializer.Deserialize<Saved[]>(File.Exists(ListPath)?File.ReadAllText(ListPath):"[]")??[]){if(!Guid.TryParseExact(saved.Id,"N",out _)||Path.GetFileName(saved.File)!=saved.File||windows.Any(w=>w.Saved.Id==saved.Id))continue;Add(saved);}}
  catch(Exception e){notice="图片窗清单读取失败："+e.Message;Plugin.Self.Log.LogWarning(notice);}
 }
 static void Add(Saved saved){var w=new Window(saved);windows.Add(w);byKey.Add(Key(w),w);InterfaceMenu.AddSlot(Key(w),saved.Name,Bounds(w));Load(w);}
 static Rect Bounds(Window w){int index=windows.IndexOf(w);float side=Math.Min(320,Math.Min(Screen.width,Screen.height));return new Rect(24+(index*28)%Math.Max(1,(int)(Screen.width-side)),80+(index*28)%Math.Max(1,(int)(Screen.height-side-80)),side,side);}
 static void Load(Window w){if(w.Loading!=null)return;w.Error="";int limit=SystemInfo.maxTextureSize;var token=cancel.Token;string path=Path.Combine(home,w.Saved.File);w.Loading=Task.Run(()=>PictureDecoder.Read(path,limit,token),token);}
 static void Save(){var stage=ListPath+".tmp";File.WriteAllText(stage,JsonSerializer.Serialize(windows.Select(w=>w.Saved),new JsonSerializerOptions{WriteIndented=true}));File.Move(stage,ListPath,true);}
 static void BeginImport(){if(picking!=null)return;picking=WindowsDialogs.PickOpenFile("添加图片悬浮窗","图片 (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.ico;*.webp;*.heif;*.heic)\0*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.ico;*.webp;*.heif;*.heic\0所有文件 (*.*)\0*.*\0\0");}
 internal static void Tick(){
  if(picking?.IsCompleted==true){var done=picking;picking=null;try{if(done.GetAwaiter().GetResult() is {} source){string id=Guid.NewGuid().ToString("N"),file=id+Path.GetExtension(source).ToLowerInvariant();File.Copy(source,Path.Combine(home,file));Add(new(){Id=id,File=file,Name=Path.GetFileName(source)});selected=windows.Count-1;InterfaceMenu.SelectLayoutSlot(Key(windows[selected]));Save();notice="已添加图片窗；可继续添加其他图片。";}}catch(Exception e){notice=e.Message;FeatureToasts.Show(notice);}}
  long started=System.Diagnostics.Stopwatch.GetTimestamp();
  for(int visited=0;visited<windows.Count;visited++){
   if(visited>0&&System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds>=4)break;
   uploadCursor%=windows.Count;var w=windows[uploadCursor];uploadCursor=(uploadCursor+1)%windows.Count;
   if(w.Loading?.IsCompleted==true){var done=w.Loading;w.Loading=null;try{var image=done.GetAwaiter().GetResult();var texture=new Texture2D(image.Width,image.Height,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};if(w.Texture!=null)UnityEngine.Object.Destroy(w.Texture);w.Texture=texture;w.Image=image;w.Frame=-1;w.Started=Time.unscaledTimeAsDouble;w.Error="";}catch(Exception e){w.Error=e.Message;FeatureToasts.Show(w.Saved.Name+"："+w.Error);}}
   if(w.Image==null||w.Texture==null||!w.Saved.Enabled||!InterfaceMenu.PreviewImageVisible(Key(w))||InterfaceMenu.SlotOpacity(Key(w))<=0||DirectorStage.HudHidden&&!InterfaceMenu.Editing)continue;
   int frame=PictureDecoder.FrameAt(w.Image,Time.unscaledTimeAsDouble-w.Started);if(frame==w.Frame)continue;
   try{var bytes=w.Image.Frames[frame].Rgba;unsafe{fixed(byte* pixels=bytes)w.Texture.LoadRawTextureData((IntPtr)pixels,bytes.Length);}w.Texture.Apply(false,false);w.Frame=frame;}
   catch(Exception e){w.Error=e.Message;w.Image=null;UnityEngine.Object.Destroy(w.Texture);w.Texture=null;FeatureToasts.Show(w.Saved.Name+"："+w.Error);}
  }
 }
 internal static void QueueWindows(){if(Event.current.type!=EventType.Repaint)return;foreach(var w in windows)if(w.Saved.Enabled&&w.Texture!=null&&w.Frame>=0)InterfaceMenu.QueueWindow(Key(w),()=>DrawWindow(w));}
 internal static void DrawPreview(string id){if(InterfaceMenu.PreviewImageVisible(id)&&byKey.TryGetValue(id,out var w))DrawWindow(w);}
 static void DrawWindow(Window w){
  if(Event.current.type!=EventType.Repaint||!w.Saved.Enabled||w.Texture==null||w.Frame<0)return;
  using var opacity=InterfaceMenu.BeginWindow(Key(w));var rect=InterfaceMenu.Place(Key(w),Bounds(w));var previous=GUI.color;
  try{GUI.color=InterfaceMenu.WindowTint(Color.white);GUI.DrawTexture(rect,w.Texture,ScaleMode.ScaleToFit,true);}finally{GUI.color=previous;}
 }
 internal static void Toolbar(Rect rect){
  float x=rect.x,y=rect.y,width=rect.width;
  if(InterfaceMenu.Button(new(x,y,width,28),picking==null?"添加图片悬浮窗":"正在选择图片…")&&picking==null)BeginImport();y+=34;
  if(windows.Count==0){InterfaceMenu.Paragraph(new(x,y,width,52),"可添加多个图片窗。GIF 保留动画；HEIF 使用 Windows 图像扩展。",null,11);return;}
  selected=Math.Clamp(selected,0,windows.Count-1);
  if(InterfaceMenu.Button(new(x,y,32,26),"‹")){selected=(selected+windows.Count-1)%windows.Count;InterfaceMenu.SelectLayoutSlot(Key(windows[selected]));}
  if(InterfaceMenu.Button(new(x+width-32,y,32,26),"›")){selected=(selected+1)%windows.Count;InterfaceMenu.SelectLayoutSlot(Key(windows[selected]));}
  var w=windows[selected];InterfaceMenu.Label(new(x+38,y,width-76,26),$"{selected+1}/{windows.Count}  {w.Saved.Name}",null,11);y+=31;
  if(InterfaceMenu.Button(new(x,y,96,26),w.Saved.Enabled?"显示 · 开":"显示 · 关",w.Saved.Enabled)){w.Saved.Enabled=!w.Saved.Enabled;Save();}
  if(InterfaceMenu.Button(new(x+104,y,96,26),"重新读取"))Load(w);
  if(InterfaceMenu.Button(new(x+208,y,width-208,26),"移除此窗")){windows.Remove(w);byKey.Remove(Key(w));InterfaceMenu.RemoveSlot(Key(w));if(w.Texture!=null)UnityEngine.Object.Destroy(w.Texture);Observe(w.Loading);Save();File.Delete(Path.Combine(home,w.Saved.File));return;}y+=31;
  float opacity=InterfaceMenu.SlotOpacity(Key(w));InterfaceMenu.Label(new(x,y,104,24),"透明度 "+opacity.ToString("P0"),null,11);InterfaceMenu.SetSlotOpacity(Key(w),GUI.HorizontalSlider(new(x+110,y+7,width-110,18),opacity,0,1));y+=26;
  InterfaceMenu.Paragraph(new(x,y,width,36),w.Error.Length>0?w.Error:w.Loading!=null?"正在解码图片…":notice,null,10);
 }
 static void Observe(Task? task){if(task!=null)_=task.ContinueWith(t=>{_=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);}
 internal static void Shutdown(){cancel.Cancel();foreach(var w in windows){if(w.Texture!=null)UnityEngine.Object.Destroy(w.Texture);Observe(w.Loading);}Observe(picking);windows.Clear();byKey.Clear();picking=null;cancel.Dispose();}
}
