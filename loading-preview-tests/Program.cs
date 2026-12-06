using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.CameraControl;
using EFT.UI;
using EFT.UI.Matchmaker;
using LocalSpt5Esp;
using UnityEngine;
using UnityEngine.UI;
int checks=0;
void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
void Set<T>(string key,T value)=>((ConfigEntry<T>)FeatureConfig.Values[key]).Value=value;
var load=new GameObject().AddComponent<MatchmakerTimeHasCome>();
var countdown=new GameObject().AddComponent<MatchmakerFinalCountdown>();countdown.gameObject.activeSelf=false;
var local=new Player();var world=new GameWorld{MainPlayer=local};Singleton<GameWorld>.Instance=world;
var game=new AbstractGame();Singleton<AbstractGame>.Instance=game;
var camera=new ICameraManager{Camera=new GameObject().AddComponent<Camera>()};CameraManager.Instance=camera;
var environment=new GameObject().AddComponent<EnvironmentUI>();EnvironmentUI.Instance=environment;
var image=new GameObject().AddComponent<Image>();PreloaderUI.Instance=new(){_overlapBlackImage=image};
CountdownVisualControl.Initialize();
CountdownVisualControl.Tick();Check(!camera.IsActive&&environment._lastVisibleStateCamera,"Defaults preserve native camera");
Set("Matchmaking early scene rendering",true);world.MainPlayer=null;
CountdownVisualControl.Tick();Check(!camera.IsActive&&image.canvasRenderer.GetAlpha()==1,"No preview until player exists");
world.MainPlayer=local;local.PlayerBones.Head=null;
CountdownVisualControl.Tick();Check(!camera.IsActive,"No preview before player bones exist");local.PlayerBones.Head=new();
CountdownVisualControl.Tick();Check(camera.IsActive&&!environment._lastVisibleStateCamera,"Ready loading preview renders native camera");
Check(image.color.a==1&&image.canvasRenderer.GetAlpha()==0,"Native black fade color remains untouched");
image.color=new(0,0,0,.37f);CountdownVisualControl.Tick();Check(image.color.a==.37f,"Native fade can advance while previewing");
Set("Matchmaking early scene rendering",false);CountdownVisualControl.Tick();
Check(!camera.IsActive&&environment._lastVisibleStateCamera,"Switch off restores loading camera and environment");
Check(image.color.a==.37f&&image.canvasRenderer.GetAlpha()==1,"Switch off retains latest native fade");
load.gameObject.activeSelf=false;countdown.gameObject.activeSelf=true;Set("Matchmaking countdown background opacity",35f);
CountdownVisualControl.Tick();Check(camera.IsActive,"Countdown opacity can reveal loaded scene independently");
var backdrop=UnityEngine.Object.All.OfType<Image>().Single(x=>x!=image&&x.transform.parent==countdown.transform);
Check(Math.Abs(backdrop.color.a-.35f)<.00001f&&!backdrop.raycastTarget,"35 percent backdrop does not capture input");
Set("Matchmaking countdown background opacity",0f);CountdownVisualControl.Tick();Check(backdrop.color.a==0,"Fully transparent endpoint");
Set("Matchmaking countdown background opacity",100f);CountdownVisualControl.Tick();Check(!camera.IsActive&&environment._lastVisibleStateCamera,"Original background endpoint restores ownership");
Set("Matchmaking early scene rendering",true);CountdownVisualControl.Tick();Check(camera.IsActive,"Early render works with original countdown background");
Check(UnityEngine.Object.All.OfType<Image>().Single(x=>x!=image&&x.transform.parent==countdown.transform).color.a==1,"Original countdown remains opaque at 100 percent");
game.Status=GameStatus.Started;countdown.gameObject.activeSelf=false;CountdownVisualControl.Tick();
Check(camera.IsActive&&!environment._lastVisibleStateCamera,"Native raid start keeps gameplay camera and hides menu environment");
Check(image.color.a==.37f&&image.canvasRenderer.GetAlpha()==1,"Raid start preserves native fade color");
CountdownVisualControl.Shutdown();game.Status=GameStatus.Starting;camera.IsActive=false;environment._lastVisibleStateCamera=true;load.gameObject.activeSelf=true;
CountdownVisualControl.Initialize();Set("Matchmaking early scene rendering",true);CountdownVisualControl.Tick();CountdownVisualControl.Shutdown();
Check(!camera.IsActive&&environment._lastVisibleStateCamera,"Module unload restores preview before raid");
FeatureConfig.Bind("1. ESP","Player ESP direct view","",true).Value=true;
FeatureConfig.Bind("1. ESP","Player ESP aiming view","",true).Value=true;
FeatureConfig.Bind("7. Character colors","Only inside optical scope","",true).Value=true;
var retiredOptic=new ConfigDefinition("1. ESP","Optical scope boxes");Plugin.Self.Config.SeedOrphan(retiredOptic,"false");
PlayerEspViews.Initialize();
Check(PlayerEspViews.BoxModes.Direct&&PlayerEspViews.SkeletonModes.Direct&&!PlayerEspViews.TintModes.Direct,"Scope-only legacy tint migrates only tint direct view");
Check(PlayerEspViews.BoxModes.Aiming&&PlayerEspViews.SkeletonModes.Aiming&&PlayerEspViews.TintModes.Aiming,"Legacy ADS defaults migrate to all three independent pairs");
Check(!Plugin.Self.Config.HasOrphan(retiredOptic),"Removed optic override cannot be saved as orphan");
Check(!FeatureConfig.Values.ContainsKey("Player ESP direct view")&&!FeatureConfig.Values.ContainsKey("Player ESP aiming view")&&!FeatureConfig.Values.ContainsKey("Only inside optical scope"),"Removed shared view and tint gates no longer exist");
var modes=new[]{PlayerEspViews.BoxModes,PlayerEspViews.SkeletonModes,PlayerEspViews.TintModes};
for(int mask=0;mask<64;mask++){
 for(int feature=0;feature<3;feature++){modes[feature].Direct=(mask&(1<<(feature*2)))!=0;modes[feature].Aiming=(mask&(1<<(feature*2+1)))!=0;}
 for(int feature=0;feature<3;feature++)foreach(bool ads in new[]{false,true}){
  local.ProceduralWeaponAnimation.IsAiming=ads;bool expected=(mask&(1<<(feature*2+(ads?1:0))))!=0;
  Check(modes[feature].Allows(local)==expected,$"Six mode choices remain independent: mask={mask}, feature={feature}, ADS={ads}");
 }
}
PlayerEspViews.Boxes=false;local.ProceduralWeaponAnimation.IsAiming=false;
Check(!PlayerEspViews.BoxesCurrent(local)&&PlayerEspViews.SkeletonModes.Allows(local)&&PlayerEspViews.TintCurrent,"Box feature switch does not disable skeleton or tint");PlayerEspViews.Boxes=true;
// Exercise the actual three-row UI: clicking one mode must change only that row/column.
for(int row=0;row<3;row++)for(int column=1;column<=2;column++){
 foreach(var pair in modes){pair.Direct=false;pair.Aiming=false;}
 InterfaceMenu.Click=row*3+column;InterfaceMenu.RenderEsp();
 Check(InterfaceMenu.Buttons.Count==9,"Exactly three feature switches and six view buttons");
 for(int feature=0;feature<3;feature++){
  Check(modes[feature].Direct==(feature==row&&column==1),"Clicked direct button affects its own feature only");
  Check(modes[feature].Aiming==(feature==row&&column==2),"Clicked ADS button affects its own feature only");
 }
}
Check(!InterfaceMenu.Hidden(PlayerEspViews.BoxEnabled),"Combined ESP control remains visible");
foreach(var entry in new ConfigEntryBase[]{SkeletonEsp.Enabled,BodyTint.Enabled,new(){Definition=new("1. ESP","People")},new(){Definition=retiredOptic},new(){Definition=new("7. Character colors","Only inside optical scope")}})Check(InterfaceMenu.Hidden(entry),"Duplicate feature/master/legacy optic/tint controls removed");
foreach(string feature in new[]{"boxes","skeleton","tint"})foreach(string view in new[]{"direct","aiming"})Check(InterfaceMenu.Hidden(new ConfigEntryBase{Definition=new("1. ESP","Player ESP "+feature+" "+view+" view")}),"Mode state appears only in its feature row");
PlayerEspViews.BoxModes.Direct=false;PlayerEspViews.BoxModes.Aiming=true;
PlayerEspViews.SkeletonModes.Direct=true;PlayerEspViews.SkeletonModes.Aiming=false;
PlayerEspViews.TintModes.Direct=true;PlayerEspViews.TintModes.Aiming=true;
PlayerEspViews.Initialize();
Check(!PlayerEspViews.BoxModes.Direct&&PlayerEspViews.BoxModes.Aiming&&PlayerEspViews.SkeletonModes.Direct&&!PlayerEspViews.SkeletonModes.Aiming&&PlayerEspViews.TintModes.Direct&&PlayerEspViews.TintModes.Aiming,"Six independent selections persist through module initialization");
Check(Plugin.Self.Config.Saves>=2,"Migrated settings are saved after removing obsolete gates");
Console.WriteLine($"Passed {checks} loading lifecycle, independent ESP modes, actual UI interaction and duplicate-removal checks.");
