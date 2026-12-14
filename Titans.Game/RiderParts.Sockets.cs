using Godot;
using System;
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

  private static readonly Color SocketPlateColor = new(0.05f, 0.05f, 0.06f); // the dark socket plate
  private const float SocketPlateRoughness = 0.92f, SocketPlateMetallic = 0.25f;
  // Socket-plug geometry guards and tolerances.
  private const float RimWeldFraction = 0.002f;    // rim welding quantum, as a fraction of the pod radius
  private const float RimWeldQuantumMin = 1e-6f;   // ...and its absolute floor
  private const float RimDedupFraction = 0.015f;   // rim points closer than this fraction of the pod radius merge
  private const int MinSocketRimPoints = 3;        // a fan needs at least this many rim points
  private const int MinFanIndices = 3;             // ...and at least one whole triangle
  private const float SocketAxisEpsilon = 1e-5f;   // plug axis degeneracy guard
  private const float SocketUpDotMax = 0.9f;       // |axis.Y| below this keeps world up as the fan reference
  private const float SocketFanEpsilon = 1e-8f;    // fan area-vector degeneracy guard
  private const float SocketTriEpsilon = 1e-9f;    // single fan-triangle degeneracy guard
  private const float MinBindWeight = 0.01f;       // skin weights below this don't count toward a mesh's dominant bone
                                                   // Ray-vs-mesh guards.
  private const float RayMinT = 0.001f;            // hits at or below this distance are the ray's own origin
  private const float RayParallelEpsilon = 1e-8f;  // ray/plane parallelism guard
                                                   // The wreck deformation recipe (crush + tilt, applied
                                                   // in each mesh's own space) and its audit bound.
  private const float WreckTiltRad = 0.085f, WreckPitchRad = 0.045f;
  private const float WreckScaleXZ = 1.07f, WreckScaleY = 0.92f;
  private const float WreckAuditMaxDisp = 0.3f;    // a wreck may move a mesh's centre at most this far
                                                   // Debris launch and physics.
  private const float DebrisMinAwaySq = 0.25f;     // squared distance below which the break direction falls back to facing
  private const float DebrisLaunchAway = 2.0f, DebrisLaunchUp = 2.8f;
  private const float DebrisLaunchAngSpeed = 1.6f;
  private const float DebrisGravity = 20f;
  private const float DebrisSubstepSeconds = 1f / 120f; // debris integrates at the gait's rate
  private const float DebrisMinAngSpeed = 0.02f;   // tumble below this is not integrated
  private const float DebrisContactSkin = 0.002f;  // lowest-corner contact tolerance
  private const float DebrisBounceMinSpeed = 1.6f; // impacts slower than this settle instead of bouncing
  private const float DebrisRestitution = 0.22f;
  private const float DebrisBounceFriction = 0.55f; // horizontal velocity kept through a bounce
  private const float DebrisBounceAngDamp = 0.45f;  // tumble kept through a bounce
  private const float FootPitchBand = 0.5f;        // foot verts within this of the ankle plane are neither toe nor heel
  private const float SlopeSampleStep = 2.0f;      // terrain-normal sampling distance for the slope conform
  private const float SlopeConformMinNormalY = 0.94f; // normals above this (~20 deg or gentler) keep the corner rest
  private const float ConformAxisEpsilon = 1e-8f;  // conform rotation-axis degeneracy guard
  private const float SeatRayRise = 50f;           // debris seat: ground ray starts this far above each sampled vertex
  private const float SeatRayLength = 200f;        // debris seat: ground ray reach below its start
  private const int SeatVertexBudget = 2048;       // debris seat: sampled vertices per mesh surface
  private const float SeatTerrainTolerance = 2f;   // debris seat: BVH ground accepted only this close to terrain height (roofs rejected)
  private static StandardMaterial3D SocketMat;

  private static StandardMaterial3D SocketMaterial()
  {
    SocketMat ??= new StandardMaterial3D
    {
      AlbedoColor = SocketPlateColor,
      Roughness = SocketPlateRoughness,
      Metallic = SocketPlateMetallic,
      // The plate is read at glancing angles from either
      // side of the wound - never let it cull away.
      CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };
    return SocketMat;
  }

  // Cap the wound a carved pod leaves in the core piece. The cut
  // classifies triangles by centroid, so the core's boundary and
  // the chunk's boundary are two different polylines a triangle
  // apart, sharing almost no vertices - the plate therefore fans
  // over the UNION of both rims (per slice, the boundary loop
  // nearest the chunk; the sculpt's other openings - the neck,
  // the waist - are separate loops and stay out). Each fan vert
  // keeps its own slice's bone data. The plate is an extra
  // surface of the core mesh: hidden inside the pod while it is
  // attached, it stays with the torso when the pod tears away
  // and reads as the empty socket (owner, 2026-11-22).
  private void AddSocketPlug(ArrayMesh coreMesh, Godot.Collections.Array coreArr, int[] coreIdx, Godot.Collections.Array podArr, int[] podIdx)
  {
    var pv = podArr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
    if (pv.Length == 0) { Dbg.Print($"{this.RiderId} SOCKET skip: empty pod slice"); return; }
    var (podC, podR) = PodCentroidAndRadius(pv);

    // Rim = the boundary loop of each slice that belongs to
    // THIS wound: walk each slice's boundary edges into
    // connected loops, then take the MATING pair - the core
    // loop and the pod loop whose centroids coincide (the
    // two rims of one wound sit on top of each other; the
    // neck, the waist, the missile-tube rings and stray
    // 2-vert debris loops do not mate with anything).
    // (The old rule - every boundary vert within podR + 0.35
    // of the centre, deduped at an absolute 0.02 - was
    // written in model units but runs on raw mesh-local
    // verts, whose scale differs per kit: on Prometheus it
    // merged the whole rim into 12 clusters and the fan
    // left see-through crescents along the wound, owner
    // report 2026-11-24. Loop pairing + radii relative to
    // podR are scale-free.)
    var rim = new List<(Vector3 Pos, Godot.Collections.Array Arr, int Src, int VertCount)>();
    var coreLoops = LoopsOf(coreArr, coreIdx, podR);
    var podLoops = LoopsOf(podArr, podIdx, podR);
    SelectMatingRim(coreLoops, podLoops, coreArr, podArr, podC, rim);

    if (rim.Count < 3) { Dbg.Print($"{this.RiderId} SOCKET skip: rim {rim.Count} verts"); return; }

    // The two rims pass through nearly the same points; drop
    // near-duplicates or the fan fills with sliver triangles.
    // Threshold relative to the pod's own radius (scale-free).
    rim = DedupRim(rim, podR);
    if (rim.Count < MinSocketRimPoints) { Dbg.Print($"{this.RiderId} SOCKET skip: rim {rim.Count} after dedupe"); return; }

    this.BuildSocketFan(coreMesh, rim, podC);
  }

  // Loops are traced on POSITION keys, not vertex indices:
  // the kits carry split verts along the carve seam (same
  // position, several indices), so an index graph shatters
  // the rim into ~14-vert fragments - the fan then caps a
  // fragment and leaves the rest of the wound open (the
  // first loop-pairing build still read verts=14 in-game).
  // Welding by position (quantum 0.2% of podR) restores
  // the true loops; each key's first index stands as its
  // representative for bone data.
  private static List<(List<int> Comp, Vector3 Cen)> LoopsOf(
      Godot.Collections.Array arr, int[] idx, float podR)
  {
    var vs = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
    float q = Mathf.Max(podR * RimWeldFraction, RimWeldQuantumMin);
    var keyOf = new (int, int, int)[vs.Length];
    var repOf = new Dictionary<(int, int, int), int>();
    for (int i = 0; i < vs.Length; i++)
    {
      var key = ((int)Mathf.Round(vs[i].X / q), (int)Mathf.Round(vs[i].Y / q), (int)Mathf.Round(vs[i].Z / q));
      keyOf[i] = key;
      if (!repOf.ContainsKey(key))
      {
        repOf[key] = i;
      }
    }
    var use = new Dictionary<((int, int, int), (int, int, int)), int>();
    for (int t = 0; t + 2 < idx.Length; t += 3)
    {
      for (int k = 0; k < 3; k++)
      {
        var a = keyOf[idx[t + k]]; var b = keyOf[idx[t + (k + 1) % 3]];
        if (a.Equals(b))
        {
          continue;
        }

        var e = a.CompareTo(b) < 0 ? (a, b) : (b, a);
        use[e] = use.TryGetValue(e, out int cnt) ? cnt + 1 : 1;
      }
    }

    var adj = new Dictionary<(int, int, int), List<(int, int, int)>>();
    foreach (var kv in use)
    {
      if (kv.Value != 1)
      {
        continue;
      }

      if (!adj.TryGetValue(kv.Key.Item1, out var l1))
      {
        adj[kv.Key.Item1] = l1 = new List<(int, int, int)>();
      }

      if (!adj.TryGetValue(kv.Key.Item2, out var l2))
      {
        adj[kv.Key.Item2] = l2 = new List<(int, int, int)>();
      }

      l1.Add(kv.Key.Item2);
      l2.Add(kv.Key.Item1);
    }
    var loops = new List<(List<int>, Vector3)>();
    var seen = new HashSet<(int, int, int)>();
    foreach (var start in adj.Keys)
    {
      if (!seen.Add(start))
      {
        continue;
      }

      var comp = new List<int> { repOf[start] };
      var stack = new Stack<(int, int, int)>();
      stack.Push(start);
      var cc = vs[repOf[start]];
      while (stack.Count > 0)
      {
        var x = stack.Pop();
        foreach (var y in adj[x])
        {
          if (seen.Add(y)) { comp.Add(repOf[y]); cc += vs[repOf[y]]; stack.Push(y); }
        }
      }
      cc /= comp.Count;
      loops.Add((comp, cc));
    }
    return loops;
  }

  private static (Vector3 C, float R) PodCentroidAndRadius(Vector3[] pv)
  {
    var podC = Vector3.Zero;
    foreach (var p in pv)
    {
      podC += p;
    }

    podC /= pv.Length;
    float podR = 0f;
    foreach (var p in pv)
    {
      podR = Mathf.Max(podR, (p - podC).Length());
    }
    return (podC, podR);
  }

  private static void SelectMatingRim(List<(List<int> Comp, Vector3 Cen)> coreLoops,
      List<(List<int> Comp, Vector3 Cen)> podLoops,
      Godot.Collections.Array coreArr, Godot.Collections.Array podArr, Vector3 podC,
      List<(Vector3 Pos, Godot.Collections.Array Arr, int Src, int VertCount)> rim)
  {
    (List<int> Comp, Vector3 Cen) coreBest = (null, Vector3.Zero), podBest = (null, Vector3.Zero);
    float pairD = float.MaxValue;
    foreach (var cl in coreLoops)
    {
      if (cl.Comp.Count < 8)
      {
        continue;
      }

      foreach (var pl in podLoops)
      {
        if (pl.Comp.Count < 8)
        {
          continue;
        }

        float d = (cl.Cen - pl.Cen).Length();
        if (d < pairD) { pairD = d; coreBest = cl; podBest = pl; }
      }
    }
    if (coreBest.Comp == null)
    {
      // No sane pair - fall back to each slice's loop
      // nearest the pod centre.
      float bd = float.MaxValue;
      foreach (var cl in coreLoops) { float d = (cl.Cen - podC).Length(); if (d < bd) { bd = d; coreBest = cl; } }
      bd = float.MaxValue;
      foreach (var pl in podLoops) { float d = (pl.Cen - podC).Length(); if (d < bd) { bd = d; podBest = pl; } }
    }
    if (coreBest.Comp != null)
    {
      var vs = coreArr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
      foreach (int vi in coreBest.Comp)
      {
        rim.Add((vs[vi], coreArr, vi, vs.Length));
      }
    }
    if (podBest.Comp != null)
    {
      var vs = podArr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
      foreach (int vi in podBest.Comp)
      {
        rim.Add((vs[vi], podArr, vi, vs.Length));
      }
    }
  }

  private static List<(Vector3 Pos, Godot.Collections.Array Arr, int Src, int VertCount)> DedupRim(
      List<(Vector3 Pos, Godot.Collections.Array Arr, int Src, int VertCount)> rim, float podR)
  {
    float dd = podR * RimDedupFraction;
    var dedup = new List<(Vector3 Pos, Godot.Collections.Array Arr, int Src, int VertCount)>();
    foreach (var r in rim)
    {
      bool dup = false;
      foreach (var q in dedup)
      {
        if (q.Pos.DistanceSquaredTo(r.Pos) < dd * dd) { dup = true; break; }
      }

      if (!dup)
      {
        dedup.Add(r);
      }
    }
    return dedup;
  }

  private void BuildSocketFan(ArrayMesh coreMesh,
      List<(Vector3 Pos, Godot.Collections.Array Arr, int Src, int VertCount)> rim, Vector3 podC)
  {
    var cen = Vector3.Zero;
    foreach (var r in rim)
    {
      cen += r.Pos;
    }

    cen /= rim.Count;
    var axis = podC - cen;
    if (axis.Length() < SocketAxisEpsilon) { Dbg.Print($"{this.RiderId} SOCKET skip: degenerate axis"); return; }
    axis = axis.Normalized();
    var u = (Mathf.Abs(axis.Y) < SocketUpDotMax ? Vector3.Up : Vector3.Right).Cross(axis).Normalized();
    var w = axis.Cross(u);
    rim.Sort((a, b) =>
    {
      var pa = a.Pos - cen; var pb = b.Pos - cen;
      return Mathf.Atan2(pa.Dot(w), pa.Dot(u)).CompareTo(Mathf.Atan2(pb.Dot(w), pb.Dot(u)));
    });

    int n = rim.Count;
    var verts = new Vector3[n + 1];
    for (int i = 0; i < n; i++)
    {
      verts[i] = rim[i].Pos;
    }

    verts[n] = cen;
    // Normal from the fan's total area vector (robust when
    // individual fan triangles are slivers); zero-area
    // triangles are dropped from the index list.
    var area = Vector3.Zero;
    for (int i = 0; i < n; i++)
    {
      area += (verts[i] - cen).Cross(verts[(i + 1) % n] - cen);
    }

    if (area.Length() < SocketFanEpsilon) { Dbg.Print($"{this.RiderId} SOCKET skip: degenerate fan"); return; }
    var nrm = area.Normalized();
    bool flip = nrm.Dot(axis) < 0f;
    if (flip)
    {
      nrm = -nrm;
    }

    var idxL = new List<int>();
    for (int i = 0; i < n; i++)
    {
      int j = (i + 1) % n;
      var cr = (verts[i] - cen).Cross(verts[j] - cen);
      if (cr.Length() < SocketTriEpsilon)
      {
        continue;
      }

      idxL.Add(n);
      if (flip) { idxL.Add(j); idxL.Add(i); } else { idxL.Add(i); idxL.Add(j); }
    }
    if (idxL.Count < MinFanIndices) { Dbg.Print($"{this.RiderId} SOCKET skip: all fan tris degenerate"); return; }
    var idx = idxL.ToArray();
    var nrms = new Vector3[n + 1];
    for (int i = 0; i <= n; i++)
    {
      nrms[i] = nrm;
    }

    var arr = new Godot.Collections.Array();
    arr.Resize((int)Mesh.ArrayType.Max);
    arr[(int)Mesh.ArrayType.Vertex] = verts;
    arr[(int)Mesh.ArrayType.Normal] = nrms;
    arr[(int)Mesh.ArrayType.Index] = idx;
    // Skin each fan vert with its own source vert's bone chunk;
    // the centroid takes the first rim vert's.
    foreach (int slot in new[] { (int)Mesh.ArrayType.Bones, (int)Mesh.ArrayType.Weights })
    {
      var o = new float[(n + 1) * 8];
      bool any = false;
      for (int i = 0; i <= n; i++)
      {
        var src = i < n ? rim[i] : rim[0];
        var sv = src.Arr[slot];
        if (sv.VariantType != Variant.Type.PackedFloat32Array)
        {
          continue;
        }

        var sf = sv.AsFloat32Array();
        int per = sf.Length / src.VertCount;
        if (per <= 0 || per > 8)
        {
          continue;
        }

        for (int k = 0; k < per; k++)
        {
          o[i * 8 + k] = sf[src.Src * per + k];
        }

        any = true;
      }
      if (any)
      {
        arr[slot] = o;
      }
    }
    var socketMat = SocketMaterial();
    int si = coreMesh.GetSurfaceCount();
    coreMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
    coreMesh.SurfaceSetMaterial(si, socketMat);
    Dbg.Print($"{this.RiderId} SOCKET plug verts={n}");
  }



  // ---------- queries ----------


}
