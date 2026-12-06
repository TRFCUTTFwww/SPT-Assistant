using System.Text.Json;
using LocalSpt.Shared;
using LocalSpt5Esp;

int checks=0;void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
using var inventory=JsonDocument.Parse("""{"stash":"root","items":[{"_id":"root","_tpl":"stash"},{"_id":"case","_tpl":"case","parentId":"root"},{"_id":"a","_tpl":"ammo","parentId":"case","upd":{"StackObjectsCount":40,"SpawnedInSession":true}},{"_id":"b","_tpl":"ammo","parentId":"root","upd":{"StackObjectsCount":12}},{"_id":"worn","_tpl":"ammo","parentId":"equipment","upd":{"StackObjectsCount":60}},{"_id":"mail","_tpl":"ammo","parentId":"mail"},{"_id":"sort","_tpl":"ammo","parentId":"sortingTable"},{"_id":"cycle1","_tpl":"ammo","parentId":"cycle2"},{"_id":"cycle2","_tpl":"ammo","parentId":"cycle1"},{"_id":"a","_tpl":"ammo","parentId":"case","upd":{"StackObjectsCount":40}}]}""");
var count=WarehouseGoals.Count(inventory.RootElement);Check(count["ammo"]==new WarehouseCount(52,40),"nested stash stacks only; FIR; duplicate IDs; disconnected cycles");Check(!count.ContainsKey("stash"),"exclude stash root");Check(count["case"].All==1,"include stored container itself");
Check(WarehouseGoals.Missing(10,4,3)==3,"warehouse plus pending");Check(WarehouseGoals.Missing(10,11,0)==0,"completed warehouse");Check(WarehouseGoals.Missing(long.MaxValue,0,long.MaxValue)==0,"full Int64 goal without overflow");Check(WarehouseGoals.Missing(10,0,-5)==10,"negative pending ignored");
Check(WarehouseGoals.Allowance(10,0,new(8,0),0,0,false)==2,"partial stack allowance");Check(WarehouseGoals.Allowance(10,0,new(8,0),2,0,false)==0,"queued source stops after confirmed gain");Check(WarehouseGoals.Allowance(10,0,new(8,0),1,0,false)==1,"returned loot reopens deficit");Check(WarehouseGoals.Allowance(10,5,new(10,2),0,0,false)==0,"FIR deficit cannot accept non-FIR");Check(WarehouseGoals.Allowance(10,5,new(10,2),0,0,true)==3,"FIR deficit accepts only remaining FIR units");
using var areas=JsonDocument.Parse("""[{"type":1,"level":0,"constructing":false},{"type":2,"level":0,"constructing":true},{"type":3,"level":9,"constructing":false}]""");
using var definitions=JsonDocument.Parse("""[{"type":1,"stages":{"1":{"requirements":[{"type":"Item","templateId":"ammo","count":10,"isSpawnedInSession":true},{"type":"Area","areaType":2}]}}},{"type":2,"stages":{"1":{"requirements":[{"type":"Item","templateId":"ammo","count":99}]}}},{"type":3,"stages":{}}]""");
var needs=WarehouseGoals.Hideout(areas.RootElement,definitions.RootElement);Check(needs.Length==1&&needs[0].Target==10&&needs[0].Fir,"next level only, exclude construction and nonitem requirements");
using var process=System.Diagnostics.Process.GetCurrentProcess();Check(ServerProcessStatus.Running(process.Id,DateTime.UtcNow)==ServerProcessStatus.Host(process.ProcessName),"current process host validation");Check(!ServerProcessStatus.Running(process.Id,process.StartTime.ToUniversalTime().AddSeconds(-1)),"PID reuse rejected");Check(!ServerProcessStatus.Running(int.MaxValue,DateTime.UtcNow),"dead process rejected");Check(ServerProcessStatus.Host("SPT.Server")&&ServerProcessStatus.Host("dotnet")&&!ServerProcessStatus.Host("EscapeFromTarkov"),"host names");
string scratch=Path.Combine(Path.GetTempPath(),"assistant-pictures-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(scratch);
try{
 foreach(var (ext,format) in new[]{("png","1b7cfaf4-713f-473c-bbcd-6137425faeaf"),("jpg","19e4a5aa-5662-4fc5-a0c0-1758028e1057"),("tif","163bcc30-e2e9-4f0b-961d-a3e9fdb788a3"),("heic","e1e62521-6787-405b-a339-500715b5763f")}){
  string path=Path.Combine(scratch,"encoded."+ext);
  try{PictureFixtures.Encode(path,new(format));var decoded=PictureDecoder.Read(path,16384,CancellationToken.None);Check(decoded.Width==(ext=="heic"?64:4)&&decoded.Height==(ext=="heic"?64:4),"real "+ext+" decoding");Console.WriteLine("Decoded generated "+ext);}
  catch(System.Runtime.InteropServices.COMException e) when(ext=="heic"){Console.WriteLine("No WIC HEIF encoder: "+e.Message);}
 }
 string bmp=Path.Combine(scratch,"sample.bmp");var bytes=new byte[62];bytes[0]=66;bytes[1]=77;BitConverter.GetBytes(bytes.Length).CopyTo(bytes,2);BitConverter.GetBytes(54).CopyTo(bytes,10);BitConverter.GetBytes(40).CopyTo(bytes,14);BitConverter.GetBytes(2).CopyTo(bytes,18);BitConverter.GetBytes(1).CopyTo(bytes,22);bytes[26]=1;bytes[28]=24;bytes[54]=0;bytes[55]=0;bytes[56]=255;bytes[57]=0;bytes[58]=255;bytes[59]=0;File.WriteAllBytes(bmp,bytes);
 var image=PictureDecoder.Read(bmp,16384,CancellationToken.None);Check(image.Width==2&&image.Height==1&&image.Frames.Length==1,"WIC BMP dimensions");Check(image.Frames[0].Rgba.SequenceEqual(new byte[]{255,0,0,255,0,255,0,255}),"RGBA colour and alpha");
 bool rejected=false;try{PictureDecoder.Read(bmp,1,CancellationToken.None);}catch(InvalidDataException){rejected=true;}Check(rejected,"real GPU texture capacity");
 string gif=Path.Combine(scratch,"sample.gif");using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
  writer.Write("GIF89a"u8);writer.Write((ushort)2);writer.Write((ushort)1);writer.Write((byte)0x80);writer.Write((byte)0);writer.Write((byte)0);writer.Write(new byte[]{255,0,0,0,255,0});writer.Write(new byte[]{0x21,0xff,0x0b});writer.Write("NETSCAPE2.0"u8);writer.Write(new byte[]{3,1,0,0,0});
  foreach(byte data in new byte[]{0x04,0x4c}){writer.Write(new byte[]{0x21,0xf9,4,4,10,0,0,0,0x2c,0,0,0,0,2,0,1,0,0,2,2,data,0x0a,0});}writer.Write((byte)0x3b);File.WriteAllBytes(gif,stream.ToArray());
 }
 var animation=PictureDecoder.Read(gif,16384,CancellationToken.None);Check(animation.Frames.Length==2&&animation.Plays==0,"animated GIF all frames and infinite loop");Check(animation.Frames[0].Seconds==.1&&animation.Frames[1].Seconds==.1,"GIF native delays");Check(!animation.Frames[0].Rgba.SequenceEqual(animation.Frames[1].Rgba),"GIF frames actually differ");Check(PictureDecoder.FrameAt(animation,.15)==1&&PictureDecoder.FrameAt(animation,.25)==0,"GIF frame timing and wrap");Check(PictureDecoder.FrameAt(animation with{Plays=1},10)==1,"finite GIF holds final frame");
 var oriented=PictureDecoder.Orient(new byte[]{255,0,0,255,0,255,0,255},2,1,6);Check(oriented.Width==1&&oriented.Height==2,"EXIF rotation dimensions");Check(oriented.Pixels.SequenceEqual(new byte[]{255,0,0,255,0,255,0,255}),"EXIF rotation positions");
 string partial=Path.Combine(scratch,"partial.gif");using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
  writer.Write("GIF89a"u8);writer.Write((ushort)2);writer.Write((ushort)1);writer.Write(new byte[]{0x80,0,0,255,0,0,0,255,0});
  foreach(var f in new (int Left,int Width,int Data,int End,int Disposal,int Transparent)[]{(0,2,0x44,0x0a,1,0),(0,1,0x4c,1,3,0),(1,1,0x44,1,1,0),(1,1,0x4c,1,2,0),(0,1,0x44,1,1,1)}){
   writer.Write(new byte[]{0x21,0xf9,4,(byte)(f.Disposal*4+f.Transparent),10,0,0,0,0x2c});writer.Write((ushort)f.Left);writer.Write((ushort)0);writer.Write((ushort)f.Width);writer.Write((ushort)1);writer.Write(new byte[]{0,2,2,(byte)f.Data,(byte)f.End,0});
  }writer.Write((byte)0x3b);File.WriteAllBytes(partial,stream.ToArray());
 }
 var composition=PictureDecoder.Read(partial,16384,CancellationToken.None);
 Check(composition.Frames.Length==5&&composition.Frames[1].Rgba.SequenceEqual(new byte[]{0,255,0,255,0,255,0,255}),"GIF subrectangle compositing");
 Check(composition.Frames[2].Rgba.SequenceEqual(new byte[]{255,0,0,255,255,0,0,255}),"GIF restores previous canvas");
 Check(composition.Frames[4].Rgba.SequenceEqual(new byte[]{255,0,0,255,255,0,0,255}),"GIF restores background and preserves transparency");
 foreach(string file in args.Where(File.Exists)){var extra=PictureDecoder.Read(file,16384,CancellationToken.None);Check(extra.Width>0&&extra.Frames.Length>0,"real format "+Path.GetExtension(file));Console.WriteLine($"Decoded {Path.GetExtension(file)} {extra.Width}x{extra.Height} frames={extra.Frames.Length}");}
}finally{Directory.Delete(scratch,true);}
Console.WriteLine($"Picture/warehouse/BTC: {checks} checks passed");
