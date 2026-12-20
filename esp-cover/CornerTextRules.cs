using System.Text;
namespace LocalSpt5Esp;

internal static class CornerTextRules {
 // TMP omits a final empty row unless it contains a character.
 internal static string Display(string value)=>value.EndsWith('\n')?value+'\u200B':value;
 // A zero-width glyph creates the row but does not contribute to TMP's preferred height.
 internal static string Measure(string value)=>value.EndsWith("\n\u200B",System.StringComparison.Ordinal)?value[..^1]+'M':value;
 internal static string Normalize(string value){
  var result=new StringBuilder(value.Length);
  for(int i=0;i<value.Length;i++){
   char c=value[i];
   if(c=='\r'){
    if(i+1<value.Length&&value[i+1]=='\n')i++;
    result.Append('\n');
   }else if(c is '\u0085' or '\u2028' or '\u2029')result.Append('\n');
   else if(c is '\n' or '\t'||!char.IsControl(c))result.Append(c);
  }
  string text=result.ToString();
  return string.IsNullOrWhiteSpace(text)?"":text;
 }
}
