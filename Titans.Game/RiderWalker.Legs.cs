using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// RiderWalker: reusable procedural gait + two-bone IK for a rigged rider FBX,
// extracted from the original walker test scene and
// generalized: any heading (not just -Z), signed speed (reverse stepping),
// turn-in-place stepping, torso twist/pitch aim on the torso bone, and bone
// data derived per-model from the rest pose -- the knee pole comes from the
// rest pose, so digitigrade and plantigrade legs both
// work with no hardcoded bend direction.
//
// Drive model: every frame the owner calls SetDrive(legsYaw, targetSpeed)
// and StepFrame(delta). The walker advances its root along the legs heading,
// plants feet in WORLD space (targets sampled from Main.HeightAt at each
// foot's own XZ), solves hip/knee/ankle by analytic two-bone IK written as
// skeleton global pose overrides, and sets the root height/tilt from the
// feet. Collisions are the owner's job: after stepping, the owner may call
// ApplyRootXZ to push the root out of an obstacle; planted feet stay put.
public partial class RiderWalker : Node3D
{

  private void InitLegs()
  {
    var holderG = this.GlobalTransform;
    var skelG = this.Skel.GlobalTransform;
    this.Chain = holderG.AffineInverse() * skelG;
    var worldAabb = MeasureWorldAabb(this.Inner);
    float groundY = worldAabb.Position.Y;

    if (this.TorsoBone >= 0)
    {
      var rt = this.Skel.GetBoneGlobalRest(this.TorsoBone);
      this.TorsoRestOrigin = rt.Origin;
      this.TorsoM0 = skelG.Basis.Orthonormalized() * rt.Basis;
      // Facing reference: at rest (legsYaw = 0) the model faces world
      // -Z. Store that direction in torso-bone space so the rendered
      // torso yaw can be measured later regardless of bone frames.
      var w0 = skelG.Basis.Orthonormalized()
          * this.Skel.GetBoneGlobalPose(this.TorsoBone).Basis.Orthonormalized();
      this.TorsoFwdBoneLocal = w0.Transposed() * new Vector3(0f, 0f, -1f);
    }

    this.SetupLeg(this.LegL, Bones.HipL, Bones.KneeL, Bones.AnkleL, skelG, holderG, groundY);
    this.SetupLeg(this.LegR, Bones.HipR, Bones.KneeR, Bones.AnkleR, skelG, holderG, groundY);

    if (this.Cfg.FlipKneePole)
    {
      // Plantigrade flip (owner round 22, sharpened same
      // day): the pole becomes the PURE sagittal axis on the
      // flipped side of the leg - zero lateral component.
      // From the front or back the hip, knee and ankle then
      // share one lateral coordinate and the leg reads as a
      // straight line; the entire bend shows only from the
      // side. (The sculpt's rest pole carries a +-0.559
      // lateral part - knees splayed - and an axis
      // reflection mirrored it inward; both read as offsets
      // from the front, which the owner ruled out.)
      var lateral = (this.LegR.Hrest - this.LegL.Hrest).Normalized();
      foreach (var leg in new[] { this.LegL, this.LegR })
      {
        var up = (leg.Hrest - leg.Arest).Normalized();
        var sag = up.Cross(lateral).Normalized(); // in the pole's plane, ⊥ leg axis and ⊥ lateral
        leg.PoleSk = sag * -Mathf.Sign(leg.PoleSk.Dot(sag));
        Dbg.Print($"{this.Cfg.Label} leg {leg.Name}: flipped pole={leg.PoleSk}");
      }
    }

    if (this.Cfg.SagittalKneePole)
    {
      // Sagittal-only tracking (owner, 2026-11-17):
      // the leg bends purely in the forward/back plane -
      // the pole becomes the pure sagittal axis on the
      // SAME side as the rest pole (no mirror), so hip,
      // knee and ankle share one lateral coordinate and
      // the legs can never X. A rest pole carrying an
      // inward lateral part (~22% of its length) pulls
      // both knees toward the centreline on every
      // stride.
      var lateral = (this.LegR.Hrest - this.LegL.Hrest).Normalized();
      foreach (var leg in new[] { this.LegL, this.LegR })
      {
        var up = (leg.Hrest - leg.Arest).Normalized();
        var sag = up.Cross(lateral).Normalized();
        leg.PoleSk = sag * Mathf.Sign(leg.PoleSk.Dot(sag));
        Dbg.Print($"{this.Cfg.Label} leg {leg.Name}: sagittal pole={leg.PoleSk}");
      }
    }

    float reachW = 0.5f * ((this.LegL.L1 + this.LegL.L2) + (this.LegR.L1 + this.LegR.L2)) * skelG.Basis.X.Length();
    float horizHipAnkle = 0f;
    foreach (var leg in new[] { this.LegL, this.LegR })
    {
      var hipW = skelG * leg.Hrest;
      var ankW = skelG * leg.Arest;
      horizHipAnkle += new Vector2(ankW.X - hipW.X, ankW.Z - hipW.Z).Length();
    }
    horizHipAnkle /= 2f;
    float dStand = StandReachFactor * reachW;
    this.HipRiseW = Mathf.Sqrt(Mathf.Max(dStand * dStand - horizHipAnkle * horizHipAnkle, MinHipRiseSq));
    var hipWL = skelG * this.LegL.Hrest;
    var hipWR = skelG * this.LegR.Hrest;
    this.HipAboveHolderW = 0.5f * ((hipWL.Y - this.Position.Y) + (hipWR.Y - this.Position.Y));
    // Stride budget: with the hips riding hipRiseW above the soles,
    // a planted foot can sit at most sqrt(reach^2 - hipRise^2) of
    // horizontal offset from the hip before the leg is bone-straight
    // and the IK clamp leaves the sole hovering. Near-straight rigs
    // (the digitigrade-legged riders stand at 99% of reach in the sculpt)
    // blow this budget at run speed under the pendulum stride -
    // both feet at the extremes, neither touching (owner report,
    // 2026-11-16). The 0.97 keeps a whisker of bend in reserve.
    this.StrideBudgetW = StrideBudgetReserve * Mathf.Sqrt(Mathf.Max(reachW * reachW - this.HipRiseW * this.HipRiseW, MinStrideBudgetSq));
    Dbg.Print($"{this.Cfg.Label} reachW={reachW:F3} dStand={dStand:F3} hipRiseW={this.HipRiseW:F3} hipAboveHolderW={this.HipAboveHolderW:F3}");
  }

