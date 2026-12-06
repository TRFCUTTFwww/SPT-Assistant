using System.Runtime.InteropServices;
namespace LocalSpt5Esp;

internal sealed record PictureFrame(byte[] Rgba,double Seconds);
internal sealed record DecodedPicture(int Width,int Height,PictureFrame[] Frames,int Plays){
 internal double[] Ends{get;}=Timeline(Frames);
 static double[] Timeline(PictureFrame[] frames){var ends=new double[frames.Length];double total=0;for(int i=0;i<ends.Length;i++)ends[i]=total+=frames[i].Seconds;return ends;}
}

// WIC uses the installed Windows image codecs, including HEIF/HEVC extensions.
// All COM objects and pixel decoding stay on a worker; Unity objects never enter here.
internal static unsafe class PictureDecoder {
 static readonly Guid FactoryClass=new("cacaf262-9370-4615-a13b-9f5539da4c0a"),FactoryInterface=new("ec5ec8a9-c395-4314-9c77-54d7a935ff70"),Rgba=new("f5c7ad2d-6a8d-43dd-a7a8-a29935261ae9");
 static void** V(nint p)=>(void**)Marshal.ReadIntPtr(p);
 static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
 static void Release(nint p){if(p!=0)Marshal.Release(p);}
 internal static DecodedPicture Read(string path,int textureLimit,CancellationToken token){
  int initialized=CoInitializeEx(0,0);nint factory=0,decoder=0,reader=0;
  try{
   Check(CoCreateInstance(FactoryClass,0,1,FactoryInterface,out factory));
   fixed(char* name=path)Check(((delegate* unmanaged[Stdcall]<nint,char*,nint,uint,uint,nint*,int>)V(factory)[3])(factory,name,0,0x80000000,0,&decoder));
   Guid container;Check(((delegate* unmanaged[Stdcall]<nint,Guid*,int>)V(decoder)[5])(decoder,&container));
   bool gif=container==new Guid("1f8a5601-7d4d-4cbd-9c82-1bc8d4eeb9a5");
   uint count;Check(((delegate* unmanaged[Stdcall]<nint,uint*,int>)V(decoder)[12])(decoder,&count));
   if(count==0)throw new InvalidDataException("图片没有可显示的帧。");
   int width=0,height=0;byte[]? canvas=null;var frames=new List<PictureFrame>();byte[] gifBytes=gif?File.ReadAllBytes(path):Array.Empty<byte>();
   if(gif){((delegate* unmanaged[Stdcall]<nint,nint*,int>)V(decoder)[8])(decoder,&reader);width=Number(reader,"/logscrdesc/Width",0);height=Number(reader,"/logscrdesc/Height",0);}
   for(uint i=0;i<(gif?count:1);i++){
    token.ThrowIfCancellationRequested();nint frame=0,metadata=0,converter=0;
    try{
     Check(((delegate* unmanaged[Stdcall]<nint,uint,nint*,int>)V(decoder)[13])(decoder,i,&frame));
     uint w,h;Check(((delegate* unmanaged[Stdcall]<nint,uint*,uint*,int>)V(frame)[3])(frame,&w,&h));
     int fw=checked((int)w),fh=checked((int)h);
     if(width==0||height==0){width=fw;height=fh;}
     if(width<=0||height<=0||width>textureLimit||height>textureLimit)throw new InvalidDataException("图片尺寸超出当前显卡支持的纹理范围："+width+" × "+height);
     byte[] pixels=new byte[checked(fw*fh*4)];
     Check(((delegate* unmanaged[Stdcall]<nint,nint*,int>)V(factory)[10])(factory,&converter));
     Guid format=Rgba;Check(((delegate* unmanaged[Stdcall]<nint,nint,Guid*,int,nint,double,int,int>)V(converter)[8])(converter,frame,&format,0,0,0,0));
     fixed(byte* data=pixels)Check(((delegate* unmanaged[Stdcall]<nint,nint,uint,uint,byte*,int>)V(converter)[7])(converter,0,checked(w*4),checked((uint)pixels.Length),data));
     ((delegate* unmanaged[Stdcall]<nint,nint*,int>)V(frame)[8])(frame,&metadata);
     if(gif){
      bool transparent=Number(metadata,"/grctlext/TransparencyFlag",0)!=0;int transparentIndex=Number(metadata,"/grctlext/TransparentColorIndex",-1);
      var background=GifBackground(gifBytes,transparent,transparentIndex);
      if(canvas==null){canvas=new byte[checked(width*height*4)];Fill(canvas,width,0,0,width,height,background);}
      int left=Number(metadata,"/imgdesc/Left",0),top=Number(metadata,"/imgdesc/Top",0),disposal=Number(metadata,"/grctlext/Disposal",0);
      byte[]? previous=disposal==3?(byte[])canvas.Clone():null;
      for(int y=0;y<fh&&y+top<height;y++)for(int x=0;x<fw&&x+left<width;x++){
       int source=(y*fw+x)*4,destination=((y+top)*width+x+left)*4;
       if(pixels[source+3]>0)Buffer.BlockCopy(pixels,source,canvas,destination,4);
      }
      frames.Add(new(Flip(canvas,width,height),Math.Max(1,Number(metadata,"/grctlext/Delay",10))*.01));
      if(disposal==2&&left<width&&top<height)Fill(canvas,width,left,top,Math.Min(fw,width-left),Math.Min(fh,height-top),background);
      else if(previous!=null)canvas=previous;
     }else{
      int orientation=Number(metadata,"/app1/ifd/{ushort=274}",Number(metadata,"/ifd/{ushort=274}",1));
      var oriented=Orient(pixels,fw,fh,orientation);width=oriented.Width;height=oriented.Height;
      if(width>textureLimit||height>textureLimit)throw new InvalidDataException("图片尺寸超出当前显卡支持的纹理范围。");
      frames.Add(new(Flip(oriented.Pixels,width,height),0));
     }
    }finally{Release(converter);Release(metadata);Release(frame);}
   }
   return new(width,height,frames.ToArray(),gif?GifPlays(gifBytes):1);
  }catch(COMException e){throw new InvalidDataException("图片解码失败；HEIF/HEIC 需要 Windows HEIF 图像扩展及 HEVC 扩展。"+e.Message,e);}
  finally{Release(reader);Release(decoder);Release(factory);if(initialized>=0)CoUninitialize();}
 }
 static int Number(nint reader,string key,int fallback){
  if(reader==0)return fallback;Variant value=default;
  try{fixed(char* name=key){int hr=((delegate* unmanaged[Stdcall]<nint,char*,Variant*,int>)V(reader)[5])(reader,name,&value);if(hr<0)return fallback;}
   return value.Type switch{17=>value.Byte,18=>value.Short,19=>checked((int)value.Int),2=>(short)value.Short,3=>(int)value.Int,11=>value.Short==0?0:1,_=>fallback};
  }finally{PropVariantClear(ref value);}
 }
 internal static (byte[] Pixels,int Width,int Height) Orient(byte[] pixels,int w,int h,int orientation){
  if(orientation is <2 or >8)return(pixels,w,h);
  int nw=orientation>=5?h:w,nh=orientation>=5?w:h;var result=new byte[pixels.Length];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   var (nx,ny)=orientation switch{2=>(w-1-x,y),3=>(w-1-x,h-1-y),4=>(x,h-1-y),5=>(y,x),6=>(h-1-y,x),7=>(h-1-y,w-1-x),_=>(y,w-1-x)};
   Buffer.BlockCopy(pixels,(y*w+x)*4,result,(ny*nw+nx)*4,4);
  }
  return(result,nw,nh);
 }
 static byte[] Flip(byte[] source,int w,int h){var result=new byte[source.Length];for(int y=0;y<h;y++)Buffer.BlockCopy(source,y*w*4,result,(h-1-y)*w*4,w*4);return result;}
 internal static int GifPlays(byte[] bytes){
  if(bytes.Length<13)return 1;int p=13+((bytes[10]&0x80)!=0?3*(1<<((bytes[10]&7)+1)):0);
  while(p<bytes.Length){
   byte kind=bytes[p++];if(kind==0x3b)break;
   if(kind==0x21){
    if(p>=bytes.Length)break;byte label=bytes[p++];
    if(label==0xff&&p<bytes.Length){int length=bytes[p++];if(p+length>bytes.Length)break;bool loop=bytes.AsSpan(p,length).SequenceEqual("NETSCAPE2.0"u8)||bytes.AsSpan(p,length).SequenceEqual("ANIMEXTS1.0"u8);p+=length;
     if(loop&&p+4<bytes.Length&&bytes[p]==3&&bytes[p+1]==1){int repeats=bytes[p+2]|bytes[p+3]<<8;return repeats==0?0:repeats+1;}
    }
   }else if(kind==0x2c){if(p+9>bytes.Length)break;byte packed=bytes[p+8];p+=9;if((packed&0x80)!=0)p+=3*(1<<((packed&7)+1));p++;}
   else break;
   while(p<bytes.Length){int length=bytes[p++];if(length==0)break;if(length>bytes.Length-p)return 1;p+=length;}
  }
  return 1;
 }
 internal static byte[] GifBackground(byte[] bytes,bool transparent,int index){
  if(bytes.Length<13||(bytes[10]&0x80)==0||transparent&&index==bytes[11])return new byte[4];
  int offset=13+bytes[11]*3;if(offset+3>bytes.Length)return new byte[4];return new[]{bytes[offset],bytes[offset+1],bytes[offset+2],(byte)255};
 }
 static void Fill(byte[] pixels,int stride,int left,int top,int width,int height,byte[] color){for(int y=top;y<top+height;y++)for(int x=left;x<left+width;x++)Buffer.BlockCopy(color,0,pixels,(y*stride+x)*4,4);}
 internal static int FrameAt(DecodedPicture image,double seconds){
  if(image.Frames.Length<=1)return 0;
  double duration=image.Ends[^1];
  if(image.Plays>0&&seconds>=duration*image.Plays)return image.Frames.Length-1;
  double phase=Math.Max(0,seconds)%duration;
  int index=Array.BinarySearch(image.Ends,phase);return Math.Min(image.Frames.Length-1,index>=0?index+1:~index);
 }
 [StructLayout(LayoutKind.Explicit,Size=24)]struct Variant{[FieldOffset(0)]public ushort Type;[FieldOffset(8)]public byte Byte;[FieldOffset(8)]public ushort Short;[FieldOffset(8)]public uint Int;}
 [DllImport("ole32.dll")]static extern int CoInitializeEx(nint reserved,uint flags);
 [DllImport("ole32.dll")]static extern void CoUninitialize();
 [DllImport("ole32.dll")]static extern int CoCreateInstance(in Guid cls,nint outer,uint context,in Guid iid,out nint value);
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref Variant value);
}
