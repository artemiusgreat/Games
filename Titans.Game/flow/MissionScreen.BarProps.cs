using Godot;

namespace Titans;

// Bar contact shadows and window frame (owner,
// 2026-12-26/27), split from MissionScreen.Diorama.cs
// for the 500-line file cap. Soft radial ellipses
// ground figures and front bottles where the nine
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

  // Front-bottle contact shadows (owner, 2026-12-27:
  // the two front bottles still cast none). The
  // bottles sit in merged meshes (bottle_033/034) and
  // do cast, but the pendant hangs directly over the
  // counter end between them, so their real shadows
  // fall under the bottles themselves on a transparent
  // counter top, washed out by the shadowless fills.
  // Soft ellipses offset away from that pendant, like
  // the visitor leg contact shadows. Bottle centres
  // measured from the merged mesh vertices; counter
  // top at y 1.19.
  private static readonly Vector2 BottleShadowSize = new(0.44f, 0.3f);
  private const float BottleShadowAlpha = 0.75f;
  private const float BottleShadowHeight = 1.205f;
  private static readonly Vector3 FrontBottleLeftShadow = new(0.05f, 0f, 8.42f);
  private static readonly Vector3 FrontBottleRightShadow = new(2.77f, 0f, 8.14f);
  private const float FrontBottleLeftShadowYaw = 0.5f;
  private const float FrontBottleRightShadowYaw = -0.5f;

  private static void BuildBottleContactShadows(Node3D root)
  {
    ContactShadow(root, FrontBottleLeftShadow, BottleShadowSize, BottleShadowAlpha,
      FrontBottleLeftShadowYaw, BottleShadowHeight);
    ContactShadow(root, FrontBottleRightShadow, BottleShadowSize, BottleShadowAlpha,
      FrontBottleRightShadowYaw, BottleShadowHeight);
  }

}
