using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// RiderParts: per-rider breakable-part registry for the duel. Owns the part
// model (which meshes belong to which part, per-part HP), per-mesh hit
// volumes anchored to skeleton bones, and hit attribution.
//
// The per-rider part mapping itself (which meshes form which
// part, the torso carve regions, per-part HP) lives one file
// per rider under source/riders/, reached through the
// RiderLayouts factory - this class is the shared machinery
// the layouts drive.
//
// Volumes: each mesh contributes one box in its bone's frame, derived from
// the mesh AABB at bind pose. A world point is transformed into each
// bone's frame and the box signed-distance decides attribution, so the
// volumes follow articulation (leg bends, torso twist) exactly. Attribution
// always returns the nearest part (torso included), destroyed parts are
// skipped once they break off.
public sealed partial class RiderParts
{

  public bool Has(PartId id) => this.Parts.ContainsKey(id);
  public bool PartHasVolumes(PartId id) => this.Parts.TryGetValue(id, out var p) && p.Volumes.Count > 0;
  // Tolerant lookups: a chassis may simply not HAVE a part (the
  // Demeter has no missile pods). Absent reads as destroyed / 0 HP /
  // null rather than throwing - a hard dictionary lookup here
  // crashed every frame for a Demeter player and froze the camera
  // mid-duel (owner's report, 2026-10-30).
  public Part GetPart(PartId id) => this.Parts.TryGetValue(id, out var p) ? p : null;
  public bool Alive(PartId id) => this.Parts.TryGetValue(id, out var p) && !p.Destroyed;
  public float HpOf(PartId id) => this.Parts.TryGetValue(id, out var p) ? p.Hp : 0f;
  public IEnumerable<Part> AllParts => this.Parts.Values;

  private static float BoxSdf(Vector3 p, Volume v)
  {
    var q = (p - v.CenterB).Abs() - v.HalfB;
    float ox = Mathf.Max(q.X, 0f), oy = Mathf.Max(q.Y, 0f), oz = Mathf.Max(q.Z, 0f);
    float outside = Mathf.Sqrt(ox * ox + oy * oy + oz * oz);
    float inside = Mathf.Min(Mathf.Max(q.X, Mathf.Max(q.Y, q.Z)), 0f);
    return outside + inside;
  }

  // Nearest part (by per-mesh bone-space box SDF) to a world point.
  // Destroyed parts no longer exist on the rider and are skipped.
  public PartId AttributePoint(Vector3 world)
  {
    PartId best = PartId.Torso;
    float bestSd = float.MaxValue;
    var skelInv = this.Skel.GlobalTransform.AffineInverse();
    var pSk = skelInv * world;
    var poseInv = new Dictionary<int, Transform3D>();
    foreach (var part in this.Parts.Values)
    {
      if (part.Destroyed)
      {
        continue;
      }

      foreach (var vol in part.Volumes)
      {
        if (!poseInv.TryGetValue(vol.Bone, out var inv))
        {
          inv = this.Skel.GetBoneGlobalPose(vol.Bone).AffineInverse();
          poseInv[vol.Bone] = inv;
        }
        float sd = BoxSdf(inv * pSk, vol);
        if (sd < bestSd) { bestSd = sd; best = part.Id; }
      }
    }
    return best;
  }

  // A breakable part embedded in the torso (Ares' chest
  // cannons protrude ~0.01u past the torso mesh AABB)
  // would never take a hit: the torso's clustered cell
  // box at that spot starts ahead of the part's own box.
  // Within this reach behind the torso entry, the part
  // wins the hit - the shot visibly struck the part.
  private const float PartPriorityReach = 0.5f;

  // Ray vs the per-part bone-space hit boxes (slab test in each
  // bone's frame; the affine map preserves the ray parameter).
  // Returns the nearest (t, partId) or t < 0. Destroyed parts
  // are gone and skipped. The torso tests its clustered
  // sub-boxes (RiderParts.HitVolumes.cs), not its slab, so
  // mesh protruding past the capsule - shoulders, backpack,
  // launcher base - registers hits without the slab's empty
  // corners shadowing the shoulder/arm boxes.
  public (float T, PartId Part) RaycastParts(Vector3 origin, Vector3 dir, float maxDist)
  {
    float bestT = -1f;
    PartId bestPart = PartId.None;
    var skelInv = this.Skel.GlobalTransform.AffineInverse();
    var oSk = skelInv * origin;
    var dSk = skelInv.Basis * dir;
    var poseInv = new Dictionary<int, Transform3D>();
    foreach (var part in this.Parts.Values)
    {
      if (part.Destroyed)
      {
        continue;
      }

      foreach (var vol in part.HitVolumes)
      {
        if (!poseInv.TryGetValue(vol.Bone, out var inv))
        {
          inv = this.Skel.GetBoneGlobalPose(vol.Bone).AffineInverse();
          poseInv[vol.Bone] = inv;
        }
        float t = RayBox(inv * oSk, inv.Basis * dSk, vol);
        bool wins = bestT < 0f
          || (bestPart == PartId.Torso && part.Id != PartId.Torso
            && t <= bestT + PartPriorityReach)
          || (t < bestT && !(part.Id == PartId.Torso
            && bestPart != PartId.Torso && t >= bestT - PartPriorityReach));
        if (t > RayMinT && t <= maxDist && wins)
        {
          // Keep the nearer entry distance for the hit
          // point; only the attribution moves to the part.
          bestT = bestT < 0f ? t : Mathf.Min(bestT, t);
          bestPart = part.Id;
        }
      }
    }
    return (bestT, bestPart);
  }

