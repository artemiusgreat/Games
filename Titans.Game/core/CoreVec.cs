using Godot;

namespace Titans;

// The Godot <-> Titans.Core vector boundary (AGENTS.md SS6:
// POCOs use System.Numerics types; conversion happens at the
// Node boundary, here and nowhere else).
public static class CoreVec
{
  public static System.Numerics.Vector3 ToCore(Vector3 v) => new(v.X, v.Y, v.Z);

  public static Vector3 ToGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}
