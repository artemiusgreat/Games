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

  // The leg-wreck look: a charred translucent overlay darkens the
  // leg's own texture, and the meshes are crushed slightly (shorter,
  // wider) and tilted - deformation without detachment.
  // The wreck deformation (a slight crush and tilt under the
  // char overlay) is applied in each mesh's own space, pivoting
  // on the mesh's own centre. It used to ride on the instance's
  // Scale/Rotation, which pivot on the MODEL ORIGIN at ground
  // level: a wrecked head (centre ~13u up) was scaled ~1u down
  // into the torso and swung ~1u sideways off the neck - "half
  // the head gone, the rest floating" (owner, 2026-11-15) - and
  // wrecked legs sheared away from the pelvis the same way.
  private void WreckPart(Part part)
  {
    part.Destroyed = true;
    part.Wrecked = true;
    float tilt = part.Id == PartId.LegL ? WreckTiltRad : -WreckTiltRad;
    var rs = Basis.FromEuler(new Vector3(WreckPitchRad, 0f, tilt))
        .Scaled(new Vector3(WreckScaleXZ, WreckScaleY, WreckScaleXZ));
    foreach (var rec in part.Meshes)
    {
      rec.SavedOverlay = rec.Mi.MaterialOverlay;
      var pivot = rec.Mi.Mesh.GetAabb().GetCenter();
      var d = new Transform3D(rs, pivot - rs * pivot);
      // Audit (owner report, 2026-11-23: a chunk of a
      // wrecked Demeter leg hung in the air beside it):
      // the deformation must move a mesh's skinned centre
      // by centimetres, not metres - measure it in the
      // same skinning chain BreakPart uses and log any
      // mesh the wreck throws off its part.
      var bind = rec.OrigSkin != null && rec.BindIndex >= 0
          ? rec.OrigSkin.GetBindPose(rec.BindIndex)
          : this.Skel.GetBoneGlobalRest(rec.Bone).AffineInverse();
      var skin = this.Skel.GetBoneGlobalPose(rec.Bone) * bind;
      var cBefore = (rec.Mi.GlobalTransform * skin) * pivot;
      var after = new Transform3D(rec.Mi.GlobalTransform.Basis * (rec.OrigLocal * d).Basis,
          rec.Mi.GlobalTransform.Origin + rec.Mi.GlobalTransform.Basis * (rec.OrigLocal * d).Origin);
      var cAfter = (after * skin) * pivot;
      float disp = cBefore.DistanceTo(cAfter);
      if (disp > WreckAuditMaxDisp)
      {
        Dbg.Print($"BRK WRECKAUDIT {this.RiderId} {part.Id} mesh={rec.Mi.Name} disp={disp:F2}u bone={rec.BoneName} origLocalOrigin={rec.OrigLocal.Origin}"
          + $" aabbC={pivot}");
      }

      rec.Mi.Transform = rec.OrigLocal * d;
      rec.Mi.MaterialOverlay = WreckOverlay;
    }
  }

  private static void UnWreck(Part part)
  {
    if (!part.Wrecked)
    {
      return;
    }

    part.Wrecked = false;
    foreach (var rec in part.Meshes)
    {
      rec.Mi.MaterialOverlay = rec.SavedOverlay;
      rec.Mi.Transform = rec.OrigLocal;
    }
  }

  // Death explosion: EVERY part detaches into debris at once -
  // including the torso core, which normal damage can never break
  // (its MaxHp 0 marks it as the pool itself). OnBreak still fires
  // per part; the owner suppresses the usual consequences while a
  // whole rider is coming apart.
  public void ExplodeAll()
  {
    foreach (var part in this.Parts.Values)
    {
      if (part.Destroyed && !part.Wrecked)
      {
        continue;
      }

      if (part.Wrecked)
      {
        UnWreck(part); // debris piece starts clean
      }

      part.Hp = 0f;
      var center = this.PartCenterWorld(part.Id);
      this.BreakPart(part, center, deathExplosion: true);
      this.OnBreak?.Invoke(part.Id, center);
    }
  }

  // Apply damage to a part's own HP. Returns true when this hit broke
  // the part off. Torso is pool-owned (MaxHp 0) and never breaks here.
  public bool DamagePart(PartId partId, float dmg)
  {
    var part = this.Parts[partId];
    if (part.Destroyed || part.MaxHp <= 0f)
    {
      return false;
    }

    part.Hp = Mathf.Max(part.Hp - dmg, 0f);
    Dbg.Print($"BRK DMG {this.RiderId} part={partId} dmg={dmg:F1} partHp={part.Hp:F1}/{part.MaxHp:F0}");
    if (part.Hp > 0f)
    {
      return false;
    }

    var center = this.PartCenterWorld(partId);
    if (partId == PartId.LegL || partId == PartId.LegR || partId == PartId.Head)
    {
      // Owner's rule: legs NEVER fall off. A destroyed leg stays
      // attached - darkened and deformed - and the rider limps.
      // The head stays on too (owner, 2026-10-31): a shot-off
      // head left the torso a hollow shell you could see
      // through from behind. A wrecked head stays attached,
      // charred and lolling, like the legs.
      this.WreckPart(part);
      Dbg.Print($"BRK WRECK {this.RiderId} part={partId} '{part.Display}' (stays attached, rider limps)");
    }
    else
    {
      this.BreakPart(part, center);
      Dbg.Print($"BRK BREAK {this.RiderId} part={partId} '{part.Display}' at {center}");
    }
    this.OnBreak?.Invoke(partId, center);
    return true;
  }

}
