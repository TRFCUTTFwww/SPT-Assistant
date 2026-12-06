using System.Runtime.InteropServices;
internal static unsafe class PictureFixtures {
 static void** V(nint p)=>(void**)Marshal.ReadIntPtr(p);
 static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
 internal static void Encode(string path,Guid container){
  int init=CoInitializeEx(0,0);nint factory=0,stream=0,encoder=0,frame=0,bag=0,bitmap=0,converter=0;
  try{
   Check(CoCreateInstance(new("cacaf262-9370-4615-a13b-9f5539da4c0a"),0,1,new("ec5ec8a9-c395-4314-9c77-54d7a935ff70"),out factory));
   Check(((delegate* unmanaged[Stdcall]<nint,Guid*,nint,nint*,int>)V(factory)[8])(factory,&container,0,&encoder));
   Check(((delegate* unmanaged[Stdcall]<nint,nint*,int>)V(factory)[14])(factory,&stream));
   fixed(char* name=path)Check(((delegate* unmanaged[Stdcall]<nint,char*,uint,int>)V(stream)[15])(stream,name,0x40000000));
   Check(((delegate* unmanaged[Stdcall]<nint,nint,int,int>)V(encoder)[3])(encoder,stream,2));
   Check(((delegate* unmanaged[Stdcall]<nint,nint*,nint*,int>)V(encoder)[10])(encoder,&frame,&bag));
   Check(((delegate* unmanaged[Stdcall]<nint,nint,int>)V(frame)[3])(frame,bag));
   uint size=container==new Guid("e1e62521-6787-405b-a339-500715b5763f")?64u:4u;
   Check(((delegate* unmanaged[Stdcall]<nint,uint,uint,int>)V(frame)[4])(frame,size,size));
   Guid rgba=new("f5c7ad2d-6a8d-43dd-a7a8-a29935261ae9"),output=rgba;
   Check(((delegate* unmanaged[Stdcall]<nint,Guid*,int>)V(frame)[6])(frame,&output));
   byte[] pixels=Enumerable.Range(0,(int)(size*size)).SelectMany(i=>new byte[]{(byte)(i%size*3),(byte)(i/size*3),80,255}).ToArray();
   fixed(byte* data=pixels)Check(((delegate* unmanaged[Stdcall]<nint,uint,uint,Guid*,uint,uint,byte*,nint*,int>)V(factory)[20])(factory,size,size,&rgba,size*4,(uint)pixels.Length,data,&bitmap));
   Check(((delegate* unmanaged[Stdcall]<nint,nint*,int>)V(factory)[10])(factory,&converter));
   Check(((delegate* unmanaged[Stdcall]<nint,nint,Guid*,int,nint,double,int,int>)V(converter)[8])(converter,bitmap,&output,0,0,0,0));
   Check(((delegate* unmanaged[Stdcall]<nint,nint,nint,int>)V(frame)[11])(frame,converter,0));
   Check(((delegate* unmanaged[Stdcall]<nint,int>)V(frame)[12])(frame));
   Check(((delegate* unmanaged[Stdcall]<nint,int>)V(encoder)[11])(encoder));
  }finally{foreach(nint p in new[]{converter,bitmap,bag,frame,encoder,stream,factory})if(p!=0)Marshal.Release(p);if(init>=0)CoUninitialize();}
 }
 [DllImport("ole32.dll")]static extern int CoInitializeEx(nint reserved,uint flags);
 [DllImport("ole32.dll")]static extern void CoUninitialize();
 [DllImport("ole32.dll")]static extern int CoCreateInstance(in Guid cls,nint outer,uint context,in Guid iid,out nint value);
}