  private void SetupLeg(Leg leg, string hipName, string kneeName, string ankleName,
      Transform3D skelG, Transform3D holderG, float groundY)
  {
    leg.Hip = this.Skel.FindBone(hipName);
    leg.Knee = this.Skel.FindBone(kneeName);
    leg.Ankle = this.Skel.FindBone(ankleName);
    var rh = this.Skel.GetBoneGlobalRest(leg.Hip);
    var rk = this.Skel.GetBoneGlobalRest(leg.Knee);
    var ra = this.Skel.GetBoneGlobalRest(leg.Ankle);
    leg.Hrest = rh.Origin; leg.Krest = rk.Origin; leg.Arest = ra.Origin;
    leg.HrestBasis = rh.Basis; leg.KrestBasis = rk.Basis;
    leg.L1 = (leg.Krest - leg.Hrest).Length();
    leg.L2 = (leg.Arest - leg.Krest).Length();
    leg.ThighRestDir = (leg.Krest - leg.Hrest).Normalized();
    leg.ShinRestDir = (leg.Arest - leg.Krest).Normalized();
    // Pole: rest knee offset from the hip->ankle line. Works for both
    // digitigrade (knee back) and plantigrade (knee forward) rigs.
    var ha = leg.Arest - leg.Hrest;
    var pole = (leg.Krest - leg.Hrest) - ha.Normalized() * (leg.Krest - leg.Hrest).Dot(ha.Normalized());
    leg.PoleSk = pole.Normalized();
    // The knee-pole flip itself runs in Init, once both legs
    // are known (it needs the lateral hip axis).
    var ankW = skelG * leg.Arest;
    var soleW = new Vector3(ankW.X, groundY, ankW.Z);
    var soleSk = skelG.AffineInverse() * soleW;
    leg.SoleOffLocal = ra.AffineInverse() * soleSk;
    leg.M0 = skelG.Basis.Orthonormalized() * ra.Basis;
    leg.SoleOffFrame = leg.M0 * leg.SoleOffLocal;
    leg.AnkleAboveSoleW = ankW.Y - groundY;
    var hipLocal = holderG.AffineInverse() * (skelG * leg.Hrest);
    leg.HomeLocal = new Vector2(hipLocal.X, hipLocal.Z);
    leg.SoleTarget = new Vector3(soleW.X, GroundHere(soleW.X, soleW.Z), soleW.Z);
    leg.PlantBasisW = FootBasisAt(leg.SoleTarget, 0f);
    leg.CurBasisW = leg.PlantBasisW;
    leg.SolvedSoleWorld = leg.SoleTarget;
    Dbg.Print($"{this.Cfg.Label} leg {leg.Name}: L1={leg.L1:F2} L2={leg.L2:F2} pole={leg.PoleSk} homeLocal={leg.HomeLocal} plant={leg.SoleTarget}");
  }

