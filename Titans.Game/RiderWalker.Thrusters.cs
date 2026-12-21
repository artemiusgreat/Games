using Godot;
using Titans.Definitions;

namespace Titans;

// RiderWalker thrusters (owner, 2026-12-12): the
// mounted thrusters' class keys power and recharge
// (CombatMath, anchored at class 5 on the tuned
// feel); flight integrates per gait substep like
// the legs. Split from RiderWalker.cs /
// RiderWalker.Gait.cs at the file-length cap.
public partial class RiderWalker : Node3D
{
  // The mounted thrusters' class (owner, 2026-12-12):
  // power and recharge scale with it. Cached figures
  // below are what the gait integrates; the default
  // is the reference class, so a walker nobody set
  // flies with the tuned feel.
  public int ThrusterClass { get; private set; }
  private float ThrustClimbSpeed;
  private float ThrustAccel;
  private float ThrustRechargeSeconds;

  public void SetThrusterClass(int thrusterClass)
  {
    this.ThrusterClass = thrusterClass;
    this.ThrustClimbSpeed = CombatMath.ThrusterClimbSpeed(thrusterClass);
    this.ThrustAccel = CombatMath.ThrusterAccel(thrusterClass);
    this.ThrustRechargeSeconds = CombatMath.ThrusterRechargeSeconds(thrusterClass);
  }

  private void GaitThrusters(float h)
  {
    // Thruster flight, integrated per substep like the gait:
    // burn climbs and drains, otherwise gravity rules.
    this.Thrusting = this.ThrustHeld && this.JumpJets && this.JumpCharge > 0f && this.FallT < 0f;
    // Thruster flight: the legs hang (owner, 2026-11-11
    // rounds 4-5: no stepping while thrusters are in use,
    // and in the air the legs hang straight). The latch
    // runs from burn start until touchdown: liftoff
    // cancels any step in progress, no new steps start,
    // and both soles are pinned to the hang pose (set
    // after UpdateRoot, below).
    if (this.Thrusting && !this.FreezeLegs)
    {
      this.FreezeLegs = true;
      foreach (var leg in new[] { this.LegL, this.LegR }) { leg.StepT = -1f; leg.Planted = true; }
    }
    else if (!this.Thrusting && this.JumpH <= 0f)
    {
      this.FreezeLegs = false;
    }

    if (this.Thrusting)
    {
      this.JumpCharge = Mathf.Max(0f, this.JumpCharge - h / CombatMath.ThrusterBurnSeconds);
      this.JumpVel = Mathf.Min(this.JumpVel + this.ThrustAccel * h, this.ThrustClimbSpeed);
    }
    else if (this.JumpH > 0f)
    {
      this.JumpVel = Mathf.Max(this.JumpVel - FallGravity * h, FallTerminalSpeed);
    }
    else
    {
      this.JumpVel = 0f;
    }

    if (this.JumpH > 0f || this.JumpVel > 0f)
    {
      this.JumpH += this.JumpVel * h;
      if (this.JumpH <= 0f) { this.JumpH = 0f; this.JumpVel = 0f; }
    }
    if (!this.ThrustHeld && this.JumpCharge < 1f)
    {
      // recharge is gated on the KEY, not on thrust: it starts the moment SPACE is released - ground or air (owner round 22) - and a held key on empty tanks
      // stays dead instead of sputtering
      this.JumpCharge = Mathf.Min(1f, this.JumpCharge + h / this.ThrustRechargeSeconds);
    }
  }

  // The model-file-to-world normalisation factor: model
  // files arrive at different raw sizes (1 unit, 13 units)
  // and Init scales each to its spec height. House paint
  // multiplies its world-unit pattern scales by this so
  // lines read the same size on every rider.
  public float ModelScale => this.ScaleF;
}
