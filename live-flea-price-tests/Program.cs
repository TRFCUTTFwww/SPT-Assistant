using System.Text.Json;
using LocalGearMail;
const string key="68e9654d72488961110dbf69",old="5447a9cd4bdc2dbd208b4567";
int checks=0;
void Check(bool condition,string name){if(!condition)throw new Exception(name);checks++;}
object Item(string id,object? price,int avg=250000,string[]? types=null)=>new{id,lastLowPrice=price,avg24hPrice=avg,types=types??["keys"],updated="2026-11-30T12:18:02Z"};
string Feed(params object[] items)=>JsonSerializer.Serialize(new{data=new{items}});
void Reject(string payload){try{FleaLiveFeed.Parse(payload);throw new Exception("Invalid live feed accepted");}catch(JsonException){checks++;}}
var feed=FleaLiveFeed.Parse(Feed(Item(key,1199999)));
Check(feed.Prices[key]==1199999,"New PKPTS template is included without an old SPT whitelist");
Check(feed.Observed==DateTimeOffset.Parse("2026-11-30T12:18:02Z"),"Observed time is retained separately from download time");
Check(!feed.Prices.ContainsValue(250000),"The old estimate or average is not presented as latest price");
var objectFeed=JsonSerializer.Serialize(new{data=new{items=new Dictionary<string,object>{{key,Item(key,900000)}}}});
Check(FleaLiveFeed.Parse(objectFeed).Prices[key]==900000,"Actual dictionary item layout is supported");
var filtered=FleaLiveFeed.Parse(Feed(Item(key,900000),Item(old,100,types:["noFlea"]),Item("invalid",99),Item(old,null),Item(old,0),Item(old,-2),Item(old,2.5),Item(old,"900")));
Check(filtered.Prices.Count==1&&filtered.Prices[key]==900000,"Non-market, missing, invalid, fractional, string and nonpositive values are excluded");
foreach(var input in new[]{"{","null","[]","{}","{\"data\":[]}","{\"data\":{\"items\":null}}",Feed(),Feed(Item(old,null))})Reject(input);
Check(FleaLiveFeed.PveUrls.All(url=>url.Contains("/pve/")),"Every failover endpoint explicitly requests PvE");
if(args.Length>0){var actual=FleaLiveFeed.Parse(File.ReadAllText(args[0]));Check(actual.Prices.ContainsKey(key),"Downloaded live data covers the reported PKPTS gap");Console.WriteLine($"Installed sample: PKPTS={actual.Prices[key]}, prices={actual.Prices.Count}, observed={actual.Observed:O}");}
Console.WriteLine($"PASS {checks} live PvE source, coverage and parser checks");
