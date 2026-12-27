using Godot;
using System.Collections.Generic;

namespace Titans;

// Bar contact shadows and window frame (owner,
// 2026-12-26/27), split from MissionScreen.Diorama.cs
// for the 500-line file cap. Soft radial ellipses
// ground figures and the front bottle where the nine
// positional shadow maps wash each other out; dark
// mullion bars break the near-transparent window pane
// into real window lights.
public partial class MissionScreen : Control
{
  // Soft contact shadow under a seated visitor (owner,
  // 2026-12-27: legs without visible shadows). Nine
  // positional shadow maps share one atlas and every
  // light fills in the others' shadows, so the real
  // leg shadow never reads on the floor; this radial
  // dark ellipse grounds the boots and stool. It is
  // offset back-left, away from the visitor key light,
  // and hides with its visitor in RefreshPatrons.
  private static readonly Vector2 ContactShadowSize = new(1.7f, 1.25f);
  private static readonly Vector3 ContactShadowOffset = new(-0.18f, 0f, -0.12f);
  private const float ContactShadowHeight = 0.015f;
  private const float ContactShadowYaw = 0.45f;
  private const float ContactShadowAlpha = 0.8f;

  private static MeshInstance3D ContactShadow(Node3D root, Vector3 figurePos)
  {
    return ContactShadow(root, figurePos, ContactShadowSize, ContactShadowAlpha, ContactShadowYaw, ContactShadowHeight);
  }

