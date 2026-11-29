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
  public sealed class Volume
  {
    public int Bone { get; set; }
    public Vector3 CenterB { get; set; }
    public Vector3 HalfB { get; set; }
  }

  public sealed class MeshRec
  {
    public MeshInstance3D Mi { get; set; }
    public Node OrigParent { get; set; }
    public Transform3D OrigLocal { get; set; }
    public Skin OrigSkin { get; set; }
    public NodePath OrigSkeleton { get; set; }
    public int Bone { get; set; }
    public int BindIndex { get; set; }
    public string BoneName { get; set; }
    public bool Detached { get; set; }
    // Saved overlay for the wreck state (restored on unwreck/reset;
    // the wreck transform itself is rebuilt from OrigLocal).
    public Material SavedOverlay { get; set; }
  }

  public sealed class Debris
  {
    public Part Part { get; set; }
    public Node3D Node { get; set; }
    public Vector3 Vel { get; set; }
    public Vector3 AngAxisW { get; set; }

    public Debris()
    {
      this.AngAxisW = Vector3.Up;
    }
    public float AngSpeed { get; set; }
    public bool Settled { get; set; }
    public float RestMinY { get; set; }
    public float RestGroundY { get; set; }
  }

  public sealed class Part
  {
    public PartId Id { get; set; }
    public string Display { get; set; }
    public float MaxHp { get; set; }
    public float Hp { get; set; }
    public bool Destroyed { get; set; }
    // Legs only: destroyed but still attached (darkened + deformed),
    // per the owner's rule that legs never fall off.
    public bool Wrecked { get; set; }
    public List<MeshRec> Meshes { get; }
    public List<Volume> Volumes { get; }

    public Part()
    {
      this.Meshes = new();
      this.Volumes = new();
    }
  }

  // Set by a rider's layout: the fused-miniature builds are
  // cut from one shell, so their parts have open seams; with
  // backface culling on, a seam reads as a see-through hole
  // (owner report, 2026-11-01). Those riders' materials
  // render double-sided so a seam shows the part's dark
  // interior instead of the sky.
  internal bool DoubleSidedMaterials;
  private readonly RiderWalker _walker;
  private readonly Skeleton3D _skel;
  private readonly RiderId _riderId;
  private readonly Dictionary<PartId, Part> _parts = new();

  public RiderId RiderId => this._riderId;
  public System.Action<PartId, Vector3> OnBreak { get; set; } // (partId, worldCenter)

  public RiderParts(RiderWalker walker, RiderId riderId)
  {
    this._walker = walker;
    this._riderId = riderId;
    this._skel = walker.Skeleton;

    var byName = new Dictionary<string, MeshInstance3D>();
    CollectMeshes(walker.ModelRoot, byName);

    // Rider paint lives in the textures, never in vertex colours.
    // An export that carries a stray colour layer (the owner's
    // 2026-11-21 Hector Torso: near-black values, the only mesh in
    // the file with a colour slot) turns the importer's
    // vertex-colour-as-albedo flag into a black part in-game while
    // Blender shows the texture fine. Neutralise the flag on every
    // rider material before the torso carve copies materials.
    StripVertexColorAlbedo(byName);

    // The per-rider layout comes from the factory (owner,
    // 2026-11-27: one file per rider under source/riders/,
    // like the maps) - this class keeps only the shared
    // machinery.
    if (!RiderLayouts.TryBuild(riderId, this, byName))
    {
      // Unknown chassis: no hand-authored layout. Fail LOUD
      // and fall back to a single torso part (the whole
      // model) so the duel still runs - author a real
      // layout in source/riders/ before shipping the rider.
      Dbg.Err($"PARTS: no layout for '{riderId}' - torso-only fallback; author a layout in source/riders/");
      var all = new string[byName.Count];
      byName.Keys.CopyTo(all, 0);
      this.AddPart(PartId.Torso, "TORSO", 0f, byName, all);
    }
    this.AttachLeftoverMeshes(byName);
    foreach (var part in this._parts.Values)
    {
      var line = new System.Text.StringBuilder($"{this._riderId} PART {part.Id}"
        + $" hp={(part.MaxHp > 0 ? part.MaxHp.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) : "pool")} meshes=[");
      foreach (var rec in part.Meshes)
      {
        line.Append(System.Globalization.CultureInfo.InvariantCulture, $"{rec.Mi.Name}:{rec.BoneName} ");
        part.Volumes.Add(this.MakeVolume(rec));
      }
      Dbg.Print(line.ToString() + "]");
    }
    var centers = new System.Text.StringBuilder($"{this._riderId} PARTCENTERS root={this._walker.RootPos}");
    foreach (var part in this._parts.Values)
    {
      centers.Append(System.Globalization.CultureInfo.InvariantCulture, $" {part.Id}={this.PartCenterWorld(part.Id)}");
    }

    Dbg.Print(centers.ToString());

    if (this.DoubleSidedMaterials)
    {
      var dupCache = new Dictionary<Material, Material>();
      foreach (var part in this._parts.Values)
      {
        foreach (var rec in part.Meshes)
        {
          var mesh = rec.Mi.Mesh;
          if (mesh == null)
          {
            continue;
          }

          for (int si = 0; si < mesh.GetSurfaceCount(); si++)
          {
            var mat = rec.Mi.GetSurfaceOverrideMaterial(si) ?? mesh.SurfaceGetMaterial(si);
            if (mat is not StandardMaterial3D sm)
            {
              continue;
            }

            if (!dupCache.TryGetValue(sm, out var dup))
            {
              dup = (StandardMaterial3D)sm.Duplicate();
              ((StandardMaterial3D)dup).CullMode = BaseMaterial3D.CullModeEnum.Disabled;
              dupCache[sm] = dup;
            }
            rec.Mi.SetSurfaceOverrideMaterial(si, dup);
          }
        }
      }
    }
    this._walker.Host?.BuildMounts(this, RiderSpecs.ById(this._riderId));
  }
  // Safety net: EVERY mesh must belong to a part. A mesh
  // no layout claimed never detaches - it stays skinned to
  // the dead rider's skeleton and floats at the death
  // position while every real part lies on the ground
  // (owner report, 2026-11-17). Attach any leftover to the
  // part whose claimed meshes sit nearest to it.
  private void AttachLeftoverMeshes(System.Collections.Generic.Dictionary<string, MeshInstance3D> byName)
  {
    var claimed = new System.Collections.Generic.HashSet<MeshInstance3D>();
    var partCenters = new System.Collections.Generic.Dictionary<PartId, Vector3>();
    foreach (var part in this._parts.Values)
    {
      var acc = Vector3.Zero; int n = 0;
      foreach (var rec in part.Meshes)
      {
        claimed.Add(rec.Mi);
        acc += rec.Mi.GetAabb().GetCenter(); n++;
      }
      if (n > 0)
      {
        partCenters[part.Id] = acc / n;
      }
    }
    foreach (var kv in byName)
    {
      if (claimed.Contains(kv.Value))
      {
        continue;
      }
      // Prefer the part the mesh's own bone belongs to
      // (a fragment bound to an elbow should fall with
      // the arm, wherever its centre sits); nearest
      // centre is the fallback.
      Part best = null;
      this.DominantBone(kv.Value, out string bn, out int _);
      PartId? want = null;
      if (bn == Bones.Head)
      {
        want = PartId.Head;
      }
      else if (bn == Bones.Torso || bn == Bones.Pelvis)
      {
        want = PartId.Torso;
      }
      else if (bn == Bones.ShoulderL || bn == Bones.ElbowL)
      {
        want = PartId.ArmL;
      }
      else if (bn == Bones.ShoulderR || bn == Bones.ElbowR)
      {
        want = PartId.ArmR;
      }
      else if (bn == Bones.HipL || bn == Bones.KneeL || bn == Bones.AnkleL)
      {
        want = PartId.LegL;
      }
      else if (bn == Bones.HipR || bn == Bones.KneeR || bn == Bones.AnkleR)
      {
        want = PartId.LegR;
      }

      if (want != null)
      {
        this._parts.TryGetValue(want.Value, out best);
      }

      if (best == null)
      {
        var c = kv.Value.GetAabb().GetCenter();
        float bd = float.MaxValue;
        foreach (var part in this._parts.Values)
        {
          if (!partCenters.TryGetValue(part.Id, out var pc))
          {
            continue;
          }

          float d = c.DistanceSquaredTo(pc);
          if (d < bd) { bd = d; best = part; }
        }
      }
      if (best != null)
      {
        Dbg.Err($"PARTS {this._riderId}: mesh '{kv.Key}' claimed by no layout - attached to {best.Id} by the safety net");
        this.AttachMesh(best, kv.Value);
      }
    }
  }

  // ---------- registry construction ----------

  // See the call in the constructor: duplicate any rider material
  // that multiplies its texture by vertex colours, with the flag
  // off. Materials are shared between meshes, so dedupe by instance.
  private static void StripVertexColorAlbedo(Dictionary<string, MeshInstance3D> byName)
  {
    var done = new Dictionary<Material, Material>();
    foreach (var mi in byName.Values)
    {
      var mesh = mi.Mesh;
      if (mesh == null)
      {
        continue;
      }

      for (int s = 0; s < mesh.GetSurfaceCount(); s++)
      {
        var mat = mesh.SurfaceGetMaterial(s);
        if (mat is not StandardMaterial3D sm || !sm.VertexColorUseAsAlbedo)
        {
          continue;
        }

        if (!done.TryGetValue(mat, out var repl))
        {
          repl = (StandardMaterial3D)sm.Duplicate();
          ((StandardMaterial3D)repl).VertexColorUseAsAlbedo = false;
          done[mat] = repl;
        }
        mesh.SurfaceSetMaterial(s, repl);
      }
    }
  }

  private static void CollectMeshes(Node n, Dictionary<string, MeshInstance3D> byName)
  {
    if (n is MeshInstance3D mi)
    {
      byName[mi.Name] = mi;
    }

    foreach (var c in n.GetChildren())
    {
      CollectMeshes(c, byName);
    }
  }

  internal void AddPart(PartId id, string display, float hp,
      Dictionary<string, MeshInstance3D> byName, params string[] meshNames)
  {
    var part = new Part { Id = id, Display = display, MaxHp = hp, Hp = hp };
    foreach (var name in meshNames)
    {
      if (!byName.TryGetValue(name, out var mi))
      {
        Dbg.Err($"{this._riderId} PARTS: mesh '{name}' not found for part {id}");
        continue;
      }
      this.AttachMesh(part, mi);
    }
    this._parts[id] = part;
  }

  private void AttachMesh(Part part, MeshInstance3D mi)
  {
    int bone = this.DominantBone(mi, out string boneName, out int bindIndex);
    part.Meshes.Add(new MeshRec
    {
      Mi = mi,
      OrigParent = mi.GetParent(),
      OrigLocal = mi.Transform,
      OrigSkin = mi.Skin,
      OrigSkeleton = mi.Skeleton,
      Bone = bone,
      BindIndex = bindIndex,
      BoneName = boneName
    });
  }

  // Segmented builds ship their small fragments as separate
  // meshes named Debris_<partId>_N: sweep them into the named
  // part so each fragment breaks and flies on its own. (Only
  // the segmented Hector build uses the convention today.)
  // Debris mesh names embed the part's string name
  // (Debris_arm_L_37_small) - model-file data, resolved
  // through this map, the same exception bone names get.
  private static readonly System.Collections.Generic.Dictionary<string, PartId> PartNameMap = new()
  {
    ["arm_L"] = PartId.ArmL,
    ["arm_R"] = PartId.ArmR,
    ["gun"] = PartId.Gun,
    ["torso"] = PartId.Torso,
    ["pod_L"] = PartId.PodL,
    ["pod_R"] = PartId.PodR,
    ["head"] = PartId.Head,
    ["leg_L"] = PartId.LegL,
    ["leg_R"] = PartId.LegR,
  };

  internal void AttachDebris(Dictionary<string, MeshInstance3D> byName)
  {
    foreach (var kv in byName)
    {
      if (!kv.Key.StartsWith("Debris_", System.StringComparison.Ordinal))
      {
        continue;
      }

      var rest = kv.Key.Substring("Debris_".Length);
      // The part id is the longest leading segment chain
      // that names a real part: Debris_arm_L_37_small must
      // land on arm_L - stripping only the last segment
      // parsed it to a non-existent "arm_L_37", the bit
      // stayed unclaimed, and since an unclaimed mesh never
      // detaches it hung in the air at the death position
      // after its rider was destroyed (owner, 2026-11-17).
      string cand = rest;
      PartId hit = PartId.None;
      while (cand.Length > 0)
      {
        if (PartNameMap.TryGetValue(cand, out var pid) && this._parts.ContainsKey(pid)) { hit = pid; break; }
        int cut = cand.LastIndexOf('_');
        if (cut <= 0)
        {
          break;
        }

        cand = cand.Substring(0, cut);
      }
      if (hit != PartId.None)
      {
        this.AttachMesh(this._parts[hit], kv.Value);
      }
    }
  }

  // Dominant skin bone of a mesh from its vertex weights (bind index ->
  // bind name -> skeleton bone index).
  private int DominantBone(MeshInstance3D mi, out string boneName, out int bindIndex)
  {
    boneName = "";
    bindIndex = -1;
    if (mi.Skin == null || mi.Mesh == null)
    {
      return -1;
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
      return -1;
    }

    bindIndex = best;
    boneName = mi.Skin.GetBindName(best);
    return this._skel.FindBone(boneName);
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
    if (rec.Bone >= 0) { inv = this._skel.GetBoneGlobalRest(rec.Bone).AffineInverse(); }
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

  // ---------- torso split ----------

  // The kit FBXs merge several logical parts into the single Torso mesh.
  // Split it into region meshes (triangle-centroid classification in
  // the model's own frame: feet at y=0, +x = model left, +z = model front).
  // Regions are tested in order; unmatched triangles keep the core piece.
  // New pieces share the original skin/skeleton and sit at the same tree
  // spot, so rendering is unchanged until a piece is detached.
  // The carved piece's mesh name is the torso mesh's name
  // plus a suffix (TorsoPod_L, TorsoHead) - model-file data,
  // derived from the part here, the one place that knows it;
  // the layouts name the part, never the string.
}
