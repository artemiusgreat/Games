using Godot;
using System;
using System.Collections.Generic;

namespace Titans;

// A static world triangle soup with a BVH over it, for
// maps that supply their own geometry (Babylon's authored
// FBX scene): shots, rockets and sight lines test against
// the ACTUAL meshes - buildings included - instead of the
// heightfield alone, which knows nothing of walls and
// roofs (owner, 2026-12-05: beams passed through hills
// and buildings, rockets burst on invisible targets,
// guards saw through terrain). Built once at world build;
// a query is a stack walk plus Moller-Trumbore tests in
// the leaves it crosses. No backface culling: a shot
// fired from inside a building still hits its wall.
public sealed class MeshRaycast
{
  private const int LeafSize = 16;
  private const int MaxDepth = 32;
  private const int StackSize = 64;

  private struct BvhNode
  {
    public Vector3 Min;
    public Vector3 Max;
    public int Left;
    public int Right;
    public int Start;
    public int Count; // > 0: leaf over Order[Start..Start+Count]
  }

  private readonly Vector3[] Tris; // 3 verts per tri, world space
  private readonly int[] Order;
  private readonly BvhNode[] Nodes;

  private MeshRaycast(Vector3[] tris, int[] order, BvhNode[] nodes)
  {
    this.Tris = tris;
    this.Order = order;
    this.Nodes = nodes;
  }

  // Collects every MeshInstance3D surface under root
  // (recursive), transformed to world space. Main thread
  // only: it reads Godot mesh arrays. Split from the BVH
  // build below (owner, 2026-12-11: 'loading screen still
  // hangs') so the staged world build can run the BVH -
  // the expensive half, seconds over Babylon's 809k tris -
  // on a background thread while the loading ripple keeps
  // sweeping.
  public static Vector3[] CollectTris(Node3D root)
  {
    var tris = new List<Vector3>();
    Collect(root, tris);
    return tris.ToArray();
  }

  // The BVH over collected triangles: plain arrays in,
  // plain arrays out, no Godot API - safe on a background
  // thread.
  public static MeshRaycast BuildFromTris(Vector3[] arr)
  {
    int triCount = arr.Length / 3;
    var order = new int[triCount];
    var cents = new Vector3[triCount];
    for (int i = 0; i < triCount; i++)
    {
      order[i] = i;
      cents[i] = (arr[i * 3] + arr[i * 3 + 1] + arr[i * 3 + 2]) / 3f;
    }

    var nodes = new List<BvhNode>();
    BuildNode(nodes, arr, cents, order, 0, triCount, 0);
    Dbg.Print($"MESHRAY built: {triCount} tris, {nodes.Count} bvh nodes");
    return new MeshRaycast(arr, order, nodes.ToArray());
  }

  public static MeshRaycast Build(Node3D root) => BuildFromTris(CollectTris(root));

  private static void Collect(Node node, List<Vector3> tris)
  {
    if (node is MeshInstance3D mi && mi.Mesh != null)
    {
      var xf = mi.GlobalTransform;
      for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
      {
        var a = mi.Mesh.SurfaceGetArrays(s);
        var verts = (Vector3[])a[(int)Mesh.ArrayType.Vertex];
        var idx = (int[])a[(int)Mesh.ArrayType.Index];
        if (idx != null)
        {
          for (int i = 0; i < idx.Length; i++)
          {
            tris.Add(xf * verts[idx[i]]);
          }
        }
        else
        {
          for (int i = 0; i < verts.Length; i++)
          {
            tris.Add(xf * verts[i]);
          }
        }
      }
    }

    foreach (var ch in node.GetChildren())
    {
      Collect(ch, tris);
    }
  }