  // Debug: world positions of a leg's joints (gait audits).
  public (string, Vector3, Vector3, Vector3, bool, float)[] DebugLegJoints()
  {
    var o = new (string, Vector3, Vector3, Vector3, bool, float)[2];
    var legs = new[] { this.LegL, this.LegR };
    var gt = this.Skel.GlobalTransform;
    for (int i = 0; i < 2; i++)
    {
      o[i] = (legs[i].Name,
                gt * this.Skel.GetBoneGlobalPose(legs[i].Hip).Origin,
                gt * this.Skel.GetBoneGlobalPose(legs[i].Knee).Origin,
                gt * this.Skel.GetBoneGlobalPose(legs[i].Ankle).Origin,
                legs[i].Planted, legs[i].StepT);
    }

    return o;
  }

  public void SetDrive(float legsYaw, float targetSpeed)
  {
    this.LegsYaw = legsYaw;
    this.TargetSpeed = targetSpeed;
  }

  // Display-only yaw added to the rendered rider (the
  // lab showroom turns the model to face the screen
  // without changing its gameplay heading, the camera,
  // the deck or the slot panels).
  public float DisplayYawOffset { get; private set; }
  public float DisplayYaw => this.LegsYaw + this.DisplayYawOffset;

  public void SetDisplayYawOffset(float offset)
  {
    if (Mathf.IsEqualApprox(this.DisplayYawOffset, offset))
    {
      return;
    }

    this.DisplayYawOffset = offset;
    if (this.Built)
    {
      // Replant the feet in the displayed facing so the
      // whole model turns, not just the torso.
      this.Teleport(this.RootPos, this.LegsYaw);
    }
  }

  // Hard placement for test choreography: feet re-plant at home slots.
  public void Teleport(Vector3 pos, float legsYaw)
  {
    this.RootPos = pos;
    // A teleport that asks for height (staging a rider ON
    // a deck) must ground against that height: the feet
    // plant via GroundHere, which keys on the CURRENT sole
    // level, so without this the deck under the spot is
    // never adopted and the rider ends up standing on the
    // terrain UNDER the platform. (Found by the deck-shot
    // harness: an enemy "teleported" onto a deck stood
    // beneath it, root Y -0.6 instead of 22.)
    if (pos.Y > this.SoleLevel)
    {
      foreach (var leg in new[] { this.LegL, this.LegR })
      {
        leg.SoleTarget = new Vector3(leg.SoleTarget.X, pos.Y, leg.SoleTarget.Z);
      }
    }

    this.LegsYaw = legsYaw;
    this.PrevYaw = legsYaw;
    this.RootBasis = Basis.Identity.Rotated(Vector3.Up, this.DisplayYaw + Mathf.Pi);
    this.Speed = 0f;
    this.JumpH = 0f; this.JumpVel = 0f; this.ThrustHeld = false; this.Thrusting = false; this.FreezeLegs = false;
    this.TargetSpeed = 0f;
    this.FallT = -1f;
    this.FallAmt = 0f;
    this.JoltEnv = 0f;
    this.Sway = Vector3.Zero;
    this.Bob = 0f;
    this.UpEased = Vector3.Up;
    foreach (var leg in new[] { this.LegL, this.LegR })
    {
      leg.StepT = -1f;
      leg.Planted = true;
      var home = this.HomeSlot(leg, pos);
      leg.SoleTarget = new Vector3(home.X, GroundHere(home.X, home.Z), home.Z);
      leg.PlantBasisW = FootBasisAt(leg.SoleTarget, this.DisplayYaw);
      leg.CurBasisW = leg.PlantBasisW;
      leg.HasPrev = false;
    }
    this.GroundY = this.DesiredRootY();
    this.RootPos = new Vector3(this.RootPos.X, this.GroundY, this.RootPos.Z);
    this.RefreshPose();
  }

  // Collision push-out: move the root horizontally; planted feet stay.
  public void ApplyRootXZ(Vector2 xz)
  {
    var delta = new Vector3(xz.X - this.RootPos.X, 0f, xz.Y - this.RootPos.Z);
    if (delta.LengthSquared() < MinPushLengthSq)
    {
      return;
    }

    this.RootPos += delta;
    this.HolderXf = new Transform3D(this.HolderXf.Basis, this.HolderXf.Origin + delta);
    this.Transform = this.HolderXf;
    this.SkelGlobal = this.HolderXf * this.Chain;
    this.SolveAll();
  }


}
