using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace LocalSpt5Esp;

internal static class CircleFlags {
 static readonly Dictionary<string,Texture2D?> textures=new(StringComparer.Ordinal);
 static readonly Dictionary<string,string> resources=FindResources();
 static Dictionary<string,string> FindResources(){
  const string prefix="LocalSpt5Esp.CircleFlags.";var found=new Dictionary<string,string>(StringComparer.Ordinal);
  foreach(var name in typeof(CircleFlags).Assembly.GetManifestResourceNames())if(name.StartsWith(prefix,StringComparison.Ordinal)&&name.EndsWith(".png",StringComparison.Ordinal))
   found[name[prefix.Length..^4].Replace('\\','/')]=name;
  return found;
 }
 internal static Texture2D? Get(string code){
  if(textures.TryGetValue(code,out var texture))return texture;
  if(!resources.TryGetValue(code,out var resource))return textures[code]=null;
  using var stream=typeof(CircleFlags).Assembly.GetManifestResourceStream(resource);
  if(stream==null)return textures[code]=null;
  using var buffer=new MemoryStream();stream.CopyTo(buffer);
  texture=new Texture2D(2,2,TextureFormat.RGBA32,false){name="Circle flag "+code,hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
  try{if(!UnityCompat.LoadImage(texture,buffer.ToArray(),true))throw new InvalidDataException("Invalid embedded flag: "+code);return textures[code]=texture;}
  catch{UnityEngine.Object.Destroy(texture);throw;}
 }
 internal static void Shutdown(){foreach(var texture in textures.Values)if(texture!=null)UnityEngine.Object.Destroy(texture);textures.Clear();}
}
