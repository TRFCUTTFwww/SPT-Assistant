namespace LocalGearMail;
internal static class RaidExperienceRules {
 internal static int Read(double value){if(!double.IsFinite(value)||value<0||value>int.MaxValue||value!=Math.Truncate(value))throw new ArgumentException("经验必须是游戏可表示的非负整数。");return (int)value;}
 internal static int Total(int current,int previous,int next){long total=(long)current-previous+next;if(total<0||total>int.MaxValue)throw new ArgumentException("修改后的角色总经验超出游戏整数范围。");return (int)total;}
 internal static int Level(int experience,int[] costs){
  if(costs.Length==0)throw new ArgumentException("本次结算缺少原生等级表，请完成一次新战局。");
  long sum=0;for(int level=1;level<=costs.Length;level++){if(level>1)sum+=costs[level-1];if(experience<sum)return level-1;}return costs.Length;
 }
}
