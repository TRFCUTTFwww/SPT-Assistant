using EFT;
using LocalSpt5Esp;
using UnityEngine;

static class Checks {
 static int passed;
 static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
 static (GameWorld World,Player Local,Camera Camera) Scene(){
  CrosshairProbe.Reset();Physics.Reset();Time.frameCount=100;Time.unscaledTime=10;
  var local=new Player {IsYourPlayer=true,IsAI=false,Position=new(0,0,0)};
  var world=new GameWorld();world.AllAlivePlayersList!.Add(local);
  return(world,local,new Camera());
 }
 static Player Actor(GameWorld world,Vector3 root,Vector3? hitCenter=null){
  var actor=new Player {Position=root};
  var collider=new Collider {bounds=new(hitCenter??root+Vector3.up*.9f,new(.6f,.6f,.6f)),name="native body shape"};
  collider.transform.Parent=actor.transform;
  var body=new BodyPartCollider {Collider=collider,Player=actor};
  collider.Components[typeof(BodyPartCollider)]=body;
  actor._hitColliders=[body];world.AllAlivePlayersList!.Add(actor);
  world.PlayersColliders![collider]=actor;Physics.Scene.Add(collider);
  return actor;
 }
 static void Wall(Vector3 center)=>Physics.Scene.Add(new Collider {bounds=new(center,new(.6f,.6f,.6f)),name="environment wall"});
 static void Run(string name,Action check){check();passed++;Console.WriteLine("PASS "+name);}
 static void Target(CrosshairContact contact,Player actor,string message)=>Require(contact.State==CrosshairState.Target&&ReferenceEquals(contact.Actor,actor),message+$"; actual {contact.State}, actor={contact.Actor?.Pointer}");
 public static void Main(){
  Run("environment wall blocks a farther native body",()=>{
   var (world,local,camera)=Scene();Actor(world,new(0,0,15));Wall(new(0,.9f,5));
   var hit=CrosshairProbe.Read(world,local,camera.Ray,50);
   Require(hit.State==CrosshairState.Blocked&&hit.Distance<6,"wall must win the nearest-hit query");
   Require(Physics.Queries==1,"normal mode must query environment colliders");
  });
  Run("ignoreEnvironment still checks exact native bodies",()=>{
   var (world,local,camera)=Scene();var actor=Actor(world,new(0,0,15));Wall(new(0,.9f,5));
   Target(CrosshairProbe.Read(world,local,camera.Ray,50,true),actor,"ignoreEnvironment must hit the actor beyond the wall");
   Require(Physics.Queries==0,"ignoreEnvironment should avoid the environment scan");
  });
  Run("human body in front of an AI remains a blocker",()=>{
   var (world,local,camera)=Scene();Actor(world,new(0,0,15));var human=Actor(world,new(0,0,5));human.IsAI=false;
   var hit=CrosshairProbe.Read(world,local,camera.Ray,30);
   Require(hit.State==CrosshairState.Blocked&&hit.Actor==null&&hit.Distance<6,"a nearer human native shape must block the AI target");
  });
  Run("short empty query cannot hide a longer same-frame target",()=>{
   var (world,local,camera)=Scene();var actor=Actor(world,new(0,0,20));
   Require(CrosshairProbe.Read(world,local,camera,10).State==CrosshairState.Empty,"short query must be empty");
   Require(Physics.LastMaxDistance==10,"short query must scan its actual range");
   Target(CrosshairProbe.Read(world,local,camera,30),actor,"long query must rescan and find the actor");
   Require(Physics.Queries==2,"a larger range needs another physics scan");
  });
  Run("long Overflow cannot poison a shorter same-frame target",()=>{
   var (world,local,camera)=Scene();var actor=Actor(world,new(0,0,5));
   for(int i=0;i<512;i++)Wall(new(0,.9f,50+i));
   Require(CrosshairProbe.Read(world,local,camera,1000).State==CrosshairState.Overflow,"long query must fill the hit buffer");
   Target(CrosshairProbe.Read(world,local,camera,10),actor,"short range must scan independently of the overflow");
   Require(Physics.Queries==2,"shorter range following overflow needs a new scan");
  });
  Run("long-range cached target is clipped to an empty shorter result",()=>{
   var (world,local,camera)=Scene();var actor=Actor(world,new(0,0,20));
   Target(CrosshairProbe.Read(world,local,camera,30),actor,"long query must find the target");
   var shorter=CrosshairProbe.Read(world,local,camera,10);
   Require(shorter.State==CrosshairState.Empty&&shorter.Actor==null&&shorter.Body==null&&shorter.Distance<=10,"short query must not expose the cached out-of-range contact");
   Require(Physics.Queries==1,"a complete longer query may safely satisfy the shorter query");
   Target(CrosshairProbe.Read(world,local,camera,30),actor,"clipping must preserve the full cached result");
   Require(Physics.Queries==1,"the long cached contact should remain reusable");
  });
  Run("camera direction and origin changes invalidate same-frame cache",()=>{
   var (world,local,camera)=Scene();var front=Actor(world,new(0,0,10));var right=Actor(world,new(10,0,0));var upper=Actor(world,new(10,10,0));
   Target(CrosshairProbe.Read(world,local,camera,30),front,"initial camera ray must hit front actor");
   camera.Ray=new(new(0,.9f,0),new(1,0,0));
   Target(CrosshairProbe.Read(world,local,camera,30),right,"direction change must find right actor");
   camera.Ray=new(new(0,10.9f,0),new(1,0,0));
   Target(CrosshairProbe.Read(world,local,camera,30),upper,"origin change must find upper actor");
   Require(Physics.Queries==3,"each changed camera ray needs a new scan");
  });
  Run("prone or slope root height cannot reject an intersected body",()=>{
   foreach(float rootHeight in new[]{5f,-5f}){
    var (world,local,camera)=Scene();var actor=Actor(world,new(2.8f,rootHeight,15),new(0,.9f,15));
    Target(CrosshairProbe.Read(world,local,camera.Ray,30,true),actor,"horizontal coarse filter must defer vertical shape checks to the collider");
   }
  });
  Run("unchanged camera ray and range reuse the current-frame result",()=>{
   var (world,local,camera)=Scene();var actor=Actor(world,new(0,0,10));
   Target(CrosshairProbe.Read(world,local,camera,30),actor,"first query must find actor");
   Target(CrosshairProbe.Read(world,local,camera,30),actor,"identical query should reuse result");
   Require(Physics.Queries==1,"unchanged same-frame query should use cache");
   Time.frameCount++;
   Target(CrosshairProbe.Read(world,local,camera,30),actor,"next frame must still find actor");
   Require(Physics.Queries==2,"a later frame must refresh moving contacts even at the same timestamp");
  });
  Run("vertical ray remains valid with a horizontal coarse filter",()=>{
   var (world,local,camera)=Scene();camera.Ray=new(new(0,0,0),new(0,1,0));var actor=Actor(world,new(2.8f,20,0),new(0,20,0));
   Target(CrosshairProbe.Read(world,local,camera.Ray,30,true),actor,"zero horizontal ray length must avoid division by zero");
  });
  Run("near-vertical long ray retains its horizontal reach",()=>{
   var (world,local,camera)=Scene();camera.Ray=new(Vector3.zero,new(.0009f,1,0));
   var center=camera.Ray.origin+camera.Ray.direction*4990f;
   var actor=Actor(world,new(center.x,-10,center.z),center);
   Require(camera.Ray.direction.x*camera.Ray.direction.x<1e-6f&&center.x>3,"fixture must distinguish small horizontal motion from a vertical ray");
   Target(CrosshairProbe.Read(world,local,camera.Ray,5000,true),actor,"small nonzero horizontal ray direction must reach the distant collider");
  });
  Console.WriteLine($"{passed} crosshair performance regression checks passed.");
 }
}