  private static MeshInstance3D ContactShadow(
    Node3D root, Vector3 figurePos, Vector2 size, float alpha, float yaw, float height)
  {
    var gradient = new Gradient
    {
      Colors = new[] { new Color(0f, 0f, 0f, alpha), new Color(0f, 0f, 0f, 0f) },
      Offsets = new[] { 0.35f, 1.0f }
    };
    var shadow = new MeshInstance3D
    {
      Mesh = new PlaneMesh { Size = size },
      Position = new Vector3(figurePos.X, height, figurePos.Z),
      Rotation = new Vector3(0f, yaw, 0f),
      CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };
    shadow.MaterialOverride = new StandardMaterial3D
    {
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      AlbedoTexture = new GradientTexture2D
      {
        Gradient = gradient,
        Width = 256,
        Height = 256,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1.0f, 0.5f)
      },
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
      CullMode = BaseMaterial3D.CullModeEnum.Disabled,
      RenderPriority = 1
    };
    root.AddChild(shadow);
    return shadow;
  }


  // Window mullions (owner, 2026-12-27): the pane
  // (Plane_055, x -5.49..-5.41, y 1.29..3.33,
  // z 3.87..5.34) is near-transparent now, so the arch
  // and brick behind show through; dark frame and
  // cross bars just inside the pane break it into
  // real window lights instead of one flat sheet.
  private static readonly Vector3 WindowPaneCentre = new(-5.38f, 2.31f, 4.61f);
  private const float WindowPaneHeight = 2.04f;
  private const float WindowPaneWidth = 1.47f;
  private const float WindowFrameThickness = 0.07f;
  private const float WindowMullionThickness = 0.04f;
  private const float WindowBarDepth = 0.03f;

  private static void BuildWindowMullions(Node3D root)
  {
    var frame = new StandardMaterial3D
    {
      AlbedoColor = new Color(0.08f, 0.08f, 0.09f),
      Metallic = 0.2f,
      Roughness = 0.6f,
      MetallicSpecular = 0.2f
    };
    float halfH = WindowPaneHeight / 2f;
    float halfW = WindowPaneWidth / 2f;
    // Perimeter frame.
    WindowBar(root, frame, new Vector3(0f, halfH, 0f), new Vector3(WindowBarDepth, WindowFrameThickness, WindowPaneWidth));
    WindowBar(root, frame, new Vector3(0f, -halfH, 0f), new Vector3(WindowBarDepth, WindowFrameThickness, WindowPaneWidth));
    WindowBar(root, frame, new Vector3(0f, 0f, halfW), new Vector3(WindowBarDepth, WindowPaneHeight, WindowFrameThickness));
    WindowBar(root, frame, new Vector3(0f, 0f, -halfW), new Vector3(WindowBarDepth, WindowPaneHeight, WindowFrameThickness));
    // Cross mullions: two vertical, two horizontal.
    foreach (float dz in new[] { -WindowPaneWidth / 6f, WindowPaneWidth / 6f })
    {
      WindowBar(root, frame, new Vector3(0f, 0f, dz), new Vector3(WindowBarDepth, WindowPaneHeight, WindowMullionThickness));
    }

    foreach (float dy in new[] { -WindowPaneHeight / 6f, WindowPaneHeight / 6f })
    {
      WindowBar(root, frame, new Vector3(0f, dy, 0f), new Vector3(WindowBarDepth, WindowMullionThickness, WindowPaneWidth));
    }
  }

  private static void WindowBar(Node3D root, Material frame, Vector3 offset, Vector3 size)
  {
    var bar = new MeshInstance3D
    {
      Mesh = new BoxMesh { Size = size },
      Position = WindowPaneCentre + offset,
      CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };
    bar.MaterialOverride = frame;
    root.AddChild(bar);
  }

  // Right front bottles removed (owner, 2026-12-27:
  // its shadow stayed wrong, remove the bottle on the
  // right completely). Three bottles stand on the
  // front counter: the left one with the glasses
  // (bottle_034, x 0.16), the one seen on the right
  // of it (bottle_035, x 1.06, z 8.20) and a third at
  // the counter's far end (bottle_033, x 2.66,
  // z 8.13) that only enters the frame at wider
  // aspects - its contact-shadow ellipse was the one
  // added last round, under a bottle the camera does
  // not show, which is why the visible right bottle
  // still cast none. Both rightward bottles go, so
  // no aspect brings the shadow problem back; the
  // left bottle and glasses stay. Each is one cluster
  // in a merged mesh (the other clusters sit further
  // down the counter and on the back shelf), so the
  // nodes cannot just be hidden: their triangles are
  // cut from duplicate meshes by world position.
  // Centres measured from the merged vertices; the
  // cut radius clears each bottle (footprint ~0.11)
  // and reaches no other cluster in its mesh.
  private static readonly Dictionary<string, Vector2> RightFrontBottles = new()
  {
    { "bottle_035", new Vector2(1.06f, 8.20f) },
    { "bottle_033", new Vector2(2.66f, 8.13f) }
  };

  private const float RightFrontBottleCutRadius = 0.15f;
  private const int SurfaceAttributeMask = 0x1FFF;

  private static void RemoveRightFrontBottles(Node3D bar)
  {
    int removed = 0;
    foreach (var node in bar.FindChildren("*", "MeshInstance3D", true, false))
    {
      if (!RightFrontBottles.TryGetValue(node.Name, out var bottleCentre))
      {
        continue;
      }

      var mi = (MeshInstance3D)node;
      var transform = bar.Transform * mi.Transform;
      var mesh = new ArrayMesh();
      for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
      {
        var arrays = mi.Mesh.SurfaceGetArrays(s);
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var kept = new List<int>(indices.Length);
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
          var centre = (transform * vertices[indices[i]]
            + transform * vertices[indices[i + 1]]
            + transform * vertices[indices[i + 2]]) / 3f;
          if (new Vector2(centre.X, centre.Z).DistanceTo(bottleCentre)
            <= RightFrontBottleCutRadius)
          {
            removed++;
          }
          else
          {
            kept.Add(indices[i]);
            kept.Add(indices[i + 1]);
            kept.Add(indices[i + 2]);
          }
        }

        arrays[(int)Mesh.ArrayType.Index] = kept.ToArray();
        // Source format masked to its attribute bits:
        // the compression/blend-shape bits above them do
        // not describe these decompressed arrays.
        var format = (Mesh.ArrayFormat)((int)(mi.Mesh as ArrayMesh)
          .SurfaceGetFormat(s) & SurfaceAttributeMask);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays,
          null, null, format);
        mesh.SurfaceSetMaterial(s, mi.Mesh.SurfaceGetMaterial(s));
      }

      mi.Mesh = mesh;
    }

    Dbg.Print($"Bar right front bottles removed: {removed} triangles");
  }

  // Left front-bottle contact shadow (owner,
  // 2026-12-27: the front bottles cast none). The
  // bottle sits in a merged mesh (bottle_034) and
  // does cast, but the pendant hangs directly over
  // the counter end, so its real shadow falls under
  // the bottle itself on a transparent counter top,
  // washed out by the shadowless fills. Soft ellipse
  // offset away from that pendant, like the visitor
  // leg contact shadows. Bottle centre measured from
  // the merged mesh vertices; counter top at y 1.19.
  // The right bottles and their ellipse are gone (above).
  private static readonly Vector2 BottleShadowSize = new(0.44f, 0.3f);
  private const float BottleShadowAlpha = 0.75f;
  private const float BottleShadowHeight = 1.205f;
  private static readonly Vector3 FrontBottleLeftShadow = new(0.05f, 0f, 8.42f);
  private const float FrontBottleLeftShadowYaw = 0.5f;

  private static void BuildBottleContactShadow(Node3D root)
  {
    ContactShadow(root, FrontBottleLeftShadow, BottleShadowSize, BottleShadowAlpha,
      FrontBottleLeftShadowYaw, BottleShadowHeight);
  }

}
