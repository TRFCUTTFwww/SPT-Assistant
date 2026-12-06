using LocalSpt5Esp;
using System.Globalization;
using System.Text.Json;

internal static class QuantityRuleChecks {
 internal static int Run(){
  int checks=0;void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
  var empty=new HashSet<string>();
  bool Match(string template,long count,AutoLootRule[] rules,bool byValue=false,IReadOnlySet<string>? white=null)=>AutoLootPolicy.Matches(template,false,byValue,0,white??empty,empty,empty,empty,rules,_=>null,_=>100,null,()=>count);
  AutoLootCondition Condition(string op,string limit)=>new(){Property="$carriedCount",Comparison=op,Value=limit};
  AutoLootRule Rule(bool black,string op,string limit,string template="")=>new(){Category="all",Template=template,Blacklist=black,Conditions=new(){Condition(op,limit)}};
  long Allow(long held,AutoLootRule[] rules,bool value=false,IReadOnlySet<string>? white=null,string template="a")=>PickupCountRules.Allowance(held,rules.SelectMany(r=>r.Conditions),count=>Match(template,count,rules,value,white));
  var cap=new[]{Rule(true,">=","10","a")};
  Check(Allow(3,cap,true)==7&&Allow(10,cap,true)==0&&Allow(4,cap,true)==6,"same-type limit follows current carried quantity after pickup, return or consumption");
  Check(Allow(3,cap,true,new HashSet<string>{"a"})==7,"quantity blacklist limits stacks even when directly whitelisted");
  Check(Allow(10,cap,true,template:"b")>60,"one item's limit does not apply to a different type");
  var restored=AutoLootPolicy.Read(JsonSerializer.Serialize(cap));
  Check(restored[0].Template=="a"&&restored[0].Conditions[0].Property=="$carriedCount"&&!Match("a",10,restored.ToArray(),true)&&Match("b",10,restored.ToArray(),true),"item scope and count comparison survive persistence");
  var legacy=AutoLootPolicy.Read("[{\"Category\":\"all\",\"Blacklist\":true,\"Conditions\":[{\"Property\":\"$value\",\"Comparison\":\">=\",\"Value\":\"50\"}]}]");
  Check(legacy[0].Template==""&&!Match("a",0,legacy.ToArray(),true)&&!Match("b",0,legacy.ToArray(),true),"legacy rules retain global scope");
  foreach(string op in new[]{"<","<=",">",">=","=","!="})foreach(string limit in new[]{"-1","0","0.5","1","3.5","10","30"})foreach(bool black in new[]{false,true})foreach(bool byValue in new[]{false,true})for(long held=0;held<13;held++){
   var rules=new[]{Rule(black,op,limit)};long expected=0;
   while(expected<40&&Match("a",held+expected,rules,byValue))expected++;
   Check(Math.Min(40,Allow(held,rules,byValue))==expected,"boundary evaluator agrees with unit-by-unit policy for every comparison and rule polarity");
  }
  var alternatives=new[]{Rule(false,"<","5"),Rule(false,">=","5")};
  Check(Allow(3,alternatives)>60,"OR rules remain contiguous across an adjacent quantity boundary");
  var hole=new[]{Rule(false,"<","5"),Rule(false,">=","10")};
  Check(Allow(3,hole)==2,"a stack stops at the first disallowed gap instead of jumping to a later allowed range");
  const long exact=9007199254740993;
  Check(Match("a",exact,new[]{Rule(false,"=",exact.ToString(CultureInfo.InvariantCulture))})&&!Match("a",exact-1,new[]{Rule(false,"=",exact.ToString(CultureInfo.InvariantCulture))}),"Int64 count comparison preserves integers beyond double precision");
  Check(Allow(long.MaxValue-5,new[]{Rule(true,">=",long.MaxValue.ToString(CultureInfo.InvariantCulture))},true)==5,"full Int64 boundary uses the data type's actual range");
  Check(AutoLootPolicy.Categories.All(c=>AutoLootPolicy.PropertiesFor(c.Key).Any(p=>p.Key=="$carriedCount")),"quantity is available for every item category");

  // Per-item dedicated rules (ItemPickupRules): exclusive override, restrict, supplement, block, FIR, component props and stack splitting
  const string salewa="544fb45d4bdc2dee738b4568",bolts="57347c5b245977448d35f6e1";
  string? MedParent(string id)=>id==salewa?"543be5664bdc2dd4348b4569":id==bolts?"5448eb774bdc2d0a728b4567":null;
  var salewaRule=new ItemPickupRule{Template=salewa,Mode=ItemPickupMode.Exclusive,Fir=ItemFirRequirement.FirOnly,MaxCarried=2,MinMedical=250};
  var itemMap=ItemPickupRules.Index(new[]{salewaRule});
  bool EvalSalewa(double hp,bool fir,long held,double val=60000,IReadOnlySet<string>? whiteCats=null,IReadOnlySet<string>? blackCats=null)=>
   ItemPickupRules.Matches(salewa,false,fir,true,15000,new HashSet<string>{salewa},empty,whiteCats??new HashSet<string>{"meds"},blackCats??empty,Array.Empty<AutoLootRule>(),itemMap,MedParent,k=>k=="$medical"?hp:k=="$value"?val:null,null,()=>held);
  Check(EvalSalewa(300,true,1),"exclusive per-item rule picks matching FIR item below max carried");
  Check(!EvalSalewa(120,true,0),"exclusive per-item rule blocks low-HP medkit even when value >= threshold and meds category + direct whitelist are active");
  Check(!EvalSalewa(400,false,0),"exclusive per-item FIR requirement blocks non-FIR item");
  Check(!EvalSalewa(400,true,2),"exclusive per-item max carried cap stops pickup at exact limit");
  Check(EvalSalewa(300,true,0,val:100,whiteCats:empty,blackCats:new HashSet<string>{"meds"}),"exclusive per-item rule overrides category blacklist and global minimum value");

  var ammoCapRule=new ItemPickupRule{Template="m855a1",Mode=ItemPickupMode.Exclusive,MaxCarried=120};
  var ammoMap=ItemPickupRules.Index(new[]{ammoCapRule});
  var countConds=ItemPickupRules.CountConditions("m855a1",ammoCapRule,Array.Empty<AutoLootRule>(),_=>null).ToArray();
  long ammoAllow=PickupCountRules.Allowance(95,countConds,c=>ItemPickupRules.Matches("m855a1",false,true,false,50000,empty,empty,empty,empty,Array.Empty<AutoLootRule>(),ammoMap,_=>null,_=>100,null,()=>c));
  Check(ammoAllow==25,"per-item MaxCarried splits incoming stacks to exact remaining allowance (120 - 95 = 25)");

  var fuelRule=new ItemPickupRule{Template="fuel",Mode=ItemPickupMode.Restrict,MinResource=1};
  var fuelMap=ItemPickupRules.Index(new[]{fuelRule});
  bool EvalFuel(double fuel,double val)=>ItemPickupRules.Matches("fuel",false,true,true,50000,empty,empty,empty,empty,Array.Empty<AutoLootRule>(),fuelMap,_=>null,k=>k=="$resource"?fuel:k=="$value"?val:null);
  Check(EvalFuel(100,80000)&&!EvalFuel(0,80000)&&!EvalFuel(100,20000),"Restrict mode requires both global policy eligibility and non-empty resource");

  var medCaps=new ItemPickupCapabilities(HasMedKit:true,MaxMedical:400);
  var medProps=ItemPickupRules.ApplicableExtraProperties(medCaps).Select(p=>p.Key).ToHashSet(StringComparer.Ordinal);
  Check(medProps.Contains("$medical")&&medProps.Contains("$medicalPercent")&&!medProps.Contains("$durability")&&!medProps.Contains("$keyUses"),"single-item applicable properties expose only that item's actual capabilities");

  var manyItems=Enumerable.Range(0,2500).Select(i=>new ItemPickupRule{Template=i.ToString("x24"),MaxCarried=i+1}).ToList();
  var roundTrip=ItemPickupRules.ReadList(JsonSerializer.Serialize(manyItems));
  Check(roundTrip.Count==2500&&roundTrip[^1].MaxCarried==2500,"per-item rule storage preserves thousands of item rules without artificial caps");

  Console.WriteLine($"PASS quantity limits, partial stacks and per-item rule persistence ({checks} checks)");return checks;
 }
}
