using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
namespace LocalSpt5Esp;
internal static partial class UnityCompat {
 static Vector2 rootMouse;
 static bool guiFrame;
 internal static void BeginGuiFrame(){rootMouse=Event.current.mousePosition;guiFrame=true;nextName="";fieldOccurrences.Clear();previousFieldOrder.Clear();previousFieldOrder.AddRange(fieldOrder);fieldOrder.Clear();}
 static Vector2 RootPoint(Vector2 point){var delta=point-Event.current.mousePosition;var m=GUI.matrix;return rootMouse+new Vector2(m.m00*delta.x+m.m01*delta.y,m.m10*delta.x+m.m11*delta.y);}
 static Vector2 LocalPoint(Vector2 point){var delta=point-rootMouse;var m=GUI.matrix.inverse;return Event.current.mousePosition+new Vector2(m.m00*delta.x+m.m01*delta.y,m.m10*delta.x+m.m11*delta.y);}
 internal static void RotateAroundPivot(float angle,Vector2 pivot){
  float r=angle*Mathf.Deg2Rad,c=MathF.Cos(r),s=MathF.Sin(r);var m=Matrix4x4.identity;
  m.m00=c;m.m01=-s;m.m10=s;m.m11=c;m.m03=pivot.x*(1-c)+pivot.y*s;m.m13=pivot.y*(1-c)-pivot.x*s;GUI.matrix=GUI.matrix*m;
 }
 internal static Ray ViewportPointToRay(Camera camera,Vector3 point){
  var inverse=camera.projectionMatrix.inverse;var transform=camera.cameraToWorldMatrix;
  var near=inverse.MultiplyPoint(new Vector3(point.x*2-1,point.y*2-1,-1));
  var far=inverse.MultiplyPoint(new Vector3(point.x*2-1,point.y*2-1,1));
  var a=transform.MultiplyPoint3x4(near);var b=transform.MultiplyPoint3x4(far);return new Ray(a,(b-a).normalized);
 }
 static string nextName="",focusName="";
 static readonly Dictionary<string,int> controlIds=new();
 // Read-only overlays do not issue the same native controls on Layout and
 // Repaint. Native sequence IDs therefore cannot own editable state here.
 static readonly Dictionary<(string Scope,Rect Rect,int Occurrence),int> fieldIds=new();
 static readonly Dictionary<(string Scope,Rect Rect),int> fieldOccurrences=new();
 static readonly List<int> fieldOrder=new(),previousFieldOrder=new();
 static int FieldId(Rect rect,string name){
  if(name.Length>0){if(!controlIds.TryGetValue(name,out int named))controlIds[name]=named=GUIUtility.GetPermanentControlID();return named;}
  var location=(InterfaceMenu.TextControlScope,rect);int occurrence=fieldOccurrences.GetValueOrDefault(location);fieldOccurrences[location]=occurrence+1;
  var key=(location.Item1,rect,occurrence);
  if(!fieldIds.TryGetValue(key,out int id))fieldIds[key]=id=GUIUtility.GetPermanentControlID();
  return id;
 }
 internal static void SetNextControlName(string name){nextName=name??"";}
 internal static void FocusControl(string? name){if(string.IsNullOrEmpty(name)){GUIUtility.keyboardControl=0;focusName="";return;}focusName=name;if(controlIds.TryGetValue(name,out var id))GUIUtility.keyboardControl=id;}
 internal static string GetNameOfFocusedControl(){int id=GUIUtility.keyboardControl;foreach(var pair in controlIds)if(pair.Value==id)return pair.Key;return "";}
 internal static void PrepareTextEditor(TextEditor editor,int id,Rect rect,string text,GUIStyle style,bool multiline){
  // A reused IMGUI control can retain a selection from a longer value. Unity 6
  // converts that selection through its shaped text before Insert/Paste, so
  // synchronise the handle and bound both ends before it processes the event.
  editor.controlID=id;editor.style=style;editor.isMultiline=multiline;editor.position=rect;editor.text=text;
  editor.UpdateTextHandle();
  editor.cursorIndex=Math.Clamp(editor.cursorIndex,0,text.Length);
  editor.selectIndex=Math.Clamp(editor.selectIndex,0,text.Length);
 }
 static string NamedField(Rect rect,string text,int max,GUIStyle style,bool multiline){
  text??="";
  if(max>=0&&text.Length>max)text=text[..max];
  string name=nextName;nextName="";int id=FieldId(rect,name);
  if(GUI.enabled)fieldOrder.Add(id);
  if(name.Length>0){controlIds[name]=id;if(focusName==name){GUIUtility.keyboardControl=id;focusName="";}}
  var ev=Event.current;
  if(GUI.enabled&&GUIUtility.keyboardControl==id&&ev.type==EventType.KeyDown&&ev.keyCode==KeyCode.Tab&&!ev.control&&!ev.alt){
   int index=previousFieldOrder.IndexOf(id);
   if(index>=0&&previousFieldOrder.Count>0){GUIUtility.keyboardControl=previousFieldOrder[(index+(ev.shift?-1:1)+previousFieldOrder.Count)%previousFieldOrder.Count];ev.Use();}
  }
  if(GUIUtility.keyboardControl==id){
   var editor=GUIUtility.GetStateObject(Il2CppInterop.Runtime.Il2CppType.Of<TextEditor>(),id).Cast<TextEditor>();
   PrepareTextEditor(editor,id,rect,text,style,multiline);
  }
  var content=new GUIContent(text);GUI.DoTextField(rect,id,content,multiline,max,style);return content.text;
 }
 internal static string TextField(Rect r,string t)=>NamedField(r,t,-1,GUI.skin.textField,false);
 internal static string TextField(Rect r,string t,int max)=>NamedField(r,t,max,GUI.skin.textField,false);
 internal static string TextField(Rect r,string t,GUIStyle style)=>NamedField(r,t,-1,style,false);
 internal static string TextField(Rect r,string t,int max,GUIStyle style)=>NamedField(r,t,max,style,false);
 internal static string TextArea(Rect r,string t)=>NamedField(r,t,-1,GUI.skin.textArea,true);
 internal static string TextArea(Rect r,string t,int max)=>NamedField(r,t,max,GUI.skin.textArea,true);
 internal static string TextArea(Rect r,string t,GUIStyle style)=>NamedField(r,t,-1,style,true);
 internal static string TextArea(Rect r,string t,int max,GUIStyle style)=>NamedField(r,t,max,style,true);

