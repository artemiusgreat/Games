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
  private const float NpcFallSeconds = 1.1f;
  private const float MuzzleHeight = 1.45f;
  private const float MuzzleForward = 0.55f;
  // Final holder heights on the floor: the old fall
  // rotated about the seat origin and dropped the
  // holder to y -0.18, so the body lay mostly under
  // the floor (owner, 2027-01-02). These put the
  // lowest body point just on the floorboards.
  private const float VisitorFallY = 0.45f;
  private const float BartenderFallY = 0.28f;
  private const float FallShift = 0.55f;

  private void BuildGun()
  {
    if (this.Player.GunMount == null)
    {
      Dbg.Print("BARGAME gun: no hand mount");
      return;
    }
    var scene = GD.Load<PackedScene>(Paths.HandgunModel);
    this.Gun = scene.Instantiate<Node3D>();
    // Grip orientation (owner, 2027-01-02: handgun
    // twisted, pointing sideways). The pistol model
    // points its barrel along +X with +Y up; in the
    // aim pose the hand bone's local Y points forward
    // and its Z up-left, measured from the rig. This
    // basis maps barrel to hand-forward and pistol-up
    // to world-up, so the gun sits in the fist pointing
    // where the arm points.
    var gunBasis = new Basis(
      new Vector3(0.10f, 0.995f, 0.01f) * GunScale,
      new Vector3(-0.66f, 0.06f, 0.75f) * GunScale,
      new Vector3(0.75f, -0.08f, 0.66f) * GunScale);
    this.Gun.Transform = new Transform3D(gunBasis, new Vector3(0f, 0.03f, -0.01f));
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
    var dir = -this.Cam.GlobalTransform.Basis.Z;
    // The shot starts at the muzzle, not the camera
    // (owner, 2027-01-02: shot at the window killed the
    // woman behind him). From the camera, an NPC between
    // camera and player - behind the player - sat on the
    // crosshair line and took the hit. From the muzzle,
    // only NPCs in front of the player can be hit, and
    // walls/furniture block the ray.
    var from = this.Player.Position + Vector3.Up * MuzzleHeight + dir * MuzzleForward;
    this.FlashT = FlashSeconds;
    this.MuzzleFlash.Position = from;
    this.MuzzleFlash.LightEnergy = 5f;
    this.GunShot.Play();
    float blockT = BarPlayer.ShotBlockDistance(from, dir);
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
      if ((centre - this.Player.Position).Dot(dir) < 0.4f)
      {
        continue;
      }
      float t = (centre - from).Dot(dir);
      if (t < 0.2f || t > hitT || t > blockT)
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
    float endT = hit >= 0 ? hitT : Mathf.Min(blockT, 18f);
    this.ShowTracer(from, from + dir * endT);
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

  // Death fall (owner, 2027-01-02: unnatural, woman
  // falling through the floor). Seated visitors slump
  // sideways off the stool away from the counter; the
  // bartender falls backward. Rotation is a quaternion
  // slerp in holder-local space, the holder arcs down
  // to a floor height where the body rests on the
  // boards, with a small settle at the end.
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
      var axis = npc.FallSide ? Vector3.Back : Vector3.Right;
      float angle = (npc.FallSide ? 1.35f : -1.45f) * ease;
      npc.Holder.Quaternion = npc.BaseQuat * new Quaternion(axis, angle);
      var shiftDir = npc.BaseQuat * (npc.FallSide ? Vector3.Left : Vector3.Forward);
      shiftDir.Y = 0f;
      float finalY = npc.FallSide ? VisitorFallY : BartenderFallY;
      float bounce = t > 0.85f ? Mathf.Sin((t - 0.85f) / 0.15f * Mathf.Pi) * 0.015f : 0f;
      var pos = npc.BasePos + shiftDir.Normalized() * FallShift * ease * ease;
      pos.Y = Mathf.Lerp(npc.BasePos.Y, finalY, ease) + Mathf.Sin(t * Mathf.Pi) * 0.04f + bounce;
      npc.Holder.Position = pos;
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
