using Godot;
using Titans.Definitions;

namespace Titans;

// RiderParts: gait/dev audits of foot clearance, split out of
// RiderParts.Debris.cs for the 500-line file cap.
public sealed partial class RiderParts
{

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

}
