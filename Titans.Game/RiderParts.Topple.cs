using Godot;

namespace Titans;

// RiderParts: leg death topple (owner, 2026-12-29). A
// destroyed rider's legs stood upright because their feet
// start on the ground and the debris contact test settled
// them before any tumble. Legs detach only on death (damage
// wrecks them in place), so leg debris falls outward about
// the foot contact until lying, then the normal debris step
// seats it. Generic: every leg type, no per-rider condition.
public sealed partial class RiderParts
{

  // Topple pivot: centre of the leg's world AABB footprint at
  // ground height under it - the foot the leg falls about.
  private static Vector3 FootPivot(Node3D container)
  {
    var box = WorldAabb(container);
    var c = box.GetCenter();
    return new Vector3(c.X, Main.HeightAt(c.X, c.Z), c.Z);
  }

  // One topple substep: rotate about the foot, no gravity or
  // contact settle until lying.
  private void StepTopple(Debris d, float dt)
  {
    float step = d.AngSpeed * dt;
    d.ToppleAngle += step;
    var q = new Quaternion(d.AngAxisW, step);
    var gt = d.Node.GlobalTransform;
    d.Node.GlobalTransform = new Transform3D(new Basis(q) * gt.Basis,
        d.TopplePivot + q * (gt.Origin - d.TopplePivot));
    if (d.ToppleAngle >= LegToppleAngleRad)
    {
      d.Toppling = false;
      d.Vel = d.ToppleDir * LegToppleLaunchAway;
      Dbg.Print($"BRK DEBRIS {this.RiderId} {d.Part.Id} toppled {Mathf.RadToDeg(d.ToppleAngle):F0}deg");
    }
  }
}
