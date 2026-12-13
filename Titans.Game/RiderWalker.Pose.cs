using Godot;
using System;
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

  private float DesiredRootY()
  {
    float refL = (this.LegL.Planted ? this.LegL.SoleTarget.Y : this.LegL.StepTo.Y) + this.LegL.AnkleAboveSoleW;
    float refR = (this.LegR.Planted ? this.LegR.SoleTarget.Y : this.LegR.StepTo.Y) + this.LegR.AnkleAboveSoleW;
    return 0.5f * (refL + refR) + this.HipRiseW - this.HipAboveHolderW + this.Bob;
  }

  private void UpdateRoot(float h)
  {
    bool doubleSupport = this.LegL.Planted && this.LegR.Planted;
    float bobT = doubleSupport ? BobDoubleSupport : BobSingleSupport;
    this.Bob = Mathf.Lerp(this.Bob, bobT, 1f - Mathf.Exp(-BobEaseRate * h));
    // In thruster flight the root's ground reference is
    // the surface under the ROOT, never the feet (owner
    // round 5: with the feet feeding DesiredRootY, the
    // root chased its own carried feet upward - the
    // rider climbed to 'outer space' and hovered there
    // until a step re-planted a foot on real ground).
    float yT = this.FreezeLegs
        ? GroundHere(this.RootPos.X,
          this.RootPos.Z) + 0.5f * (this.LegL.AnkleAboveSoleW + this.LegR.AnkleAboveSoleW) + this.HipRiseW - this.HipAboveHolderW + this.Bob
        : this.DesiredRootY();
    // Knocked down: the hips drop to rest height (body on the ground).
    if (this.FallAmt > FallAmountEpsilon)
    {
      float restY = Mathf.Min(this.LegL.SoleTarget.Y, this.LegR.SoleTarget.Y) + FallRestHeight;
      yT = Mathf.Lerp(yT, restY, this.FallAmt);
    }
    this.GroundY = Mathf.Lerp(this.GroundY, yT, 1f - Mathf.Exp(-GroundFollowRate * h));
    this.RootPos = new Vector3(this.RootPos.X, this.GroundY + this.JumpH, this.RootPos.Z); // the arc itself is NOT smoothed - full ballistic height

    // Lateral pelvis sway REMOVED (owner, round 22 follow-up):
    // shifting the pelvis sideways over the stance foot slants
    // the support leg inward against its planted foot - from
    // the front the legs must read straight, so the pelvis
    // stays centered between the feet and only the vertical
    // bob remains. (GAITDBG audit: sway displaced the hips
    // 0.23u against ankles planted exactly at home +-1.956.)
    var swayT = Vector3.Zero;
    this.Sway = this.Sway.Lerp(swayT, 1f - Mathf.Exp(-SwayEaseRate * h));

    // Up vector: roll from the two feet heights across the lateral axis,
    // pitch from the terrain gradient along the heading.
    var sL = this.LegL.Planted ? this.LegL.SoleTarget : this.LegL.StepTo;
    var sR = this.LegR.Planted ? this.LegR.SoleTarget : this.LegR.StepTo;
    var right = new Vector3(Mathf.Cos(this.DisplayYaw), 0f, -Mathf.Sin(this.DisplayYaw));
    float latL = (sL - this.RootPos).Dot(right);
    float latR = (sR - this.RootPos).Dot(right);
    var sHi = latR > latL ? sR : sL;
    var sLo = latR > latL ? sL : sR;
    float span = Mathf.Max(Mathf.Abs(latR - latL), MinFootSpan);
    float dhLat = (sHi.Y - sLo.Y) / span;
    var fwd = HeadingVec(this.DisplayYaw);
    float dhFwd = (Main.HeightAt(this.RootPos.X + fwd.X * TiltGradientProbe, this.RootPos.Z + fwd.Z * TiltGradientProbe)
                 - Main.HeightAt(this.RootPos.X - fwd.X * TiltGradientProbe, this.RootPos.Z - fwd.Z * TiltGradientProbe)) / (2f * TiltGradientProbe);
    var upT = (Vector3.Up - right * dhLat - fwd * dhFwd).Normalized();
    float tilt = Mathf.Acos(Mathf.Clamp(upT.Dot(Vector3.Up), -1f, 1f));
    if (tilt > MaxRootTilt)
    {
      upT = Vector3.Up.Lerp(upT, MaxRootTilt / tilt).Normalized();
    }
    // Limp: permanent lean toward a dead leg, on top of terrain tilt.
    // upT - right*sin leans the body's top toward its anatomical left.
    if (this.LimpRoll != 0f)
    {
      upT = (upT - right * Mathf.Sin(this.LimpRoll)).Normalized();
    }
    // Knockdown: the up vector tips toward the fall direction by up
    // to ~76 degrees, scaled by the fall amount.
    if (this.FallAmt > FallAmountEpsilon)
    {
      float ang = FallTipAngle * this.FallAmt;
      var fallUp = (Vector3.Up * Mathf.Cos(ang) + this.FallDirW * Mathf.Sin(ang)).Normalized();
      upT = (upT * (1f - this.FallAmt) + fallUp * this.FallAmt).Normalized();
    }
    this.UpEased = this.UpEased.Lerp(upT, 1f - Mathf.Exp(-(this.FallAmt > FallAmountEpsilon ? FallUpEaseRate : UpEaseRate) * h)).Normalized();

    var q = new Quaternion(Vector3.Up, this.UpEased);
    this.RootBasis = new Basis(q) * Basis.Identity.Rotated(Vector3.Up, this.DisplayYaw + Mathf.Pi);
    if (this.JoltEnv > MinJoltEnvelope)
    {
      this.RootBasis = this.RootBasis
                * Basis.Identity.Rotated(Vector3.Right, this.JoltPitch * this.JoltEnv)
                * Basis.Identity.Rotated(Vector3.Forward, this.JoltRoll * this.JoltEnv);
      this.JoltEnv = Mathf.Max(this.JoltEnv - h * JoltDecayRate, 0f);
    }
    this.RecoilEnv = Mathf.Max(this.RecoilEnv - h * RecoilDecayRate, 0f);

    this.RefreshPose();
  }

  private void RefreshPose()
  {
    var pos = this.RootPos + this.Sway;
    this.HolderXf = new Transform3D(this.RootBasis.Scaled(Vector3.One * this.ScaleF), pos);
    this.Transform = this.HolderXf;
    this.SkelGlobal = this.HolderXf * this.Chain;
    this.SolveAll();
  }

  // ---------- IK ----------

  private void SolveAll()
  {
    this.SolveLeg(this.LegL);
    this.SolveLeg(this.LegR);
    this.SolveTorso();
  }

  private void SolveTorso()
  {
    if (this.TorsoBone < 0 || this.Skel == null)
    {
      return;
    }
    // Desired torso world frame: the root frame, twisted by torso
    // yaw/pitch. The trailing Yaw(Pi) undoes the model's rest flip:
    // at twist = 0 this must reproduce the rest pose exactly
    // (root * Yaw(Pi)^-1 * M0 == M0 when legsYaw = 0), otherwise the
    // torso renders 180 degrees off the legs.
    // Pitch sign: the trailing Yaw(Pi) rest-flip conjugates the
    // X rotation, so feeding +pitch here rendered the torso nose-
    // DOWN while the aim model treats +pitch as up - mouse up
    // visibly dipped the rider (owner's report). Feed (Droop -
    // pitch): rendered pitch = pitch - Droop, so +pitch points
    // the torso UP (-18/+27 deg working range) and the death
    // droop still slumps it nose-down, up to ~49 deg. Recoil
    // (owner, 2026-12-10): a decaying pullback on every shot.
    float recoil = RecoilPitchAngle * this.RecoilEnv;
    var f = this.RootBasis.Orthonormalized()
            * Basis.Identity.Rotated(Vector3.Up, this.TorsoTwist)
            * Basis.Identity.Rotated(Vector3.Right, Mathf.Clamp(this.Droop - this.TorsoPitch - recoil, TorsoRenderPitchMin, TorsoRenderPitchMax))
            * Basis.Identity.Rotated(Vector3.Up, Mathf.Pi);
    var basisSk = this.SkelGlobal.Basis.Orthonormalized().Transposed() * (f * this.TorsoM0);
    // CS0618: Godot deprecated SetBoneGlobalPoseOverride with no drop-in
    // replacement (the amount blend + persistence have no equivalent short
    // of a SkeletonModifier3D re-architecture - owner's call, flagged
    // 2026-11-28). Scoped suppression; the gait depends on this API.
#pragma warning disable CS0618
    this.Skel.SetBoneGlobalPoseOverride(this.TorsoBone,
            new Transform3D(basisSk, this.TorsoRestOrigin), 1f, true);
#pragma warning restore CS0618
  }

  // World yaw of the torso as the engine renders it (verification):
  // track the rest facing direction through the bone's actual world basis.
  public float EngineTorsoYaw()
  {
    if (this.TorsoBone < 0 || this.Skel == null)
    {
      return this.TorsoYawWorld;
    }

    var f = this.EngineTorsoFacing();
    return YawOf(new Vector3(f.X, 0f, f.Z).Normalized());
  }

  // The torso's facing as the engine actually renders it, Y
  // included - the ground truth for pitch direction checks.
  public Vector3 EngineTorsoFacing()
  {
    if (this.TorsoBone < 0 || this.Skel == null)
    {
      return Vector3.Forward;
    }

    var pose = this.Skel.GetBoneGlobalPose(this.TorsoBone);
    var w = this.Skel.GlobalTransform.Basis.Orthonormalized() * pose.Basis.Orthonormalized();
    return (w * this.TorsoFwdBoneLocal).Normalized();
  }

  private void SolveLeg(Leg leg)
  {
    var sole = leg.SoleTarget;
    var basisW = leg.Planted ? leg.PlantBasisW : leg.CurBasisW;
    float st = this.SkelGlobal.Basis.X.Length();
    var ankleWorld = sole - st * (basisW * leg.SoleOffFrame);
    var inv = this.SkelGlobal.AffineInverse();
    var A = inv * ankleWorld;
    var H = leg.Hrest;
    var toA = A - H;
    float reach = leg.L1 + leg.L2;
    float d = Mathf.Clamp(toA.Length(), reach * IkMinReachFraction, reach * IkMaxReachFraction);
    var dir = toA.Normalized();
    A = H + dir * d;
    float a = (leg.L1 * leg.L1 - leg.L2 * leg.L2 + d * d) / (2f * d);
    float hh = Mathf.Sqrt(Mathf.Max(leg.L1 * leg.L1 - a * a, 0f));
    var pole = leg.PoleSk - dir * leg.PoleSk.Dot(dir);
    if (pole.LengthSquared() < MinPoleLengthSq)
    {
      pole = dir.Cross(Vector3.Right).Normalized();
    }
    else
    {
      pole = pole.Normalized();
    }

    var K = H + dir * a + pole * hh;

    var qHip = new Quaternion(leg.ThighRestDir, (K - H).Normalized());
    // CS0618: Godot deprecated SetBoneGlobalPoseOverride with no drop-in
    // replacement (the amount blend + persistence have no equivalent short
    // of a SkeletonModifier3D re-architecture - owner's call, flagged
    // 2026-11-28). Scoped suppression; the gait depends on this API.
#pragma warning disable CS0618
    this.Skel.SetBoneGlobalPoseOverride(leg.Hip, new Transform3D(new Basis(qHip) * leg.HrestBasis, H), 1f, true);
    var qKnee = new Quaternion(leg.ShinRestDir, (A - K).Normalized());
    this.Skel.SetBoneGlobalPoseOverride(leg.Knee, new Transform3D(new Basis(qKnee) * leg.KrestBasis, K), 1f, true);
    var ankleBasisSk = this.SkelGlobal.Basis.Orthonormalized().Transposed() * (basisW * leg.M0);
    leg.SolvedAnklePose = new Transform3D(ankleBasisSk, A);
    this.Skel.SetBoneGlobalPoseOverride(leg.Ankle, leg.SolvedAnklePose, 1f, true);
#pragma warning restore CS0618
    leg.SolvedSoleWorld = this.SkelGlobal * (leg.SolvedAnklePose * leg.SoleOffLocal);
  }

  private void TrackSlide()
  {
    foreach (var leg in new[] { this.LegL, this.LegR })
    {
      if (leg.Planted)
      {
        var soleW = this.SkelGlobal * (leg.SolvedAnklePose * leg.SoleOffLocal);
        leg.LastPlantedDiff = soleW.Y - Main.HeightAt(soleW.X, soleW.Z);
      }
      // A wrecked leg still plants and steps; keep it exempt
      // from slide scoring while the limp lean settles.
      if (!leg.Disabled && leg.Planted && leg.HasPrev)
      {
        float drift = new Vector2(leg.SolvedSoleWorld.X - leg.PrevSoleWorld.X,
                                   leg.SolvedSoleWorld.Z - leg.PrevSoleWorld.Z).Length();
        if (drift > this.MaxSlide)
        {
          this.MaxSlide = drift;
        }

        this.PlantedFrames++;
      }
      leg.PrevSoleWorld = leg.SolvedSoleWorld;
      leg.HasPrev = leg.Planted && !leg.Disabled;
    }
  }

  public string FootReport(bool engine)
  {
    string One(Leg leg)
    {
      Vector3 sole;
      if (engine)
      {
        var pose = this.Skel.GetBoneGlobalPose(leg.Ankle);
        sole = this.Skel.GlobalTransform * (pose * leg.SoleOffLocal);
      }
      else
      {
        sole = leg.SolvedSoleWorld;
      }

      float terr = Main.HeightAt(sole.X, sole.Z);
      float diff = sole.Y - terr;
      return leg.Planted
          ? $"{leg.Name}: PLANTED soleY={sole.Y:F3} terrY={terr:F3} diff={diff:+0.000;-0.000}"
          : $"{leg.Name}: SWING soleY={sole.Y:F3} terrY={terr:F3} clearance={diff:F3}";
    }
    return $"{One(this.LegL)} | {One(this.LegR)}";
  }

  public float MaxPlantedDiff()
  {
    float m = 0f;
    foreach (var leg in new[] { this.LegL, this.LegR })
    {
      if (leg.Planted)
      {
        m = Mathf.Max(m, Mathf.Abs(leg.LastPlantedDiff));
      }
    }

    return m;
  }

  // ---------- weapon feedback (death darkening) ----------

  private readonly List<(StandardMaterial3D Mat, Color Base, MeshInstance3D Mesh)> Mats = new();

  // Materials are duplicated per walker instance at Init so a
  // darkening on one rider never leaks into the other (the FBX mesh
  // resources themselves are shared).
  private void CollectMaterials() => this.CollectMats(this.Inner);

  private void CollectMats(Node n)
  {
    if (n is MeshInstance3D mi && mi.Mesh != null)
    {
      int count = mi.Mesh.GetSurfaceCount();
      for (int i = 0; i < count; i++)
      {
        var m = mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i);
        if (m is StandardMaterial3D sm)
        {
          var dup = (StandardMaterial3D)sm.Duplicate();
          mi.SetSurfaceOverrideMaterial(i, dup);
          this.Mats.Add((dup, dup.AlbedoColor, mi));
        }
      }
    }
    foreach (var c in n.GetChildren())
    {
      this.CollectMats(c);
    }
  }


  // Torso pullback (owner, 2026-12-10): the torso rocks back a touch on every shot and eases back; rendered only.
  public float RecoilEnv { get; private set; }
  public void Recoil() => this.RecoilEnv = 1f;

  // Impact jolt: the body rocks under a hit and eases back over
  // ~0.4s. Pitch/roll are the push direction decomposed against the
  // legs' facing at the moment of the hit.
  private float JoltPitch, JoltRoll;
  public float JoltEnv { get; private set; }
  public void Jolt(Vector3 worldPushDir, float strength)
  {
    if (worldPushDir.LengthSquared() < MinDirLengthSq || strength <= 0f)
    {
      return;
    }

    var fwd = HeadingVec(this.DisplayYaw);
    var right = new Vector3(-fwd.Z, 0f, fwd.X);
    this.JoltPitch = -worldPushDir.Dot(fwd) * strength * JoltAngleScale;
    this.JoltRoll = worldPushDir.Dot(right) * strength * JoltAngleScale;
    this.JoltEnv = 1f;
  }

  public void SetDarkened(bool dark)
  {
    foreach (var (m, b, _) in this.Mats)
    {
      m.AlbedoColor = dark ? b * 0.5f : b;
    }
  }

  // ---------- helpers ----------

  private static Skeleton3D FindSkeleton(Node n)
  {
    if (n is Skeleton3D s)
    {
      return s;
    }

    foreach (var c in n.GetChildren())
    {
      var r = FindSkeleton(c);
      if (r != null)
      {
        return r;
      }
    }
    return null;
  }

  private static Aabb MeasureWorldAabb(Node node)
  {
    var box = new Aabb();
    bool first = true;
    Collect(node, ref box, ref first, null);
    return box;
  }

  private static Aabb MeasureWorldAabb(Node node, HashSet<string> excludeBones)
  {
    var box = new Aabb();
    bool first = true;
    Collect(node, ref box, ref first, excludeBones);
    return box;
  }

  // Bones of both arm chains (clavicle/shoulder/elbow and their
  // descendants) by name, from the rig contract every rider shares.
  private static HashSet<string> ArmChainBones(Skeleton3D skel)
  {
    var set = new HashSet<string>();
    if (skel == null)
    {
      return set;
    }

    for (int i = 0; i < skel.GetBoneCount(); i++)
    {
      int b = i;
      while (b >= 0)
      {
        string n = skel.GetBoneName(b);
        if (Bones.ArmChainRoots.Contains(n))
        { set.Add(skel.GetBoneName(i)); break; }
        b = skel.GetBoneParent(b);
      }
    }
    return set;
  }

  // The bind bone carrying most of a mesh's vertex weight (same
  // tally as RiderParts.DominantBone), or "" when unskinned.
  private static string DominantBindName(MeshInstance3D mi)
  {
    if (mi.Skin == null || mi.Mesh == null)
    {
      return "";
    }

    var tally = new Dictionary<int, double>();
    for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
    {
      var arrays = mi.Mesh.SurfaceGetArrays(s);
      var bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
      var weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
      int nv = weights.Length / 4;
      for (int v = 0; v < nv; v++)
      {
        for (int k = 0; k < 4; k++)
        {
          float w = weights[v * 4 + k];
          if (w > MinBindWeight)
          {
            int b = bones[v * 4 + k];
            tally[b] = (tally.TryGetValue(b, out var c) ? c : 0) + w;
          }
        }
      }
    }
    int best = -1; double bv = 0;
    foreach (var kv in tally)
    {
      if (kv.Value > bv) { bv = kv.Value; best = kv.Key; }
    }

    if (best < 0 || best >= mi.Skin.GetBindCount())
    {
      return "";
    }

    return mi.Skin.GetBindName(best);
  }

  private static void Collect(Node node, ref Aabb box, ref bool first, HashSet<string> excludeBones)
  {
    if (node is MeshInstance3D mi && (excludeBones == null || excludeBones.Count == 0
        || !excludeBones.Contains(DominantBindName(mi))))
    {
      var local = mi.GetAabb();
      var gt = mi.GlobalTransform;
      for (int i = 0; i < 8; i++)
      {
        var corner = new Vector3(
            (i & 1) == 0 ? local.Position.X : local.End.X,
            (i & 2) == 0 ? local.Position.Y : local.End.Y,
            (i & 4) == 0 ? local.Position.Z : local.End.Z);
        var w = gt * corner;
        if (first) { box = new Aabb(w, Vector3.Zero); first = false; }
        else
        {
          box = box.Expand(w);
        }
      }
    }
    foreach (var child in node.GetChildren())
    {
      Collect(child, ref box, ref first, excludeBones);
    }
  }

}
