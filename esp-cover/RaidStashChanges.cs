namespace LocalSpt5Esp;
// Acknowledging an older save must not clear changes made while it was in flight.
internal sealed class RaidStashChanges {
 long current,acknowledged;
 internal bool Dirty=>current!=acknowledged;
 internal long Revision=>current;
 internal void Changed()=>current++;
 internal void Acknowledge(long revision){if(revision>=acknowledged&&revision<=current)acknowledged=revision;}
 internal void Reset()=>current=acknowledged=0;
}
