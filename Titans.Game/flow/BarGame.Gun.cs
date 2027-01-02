using Godot;
using Titans.Definitions;

namespace Titans;

// Handgun in the bar (owner, 2027-01-01): H pulls out
// a Poly Haven CC0 service pistol, left click fires
// from the camera centre, NPCs can be killed. A killed
// NPC falls and offers nothing; no reputation effect
// was specified, so none is applied (flagged pick).
public partial class BarGame : Control
{
  private Node3D Gun;
  private OmniLight3D MuzzleFlash;
  private MeshInstance3D Tracer;
  private float FlashT;
  private AudioStreamPlayer GunShot;

  private const float GunScale = 0.8f;
  private const float FlashSeconds = 0.06f;
  private const float NpcHitRadius = 0.55f;
  private const float NpcHitHeight = 1.35f;
  private const float NpcFallSeconds = 0.9f;

  private void BuildGun()
  {
    if (this.Player.GunMount == null)
    {
      Dbg.Print("BARGAME gun: no hand mount");
      return;
    }
    var scene = GD.Load<PackedScene>(Paths.HandgunModel);
    this.Gun = scene.Instantiate<Node3D>();
    this.Gun.Scale = Vector3.One * GunScale;
    this.Gun.Rotation = new Vector3(0f, -Mathf.Pi / 2f, 0f);
    this.Gun.Position = new Vector3(0.02f, 0.03f, -0.04f);
    foreach (var node in this.Gun.FindChildren("*", "Node3D", true, false))
    {
      string name = node.Name;
      if (name.EndsWith("_b", System.StringComparison.Ordinal)
        || name.Contains("magazine") || name.Contains("bullet"))
      {
        ((Node3D)node).Visible = false;
      }
      if (node is MeshInstance3D mi)
      {
        mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
      }
    }
    this.Gun.Visible = false;
    this.Player.GunMount.AddChild(this.Gun);
    this.MuzzleFlash = new OmniLight3D
    {
      LightColor = new Color(1f, 0.75f, 0.4f),
      LightEnergy = 0f,
      OmniRange = 6f,
      ShadowEnabled = false,
    };
    this.Scene.AddChild(this.MuzzleFlash);
    this.GunShot = new AudioStreamPlayer
    {
      Stream = GD.Load<AudioStream>(Paths.SfxHit),
      VolumeDb = -6f,
      ProcessMode = ProcessModeEnum.Always,
    };
    this.AddChild(this.GunShot);
    Dbg.Print("BARGAME gun built");
  }

  private void ToggleGun()
  {
    this.Player.GunDrawn = !this.Player.GunDrawn;
    if (this.Gun != null)
    {
      this.Gun.Visible = this.Player.GunDrawn;
    }
    Dbg.Print($"BARGAME gun drawn={this.Player.GunDrawn}");
  }

  private void Shoot()
  {
    if (!this.Player.GunDrawn)
    {
      return;
    }
    var from = this.Cam.GlobalPosition;
    var dir = -this.Cam.GlobalTransform.Basis.Z;
    this.FlashT = FlashSeconds;
    this.MuzzleFlash.Position = this.Player.Position + Vector3.Up * 1.45f + dir * 0.6f;
    this.MuzzleFlash.LightEnergy = 5f;
    this.GunShot.Play();
    // Nearest living NPC whose body sphere the shot
    // line passes through.
    int hit = -1;
    float hitT = float.MaxValue;
    for (int i = 0; i < this.Npcs.Count; i++)
    {
      var npc = this.Npcs[i];
      if (!npc.Alive)
      {
        continue;
      }
      var centre = npc.Holder.Position + Vector3.Up * NpcHitHeight;
      float t = (centre - from).Dot(dir);
      if (t < 0.5f || t > hitT)
      {
        continue;
      }
      float dist = (from + dir * t).DistanceTo(centre);
      if (dist < NpcHitRadius)
      {
        hit = i;
        hitT = t;
      }
    }
    var end = hit >= 0 ? from + dir * hitT : from + dir * 18f;
    this.ShowTracer(this.MuzzleFlash.Position, end);
    if (hit >= 0)
    {
      this.KillNpc(hit);
    }
    Dbg.Print($"BARGAME shot hit={hit}");
  }

  private void KillNpc(int index)
  {
    var npc = this.Npcs[index];
    npc.Alive = false;
    // Fall animation starts; StepNpcFalls eases the
    // body backward off the stool onto the floor
    // (owner, 2027-01-02: fall more naturally).
    npc.FallT = 0f;
    if (this.PopupNpc == index)
    {
      this.ClosePopup();
    }
    Dbg.Print($"BARGAME npc killed {npc.Name}");
  }

  private void ShowTracer(Vector3 from, Vector3 to)
  {
    if (this.Tracer != null && IsInstanceValid(this.Tracer))
    {
      this.Tracer.QueueFree();
    }
    var mesh = new ImmediateMesh();
    mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
    mesh.SurfaceAddVertex(from);
    mesh.SurfaceAddVertex(to);
    mesh.SurfaceEnd();
    this.Tracer = new MeshInstance3D
    {
      Mesh = mesh,
      MaterialOverride = new StandardMaterial3D
      {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color(1f, 0.85f, 0.5f),
      },
      CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };
    this.Scene.AddChild(this.Tracer);
  }

  // Eased fall: slow tip, fast drop, small settle
  // bounce at the floor.
  private void StepNpcFalls(float dt)
  {
    foreach (var npc in this.Npcs)
    {
      if (npc.FallT < 0f || npc.FallT >= 1f)
      {
        continue;
      }
      npc.FallT = Mathf.Min(1f, npc.FallT + dt / NpcFallSeconds);
      float t = npc.FallT;
      float ease = t * t * (3f - 2f * t);
      float bounce = t > 0.82f ? Mathf.Sin((t - 0.82f) / 0.18f * Mathf.Pi) * 0.04f : 0f;
      npc.Holder.Rotation = npc.BaseRot + new Vector3(-Mathf.Pi / 2f * ease, 0f, 0f);
      npc.Holder.Position = npc.BasePos + new Vector3(0f, -0.55f * ease + bounce, 0.35f * ease);
    }
  }

  // Called from _Process via StepGunFx in BarGame.
  private void StepGunFx(float dt)
  {
    if (this.FlashT > 0f)
    {
      this.FlashT -= dt;
      if (this.FlashT <= 0f)
      {
        this.MuzzleFlash.LightEnergy = 0f;
        if (this.Tracer != null && IsInstanceValid(this.Tracer))
        {
          this.Tracer.QueueFree();
          this.Tracer = null;
        }
      }
    }
  }
}
