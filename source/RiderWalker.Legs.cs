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
    var skelG = this._skel.GlobalTransform;
    this._chain = holderG.AffineInverse() * skelG;
    var worldAabb = MeasureWorldAabb(this._inner);
    float groundY = worldAabb.Position.Y;

    if (this._torsoBone >= 0)
    {
      var rt = this._skel.GetBoneGlobalRest(this._torsoBone);
      this._torsoRestOrigin = rt.Origin;
      this._torsoM0 = skelG.Basis.Orthonormalized() * rt.Basis;
      // Facing reference: at rest (legsYaw = 0) the model faces world
      // -Z. Store that direction in torso-bone space so the rendered
      // torso yaw can be measured later regardless of bone frames.
      var w0 = skelG.Basis.Orthonormalized()
          * this._skel.GetBoneGlobalPose(this._torsoBone).Basis.Orthonormalized();
      this._torsoFwdBoneLocal = w0.Transposed() * new Vector3(0f, 0f, -1f);
    }

    this.SetupLeg(this._legL, Bones.HipL, Bones.KneeL, Bones.AnkleL, skelG, holderG, groundY);
    this.SetupLeg(this._legR, Bones.HipR, Bones.KneeR, Bones.AnkleR, skelG, holderG, groundY);

    if (this._cfg.FlipKneePole)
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
      var lateral = (this._legR.Hrest - this._legL.Hrest).Normalized();
      foreach (var leg in new[] { this._legL, this._legR })
      {
        var up = (leg.Hrest - leg.Arest).Normalized();
        var sag = up.Cross(lateral).Normalized(); // in the pole's plane, ⊥ leg axis and ⊥ lateral
        leg.PoleSk = sag * -Mathf.Sign(leg.PoleSk.Dot(sag));
        Dbg.Print($"{this._cfg.Label} leg {leg.Name}: flipped pole={leg.PoleSk}");
      }
    }

    if (this._cfg.SagittalKneePole)
    {
      // Sagittal-only tracking (owner, Apollo 2026-11-17):
      // the leg bends purely in the forward/back plane -
      // the pole becomes the pure sagittal axis on the
      // SAME side as the rest pole (no mirror), so hip,
      // knee and ankle share one lateral coordinate and
      // the legs can never X. Apollo's rest pole carried
      // an inward lateral part (~22% of its length) that
      // pulled both knees toward the centreline on every
      // stride.
      var lateral = (this._legR.Hrest - this._legL.Hrest).Normalized();
      foreach (var leg in new[] { this._legL, this._legR })
      {
        var up = (leg.Hrest - leg.Arest).Normalized();
        var sag = up.Cross(lateral).Normalized();
        leg.PoleSk = sag * Mathf.Sign(leg.PoleSk.Dot(sag));
        Dbg.Print($"{this._cfg.Label} leg {leg.Name}: sagittal pole={leg.PoleSk}");
      }
    }

    float reachW = 0.5f * ((this._legL.L1 + this._legL.L2) + (this._legR.L1 + this._legR.L2)) * skelG.Basis.X.Length();
    float horizHipAnkle = 0f;
    foreach (var leg in new[] { this._legL, this._legR })
    {
      var hipW = skelG * leg.Hrest;
      var ankW = skelG * leg.Arest;
      horizHipAnkle += new Vector2(ankW.X - hipW.X, ankW.Z - hipW.Z).Length();
    }
    horizHipAnkle /= 2f;
    float dStand = StandReachFactor * reachW;
    this._hipRiseW = Mathf.Sqrt(Mathf.Max(dStand * dStand - horizHipAnkle * horizHipAnkle, MinHipRiseSq));
    var hipWL = skelG * this._legL.Hrest;
    var hipWR = skelG * this._legR.Hrest;
    this._hipAboveHolderW = 0.5f * ((hipWL.Y - this.Position.Y) + (hipWR.Y - this.Position.Y));
    // Stride budget: with the hips riding hipRiseW above the soles,
    // a planted foot can sit at most sqrt(reach^2 - hipRise^2) of
    // horizontal offset from the hip before the leg is bone-straight
    // and the IK clamp leaves the sole hovering. Near-straight rigs
    // (the digitigrade-legged riders stand at 99% of reach in the sculpt)
    // blow this budget at run speed under the pendulum stride -
    // both feet at the extremes, neither touching (owner report,
    // 2026-11-16). The 0.97 keeps a whisker of bend in reserve.
    this._strideBudgetW = StrideBudgetReserve * Mathf.Sqrt(Mathf.Max(reachW * reachW - this._hipRiseW * this._hipRiseW, MinStrideBudgetSq));
    Dbg.Print($"{this._cfg.Label} reachW={reachW:F3} dStand={dStand:F3} hipRiseW={this._hipRiseW:F3} hipAboveHolderW={this._hipAboveHolderW:F3}");
  }

  private void SetupLeg(Leg leg, string hipName, string kneeName, string ankleName,
      Transform3D skelG, Transform3D holderG, float groundY)
  {
    leg.Hip = this._skel.FindBone(hipName);
    leg.Knee = this._skel.FindBone(kneeName);
    leg.Ankle = this._skel.FindBone(ankleName);
    var rh = this._skel.GetBoneGlobalRest(leg.Hip);
    var rk = this._skel.GetBoneGlobalRest(leg.Knee);
    var ra = this._skel.GetBoneGlobalRest(leg.Ankle);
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
    Dbg.Print($"{this._cfg.Label} leg {leg.Name}: L1={leg.L1:F2} L2={leg.L2:F2} pole={leg.PoleSk} homeLocal={leg.HomeLocal} plant={leg.SoleTarget}");
  }

  // Debug: world positions of a leg's joints (gait audits).
  public (string, Vector3, Vector3, Vector3, bool, float)[] DebugLegJoints()
  {
    var o = new (string, Vector3, Vector3, Vector3, bool, float)[2];
    var legs = new[] { this._legL, this._legR };
    var gt = this._skel.GlobalTransform;
    for (int i = 0; i < 2; i++)
    {
      o[i] = (legs[i].Name,
                gt * this._skel.GetBoneGlobalPose(legs[i].Hip).Origin,
                gt * this._skel.GetBoneGlobalPose(legs[i].Knee).Origin,
                gt * this._skel.GetBoneGlobalPose(legs[i].Ankle).Origin,
                legs[i].Planted, legs[i].StepT);
    }

    return o;
  }

  public void SetDrive(float legsYaw, float targetSpeed)
  {
    this._legsYaw = legsYaw;
    this._targetSpeed = targetSpeed;
  }

  // Hard placement for test choreography: feet re-plant at home slots.
  public void Teleport(Vector3 pos, float legsYaw)
  {
    this._rootPos = pos;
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
      foreach (var leg in new[] { this._legL, this._legR })
      {
        leg.SoleTarget = new Vector3(leg.SoleTarget.X, pos.Y, leg.SoleTarget.Z);
      }
    }

    this._legsYaw = legsYaw;
    this._prevYaw = legsYaw;
    this._speed = 0f;
    this._jumpH = 0f; this._jumpVel = 0f; this._thrustHeld = false; this.Thrusting = false; this._freezeLegs = false;
    this._targetSpeed = 0f;
    this._fallT = -1f;
    this._fallAmt = 0f;
    this._joltEnv = 0f;
    this._sway = Vector3.Zero;
    this._bob = 0f;
    this._upEased = Vector3.Up;
    foreach (var leg in new[] { this._legL, this._legR })
    {
      leg.StepT = -1f;
      leg.Planted = true;
      var home = this.HomeSlot(leg, pos);
      leg.SoleTarget = new Vector3(home.X, GroundHere(home.X, home.Z), home.Z);
      leg.PlantBasisW = FootBasisAt(leg.SoleTarget, legsYaw);
      leg.CurBasisW = leg.PlantBasisW;
      leg.HasPrev = false;
    }
    this._groundY = this.DesiredRootY();
    this._rootPos.Y = this._groundY;
    this.RefreshPose();
  }

  // Collision push-out: move the root horizontally; planted feet stay.
  public void ApplyRootXZ(Vector2 xz)
  {
    var delta = new Vector3(xz.X - this._rootPos.X, 0f, xz.Y - this._rootPos.Z);
    if (delta.LengthSquared() < MinPushLengthSq)
    {
      return;
    }

    this._rootPos += delta;
    this._holderXf = new Transform3D(this._holderXf.Basis, this._holderXf.Origin + delta);
    this.Transform = this._holderXf;
    this._skelGlobal = this._holderXf * this._chain;
    this.SolveAll();
  }


}
