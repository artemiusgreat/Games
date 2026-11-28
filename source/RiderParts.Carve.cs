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

  private static string CarveSuffix(PartId part) => part switch
  {
    PartId.PodL => "Pod_L",
    PartId.PodR => "Pod_R",
    PartId.Head => "Head",
    _ => "Core",
  };

  internal void SplitTorso(Dictionary<string, MeshInstance3D> byName,
      (PartId Part, System.Func<Vector3, bool> Region)[] regions)
  {
    if (!byName.TryGetValue("Torso", out var orig) || orig.Mesh == null)
    {
      return;
    }

    var parent = orig.GetParent();
    // Classify against the model root, not the walker: both nodes
    // live in the same subtree, so the walker's placement, scale
    // and AABB centring cancel exactly. The walker-relative form
    // drifted whenever parts were rebuilt after the walker had
    // been placed or teleported, and the carve changed with the
    // build timing (Hector's head split, 2026-11-15).
    Node3D modelRoot = null;
    for (Node n = orig; n != null; n = n.GetParent())
    {
      if (n.GetParent() == this._walker) { modelRoot = n as Node3D; break; }
    }

    var modelXf = modelRoot != null
            ? modelRoot.GlobalTransform.AffineInverse() * orig.GlobalTransform
            : this._walker.GlobalTransform.AffineInverse() * orig.GlobalTransform;
    string baseName = orig.Name;
    var pieces = new Dictionary<string, MeshInstance3D>();
    var triCounts = new Dictionary<string, int>();

    MeshInstance3D Piece(string suffix)
    {
      if (!pieces.TryGetValue(suffix, out var mi))
      {
        mi = new MeshInstance3D
        {
          Name = baseName + suffix,
          Skin = orig.Skin,
          Skeleton = orig.Skeleton,
          Transform = orig.Transform
        };
        mi.Mesh = new ArrayMesh();
        pieces[suffix] = mi;
        triCounts[suffix] = 0;
      }
      return mi;
    }

    for (int s = 0; s < orig.Mesh.GetSurfaceCount(); s++)
    {
      var arrays = orig.Mesh.SurfaceGetArrays(s);
      var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
      var idxArr = arrays[(int)Mesh.ArrayType.Index];
      int[] idx;
      if (idxArr.VariantType == Variant.Type.PackedInt32Array)
      {
        idx = idxArr.AsInt32Array();
      }
      else if (idxArr.VariantType == Variant.Type.PackedInt64Array)
      {
        var l = idxArr.AsInt64Array();
        idx = new int[l.Length];
        for (int i = 0; i < l.Length; i++)
        {
          idx[i] = (int)l[i];
        }
      }
      else
      {
        idx = new int[verts.Length];
        for (int i = 0; i < idx.Length; i++)
        {
          idx[i] = i;
        }
      }

      var emitted = ClassifyAndEmit(idx, verts, modelXf, regions, arrays, s, orig, Piece, triCounts);

      this.PlugCarvedSockets(regions, emitted, Piece);
    }

    int insertAt = orig.GetIndex();
    foreach (var kv in pieces)
    {
      parent.AddChild(kv.Value);
      parent.MoveChild(kv.Value, insertAt++);
      byName[kv.Value.Name] = kv.Value;
      Dbg.Print($"{this._riderId} SPLIT {kv.Value.Name} tris={triCounts[kv.Key]}");
    }
    byName.Remove(baseName);
    parent.RemoveChild(orig);
    orig.Free();
  }

  private static System.Collections.Generic.Dictionary<int, (Godot.Collections.Array Arr, int[] Idx)> ClassifyAndEmit(
      int[] idx, Vector3[] verts, Transform3D modelXf, (PartId Part, System.Func<Vector3, bool> Region)[] regions,
      Godot.Collections.Array arrays, int s, MeshInstance3D orig, System.Func<string, MeshInstance3D> piece,
      System.Collections.Generic.Dictionary<string, int> triCounts)
  {
    // Classify triangles.
    var triRegion = new int[idx.Length / 3];
    for (int t = 0; t < triRegion.Length; t++)
    {
      var c = (verts[idx[t * 3]] + verts[idx[t * 3 + 1]] + verts[idx[t * 3 + 2]]) / 3f;
      var cm = modelXf * c;
      triRegion[t] = regions.Length; // core
      for (int r = 0; r < regions.Length; r++)
      {
        if (regions[r].Region(cm)) { triRegion[t] = r; break; }
      }
    }

    // Emit one surface per (region) that has triangles.
    var emitted = new Dictionary<int, (Godot.Collections.Array Arr, int[] Idx)>();
    for (int r = 0; r <= regions.Length; r++)
    {
      var remap = new Dictionary<int, int>();
      var srcVerts = new List<int>();
      var newIdx = new List<int>();
      for (int t = 0; t < triRegion.Length; t++)
      {
        if (triRegion[t] != r)
        {
          continue;
        }

        for (int k = 0; k < 3; k++)
        {
          int sv = idx[t * 3 + k];
          if (!remap.TryGetValue(sv, out int nv))
          {
            nv = srcVerts.Count;
            remap[sv] = nv;
            srcVerts.Add(sv);
          }
          newIdx.Add(nv);
        }
      }
      if (newIdx.Count == 0)
      {
        continue;
      }

      string suffix = r < regions.Length ? CarveSuffix(regions[r].Part) : "Core";
      var mi = piece(suffix);
      var am = (ArrayMesh)mi.Mesh;
      var outArrays = SliceSurface(arrays, srcVerts, newIdx, verts.Length);
      emitted[r] = (outArrays, newIdx.ToArray());
      int si = am.GetSurfaceCount();
      am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, outArrays);
      var mat = orig.Mesh.SurfaceGetMaterial(s);
      if (mat != null)
      {
        am.SurfaceSetMaterial(si, mat);
      }

      triCounts[suffix] += newIdx.Count / 3;
    }
    return emitted;
  }

  private void PlugCarvedSockets((PartId Part, System.Func<Vector3, bool> Region)[] regions,
      System.Collections.Generic.Dictionary<int, (Godot.Collections.Array Arr, int[] Idx)> emitted,
      System.Func<string, MeshInstance3D> piece)
  {
    // Socket plugs (owner, 2026-11-22): a carved pod leaves
    // an open wound in the core - the shell is hollow and
    // single-sided, so once the pod breaks off the player
    // sees straight through the rider. Cap the wound on the
    // CORE piece with a dark plate (see AddSocketPlug).
    for (int r = 0; r < regions.Length; r++)
    {
      if (regions[r].Part is not (PartId.PodL or PartId.PodR))
      {
        continue;
      }

      if (!emitted.TryGetValue(r, out var podE))
      {
        continue;
      }

      if (!emitted.TryGetValue(regions.Length, out var coreE))
      {
        continue;
      }

      this.AddSocketPlug((ArrayMesh)piece("Core").Mesh, coreE.Arr, coreE.Idx, podE.Arr, podE.Idx);
    }
  }



  // Copy every attribute slot of a surface, keeping only srcVerts
  // (in order) and the given triangle index list.
  private static Godot.Collections.Array SliceSurface(Godot.Collections.Array arrays,
      List<int> srcVerts, List<int> newIdx, int srcVertCount)
  {
    var outArr = new Godot.Collections.Array();
    outArr.Resize((int)Mesh.ArrayType.Max);
    for (int slot = 0; slot < (int)Mesh.ArrayType.Max; slot++)
    {
      if (slot == (int)Mesh.ArrayType.Index)
      {
        outArr[slot] = newIdx.ToArray();
        continue;
      }
      var v = arrays[slot];
      if (v.VariantType == Variant.Type.Nil)
      {
        continue;
      }

      outArr[slot] = SliceVariant(v, srcVerts, srcVertCount);
    }
    return outArr;
  }

  // Note: Godot 4.7 C# surface slots carry plain System arrays
  // (Vector3[], float[], int[], ...) under the Packed* Variant types.
  private static Variant SliceVariant(Variant v, List<int> src, int srcCount)
  {
    switch (v.VariantType)
    {
      case Variant.Type.PackedVector3Array:
        {
          var a = v.AsVector3Array();
          var o = new Vector3[src.Count];
          for (int i = 0; i < src.Count; i++)
          {
            o[i] = a[src[i]];
          }

          return o;
        }
      case Variant.Type.PackedVector2Array:
        {
          var a = v.AsVector2Array();
          var o = new Vector2[src.Count];
          for (int i = 0; i < src.Count; i++)
          {
            o[i] = a[src[i]];
          }

          return o;
        }
      case Variant.Type.PackedColorArray:
        {
          var a = v.AsColorArray();
          var o = new Color[src.Count];
          for (int i = 0; i < src.Count; i++)
          {
            o[i] = a[src[i]];
          }

          return o;
        }
      case Variant.Type.PackedFloat32Array:
        {
          var a = v.AsFloat32Array();
          int per = srcCount > 0 ? a.Length / srcCount : 0;
          var o = new float[src.Count * per];
          for (int i = 0; i < src.Count; i++)
          {
            for (int k = 0; k < per; k++)
            {
              o[i * per + k] = a[src[i] * per + k];
            }
          }

          return o;
        }
      case Variant.Type.PackedInt32Array:
        {
          var a = v.AsInt32Array();
          int per = srcCount > 0 ? a.Length / srcCount : 0;
          var o = new int[src.Count * per];
          for (int i = 0; i < src.Count; i++)
          {
            for (int k = 0; k < per; k++)
            {
              o[i * per + k] = a[src[i] * per + k];
            }
          }

          return o;
        }
      case Variant.Type.PackedByteArray:
        {
          var a = v.AsByteArray();
          int per = srcCount > 0 ? a.Length / srcCount : 0;
          var o = new byte[src.Count * per];
          for (int i = 0; i < src.Count; i++)
          {
            for (int k = 0; k < per; k++)
            {
              o[i * per + k] = a[src[i] * per + k];
            }
          }

          return o;
        }
      default:
        return v;
    }
  }

}
