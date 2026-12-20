using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
namespace LocalSpt5Esp;

internal sealed record WeaponOrigin(string Model,string[] Countries,bool Nato=false,bool Fictional=false);
internal static class WeaponOriginCatalog {
 static readonly Lazy<Dictionary<string,WeaponOrigin>> catalog=new(()=>{
  using var stream=typeof(WeaponOriginCatalog).Assembly.GetManifestResourceStream("LocalSpt5Esp.WeaponOrigins.json")??throw new InvalidDataException("Missing weapon origin catalog");
  return JsonSerializer.Deserialize<Dictionary<string,WeaponOrigin>>(stream,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
 });
 internal static WeaponOrigin? Find(string id)=>catalog.Value.GetValueOrDefault(id);
 internal static string Country(string code)=>code switch{
  "us"=>"美国","ru"=>"俄罗斯","de"=>"德国","at"=>"奥地利","be"=>"比利时","it"=>"意大利","ch"=>"瑞士",
  "gb"=>"英国","fi"=>"芬兰","jp"=>"日本","cn"=>"中国","il"=>"以色列","za"=>"南非",_=>code.ToUpperInvariant()
 };
}
