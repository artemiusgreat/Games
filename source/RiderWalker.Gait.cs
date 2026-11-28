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

  public void StepFrame(double delta)
  {
    if (!this._ready)
    {
      return;
    }

    if (this.Halted) { this.SolveAll(); return; }
    if (this._fallT >= 0f)
    {
      const float FallSeconds = 0.5f; // the tip-over takes half a second
      this._fallT += (float)delta;
      float t = this._fallT;
      if (t < FallSeconds) { float u = t / FallSeconds; this._fallAmt = u * u; }
      else
      {
        this._fallAmt = 1f; // down for good - no rise, ever
      }
    }
    this._acc += Mathf.Min(delta, MaxFrameDelta);
    const float h = 1f / 120f;
    int guard = 0;
    while (this._acc >= h && guard++ < MaxGaitSubsteps)
    {
      this.GaitStep(h);
      this._acc -= h;
    }
  }

  public bool ConsumeStepMidCross()
  {
    bool r = this.StepMidCrossed;
    this.StepMidCrossed = false;
    return r;
  }

  public bool AnySwinging => this._legL.StepT >= 0f || this._legR.StepT >= 0f;

  // ---------- gait ----------

  private static Vector3 TerrainNormal(float x, float z)
  {
    const float e = 0.7f;
    float dhdx = (Main.HeightAt(x + e, z) - Main.HeightAt(x - e, z)) / (2f * e);
    float dhdz = (Main.HeightAt(x, z + e) - Main.HeightAt(x, z - e)) / (2f * e);
    return new Vector3(-dhdx, 1f, -dhdz).Normalized();
  }

  private static Basis FootBasisAt(Vector3 sole, float yaw)
  {
    var n = TerrainNormal(sole.X, sole.Z);
    var back = HeadingVec(yaw) * -1f;
    var zA = (back - n * back.Dot(n)).Normalized();
    var xA = n.Cross(zA);
    return new Basis(xA, n, zA);
  }

  // FootBasisAt for a level floor (normal = +Y): the hang
  // pose's foot basis. It MUST share FootBasisAt's axes -
  // the flight code used YawBasis() here before, which is
  // the same frame spun 180 degrees about Y, so the feet
  // rendered toes-back/twisted for the whole burn (owner's
  // report, 2026-11-13; measured foot yaw error ~174 deg
  // in the air vs ~0 planted). YawBasis stays correct for
  // its other job (step-space math), just not for feet.
  private static Basis FlatFootBasis(float yaw)
  {
    var back = HeadingVec(yaw) * -1f;
    var xA = Vector3.Up.Cross(back);
    return new Basis(xA, Vector3.Up, back);
  }

  private Vector3 HomeSlot(Leg leg, Vector3 rootXZ)
  {
    var off = this._rootBasis * new Vector3(leg.HomeLocal.X * this._scaleF, 0f, leg.HomeLocal.Y * this._scaleF);
    return new Vector3(rootXZ.X + off.X, 0f, rootXZ.Z + off.Z);
  }

  private Leg Other(Leg leg) => leg == this._legL ? this._legR : this._legL;

  // The walker's yaw (facing) frame: origin at the root, axes
  // from the legs yaw alone (no terrain tilt). Home slots and
  // swing paths are defined in this frame.
  private Basis YawBasis() => Basis.Identity.Rotated(Vector3.Up, this._legsYaw + Mathf.Pi);

  private void BeginStep(Leg leg)
  {
    var vel = HeadingVec(this._legsYaw) * this._speed;
    // Pendulum stride (owner, 2026-11-16): the plant point
    // is the home slot of the root predicted ahead so that,
    // after the swing's own step-time of root travel, the
    // foot lands the same distance AHEAD of the body that
    // the trigger lets it trail BEHIND (see GaitStep):
    // prediction time = StepTime + trail / speed, which is
    // exactly 1.5 step-times at the uncapped half-stride
    // trail. The old lead (StepTime + 0.10, plus a flat
    // vel*0.30) grew with speed while the lift threshold
    // stayed fixed, so at run speed the legs reached ~4.7u
    // ahead but lifted only ~2.0u behind (measured,
    // STRIDEDBG): thrown forward, no pendulum.
    float demand = Mathf.Abs(this._speed) * this._cfg.StepTime * 0.5f;
    float trail = Mathf.Min(demand, this._strideBudgetW);
    // Capped-stride cadence (owner playtest 2026-11-16):
    // when the budget caps the trail, the stance phase
    // shortens to 2*trail/speed but the swing still took the
    // full StepTime, so the support foot over-trailed ~2u
    // past the pendulum point at run (measured LEANPROBE:
    // the 90t chassis -4.68 dynamic vs the 75t digitigrade -3.04) and the rider
    // read as leaning forward. The swing now takes the
    // stance's duration when capped - cadence rises with
    // speed, like a runner's - restoring the symmetric
    // pendulum. Uncapped (walk, crawl, turns): StepTime
    // exactly as before.
    leg.StepDur = (trail < demand - StrideCapSlack && Mathf.Abs(this._speed) > MinDriveSpeed)
        ? Mathf.Min(this._cfg.StepTime, 2f * trail / Mathf.Abs(this._speed))
        : this._cfg.StepTime;
    float predT = leg.StepDur + (Mathf.Abs(this._speed) > MinDriveSpeed ? trail / Mathf.Abs(this._speed) : 0f);
    var predRoot = this._rootPos + vel * predT;
    var home = this.HomeSlot(leg, predRoot);
    leg.StepFrom = leg.SoleTarget;
    leg.StepTo = new Vector3(home.X, GroundHere(home.X, home.Z), home.Z);
    if (this.FootClamp != null)
    {
      // Clamp the landing point out of obstacles, then
      // re-sample the ground at the clamped spot (the
      // ground there is the surrounding level, not
      // whatever the unclamped point sampled).
      var ct = this.FootClamp(leg.StepTo);
      if (Mathf.Abs(ct.X - leg.StepTo.X) > FootClampEpsilon || Mathf.Abs(ct.Z - leg.StepTo.Z) > FootClampEpsilon)
      {
        leg.StepTo = new Vector3(ct.X, GroundHere(ct.X, ct.Z), ct.Z);
      }
    }
    // Swing endpoints in the FACING frame (owner: leg motion
    // must read in the sagittal plane from the front - a
    // world-space lerp cuts across the body whenever the rider
    // turns mid-step, the 'needs to pee' scissor). AdvanceLeg
    // re-projects both endpoints through the CURRENT yaw every
    // substep, so the foot travels a clean in-frame line while
    // the body rotates under it.
    var inv = this.YawBasis().Inverse();
    leg.StepFromLocal = inv * (leg.StepFrom - this._rootPos);
    leg.StepToLocal = inv * (leg.StepTo - this._rootPos);
    leg.StepBasisFrom = leg.CurBasisW;
    leg.StepBasisTo = FootBasisAt(leg.StepTo, this._legsYaw);
    leg.StepT = 0f;
    leg.Planted = false;
  }

  private void AdvanceLeg(Leg leg, float h)
  {
    if (leg.StepT < 0f)
    {
      return;
    }

    float prev = leg.StepT;
    leg.StepT += h / (leg.StepDur > MinStepDuration ? leg.StepDur : this._cfg.StepTime);
    float t = Mathf.Clamp(leg.StepT, 0f, 1f);
    float e = t * t * (3f - 2f * t);
    // Swing path: forward and vertical ride the original
    // WORLD-space lerp (stride length exactly as tuned), but
    // the LATERAL coordinate is re-anchored to the CURRENT
    // facing frame \u2014 in-frame it lerps straight from the old
    // plant's lateral to the target's, so a mid-step turn
    // can't drag the foot across the body (the scissor), and
    // the target can't run away from the body either.
    // (The first cut re-projected ALL axes through the frame:
    // the forward prediction offset baked into the local
    // target kept advancing with the root, doubling the
    // stride at run speed \u2014 the digitigrade legs spread
    // enormously in run mode. Forward must stay world-anchored.)
    var pos = leg.StepFrom.Lerp(leg.StepTo, e);
    pos.Y += Mathf.Sin(Mathf.Pi * t) * this._cfg.StepLift;
    var yawB = this.YawBasis();
    var rel = yawB.Inverse() * (pos - this._rootPos);
    rel.X = leg.StepFromLocal.X + (leg.StepToLocal.X - leg.StepFromLocal.X) * e;
    pos = this._rootPos + yawB * rel;
    leg.SoleTarget = pos;
    if (t >= 1f)
    {
      leg.StepTo = pos; // plant at the corrected spot
    }

    var qa = leg.StepBasisFrom.GetRotationQuaternion();
    var qb = leg.StepBasisTo.GetRotationQuaternion();
    leg.CurBasisW = new Basis(qa.Slerp(qb, e));
    if (prev < 0.5f && leg.StepT >= 0.5f)
    {
      this.StepMidCrossed = true;
    }

    if (leg.StepT >= 1f)
    {
      leg.StepT = -1f;
      leg.Planted = true;
      leg.StepBasisTo = FootBasisAt(leg.StepTo, this._legsYaw); // refresh: the yaw may have turned during the step
      leg.SoleTarget = leg.StepTo;
      leg.PlantBasisW = leg.StepBasisTo;
      leg.CurBasisW = leg.StepBasisTo;
      this._steps++;
      this.LastPlantPos = leg.StepTo;
      this.LastPlantBasis = leg.PlantBasisW;
    }
  }

  private void GaitStep(float h)
  {
    this.GaitThrusters(h);

    this.GaitSpeed(h);
    this.GaitCohesion(h);
    var stepping = this._legR.StepT >= 0f ? this._legR : null;
    if (this._legL.StepT >= 0f) { stepping = this._legL; }
    if (stepping == null && this._fallT < 0f && !this._freezeLegs)
    {
      bool settling = Mathf.Abs(this._targetSpeed) < MinDriveSpeed && Mathf.Abs(this._speed) < SettleSpeedThreshold && this._yawRate < SettleYawRateThreshold;
      // Pendulum pair to BeginStep's plant lead: a planted
      // foot lifts once it trails half a stride cycle
      // behind its home (lag measured against the CURRENT
      // root - the old +vel*0.30 reference and the fixed
      // StepThreshold made the trail speed-independent).
      // The 0.65 floor keeps crawl and turn-in-place steps
      // from shrinking to shuffles.
      float threshold = settling ? SettleStepThreshold : Mathf.Min(Mathf.Max(TrailFloor, this._speed * this._cfg.StepTime * 0.5f),
        Mathf.Max(this._strideBudgetW, TrailFloor));
      Leg best = null; float bestLag = threshold;
      foreach (var leg in new[] { this._legL, this._legR })
      {
        if (!leg.Planted || !this.Other(leg).Planted)
        {
          continue;
        }

        var home = this.HomeSlot(leg, this._rootPos);
        float lag = new Vector2(leg.SoleTarget.X - home.X, leg.SoleTarget.Z - home.Z).Length();
        if (lag > bestLag) { bestLag = lag; best = leg; }
      }
      // No blocked special case (owner, 2026-11-11
      // round 3): the two gait behaviours tried earlier
      // today - stand still, then march in place - are
      // both REMOVED. Against a collider the generic
      // trigger below is all there is: whatever the rig
      // does at a wall is what it does everywhere.
      if (best != null)
      {
        this.BeginStep(best);
      }
    }
    this.AdvanceLeg(this._legL, h);
    this.AdvanceLeg(this._legR, h);
    // Dynamic ground (owner: Harbor lift pads): a surface
    // moving under a planted foot carries the foot with
    // it - up always, down when the gap is small (a
    // descending pad). Static ground re-samples identical,
    // so ordinary walking is untouched.
    if (!this._freezeLegs)
    {
      foreach (var leg in new[] { this._legL, this._legR })
      {
        if (!leg.Planted)
        {
          continue;
        }

        float g = GroundHere(leg.SoleTarget.X, leg.SoleTarget.Z);
        float diff = g - leg.SoleTarget.Y;
        if (diff > GroundCarryEpsilon || diff < -GroundCarryEpsilon && diff > -GroundCarryDropMax)
        {
          leg.SoleTarget = new Vector3(leg.SoleTarget.X, g, leg.SoleTarget.Z);
        }
      }
    }
    // A wrecked leg steps like any other (see the state comment
    // above): no drag override - its stride shortens naturally
    // with the rider's throttled speed.

    this.UpdateRoot(h);
    if (this._freezeLegs)
    {
      // The hang pose (owner, 2026-11-11 round 5): each
      // sole sits directly under its hip, a touch below
      // full leg extension - SolveLeg clamps the ankle
      // to reach along the hip->target line, so an
      // over-long drop renders the leg straight down.
      // Recomputed from the live skeleton transform
      // every substep, so the legs ride the body without
      // stepping, swinging or stretching. (Round 4's
      // rigid carry of the liftoff pose is REMOVED: it
      // fed DesiredRootY and pumped the root's ground
      // reference to 'outer space' - see UpdateRoot.)
      float st = this._skelGlobal.Basis.X.Length();
      foreach (var leg in new[] { this._legL, this._legR })
      {
        var hipW = this._skelGlobal * leg.Hrest;
        float drop = (leg.L1 + leg.L2) * st + leg.AnkleAboveSoleW + HangDropExtra;
        leg.SoleTarget = new Vector3(hipW.X, hipW.Y - drop, hipW.Z);
        leg.PlantBasisW = FlatFootBasis(this._legsYaw);
        leg.CurBasisW = leg.PlantBasisW;
      }
    }
    this.SolveAll();
    this.TrackSlide();
  }

  private void GaitThrusters(float h)
  {
    // Thruster flight, integrated per substep like the gait:
    // burn climbs and drains, otherwise gravity rules.
    this.Thrusting = this._thrustHeld && this.JumpJets && this.JumpCharge > 0f && this._fallT < 0f;
    // Thruster flight: the legs hang (owner, 2026-11-11
    // rounds 4-5: no stepping while thrusters are in use,
    // and in the air the legs hang straight). The latch
    // runs from burn start until touchdown: liftoff
    // cancels any step in progress, no new steps start,
    // and both soles are pinned to the hang pose (set
    // after UpdateRoot, below).
    if (this.Thrusting && !this._freezeLegs)
    {
      this._freezeLegs = true;
      foreach (var leg in new[] { this._legL, this._legR }) { leg.StepT = -1f; leg.Planted = true; }
    }
    else if (!this.Thrusting && this._jumpH <= 0f)
    {
      this._freezeLegs = false;
    }

    if (this.Thrusting)
    {
      this.JumpCharge = Mathf.Max(0f, this.JumpCharge - h / ThrustBurnSeconds);
      this._jumpVel = Mathf.Min(this._jumpVel + ThrustAccel * h, ThrustClimbSpeed);
    }
    else if (this._jumpH > 0f)
    {
      this._jumpVel = Mathf.Max(this._jumpVel - FallGravity * h, FallTerminalSpeed);
    }
    else
    {
      this._jumpVel = 0f;
    }

    if (this._jumpH > 0f || this._jumpVel > 0f)
    {
      this._jumpH += this._jumpVel * h;
      if (this._jumpH <= 0f) { this._jumpH = 0f; this._jumpVel = 0f; }
    }
    if (!this._thrustHeld && this.JumpCharge < 1f)
    {
      // recharge is gated on the KEY, not on thrust: it starts the moment SPACE is released - ground or air (owner round 22) - and a held key on empty tanks
      // stays dead instead of sputtering
      this.JumpCharge = Mathf.Min(1f, this.JumpCharge + h / ThrustRechargeSeconds);
    }
  }

  private void GaitSpeed(float h)
  {
    this._yawRate = Mathf.Abs(WrapAngle(this._legsYaw - this._prevYaw)) / h;
    this._prevYaw = this._legsYaw;

    float tgt = this._fallT >= 0f ? 0f : this._targetSpeed * this.SpeedFactor;
    float dv = this._cfg.Accel * h;
    if (Mathf.Abs(tgt) < Mathf.Abs(this._speed) - BrakeDetectEpsilon)
    {
      // Braking (owner, 2026-10-31): no inertia - a stop from
      // ANY speed completes within one second, whatever the
      // chassis weighs (the spec Accel made the 100t Hector
      // glide 5+ seconds from a run). The brake rate is the
      // episode's peak speed, captured and held, so the stop
      // is linear at >= 1x speed per second - not an
      // exponential glide that never quite arrives. The 1.15
      // factor keeps the measured stop (which includes a
      // frame of detection lag) inside the second, and the
      // rate never drops below the spec's Accel: at low
      // speeds a bare 1.15x rate would brake SLOWER than the
      // mech used to accelerate (the duel's limp-reverse
      // phase caught exactly that).
      // Acceleration still uses the spec's Accel.
      this._brakeV = Mathf.Max(this._brakeV, Mathf.Max(Mathf.Abs(this._speed) * BrakeOvershootFactor, this._cfg.Accel));
      dv = this._brakeV * h;
    }
    else
    {
      this._brakeV = 0f;
    }

    this._speed = Mathf.MoveToward(this._speed, tgt, dv);
  }

  private void GaitCohesion(float h)
  {
    var vel = HeadingVec(this._legsYaw) * this._speed;
    var rootXZ = new Vector2(this._rootPos.X, this._rootPos.Z);
    if (this._cohInit)
    {
      float spd = vel.Length();
      if (spd > MinDriveSpeed)
      {
        this._cohWinNet += (rootXZ - this._cohPrev).Dot(new Vector2(vel.X, vel.Z) / spd); // signed: snap-back subtracts
        this._cohWinWant += spd * h;
      }
      this._cohWinT += h;
      if (this._cohWinT >= CohesionWindowSeconds)
      {
        this._cohRatio = this._cohWinWant > CohesionMinWant ? Mathf.Clamp(this._cohWinNet / this._cohWinWant, 0f, 1f) : 1f;
        this._cohWinNet = 0f; this._cohWinWant = 0f; this._cohWinT = 0f;
      }
    }
    this._cohPrev = rootXZ; this._cohInit = true;
    bool cohBlocked = this._cohRatio < CohesionBlockedRatio && Mathf.Abs(this._targetSpeed) > MinDriveSpeed && this._fallT < 0f;
    this._cohBlockT = cohBlocked ? this._cohBlockT + h : 0f;
    this._rootPos += vel * h;

  }


}
