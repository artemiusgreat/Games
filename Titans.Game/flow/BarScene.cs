using Godot;
using System.Collections.Generic;

namespace Titans;

// The walkable outpost bar room (owner, 2027-01-01):
// the Baranco bar, its lighting and its people, built
// once here and hosted by the bar sub-game overlay.
// Builder pattern: BarGame hosts the viewport, camera
// and player; this node builds the room and exposes
// the NPC holders for interaction. Extracted from the
// mission selector diorama when the selector switched
// to the outpost map.
public partial class BarScene : Node3D
{
  public Node3D Bartender { get; private set; }
  public List<Node3D> Visitors { get; } = new();
  public MeshInstance3D Holo { get; private set; }

  // The Baranco bar model (owner, 2026-12-17): room
  // centre sits at z = -24.4 in model space, so the
  // instance shifts +24.4 to centre it on the origin.
  private static readonly Vector3 BarModelOffset = new(0f, 0f, 24.4f);
  private static readonly Vector3 HoloPosition = new(1.5f, 2.6f, -8.5f);
  // Futuristic v2 pendant lamps at the model's lamp
  // positions (model z + BarModelOffset), alternating the
  // two neon colours; fills from the v2 scene.
  private static readonly Vector3[] PendantPositions =
  {
        new(-0.6f, 2.5f, 6.8f), new(-0.6f, 2.5f, 4.8f),
        new(-0.6f, 2.5f, 2.8f), new(-0.6f, 2.5f, 0.8f),
        new(1.4f, 2.5f, -0.9f), new(1.4f, 2.5f, 8.3f)
    };
  // Inside the room, below the 4.0 ceiling plane: at the
  // v2 scene's 4.2 the fill shone through the ceiling,
  // which worked only while it cast no shadow - with
  // shadows on (2026-12-26) the ceiling blocked it
  // entirely and the floor pools halved in brightness.
  private static readonly Vector3 CeilingFillPosition = new(0.3f, 3.6f, 0f);
  private static readonly Vector3 SeatingFillPosition = new(-4.0f, 3.2f, 6.4f);
  private static readonly Vector3 ProbePosition = new(0.3f, 2.2f, 0f);
  // Diorama camera inside the bar's south end, looking
  // down the counter (owner's model, 2026-12-17).
  public static readonly Vector3 CameraStartPosition = new(-2.5f, 2.2f, 11.5f);
  public static readonly Vector3 CameraStartTarget = new(0.5f, 1.1f, -6.0f);
  // Bar characters (owner, 2026-12-26): Tripo models
  // replace the People.zip patrons. The standing
  // bartender is always visible behind the counter; the
  // two visitors sit on the bar chairs, one per contract
  // shown. The visitors' own FBX stools are removed at
  // export and each mesh is translated so its seat
  // centre is the origin, so a holder placed on a bar
  // chair centre seats the hips on that chair at any
  // yaw. Models are normalised to height 1 seated, so
  // visitor scale is picked by head/torso size against
  // the standing bartender (2.4), not by matching the
  // high bar seat: at 1.7/1.95 seated heads sit below
  // his standing head (owner, 2026-12-27) and
  // the feet dangle above the floor instead of dipping.
  // The woman went 1.8 -> 1.55 -> 1.7 the same day: at
  // 1.8 her 90-degree shins read as reaching the floor,
  // 1.55 was too much; at the owner's 1.7 her shins are
  // bent back at the knees in the export (46 degrees,
  // knee angle well under 90 like the man's, spread leg
  // rolled inward), so the boots rest on the chair's
  // lower footrest platform (top 0.479) instead of
  // floating in the air (owner, 2026-12-27).
  // into it. Holder height is seat top minus the
  // model's measured hip-contact height times scale.
  // Yaws turn the visitors' faces toward the diorama
  // camera at (-2.5, 2.2, 11.5).
  private const float PatronStoolSeatTop = 0.882f;
  // NPCs the same size as the player (owner,
  // 2027-01-02): bartender standing at the player's
  // 1.8, seated visitors at 1.5 - their models are
  // normalised to seated height, so 1.5 seated reads
  // as the same body size as 1.8 standing.
  private const float BartenderScale = 1.8f;
  private static readonly Vector3 BartenderPosition = new(0.35f, 0f, 3.9f);
  private const float BartenderYaw = -1.2f;
  // Visitors lean on the counter (owner, 2027-01-02:
  // elbows floating above the bar stand). The static
  // seated meshes cannot bend an arm, so the holders
  // sit closer to the counter (edge x -0.83, top
  // y 1.19), drop a little into the seat and roll
  // toward the counter until the counter-side forearm
  // rests on the top instead of hovering short of it.
  private const float VisitorCounterLean = -0.14f;
  private const float VisitorSeatSink = 0.05f;
  private const float VisitorWomanScale = 1.5f;
  private const float VisitorWomanSeatContact = 0.34f;
  private static readonly Vector3 VisitorWomanPosition =
    new(-1.27f, PatronStoolSeatTop - VisitorWomanSeatContact * VisitorWomanScale - VisitorSeatSink, 5.9f);
  private const float VisitorWomanYaw = -0.4f;
  private const float VisitorManScale = 1.5f;
  private const float VisitorManSeatContact = 0.32f;
  private static readonly Vector3 VisitorManPosition =
    new(-1.27f, PatronStoolSeatTop - VisitorManSeatContact * VisitorManScale - VisitorSeatSink, 1.9f);
  private const float VisitorManYaw = -0.1f;
  private static readonly Vector3 WindowFixtureLightPosition = new(-4.7f, 3.45f, 4.6f);
  private static readonly Color WindowFixtureLightColor = new(1f, 0.95f, 0.88f);
  private const float WindowFixtureLightEnergy = 0.55f;
  private const float WindowFixtureLightRange = 3.2f;
  private const float WindowFixtureLightAttenuation = 1.2f;
  private static readonly Vector3 FaceFillPosition = new(-3.4f, 2.6f, 9.5f);
  private static readonly Vector3 FaceFillTarget = new(-1.5f, 1.7f, 5.9f);
  private static readonly Color FaceFillColor = new(1f, 0.9f, 0.8f);
  private const float FaceFillEnergy = 4.5f;
  private const float FaceFillRange = 10.0f;
  private const float FaceFillAttenuation = 1.1f;
  private const float FaceFillAngle = 25.0f;
  private const float FaceFillPenumbra = 0.6f;


  private static Node3D Patron(Node3D root, Vector3 pos, string modelPath, float yaw, float scale, float lean = 0f)
  {
    var holder = new Node3D { Position = pos, Rotation = new Vector3(0f, yaw, lean), Scale = Vector3.One * scale };
    root.AddChild(holder);
    var scene = GD.Load<PackedScene>(modelPath);
    var model = scene.Instantiate<Node3D>();
    holder.AddChild(model);
    // Cast explicitly (owner, 2026-12-27: legs without
    // visible shadows) - do not rely on the GLB import
    // default surviving a re-export.
    foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
    {
      ((MeshInstance3D)node).CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
    }

    return holder;
  }
}