  private static int BuildNode(List<BvhNode> nodes, Vector3[] tris, Vector3[] cents, int[] order, int start, int count, int depth)
  {
    var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
    var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
    var cmin = min;
    var cmax = max;
    for (int i = start; i < start + count; i++)
    {
      int t = order[i];
      for (int k = 0; k < 3; k++)
      {
        var v = tris[t * 3 + k];
        min = min.Min(v);
        max = max.Max(v);
      }

      var c = cents[t];
      cmin = cmin.Min(c);
      cmax = cmax.Max(c);
    }

    int self = nodes.Count;
    nodes.Add(default);
    if (count <= LeafSize || depth >= MaxDepth)
    {
      nodes[self] = new BvhNode { Min = min, Max = max, Left = -1, Right = -1, Start = start, Count = count };
      return self;
    }

    var ext = cmax - cmin;
    int axis = 0;
    if (ext.Y > ext[axis])
    {
      axis = 1;
    }

    if (ext.Z > ext[axis])
    {
      axis = 2;
    }
    float mid = (cmin[axis] + cmax[axis]) * 0.5f;
    int lo = start, hi = start + count - 1;
    while (lo <= hi)
    {
      if (cents[order[lo]][axis] < mid)
      {
        lo++;
      }
      else
      {
        (order[lo], order[hi]) = (order[hi], order[lo]);
        hi--;
      }
    }

    int leftCount = lo - start;
    if (leftCount <= 0 || leftCount >= count)
    {
      nodes[self] = new BvhNode { Min = min, Max = max, Left = -1, Right = -1, Start = start, Count = count };
      return self;
    }

    int left = BuildNode(nodes, tris, cents, order, start, leftCount, depth + 1);
    int right = BuildNode(nodes, tris, cents, order, lo, count - leftCount, depth + 1);
    nodes[self] = new BvhNode { Min = min, Max = max, Left = left, Right = right, Start = 0, Count = 0 };
    return self;
  }

  // Nearest hit distance along the ray, or -1 for no hit
  // within maxDist. dir need not be normalized; t is in
  // dir units (callers pass normalized dirs).
  public float Ray(Vector3 from, Vector3 dir, float maxDist)
  {
    float best = -1f;
    float limit = maxDist;
    var stack = new int[StackSize];
    int sp = 0;
    stack[sp++] = 0;
    while (sp > 0)
    {
      var node = this.Nodes[stack[--sp]];
      if (!RayBox(from, dir, node.Min, node.Max, limit))
      {
        continue;
      }

      if (node.Count > 0)
      {
        for (int i = node.Start; i < node.Start + node.Count; i++)
        {
          int t = this.Order[i];
          float hit = RayTri(from, dir, this.Tris[t * 3], this.Tris[t * 3 + 1], this.Tris[t * 3 + 2], limit);
          if (hit >= 0f)
          {
            best = hit;
            limit = hit;
          }
        }
      }
      else
      {
        if (sp + 2 > StackSize)
        {
          continue;
        }

        stack[sp++] = node.Left;
        stack[sp++] = node.Right;
      }
    }

    return best;
  }

  private static bool RayBox(Vector3 from, Vector3 dir, Vector3 min, Vector3 max, float limit)
  {
    float tmin = 0f, tmax = limit;
    for (int a = 0; a < 3; a++)
    {
      float d = dir[a];
      if (Mathf.Abs(d) < 1e-9f)
      {
        if (from[a] < min[a] || from[a] > max[a])
        {
          return false;
        }
      }
      else
      {
        float inv = 1f / d;
        float t1 = (min[a] - from[a]) * inv;
        float t2 = (max[a] - from[a]) * inv;
        if (t1 > t2)
        {
          (t1, t2) = (t2, t1);
        }

        tmin = Mathf.Max(tmin, t1);
        tmax = Mathf.Min(tmax, t2);
        if (tmin > tmax)
        {
          return false;
        }
      }
    }

    return true;
  }

  private static float RayTri(Vector3 from, Vector3 dir, Vector3 a, Vector3 b, Vector3 c, float limit)
  {
    var e1 = b - a;
    var e2 = c - a;
    var p = dir.Cross(e2);
    float det = e1.Dot(p);
    if (Mathf.Abs(det) < 1e-9f)
    {
      return -1f;
    }

    float inv = 1f / det;
    var tv = from - a;
    float u = tv.Dot(p) * inv;
    if (u < 0f || u > 1f)
    {
      return -1f;
    }

    var q = tv.Cross(e1);
    float v = dir.Dot(q) * inv;
    if (v < 0f || u + v > 1f)
    {
      return -1f;
    }

    float t = e2.Dot(q) * inv;
    return t >= 0f && t <= limit ? t : -1f;
  }
}
