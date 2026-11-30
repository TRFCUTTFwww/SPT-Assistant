namespace LocalSpt5Esp;
internal static class TransitDestinationRules {
 internal static string? KnownMapName(string? id)=>(id??"").Trim().ToLowerInvariant() switch {
  "bigmap"=>"海关","factory4_day" or "factory4_night"=>"工厂","woods"=>"森林","shoreline"=>"海岸线",
  "interchange"=>"立交桥","rezervbase"=>"储备站","lighthouse"=>"灯塔","tarkovstreets"=>"塔科夫街区",
  "sandbox" or "sandbox_high"=>"零号地带","laboratory"=>"实验室","labyrinth"=>"迷宫","terminal"=>"终端","icebreaker"=>"破冰船",
  _=>null
 };
}