  private static float RayBox(Vector3 o, Vector3 d, Volume v)
  {
    float tmin = 0f, tmax = float.MaxValue;
    for (int i = 0; i < 3; i++)
    {
      float lo = v.CenterB[i] - v.HalfB[i];
      float hi = v.CenterB[i] + v.HalfB[i];
      if (Mathf.Abs(d[i]) < RayParallelEpsilon)
      {
        if (o[i] < lo || o[i] > hi)
        {
          return -1f;
        }
      }
      else
      {
        float t1 = (lo - o[i]) / d[i];
        float t2 = (hi - o[i]) / d[i];
        if (t1 > t2)
        {
          (t1, t2) = (t2, t1);
        }

        if (t1 > tmin)
        {
          tmin = t1;
        }

        if (t2 < tmax)
        {
          tmax = t2;
        }

        if (tmax < tmin)
        {
          return -1f;
        }
      }
    }
    return tmin;
  }

  // Aim point for tests and targeting: the world center of the part's
  // LARGEST volume. The mean of all volume centers can land in empty
  // space for multi-piece parts (head + a thin antenna spike), where
  // attribution would rightly name a different part.
  public Vector3 PartAimPoint(PartId partId)
  {
    var part = this.Parts[partId];
    Volume best = null;
    float bestSize = -1f;
    foreach (var vol in part.Volumes)
    {
      float s = vol.HalfB.X * vol.HalfB.Y * vol.HalfB.Z;
      if (s > bestSize) { bestSize = s; best = vol; }
    }
    if (best == null)
    {
      return this.Walker.RootPos;
    }
    // Volumes on skeleton-less binds (Bone -1, see
    // MakeVolume) cannot be posed; their centre is the
    // walker's root rather than an identity-pose guess.
    if (best.Bone < 0)
    {
      return this.Walker.RootPos;
    }

    return this.Skel.GlobalTransform * (this.Skel.GetBoneGlobalPose(best.Bone) * best.CenterB);
  }

  // The skeleton bone of the part's largest volume - the
  // same selection PartAimPoint makes. The RiderNode's
  // WeaponMount for the part hangs off this bone (step 3,
  // phase 2a). -1 when the part has no posed volume.
  public int AimBone(PartId partId)
  {
    if (!this.Parts.TryGetValue(partId, out var part))
    {
      return -1;
    }

    Volume best = null;
    float bestSize = -1f;
    foreach (var vol in part.Volumes)
    {
      float s = vol.HalfB.X * vol.HalfB.Y * vol.HalfB.Z;
      if (s > bestSize) { bestSize = s; best = vol; }
    }

    return best?.Bone ?? -1;
  }

  // The bone-space center of the same largest volume
  // AimBone selects: a WeaponMount marker offset by this
  // sits exactly on the part's aim point.
  public Vector3 AimCenterB(PartId partId)
  {
    if (!this.Parts.TryGetValue(partId, out var part))
    {
      return Vector3.Zero;
    }

    Volume best = null;
    float bestSize = -1f;
    foreach (var vol in part.Volumes)
    {
      float s = vol.HalfB.X * vol.HalfB.Y * vol.HalfB.Z;
      if (s > bestSize) { bestSize = s; best = vol; }
    }

    return best?.CenterB ?? Vector3.Zero;
  }

  // World-space center of a part (mean of its volume centers).
  public Vector3 PartCenterWorld(PartId partId)
  {
    var part = this.Parts[partId];
    if (part.Volumes.Count == 0)
    {
      return this.Walker.RootPos;
    }

    var sum = Vector3.Zero;
    var skelG = this.Skel.GlobalTransform;
    int n = 0;
    foreach (var vol in part.Volumes)
    {
      // Skip skeleton-less binds (Bone -1): posing them
      // logs an engine error and contributes an
      // identity-space centre - worse than leaving the
      // volume out of the mean.
      if (vol.Bone < 0)
      {
        continue;
      }

      sum += skelG * (this.Skel.GetBoneGlobalPose(vol.Bone) * vol.CenterB);
      n++;
    }
    return n > 0 ? sum / n : this.Walker.RootPos;
  }

  // World-space mount point of a slot: the part centre
  // plus the slot's anchor offset in the torso frame
  // (see SlotDef). Every muzzle reads this one point;
  // lab panels are static UI and do not (2026-12-12).
  public Vector3 SlotAnchorWorld(SlotDef slot)
  {
    var center = this.PartCenterWorld(slot.Id);
    if (!slot.HasAnchorOffset)
    {
      return center;
    }

    var fwd = RiderWalker.HeadingVec(this.Walker.TorsoYawWorld);
    var right = new Vector3(-fwd.Z, 0f, fwd.X);
    return center + Vector3.Up * slot.AnchorUp + right * slot.AnchorSide + fwd * slot.AnchorForward;
  }

  // ---------- damage / break-off / debris ----------


}
