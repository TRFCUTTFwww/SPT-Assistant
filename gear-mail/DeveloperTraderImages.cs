using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Routers;

namespace LocalGearMail;

internal static class DeveloperTraderImages {
 internal const string Route="/files/trader/avatar/local-developer.png";
 internal static bool Register(ImageRouter images){
  string file=System.IO.Path.Combine(AppContext.BaseDirectory,"user","mods","LocalGearMail","Minecraft","ProjectE","Assets","developer.png");
  if(!File.Exists(file)){
   using var source=typeof(DeveloperTraderImages).Assembly.GetManifestResourceStream("LocalGearMail.DeveloperAvatar.png");
   if(source==null)return false;
   Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
   using var target=File.Create(file);source.CopyTo(target);
  }
  // ImageRouter strips the requested extension before looking up registered keys.
  images.AddRoute(System.IO.Path.ChangeExtension(Route,null),file);
  images.AddRoute("/files/trader/avatar/developer",file);
  return true;
 }
}

[Injectable(TypePriority=OnLoadOrder.TraderRegistration+4)]
public sealed class DeveloperTraderAvatar(ImageRouter images):IOnLoad {
 public Task OnLoadAsync(CancellationToken ct){DeveloperTraderImages.Register(images);return Task.CompletedTask;}
}
