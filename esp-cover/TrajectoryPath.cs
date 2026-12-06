using System;
using System.Collections.Generic;
using System.Numerics;
namespace LocalSpt5Esp;
internal sealed class TrajectoryPath {
 internal readonly List<Vector3> Points=new();
 internal int Revision {get;private set;}
 internal void Clear(){Points.Clear();Revision++;}
 internal void Add(Vector3 point){if(!float.IsFinite(point.X)||!float.IsFinite(point.Y)||!float.IsFinite(point.Z)||Points.Count>0&&Vector3.DistanceSquared(Points[^1],point)<1e-12f)return;Points.Add(point);Revision++;}
}