 internal static Font? DefaultFont()=>GUI.skin?.font??Font.GetDefault();

 static Il2CppSystem.Collections.Generic.List<AnimatorClipInfo>? sharedClipList;
 internal static AnimatorClipInfo[] GetAnimatorClips(Animator animator,int layer,bool next){
  if(!animator)return Array.Empty<AnimatorClipInfo>();
  var list=sharedClipList??=new Il2CppSystem.Collections.Generic.List<AnimatorClipInfo>();
  list.Clear();
  if(next)animator.GetNextAnimatorClipInfo(layer,list);
  else animator.GetCurrentAnimatorClipInfo(layer,list);
  if(list.Count==0)return Array.Empty<AnimatorClipInfo>();
  var result=new AnimatorClipInfo[list.Count];
  for(int i=0;i<result.Length;i++)result[i]=list[i];
  return result;
 }

 internal sealed record DecodedAudio(int Channels,int SampleRate,float[] Samples);
 internal static AudioClip CreateAudioClip(string name,DecodedAudio audio){
  var clip=AudioClip.Create(name,audio.Samples.Length/audio.Channels,audio.Channels,audio.SampleRate,false);
  if(clip==null||!clip.SetData(new Il2CppStructArray<float>(audio.Samples),0))
   throw new IOException("音频未能写入原生剪辑。");
  return clip;
 }
 internal static DecodedAudio DecodeAudioFile(string path){
  byte[] bytes=File.ReadAllBytes(path);
  if(TryDecodeWav(bytes,out var wav))return wav;
  if(OperatingSystem.IsWindows()&&TryDecodeMediaFoundation(path,out var mf))return mf;
  throw new IOException("音频格式无法解码，请使用标准 PCM/Float WAV 或受支持的 MP3/OGG。");
 }
 static bool TryDecodeWav(byte[] bytes,out DecodedAudio audio){
  audio=null!;
  if(bytes.Length<44||Encoding.ASCII.GetString(bytes,0,4)!="RIFF"||Encoding.ASCII.GetString(bytes,8,4)!="WAVE")return false;
  int format=0,channels=0,rate=0,bits=0,align=0;ReadOnlySpan<byte> data=default;
  for(int p=12;p+8<=bytes.Length;){
   string id=Encoding.ASCII.GetString(bytes,p,4);uint size=BitConverter.ToUInt32(bytes,p+4);int start=p+8;
   if(size>(uint)(bytes.Length-start))break;
   if(id=="fmt "&&size>=16){
    format=BitConverter.ToUInt16(bytes,start);channels=BitConverter.ToUInt16(bytes,start+2);
    rate=BitConverter.ToInt32(bytes,start+4);align=BitConverter.ToUInt16(bytes,start+12);bits=BitConverter.ToUInt16(bytes,start+14);
    if(format==65534&&size>=40)format=BitConverter.ToUInt16(bytes,start+24);
   }else if(id=="data")data=bytes.AsSpan(start,(int)size);
   long next=(long)start+size+(size&1);if(next>bytes.Length)break;p=(int)next;
  }
  if(channels is <1 or >8||rate is <4000 or >192000||bits is not (8 or 16 or 24 or 32)||data.IsEmpty||format is not (1 or 3)||format==3&&bits!=32)return false;
  int step=bits/8;if(align<=0)align=channels*step;
  int count=data.Length/step;if(count<channels)return false;
  var samples=new float[count];
  for(int i=0;i<count;i++){
   var s=data.Slice(i*step,step);
   float v=format==3?BitConverter.ToSingle(s):bits==8?(s[0]-128)/128f:bits==16?BitConverter.ToInt16(s)/32768f:bits==32?BitConverter.ToInt32(s)/2147483648f:((s[0]|(s[1]<<8)|(s[2]<<16))<<8>>8)/8388608f;
   samples[i]=float.IsFinite(v)?Math.Clamp(v,-1f,1f):0f;
  }
  audio=new(channels,rate,samples);return true;
 }
 static unsafe bool TryDecodeMediaFoundation(string path,out DecodedAudio audio){
  audio=null!;
  const uint MF_VERSION=0x00020070,MF_SOURCE_READER_FIRST_AUDIO_STREAM=0xFFFFFFFC,MF_SOURCE_READERF_ENDOFSTREAM=1;
  Guid MFMediaType_Audio=new("73647561-0000-0010-8000-00AA00389B71");
  Guid MFAudioFormat_Float=new("00000003-0000-0010-8000-00AA00389B71");
  Guid MF_MT_MAJOR_TYPE=new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
  Guid MF_MT_SUBTYPE=new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
  Guid MF_MT_AUDIO_NUM_CHANNELS=new("37e48bf5-645e-4c5b-89de-ada9e29b696a");
  Guid MF_MT_AUDIO_SAMPLES_PER_SECOND=new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
  IntPtr reader=IntPtr.Zero,targetType=IntPtr.Zero,actualType=IntPtr.Zero;
  bool started=false;
  try{
   if(MFStartup(MF_VERSION,0)<0)return false;started=true;
   if(MFCreateSourceReaderFromURL(path,IntPtr.Zero,out reader)<0||reader==IntPtr.Zero)return false;
   if(MFCreateMediaType(out targetType)<0||targetType==IntPtr.Zero)return false;
   // IMFAttributes::SetGUID is vtable slot 24
   var vtTarget=*(IntPtr**)targetType;
   if(((delegate* unmanaged[Stdcall]<IntPtr,Guid*,Guid*,int>)vtTarget[24])(targetType,&MF_MT_MAJOR_TYPE,&MFMediaType_Audio)<0)return false;
   if(((delegate* unmanaged[Stdcall]<IntPtr,Guid*,Guid*,int>)vtTarget[24])(targetType,&MF_MT_SUBTYPE,&MFAudioFormat_Float)<0)return false;
   // IMFSourceReader::SetCurrentMediaType is vtable slot 7; GetCurrentMediaType is slot 5; ReadSample is slot 9
   var vtReader=*(IntPtr**)reader;
   if(((delegate* unmanaged[Stdcall]<IntPtr,uint,IntPtr,IntPtr,int>)vtReader[7])(reader,MF_SOURCE_READER_FIRST_AUDIO_STREAM,IntPtr.Zero,targetType)<0)return false;
   if(((delegate* unmanaged[Stdcall]<IntPtr,uint,IntPtr*,int>)vtReader[5])(reader,MF_SOURCE_READER_FIRST_AUDIO_STREAM,&actualType)<0||actualType==IntPtr.Zero)return false;
   var vtActual=*(IntPtr**)actualType;
   uint channels=0,rate=0;
   // IMFAttributes::GetUINT32 is vtable slot 11
   if(((delegate* unmanaged[Stdcall]<IntPtr,Guid*,uint*,int>)vtActual[11])(actualType,&MF_MT_AUDIO_NUM_CHANNELS,&channels)<0||channels is <1 or >8)return false;
   if(((delegate* unmanaged[Stdcall]<IntPtr,Guid*,uint*,int>)vtActual[11])(actualType,&MF_MT_AUDIO_SAMPLES_PER_SECOND,&rate)<0||rate is <4000 or >192000)return false;
   var pcm=new List<float>(65536);
   while(pcm.Count<rate*channels*120){
    uint streamIdx=0,flags=0;long ts=0;IntPtr sample=IntPtr.Zero;
    int hr=((delegate* unmanaged[Stdcall]<IntPtr,uint,uint,uint*,uint*,long*,IntPtr*,int>)vtReader[9])(reader,MF_SOURCE_READER_FIRST_AUDIO_STREAM,0,&streamIdx,&flags,&ts,&sample);
    if(hr<0)break;
    try{
     if(sample!=IntPtr.Zero){
      IntPtr buffer=IntPtr.Zero;
      var vtSample=*(IntPtr**)sample;
      // IMFSample::ConvertToContiguousBuffer is slot 42
      if(((delegate* unmanaged[Stdcall]<IntPtr,IntPtr*,int>)vtSample[42])(sample,&buffer)>=0&&buffer!=IntPtr.Zero){
       try{
        var vtBuf=*(IntPtr**)buffer;byte* ptr=null;uint maxLen=0,curLen=0;
        // IMFMediaBuffer::Lock is slot 3, Unlock is slot 4
        if(((delegate* unmanaged[Stdcall]<IntPtr,byte**,uint*,uint*,int>)vtBuf[3])(buffer,&ptr,&maxLen,&curLen)>=0&&ptr!=null){
         try{
          int floats=(int)(curLen/4);float* fp=(float*)ptr;
          for(int i=0;i<floats;i++){float v=fp[i];pcm.Add(float.IsFinite(v)?Math.Clamp(v,-1f,1f):0f);}
         }finally{((delegate* unmanaged[Stdcall]<IntPtr,int>)vtBuf[4])(buffer);}
        }
       }finally{Marshal.Release(buffer);}
      }
     }
    }finally{if(sample!=IntPtr.Zero)Marshal.Release(sample);}
    if((flags&MF_SOURCE_READERF_ENDOFSTREAM)!=0)break;
   }
   if(pcm.Count<(int)channels)return false;
   audio=new((int)channels,(int)rate,pcm.ToArray());return true;
  }catch{return false;}
  finally{
   if(actualType!=IntPtr.Zero)Marshal.Release(actualType);
   if(targetType!=IntPtr.Zero)Marshal.Release(targetType);
   if(reader!=IntPtr.Zero)Marshal.Release(reader);
   if(started)MFShutdown();
  }
 }
 [DllImport("mfplat.dll")] static extern int MFStartup(uint version,uint dwFlags);
 [DllImport("mfplat.dll")] static extern int MFShutdown();
 [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr ppMFType);
 [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string pwszURL,IntPtr pAttributes,out IntPtr ppSourceReader);
}
