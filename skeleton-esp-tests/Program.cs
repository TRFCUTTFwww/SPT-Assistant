using System.Numerics;
using LocalSpt5Esp;

int checks = 0;
void Check(bool condition, string name)
{
    checks++;
    if (!condition) throw new InvalidOperationException(name);
}
bool Close(Vector2 a, Vector2 b) => Vector2.Distance(a, b) < .001f;
bool Close3(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < .001f;

// Clipping must preserve the limb's slope rather than pinning its ends to a border.
var a = new Vector2(-50, 25); var b = new Vector2(150, 75);
Check(SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100), "crossing limb visible");
Check(Close(a, new(0, 37.5f)) && Close(b, new(100, 62.5f)), "crossing limb slope preserved");
var reverseA = new Vector2(150, 75); var reverseB = new Vector2(-50, 25);
Check(SkeletonGeometry.ClipViewport(ref reverseA, ref reverseB, 100, 100)
    && Close(reverseA, b) && Close(reverseB, a), "endpoint order does not change clipped limb");
a = new(25, -50); b = new(75, 150);
Check(SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100)
    && Close(a, new(37.5f, 0)) && Close(b, new(62.5f, 100)), "top and bottom clipping");
a = new(-10, -10); b = new(10, -10);
Check(!SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100), "fully offscreen parallel limb rejected");
a = new(-10, 0); b = new(0, -10);
Check(!SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100), "outside corner rejected");
a = new(0, 0); b = new(0, 100);
Check(SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100), "vertical edge limb retained");
a = new(30, 30); b = a;
Check(!SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100), "zero length has no geometry");
a = new(float.NaN, 30); b = new(80, 80);
Check(!SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100), "invalid screen coordinates rejected");
a = new(0, 50); b = new(100, 50);
Check(!SkeletonGeometry.ClipViewport(ref a, ref b, 0, 100), "unavailable render texture rejected");
a = new(-float.MaxValue, 50); b = new(100, 50);
bool extremeVisible = SkeletonGeometry.ClipViewport(ref a, ref b, 100, 100);
Check(!extremeVisible || (float.IsFinite(a.X) && float.IsFinite(b.X)
    && a.X >= 0 && a.X <= 100 && b.X >= 0 && b.X <= 100), "extreme inputs never upload overflowing geometry");

var nearA = new Vector3(-4, 2, -2); var nearB = new Vector3(4, 6, 0);
Check(SkeletonGeometry.ClipNear(ref nearA, ref nearB, 1), "limb crossing near plane visible");
Check(Close3(nearA, new(-4, 2, -2)) && Close3(nearB, new(0, 4, -1)), "near clipping occurs before perspective division");
nearA = new(4, 6, 0); nearB = new(-4, 2, -2);
Check(SkeletonGeometry.ClipNear(ref nearA, ref nearB, 1)
    && Close3(nearA, new(0, 4, -1)) && Close3(nearB, new(-4, 2, -2)), "near clipping independent of endpoint order");
nearA = new(0, 0, -.5f); nearB = new(1, 1, 1);
Check(!SkeletonGeometry.ClipNear(ref nearA, ref nearB, 1), "both ends behind near plane rejected");
nearA = new(0, 0, -1); nearB = new(1, 1, -2);
Check(SkeletonGeometry.ClipNear(ref nearA, ref nearB, 1), "joint on near plane retained");
nearA = new(float.PositiveInfinity, 0, -2);
Check(!SkeletonGeometry.ClipNear(ref nearA, ref nearB, 1), "invalid world coordinates rejected");
nearA = new(0, 0, -2);
Check(!SkeletonGeometry.ClipNear(ref nearA, ref nearB, float.NaN), "invalid camera near plane rejected");

// Every native joint must connect to the torso, with no duplicated or out-of-range edges.
var connected = new HashSet<int> { 0 }; var edges = new HashSet<(int, int)>();
foreach (var edge in SkeletonGeometry.Edges)
    Check(edge.A >= 0 && edge.B >= 0 && edge.A < SkeletonGeometry.JointCount
        && edge.B < SkeletonGeometry.JointCount && edge.A != edge.B
        && edges.Add((Math.Min(edge.A, edge.B), Math.Max(edge.A, edge.B))), "valid unique skeleton segment");
bool changed;
do
{
    changed = false;
    foreach (var edge in edges)
        if (connected.Contains(edge.Item1) || connected.Contains(edge.Item2))
        { changed |= connected.Add(edge.Item1); changed |= connected.Add(edge.Item2); }
} while (changed);
Check(connected.Count == SkeletonGeometry.JointCount, "all limbs connected to torso");
var nativePaths = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "NativeBonePaths.txt"));
var resolved = new Dictionary<int, string>();
foreach (var path in nativePaths)
{
    int slot = SkeletonBoneNames.Slot(path);
    if (slot >= 0) Check(resolved.TryAdd(slot, path), "native path resolves once per joint");
}
Check(resolved.Count == SkeletonGeometry.JointCount, "all 19 joints resolve from real 48982 hierarchy paths");
foreach (var edge in SkeletonGeometry.Edges)
    Check(resolved.ContainsKey(edge.A) && resolved.ContainsKey(edge.B), "native mapping supplies every limb segment");
Check(SkeletonBoneNames.Slot("Base HumanLForearm1") == 7, "Base leaf name supported");
Check(SkeletonBoneNames.Slot("HumanRFoot") == 18, "short name remains supported");
Check(SkeletonBoneNames.Slot("Root_Joint/Base HumanLForearm2") == -1, "forearm twist does not replace elbow");
Check(SkeletonBoneNames.Slot("Root_Joint/Base HumanLToe") == -1, "toe does not replace ankle");
Check(SkeletonBoneNames.Slot("Root_Joint/Base HumanLFootExtra") == -1, "suffix must match full leaf name");
Check(SkeletonGeometry.HeadOutline(new(0, 1.7f, 0), new(0, 1.6f, 0), out var center, out var radius)
    && center.Y > 1.7f && radius > 0, "head has a visible outline around native head joint");
var start = SkeletonGeometry.CirclePoint(new(100, 100), radius, 0);
Check(Close(start, SkeletonGeometry.CirclePoint(new(100, 100), radius, SkeletonGeometry.HeadSegments)), "head outline closes");
for (int i = 0; i < SkeletonGeometry.HeadSegments; i++)
    Check(Vector2.Distance(SkeletonGeometry.CirclePoint(Vector2.Zero, radius, i),
        SkeletonGeometry.CirclePoint(Vector2.Zero, radius, i + 1)) > 0, "head outline has nonzero segments");
Check(!SkeletonGeometry.HeadOutline(Vector3.Zero, Vector3.Zero, out _, out _), "invalid coincident head joints rejected");
Console.WriteLine($"Skeleton geometry: {checks} checks passed.");
