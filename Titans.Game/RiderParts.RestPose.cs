using Godot;
using System;
using System.Collections.Generic;

namespace Titans;

// RiderParts rest pose: the paint pattern's anchor
// (owner pick, 2026-12-21, "static lines via shader
// fix"). The house-paint shader used to evaluate its
// dashed traces and panel cells on VERTEX, which is the
// skinned position, so the pattern stayed fixed in rider
// space and swam across moving limbs. Instead, every
// painted surface carries its bind-pose (rest) vertex
// position in the CUSTOM0 channel and its rest normal in
// CUSTOM1, written once at load by duplicating the mesh;
// the paint and Medea camo shaders evaluate the pattern
// on those, so lines are glued to the plates exactly as
// a texture bake would look, including on debris that
// has fallen off (the mesh, and its rest data, travels
// with the part). Imported rider meshes use neither
// custom channel (and vertex colours are stripped at
// export), so nothing else sharing the mesh is affected;
// unpainted surfaces are copied untouched and keep their
// authored materials. Duplicates are cached per source
// mesh, so player, enemy, team and Lab instances of one
// rider share one rest-pose copy.
public sealed partial class RiderParts
{
  private static readonly Dictionary<Mesh, Mesh> RestMeshCache = new();
  private int RestPaintedMeshes;
  private long RestPaintedVerts;

  // The rest-pose duplicate of one mesh, with CUSTOM0 /
  // CUSTOM1 written on the surfaces flagged painted.
  private Mesh RestPoseMesh(Mesh source, bool[] painted)
  {
    if (RestMeshCache.TryGetValue(source, out var cached))
    {
      return cached;
    }

    var mesh = new ArrayMesh();
    var sourceMesh = source as ArrayMesh;
    int blendShapes = sourceMesh?.GetBlendShapeCount() ?? 0;
    for (int si = 0; si < source.GetSurfaceCount(); si++)
    {
      var arrays = source.SurfaceGetArrays(si);
      var format = SurfaceFormat(arrays);
      if (painted[si])
      {
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        if (normals.Length != vertices.Length)
        {
          normals = new Vector3[vertices.Length];
          Array.Fill(normals, Vector3.Up);
        }
        arrays[(int)Mesh.ArrayType.Custom0] = PackedVec3(vertices);
        arrays[(int)Mesh.ArrayType.Custom1] = PackedVec3(normals);
        format |= Mesh.ArrayFormat.FormatCustom0
          | (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbFloat
            << (int)Mesh.ArrayFormat.FormatCustom0Shift)
          | Mesh.ArrayFormat.FormatCustom1
          | (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbFloat
            << (int)Mesh.ArrayFormat.FormatCustom1Shift);
        this.RestPaintedVerts += vertices.Length;
      }

      var blendArrays = blendShapes > 0
        ? sourceMesh.SurfaceGetBlendShapeArrays(si)
        : null;
      mesh.AddSurfaceFromArrays(
        sourceMesh?.SurfaceGetPrimitiveType(si) ?? Mesh.PrimitiveType.Triangles,
        arrays, blendArrays, null, format);
      mesh.SurfaceSetMaterial(si, source.SurfaceGetMaterial(si));
    }

    mesh.CustomAabb = source.GetAabb();
    RestMeshCache[source] = mesh;
    this.RestPaintedMeshes++;
    return mesh;
  }

  // One vec3 per vertex as the packed floats a
  // RgbFloat custom channel expects.
  private static float[] PackedVec3(Vector3[] values)
  {
    var floats = new float[values.Length * 3];
    for (int i = 0; i < values.Length; i++)
    {
      floats[i * 3] = values[i].X;
      floats[i * 3 + 1] = values[i].Y;
      floats[i * 3 + 2] = values[i].Z;
    }

    return floats;
  }

  // The format mask for the arrays a surface actually
  // carries, so the duplicate matches the source layout
  // (the source mask itself may carry compression flags
  // that no longer describe the decompressed arrays).
  private static Mesh.ArrayFormat SurfaceFormat(Godot.Collections.Array arrays)
  {
    var format = Mesh.ArrayFormat.FormatVertex;
    if (HasArray(arrays, Mesh.ArrayType.Normal))
    {
      format |= Mesh.ArrayFormat.FormatNormal;
    }

    if (HasArray(arrays, Mesh.ArrayType.Tangent))
    {
      format |= Mesh.ArrayFormat.FormatTangent;
    }

    if (HasArray(arrays, Mesh.ArrayType.Color))
    {
      format |= Mesh.ArrayFormat.FormatColor;
    }

    if (HasArray(arrays, Mesh.ArrayType.TexUV))
    {
      format |= Mesh.ArrayFormat.FormatTexUV;
    }

    if (HasArray(arrays, Mesh.ArrayType.TexUV2))
    {
      format |= Mesh.ArrayFormat.FormatTexUV2;
    }

    if (HasArray(arrays, Mesh.ArrayType.Bones))
    {
      format |= Mesh.ArrayFormat.FormatBones;
    }

    if (HasArray(arrays, Mesh.ArrayType.Weights))
    {
      format |= Mesh.ArrayFormat.FormatWeights;
    }

    if (HasArray(arrays, Mesh.ArrayType.Index))
    {
      format |= Mesh.ArrayFormat.FormatIndex;
    }

    return format;
  }

  private static bool HasArray(Godot.Collections.Array arrays, Mesh.ArrayType type)
  {
    var value = arrays[(int)type];
    return value.VariantType != Variant.Type.Nil && ArrayLength(value) > 0;
  }

  // Element count of a packed array variant, whichever
  // packed type the importer produced.
  private static int ArrayLength(Variant value)
  {
    return value.VariantType switch
    {
      Variant.Type.PackedByteArray => value.AsByteArray().Length,
      Variant.Type.PackedInt32Array => value.AsInt32Array().Length,
      Variant.Type.PackedInt64Array => value.AsInt64Array().Length,
      Variant.Type.PackedFloat32Array => value.AsFloat32Array().Length,
      Variant.Type.PackedFloat64Array => value.AsFloat64Array().Length,
      Variant.Type.PackedVector2Array => value.AsVector2Array().Length,
      Variant.Type.PackedVector3Array => value.AsVector3Array().Length,
      Variant.Type.PackedColorArray => value.AsColorArray().Length,
      _ => 0,
    };
  }
}
