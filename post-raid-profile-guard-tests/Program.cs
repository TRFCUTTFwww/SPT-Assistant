using EFT;
using PostRaidProfileGuard;
using Local.ModHost;
using System.Reflection;
using NativeTask=Il2CppSystem.Threading.Tasks.Task;
int checks=0;void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
var prefix=typeof(ProfileGuard).GetMethod("BeforeInit",BindingFlags.Static|BindingFlags.NonPublic)!;
(bool Run,NativeTask? Task) Admit(SessionResultShowOperation op){object?[] args=[op,null];bool run=(bool)prefix.Invoke(null,args)!;return(run,args[1] as NativeTask);}
Profile Profile(string id,int pointer,bool ready=true)=>new(){Id=id,Pointer=new(pointer),Inventory=new(){Equipment=ready?new():null}};
SessionResultShowOperation Operation(bool mainReady=true,bool scavReady=false)=>new(){_session=new(){Profile=Profile("pmc",1,mainReady),ProfileOfPet=Profile("scav",2,scavReady)}};
void Respond(SessionResultShowOperation op,bool valid=true){op._session!.Loading.Result=[new(){Id=new("pmc"),Inventory=new()},new(){Id=new("scav"),Inventory=new(){Equipment=valid?new():null}}];op._session.Loading.IsCompleted=true;}
var guard=new ProfileGuard();var context=new ModuleContext("test","","","test",(_,_)=>{});guard.Initialize(context);
var ready=Operation(true,true);Check(Admit(ready).Run&&ready._session!.Requests==0,"valid inventories run native initialization without a request");
var op=Operation();var old=op._session!.ProfileOfPet!.Inventory;var admission=Admit(op);
Check(!admission.Run&&!guard.CanReload&&!admission.Task!.IsCompleted,"missing pet equipment defers native initialization and blocks module replacement");
guard.Tick();Check(op.Calls==0&&ReferenceEquals(old,op._session.ProfileOfPet.Inventory),"incomplete HTTP request neither blocks the main thread nor changes the profile");
Check(ReferenceEquals(Admit(op).Task,admission.Task)&&op._session.Requests==1,"repeated initialization shares one refresh");
op.OnInit=()=>Check(Admit(op).Run,"native replay bypasses its own interception");Respond(op);guard.Tick();
Check(op._session.ProfileOfPet.Inventory!.Equipment!=null&&op.Calls==1&&!admission.Task!.IsCompleted,"validated pet inventory is installed before native UI initialization");
op.Work.IsCompleted=true;guard.Tick();Check(admission.Task!.IsCompleted&&!admission.Task.IsFaulted&&guard.CanReload,"wrapper completes only after native initialization succeeds");
op=Operation(false,false);var oldMain=op._session!.Profile!.Inventory;old=op._session.ProfileOfPet!.Inventory;admission=Admit(op);Respond(op,false);guard.Tick();
Check(admission.Task!.IsFaulted&&op.Calls==0&&ReferenceEquals(oldMain,op._session.Profile.Inventory)&&ReferenceEquals(old,op._session.ProfileOfPet.Inventory),"invalid second replacement never partially replaces the first profile");
op=Operation();old=op._session!.ProfileOfPet!.Inventory;admission=Admit(op);Respond(op);op._session.ProfileOfPet=Profile("different",9);guard.Tick();
Check(admission.Task!.IsFaulted&&old!.Equipment==null&&op.Calls==0,"session identity change rejects a stale response");
op=Operation();Comfort.Common.Singleton<GameWorld>.Instance=new(){MainPlayer=new()};Check(Admit(op).Run&&op._session!.Requests==0,"live player inventory is never replaced");Comfort.Common.Singleton<GameWorld>.Instance=null;
op=Operation();admission=Admit(op);Respond(op);op.Work.IsCompleted=op.Work.IsFaulted=true;op.Work.Exception=new();guard.Tick();Check(admission.Task!.IsFaulted&&guard.CanReload,"native initialization failure reaches the original caller");
op=Operation();admission=Admit(op);guard.Shutdown();Check(admission.Task!.IsCanceled&&guard.CanReload,"shutdown cancels pending wrappers");context.Release();
Console.WriteLine($"PASS {checks} post-raid profile refresh lifecycle checks");
