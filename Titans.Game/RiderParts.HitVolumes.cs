using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// RiderParts hit volumes: the boxes weapon rays actually test
// (RaycastParts), as opposed to the per-mesh slab Volumes used
// for attribution and aim points.
//
// Non-torso parts test their slab volumes directly. The torso
// cannot: its core mesh is one wide slab whose AABB corners are
// empty space, so the torso used to be excluded from part
// raycasts and the rider capsule was its only hit volume. But
// the visible torso mesh protrudes past the capsule - shoulders,
// backpack, the uncarved base of a shoulder missile launcher -
// and shots through those protrusions registered nothing
// (owner, 2026-12-11: "Cannon shoots through Prometheus'
// missile launcher without impact"). Measured on Prometheus:
// 386 of 8,424 front-facing TorsoCore triangles were
// pass-through, the worst at radial 2.8u against a 2.2u
// capsule. The launcher pod mesh itself was fully covered;
// the hole was the torso mesh around it.
//
// So torso meshes contribute clustered sub-boxes instead: their
// triangles are grouped into ~1u cells in bone space and each
// cell contributes the AABB of its triangles. A ray through any
// torso triangle now enters that triangle's cell box at or
// before the triangle, while empty-space hits stay bounded by
// the cell size. Generic for every rider - no per-rider cases.
public sealed partial class RiderParts
{
  public sealed partial class Part
  {
    // Boxes weapon rays test; built by BuildHitVolumes.
    public List<Volume> HitVolumes { get; }
  }

  // Target cell edge for torso sub-boxes, in world units.
  private const float HitCellWorldSize = 1.0f;

  private void BuildHitVolumes(Part part)
  {
    if (part.Id != PartId.Torso)
    {
      part.HitVolumes.AddRange(part.Volumes);
      return;
    }

    foreach (var rec in part.Meshes)
    {
      this.AddClusteredVolumes(part, rec);
    }

    if (part.HitVolumes.Count == 0)
    {
      part.HitVolumes.AddRange(part.Volumes);
    }
  }

  // Group one torso mesh's triangles into bone-space grid
  // cells; each occupied cell becomes one hit volume holding
  // the AABB of its triangles' vertices.
  private void AddClusteredVolumes(Part part, MeshRec rec)
  {
    var mesh = rec.Mi.Mesh;
    if (mesh == null)
    {
      return;
    }

    var inv = Transform3D.Identity;
    if (rec.Bone >= 0) { inv = this.Skel.GetBoneGlobalRest(rec.Bone).AffineInverse(); }
    else if (rec.BindIndex >= 0 && rec.OrigSkin != null) { inv = rec.OrigSkin.GetBindPose(rec.BindIndex); }

    // Bone space may be scaled against world units; size the
    // cell from the mesh AABB in both frames so cells land
    // near HitCellWorldSize in the world.
    var aabb = rec.Mi.GetAabb();
    var boneMn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
    var boneMx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
    for (int i = 0; i < 8; i++)
    {
      var c = new Vector3(
          (i & 1) == 0 ? aabb.Position.X : aabb.End.X,
          (i & 2) == 0 ? aabb.Position.Y : aabb.End.Y,
          (i & 4) == 0 ? aabb.Position.Z : aabb.End.Z);
      var b = inv * c;
      boneMn = boneMn.Min(b);
      boneMx = boneMx.Max(b);
    }

    float ratio = aabb.Size.Length() > 0f
        ? (boneMx - boneMn).Length() / aabb.Size.Length()
        : 1f;
    float cell = HitCellWorldSize * ratio;
    if (cell <= 0f)
    {
      return;
    }

    var cells = new Dictionary<(int, int, int), (Vector3 Mn, Vector3 Mx)>();
    for (int surf = 0; surf < mesh.GetSurfaceCount(); surf++)
    {
      var arrays = mesh.SurfaceGetArrays(surf);
      var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
      var idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
      int triCount = idx.Length > 0 ? idx.Length / 3 : verts.Length / 3;
      for (int t = 0; t < triCount; t++)
      {
        var a = inv * verts[idx.Length > 0 ? idx[t * 3] : t * 3];
        var b = inv * verts[idx.Length > 0 ? idx[t * 3 + 1] : t * 3 + 1];
        var c = inv * verts[idx.Length > 0 ? idx[t * 3 + 2] : t * 3 + 2];
        var centroid = (a + b + c) / 3f;
        var key = (
            Mathf.FloorToInt((centroid.X - boneMn.X) / cell),
            Mathf.FloorToInt((centroid.Y - boneMn.Y) / cell),
            Mathf.FloorToInt((centroid.Z - boneMn.Z) / cell));
        var mn = a.Min(b).Min(c);
        var mx = a.Max(b).Max(c);
        if (cells.TryGetValue(key, out var cur))
        {
          cells[key] = (cur.Mn.Min(mn), cur.Mx.Max(mx));
        }
        else
        {
          cells[key] = (mn, mx);
        }
      }
    }

    foreach (var cellBox in cells.Values)
    {
      part.HitVolumes.Add(new Volume
      {
        Bone = rec.Bone,
        CenterB = (cellBox.Mn + cellBox.Mx) * 0.5f,
        HalfB = (cellBox.Mx - cellBox.Mn) * 0.5f,
      });
    }
  }

  private Volume MakeVolume(MeshRec rec)
  {
    var aabb = rec.Mi.GetAabb();
    // A mesh whose dominant bind names a bone the skeleton
    // does not carry (Hermes's skin binds do this) resolves
    // Bone to -1: the volume then comes from the skin's own
    // bind pose - the same transform the detach path below
    // uses - instead of querying the skeleton with -1,
    // which logged an engine error per mesh and left the
    // volume in identity space.
    var inv = Transform3D.Identity;
    if (rec.Bone >= 0) { inv = this.Skel.GetBoneGlobalRest(rec.Bone).AffineInverse(); }
    else if (rec.BindIndex >= 0 && rec.OrigSkin != null) { inv = rec.OrigSkin.GetBindPose(rec.BindIndex); }
    Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
    Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
    for (int i = 0; i < 8; i++)
    {
      var c = new Vector3(
          (i & 1) == 0 ? aabb.Position.X : aabb.End.X,
          (i & 2) == 0 ? aabb.Position.Y : aabb.End.Y,
          (i & 4) == 0 ? aabb.Position.Z : aabb.End.Z);
      var b = inv * c;
      mn = mn.Min(b); mx = mx.Max(b);
    }
    return new Volume { Bone = rec.Bone, CenterB = (mn + mx) * 0.5f, HalfB = (mx - mn) * 0.5f };
  }
}
