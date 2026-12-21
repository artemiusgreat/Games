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

  private readonly List<Debris> DebrisItems = new();
  public IReadOnlyList<Debris> DebrisList => this.DebrisItems;

  private static readonly StandardMaterial3D WreckOverlay = new()
  {
    AlbedoColor = new Color(0.05f, 0.04f, 0.03f, 0.62f),
    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
    Roughness = 1f
  };

  // Detach the part's meshes from the skeleton and turn them into
  // falling debris. The skinless-equivalent transform
  // (meshGlobal * bonePose * bindPose) reproduces the skinned vertex
  // positions at the detach instant, so nothing visually jumps; after
  // that the piece is plain scenery under simple gravity.
  private void BreakPart(Part part, Vector3 center)
  {
    part.Destroyed = true;
    if (part.Meshes.Count == 0)
    {
      // A part with no meshes of its own (its geometry
      // rides another part's list) has nothing to detach:
      // an empty container's AABB sits at the origin, so
      // the debris step read it as buried and lifted it
      // skyward a ground-height per substep (measured:
      // a phantom PodL settled at y=380, 2026-12-11).
      return;
    }
    var container = new Node3D { Name = $"{this.RiderId}_Debris_{part.Id}" };
    this.Walker.GetParent().AddChild(container);
    container.GlobalTransform = new Transform3D(Basis.Identity, center);
    foreach (var rec in part.Meshes)
    {
      var mi = rec.Mi;
      var bind = rec.OrigSkin != null && rec.BindIndex >= 0
          ? rec.OrigSkin.GetBindPose(rec.BindIndex)
          : this.Skel.GetBoneGlobalRest(rec.Bone).AffineInverse();
      var eff = mi.GlobalTransform * (this.Skel.GetBoneGlobalPose(rec.Bone) * bind);
      mi.GetParent().RemoveChild(mi);
      container.AddChild(mi);
      mi.GlobalTransform = eff;
      mi.Skin = null;
      mi.Skeleton = new NodePath("");
      rec.Detached = true;
    }
    var away = center - this.Walker.RootPos;
    away.Y = 0f;
    if (away.LengthSquared() < DebrisMinAwaySq)
    {
      away = RiderWalker.HeadingVec(this.Walker.TorsoYawWorld);
    }
    away = away.Normalized();
    var d = new Debris
    {
      Part = part,
      Node = container,
      Vel = away * DebrisLaunchAway + Vector3.Up * DebrisLaunchUp,
      AngAxisW = Vector3.Up.Cross(away).Normalized(),
      AngSpeed = DebrisLaunchAngSpeed
    };
    this.DebrisItems.Add(d);
  }
  // Probe dump: every debris piece's rest state against the
  // terrain under its own box (owner report, 2026-11-23: a
  // chunk hanging in the air beside a walking Demeter).
  public void DumpDebris(string tag)
  {
    foreach (var d in this.DebrisItems)
    {
      var box = WorldAabb(d.Node);
      var low = LowestCorner(box);
      Dbg.Print($"DEBRISDUMP {tag} {this.RiderId} part={d.Part.Id} settled={d.Settled} pos={d.Node.GlobalPosition} aabbMinY={box.Position.Y:F2}"
        + $" lowCornerY={low.Y:F2} groundAtLow={Main.HeightAt(low.X, low.Z):F2} groundAtCenter={Main.HeightAt(box.GetCenter().X, box.GetCenter().Z):F2}");
    }
    if (this.DebrisItems.Count == 0)
    {
      Dbg.Print($"DEBRISDUMP {tag} {this.RiderId} (no debris)");
    }
  }

  public void StepDebris(float dt)
  {
    if (dt <= 0f)
    {
      return;
    }
    // Substep at 120 Hz like the gait: with a raw frame dt the
    // gravity increment per step (20*dt) can exceed the settle
    // threshold outright - at dt 0.2 a resting piece gains
    // -4 u/s every frame, bounces at 0.22 restitution forever,
    // and never settles (measured: breakable POD phase timing
    // out at slow render rates; the same class of bug as the
    // gait dt clamp found in the terrain stage).
    int n = Mathf.Max(1, Mathf.CeilToInt(dt / DebrisSubstepSeconds));
    float h = dt / n;
    for (int i = 0; i < n; i++)
    {
      this.StepDebrisStep(h);
    }
  }

  private void StepDebrisStep(float dt)
  {
    foreach (var d in this.DebrisItems)
    {
      if (d.Settled)
      {
        continue;
      }

      d.Vel = new Vector3(d.Vel.X, d.Vel.Y - DebrisGravity * dt, d.Vel.Z);
      d.Node.GlobalPosition += d.Vel * dt;
      if (d.AngSpeed > DebrisMinAngSpeed)
      {
        var gt = d.Node.GlobalTransform;
        var nb = new Basis(new Quaternion(d.AngAxisW, d.AngSpeed * dt)) * gt.Basis;
        d.Node.GlobalTransform = new Transform3D(nb, gt.Origin);
      }
      var box = WorldAabb(d.Node);
      // Contact is judged at the AABB's lowest corner: on a slope the
      // downhill corner touches first and is where the piece rests.
      Vector3 low = LowestCorner(box);
      float groundY = Main.HeightAt(low.X, low.Z);
      d.RestMinY = box.Position.Y;
      d.RestGroundY = Main.HeightAt(box.GetCenter().X, box.GetCenter().Z);
      if (low.Y <= groundY + DebrisContactSkin)
      {
        d.Node.GlobalPosition += Vector3.Up * (groundY - low.Y);
        d.RestMinY = box.Position.Y + (groundY - low.Y);
        if (d.Vel.Y < -DebrisBounceMinSpeed)
        {
          d.Vel = new Vector3(d.Vel.X * DebrisBounceFriction, -d.Vel.Y * DebrisRestitution, d.Vel.Z * DebrisBounceFriction); // one bounce
          d.AngSpeed *= DebrisBounceAngDamp;
        }
        else
        {
          ConformDebrisToSlope(d);
          SeatDebrisOnGround(d);
          d.Settled = true;
          d.Vel = Vector3.Zero;
          d.AngSpeed = 0f;
          Dbg.Print($"BRK DEBRIS {this.RiderId} {d.Part.Id} settled pos={d.Node.GlobalPosition} minY={d.RestMinY:F3} groundAtCenter={d.RestGroundY:F3}");
        }
      }
    }
  }

  // Dev audit (gait-shot): the VISUAL clearance of a leg's foot -
  // the lowest skinned vertex of the ankle-bound meshes in the
  // leg part, measured above the terrain under that vertex. The
  // walker's sole point is derived from the ankle's bind-pose
  // projection; this measures what is actually rendered, so a
  // bind/geometry mismatch shows up here even when the sole
  // solver itself is exact.
  public float FootVisualGap(PartId partId)
  {
    var part = this.Parts[partId];
    string ankle = partId == PartId.LegL ? Bones.AnkleL : Bones.AnkleR;
    float best = float.MaxValue;
    foreach (var rec in part.Meshes)
    {
      if (rec.Detached || rec.BoneName != ankle || rec.Mi.Mesh == null)
      {
        continue;
      }

      var bind = rec.OrigSkin != null && rec.BindIndex >= 0
                ? rec.OrigSkin.GetBindPose(rec.BindIndex)
                : this.Skel.GetBoneGlobalRest(rec.Bone).AffineInverse();
      var eff = rec.Mi.GlobalTransform * (this.Skel.GetBoneGlobalPose(rec.Bone) * bind);
      for (int s = 0; s < rec.Mi.Mesh.GetSurfaceCount(); s++)
      {
        var verts = rec.Mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        foreach (var v in verts)
        {
          var w = eff * v;
          float gap = w.Y - Main.HeightAt(w.X, w.Z);
          if (gap < best)
          {
            best = gap;
          }
        }
      }
    }
    return best;
  }

  // Dev audit (gait-shot): the same visual clearance split by
  // foot end - the lowest toe-side vertex (forward of the ankle)
  // vs the lowest heel-side vertex. A foot can touch at the toe
  // (gap 0) while standing pitched on its toes with the heel
  // high; the split reads that pitch as two numbers.
  public (float Toe, float Heel) FootPitchGaps(PartId partId, Vector3 ankleW, Vector3 fwdW)
  {
    var part = this.Parts[partId];
    string ankle = partId == PartId.LegL ? Bones.AnkleL : Bones.AnkleR;
    float toe = float.MaxValue, heel = float.MaxValue;
    foreach (var rec in part.Meshes)
    {
      if (rec.Detached || rec.BoneName != ankle || rec.Mi.Mesh == null)
      {
        continue;
      }

      var bind = rec.OrigSkin != null && rec.BindIndex >= 0
                ? rec.OrigSkin.GetBindPose(rec.BindIndex)
                : this.Skel.GetBoneGlobalRest(rec.Bone).AffineInverse();
      var eff = rec.Mi.GlobalTransform * (this.Skel.GetBoneGlobalPose(rec.Bone) * bind);
      for (int s = 0; s < rec.Mi.Mesh.GetSurfaceCount(); s++)
      {
        var verts = rec.Mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        foreach (var v in verts)
        {
          var w = eff * v;
          float fwd = (w - ankleW).Dot(fwdW);
          if (Mathf.Abs(fwd) < FootPitchBand)
          {
            continue;
          }

          float gap = w.Y - Main.HeightAt(w.X, w.Z);
          if (fwd > 0f)
          {
            if (gap < toe)
            {
              toe = gap;
            }
          }
          else if (gap < heel)
          {
            heel = gap;
          }
        }
      }
    }
    return (toe, heel);
  }

  public Debris DebrisOf(PartId partId)
  {
    foreach (var d in this.DebrisItems)
    {
      if (d.Part.Id == partId)
      {
        return d;
      }
    }

    return null;
  }

  // Resting check for the harness: the part's debris is settled and its
  // world AABB's lowest corner sits on the terrain sampled at that
  // corner (the physically meaningful contact on a slope).
  public bool DebrisRestOk(PartId partId, float tol, out float minY, out float groundY)
  {
    minY = 0f; groundY = 0f;
    var d = this.DebrisOf(partId);
    if (d == null || !d.Settled)
    {
      return false;
    }

    var box = WorldAabb(d.Node);
    var low = LowestCorner(box);
    minY = low.Y;
    groundY = Main.HeightAt(low.X, low.Z);
    return Mathf.Abs(low.Y - groundY) <= tol;
  }

  // Rebind every detached mesh to the skeleton and refill all part HP.
  // Safe to call repeatedly and mid-flight.
  public void RestoreAll()
  {
    foreach (var d in this.DebrisItems)
    {
      foreach (var rec in d.Part.Meshes)
      {
        var mi = rec.Mi;
        mi.GetParent()?.RemoveChild(mi);
        rec.OrigParent.AddChild(mi);
        mi.Transform = rec.OrigLocal;
        mi.Skin = rec.OrigSkin;
        mi.Skeleton = rec.OrigSkeleton;
        rec.Detached = false;
      }
      d.Node.QueueFree();
    }
    this.DebrisItems.Clear();
    foreach (var part in this.Parts.Values)
    {
      if (part.Wrecked)
      {
        UnWreck(part);
      }

      part.Hp = part.MaxHp;
      part.Destroyed = false;
    }
  }

  private static Vector3 CornerOf(Aabb box, int i) => new Vector3(
      (i & 1) == 0 ? box.Position.X : box.End.X,
      (i & 2) == 0 ? box.Position.Y : box.End.Y,
      (i & 4) == 0 ? box.Position.Z : box.End.Z);

  private static Vector3 LowestCorner(Aabb box)
  {
    Vector3 best = box.Position;
    float bestY = float.MaxValue;
    for (int i = 0; i < 8; i++)
    {
      var c = CornerOf(box, i);
      if (c.Y < bestY) { bestY = c.Y; best = c; }
    }
    return best;
  }

  // A piece settles at its first AABB-corner touch, frozen in
  // whatever tumble orientation it had: on a steep slope the
  // rest of the piece hangs in the air over the downhill side
  // (owner, 2026-11-22: a destroyed enemy floated above the
  // snow). On steep ground only, rotate the settled piece
  // about its contact corner until world down meets the
  // terrain normal, then re-seat it: lift out of any corner
  // penetration, drop the lowest corner back onto its own
  // ground. Gentle ground keeps the original rest untouched.
  private static void ConformDebrisToSlope(Debris d)
  {
    var box = WorldAabb(d.Node);
    var centre = box.GetCenter();
    float e = SlopeSampleStep;
    float hx = (Main.HeightAt(centre.X + e, centre.Z) - Main.HeightAt(centre.X - e, centre.Z)) / (2f * e);
    float hz = (Main.HeightAt(centre.X, centre.Z + e) - Main.HeightAt(centre.X, centre.Z - e)) / (2f * e);
    var n = new Vector3(-hx, 1f, -hz).Normalized();
    if (n.Y > SlopeConformMinNormalY)
    {
      return; // under ~20 degrees the corner rest reads fine
    }

    var low = LowestCorner(box);
    var axis = Vector3.Up.Cross(n);
    if (axis.LengthSquared() < ConformAxisEpsilon)
    {
      return;
    }

    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Up.Dot(n), -1f, 1f));
    var q = new Quaternion(axis.Normalized(), ang);
    var gt = d.Node.GlobalTransform;
    d.Node.GlobalTransform = new Transform3D(new Basis(q) * gt.Basis, low + q * (gt.Origin - low));
    // The vertex seat that follows puts the piece on the
    // ground in its conformed orientation.
  }

  // Final rest seat (owner, 2026-12-11: remains of
  // destroyed riders floating in the air). The fall's
  // contact test reads ONE AABB corner - the (minX, minZ)
  // bottom corner, whichever way the slope runs - so a
  // piece whose sampled corner was uphill stopped with
  // its body hanging metres over the downhill side
  // (measured: lowest corner on its ground, ground under
  // the piece centre 6-10u lower), and the AABB corner is
  // empty space besides: the mesh inside never reached
  // the ground at all. Seat by the mesh itself instead:
  // shift the piece vertically until its most-penetrating
  // sampled vertex just touches the ground under that
  // vertex - no vertex buried, at least one in contact,
  // following the slope at the piece's own position.
  // Ground truth is the visible world mesh where the map
  // has one (Babylon's BVH raycast) and it agrees with
  // the terrain height, else the analytic heightfield
  // the arena renders from (see GroundYAt).
  private static void SeatDebrisOnGround(Debris d)
  {
    float shift = float.NegativeInfinity;
    int budget = SeatVertexBudget;
    foreach (var child in d.Node.GetChildren())
    {
      if (child is not MeshInstance3D mi || mi.Mesh == null)
      {
        continue;
      }

      var gt = mi.GlobalTransform;
      for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
      {
        var verts = mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int stride = Mathf.Max(1, verts.Length / budget);
        for (int i = 0; i < verts.Length; i += stride)
        {
          var w = gt * verts[i];
          shift = Mathf.Max(shift, GroundYAt(w.X, w.Z, w.Y + SeatRayRise) - w.Y);
        }
      }
    }

    if (float.IsNegativeInfinity(shift))
    {
      return;
    }

    d.Node.GlobalPosition += Vector3.Up * shift;
    var fb = WorldAabb(d.Node);
    d.RestMinY = fb.Position.Y;
    d.RestGroundY = Main.HeightAt(fb.GetCenter().X, fb.GetCenter().Z);
    Dbg.Print($"BRK DEBRIS seat {d.Part.Id} shift={shift:F2}u");
  }

  private static float GroundYAt(float x, float z, float fromY)
  {
    float terrainY = Main.HeightAt(x, z);
    var ray = Maps.Active.WorldRaycast;
    if (ray != null)
    {
      float t = ray(new Vector3(x, fromY, z), Vector3.Down, SeatRayLength);
      if (t >= 0f)
      {
        float meshY = fromY - t;
        // Owner bug, 2026-12-14: destroyed parts seated
        // on outpost roofs. The fall judges contact on
        // terrain only, but this raycast reads the whole
        // world mesh - a vertex beside or under a building
        // hit its roof and the seat lifted the piece onto
        // it. Accept the mesh ground only near the
        // terrain height (the slope-seat case, where mesh
        // and heightfield agree); a roof is far above it
        // and falls back to the terrain.
        if (Mathf.Abs(meshY - terrainY) <= SeatTerrainTolerance)
        {
          return meshY;
        }
      }
    }

    return terrainY;
  }

  private static Aabb WorldAabb(Node node)
  {
    var box = new Aabb();
    bool first = true;
    CollectAabb(node, ref box, ref first);
    return box;
  }

  private static void CollectAabb(Node node, ref Aabb box, ref bool first)
  {
    if (node is MeshInstance3D mi)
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
      CollectAabb(child, ref box, ref first);
    }
  }
}
