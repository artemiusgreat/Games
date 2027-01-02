using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Third-person bar player (owner, 2027-01-01): her
// Soldier rig, procedurally animated - the archive has
// a Mixamo skeleton and no animation clips, so idle and
// walk are posed in code from the rest pose each frame.
// Movement and collision are analytic (circle push-out
// of hand-authored boxes), the house style; no physics
// body. State pattern would be overkill for two poses.
public partial class BarPlayer : Node3D
{
  public float Yaw { get; set; } = Mathf.Pi;
  public bool Moving { get; private set; }
  public bool GunDrawn { get; set; }
  // Camera aim pitch, positive looking up; the gun
  // arm follows it so the pistol points where the
  // crosshair points (owner, 2027-01-02).
  public float AimPitch { get; set; }
  public Node3D GunMount { get; private set; }

  private Skeleton3D Skeleton;
  private readonly Dictionary<string, int> Bones = new();
  private readonly Dictionary<int, Quaternion> Rest = new();
  private float WalkPhase;
  private float SpeedBlend;
  private float SpeedFactor = 1f;
  private float Roll;

  private const float PlayerScale = 1.8f;
  private const float WalkSpeed = 2.2f;
  private const float RunSpeed = 3.6f;
  private const float Radius = 0.32f;
  // Gait matched to walk speed: a full cycle covers
  // about 1.3 m at this swing, so phase rate is
  // 2*pi*speed/1.3 - feet plant instead of skating.
  // The old 0.55 rad swing split the legs 63 degrees
  // with stiff spread arms (owner, 2027-01-02: walks
  // like he pooped in his pants).
  private const float WalkCycleRate = 10.5f;
  private const float LegSwing = 0.38f;
  private const float KneeBend = 0.5f;
  private const float ArmSwing = 0.32f;
  private const float ArmDown = 1.25f;
  private const float RightArmNeutral = 0.25f;
  private const float GunArmRaise = 1.45f;
  private const float HipSway = 0.035f;

  // Room bounds and solid boxes (x min, x max, z min,
  // z max), hand-authored against the bar model: walls,
  // counter run, back bar. Picks, tuned by capture.
  private static readonly Vector4[] Solids =
  {
    new(-1.05f, 1.35f, -7.0f, 9.2f),   // counter + back bar block
    new(-5.3f, -4.6f, -11.5f, 11.8f),  // west wall / window side
    new(3.6f, 4.4f, -11.5f, 11.8f),    // east wall
    new(-5.3f, 4.4f, -12.2f, -11.2f),  // north end
    new(-5.3f, 4.4f, 11.8f, 12.6f),    // south end / entry
    // Furniture measured off the bar model (owner,
    // 2027-01-02: no walking through walls, tables or
    // furniture - crates, fridge, plants, booths).
    new(2.19f, 2.99f, 3.22f, 4.22f),   // fridge behind counter
    new(1.40f, 2.96f, 10.0f, 11.78f),  // south-east crates
    new(1.99f, 3.03f, 9.22f, 10.23f),  // south-east plant
    new(-2.35f, 2.95f, 11.9f, 12.5f),  // south crates / paintings
    new(-6.10f, -4.92f, 11.51f, 12.69f), // south-west plant
    new(-5.61f, -4.60f, 5.45f, 6.49f), // west plant
    new(-5.57f, -4.67f, 2.75f, 3.64f), // west plant
  };
  // Hard room bounds inside the walls, so no step or
  // push-out resolution can leave the room through a
  // wall or painting.
  private static readonly Vector4 RoomBounds = new(-4.28f, 3.28f, -10.88f, 11.48f);
  private static readonly Vector3[] StoolCentres =
  {
    new(-1.5f, 0f, 7.9f), new(-1.5f, 0f, 5.9f), new(-1.5f, 0f, 3.9f),
    new(-1.5f, 0f, 1.9f), new(-1.5f, 0f, -0.1f),
  };
  private const float StoolRadius = 0.42f;

  public override void _Ready()
  {
    var scene = GD.Load<PackedScene>(Paths.SoldierPlayerModel);
    var model = scene.Instantiate<Node3D>();
    model.Scale = Vector3.One * PlayerScale;
    this.AddChild(model);
    foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
    {
      ((MeshInstance3D)node).CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
    }
    foreach (var node in model.FindChildren("*", "Skeleton3D", true, false))
    {
      this.Skeleton = (Skeleton3D)node;
    }
    if (this.Skeleton != null)
    {
      for (int i = 0; i < this.Skeleton.GetBoneCount(); i++)
      {
        string name = this.Skeleton.GetBoneName(i);
        this.Bones[name] = i;
        this.Rest[i] = this.Skeleton.GetBoneRest(i).Basis.GetRotationQuaternion();
      }
      Dbg.Print($"BARPLAYER bones={this.Skeleton.GetBoneCount()}");
      var attach = new BoneAttachment3D();
      int hand = this.Bone("RightHand");
      if (hand >= 0)
      {
        attach.BoneIdx = hand;
        this.Skeleton.AddChild(attach);
        this.GunMount = attach;
      }
    }
    this.Pose(0f);
  }

  private int Bone(string suffix)
  {
    foreach (var entry in this.Bones)
    {
      if (entry.Key.EndsWith(suffix, StringComparison.Ordinal))
      {
        return entry.Value;
      }
    }
    return -1;
  }

  private readonly Dictionary<int, Quaternion> PoseAccum = new();

  private void Rotate(string suffix, Vector3 axis, float angle)
  {
    int idx = this.Bone(suffix);
    if (idx < 0)
    {
      return;
    }
    var q = new Quaternion(axis.Normalized(), angle);
    this.PoseAccum[idx] = this.PoseAccum.TryGetValue(idx, out var cur) ? cur * q : q;
  }

  private void FlushPose()
  {
    foreach (var entry in this.PoseAccum)
    {
      this.Skeleton.SetBonePoseRotation(entry.Key, this.Rest[entry.Key] * entry.Value);
    }
    this.PoseAccum.Clear();
  }

  // Pose from rest: arms down (the rig rests in an
  // A-pose), walk swing when moving, gun arm raised
  // when the handgun is drawn.
  private void Pose(float delta)
  {
    if (this.Skeleton == null)
    {
      return;
    }
    this.WalkPhase += delta * WalkCycleRate * this.SpeedBlend * this.SpeedFactor;
    float swing = Mathf.Sin(this.WalkPhase) * this.SpeedBlend;
    // No bob (owner, 2027-01-02): the idle/walk bob read
    // as floating and breathing - feet stay grounded,
    // hips stay at rest height. A small hip roll sway
    // keeps the gait from reading as a stiff march.
    this.Roll = Mathf.Sin(this.WalkPhase) * HipSway * this.SpeedBlend;
    // Leg swing is about the bone-local back axis; the
    // right axis swung the legs sideways (owner report).
    this.Rotate("LeftUpLeg", Vector3.Back, swing * LegSwing);
    this.Rotate("RightUpLeg", Vector3.Back, -swing * LegSwing);
    this.Rotate("LeftLeg", Vector3.Back, -Mathf.Max(0f, -Mathf.Cos(this.WalkPhase)) * KneeBend * this.SpeedBlend);
    this.Rotate("RightLeg", Vector3.Back, Mathf.Max(0f, Mathf.Cos(this.WalkPhase)) * KneeBend * this.SpeedBlend);
    // Arms down (owner, 2027-01-02: arms unnaturally
    // spread). The rig rests in an A-pose with each arm
    // bone's local Y along the arm, so rotating about
    // local Up only twisted the arm around its own
    // length and never lowered it - that was the spread.
    // Local Right is the hinge that drops the arm to
    // the side; local Back then swings it fore/aft,
    // opposite the same-side leg.
    this.Rotate("LeftArm", Vector3.Right, -ArmDown);
    this.Rotate("LeftArm", Vector3.Back, -swing * ArmSwing);
    this.Rotate("LeftForeArm", Vector3.Right, -0.1f - Mathf.Abs(swing) * 0.15f);
    if (this.GunDrawn)
    {
      // Right arm forward and level, following the
      // camera pitch: local Back is the shoulder hinge
      // that raises the arm in front.
      this.Rotate("RightArm", Vector3.Back, -(GunArmRaise + this.AimPitch * 0.85f));
    }
    else
    {
      this.Rotate("RightArm", Vector3.Right, ArmDown);
      this.Rotate("RightArm", Vector3.Back, -RightArmNeutral + swing * ArmSwing);
    }
    this.Rotate("Spine", Vector3.Right, 0.05f * this.SpeedBlend);
    this.FlushPose();
  }

  // Harness: freeze a mid-stride walk pose for captures.
  private bool HarnessFrozen;

  public void HarnessWalkPose()
  {
    this.HarnessFrozen = true;
    this.SpeedBlend = 1f;
    this.WalkPhase = 1.1f;
    this.Pose(0f);
  }

  // WASD in camera space; the soldier turns to face his
  // movement, or the camera yaw while the gun is drawn.
  public void Step(float delta, float cameraYaw, bool popupOpen)
  {
    if (this.HarnessFrozen)
    {
      return;
    }
    var input = Vector2.Zero;
    if (!popupOpen)
    {
      if (Input.IsPhysicalKeyPressed(Key.W)) { input.Y -= 1f; }
      if (Input.IsPhysicalKeyPressed(Key.S)) { input.Y += 1f; }
      if (Input.IsPhysicalKeyPressed(Key.A)) { input.X -= 1f; }
      if (Input.IsPhysicalKeyPressed(Key.D)) { input.X += 1f; }
    }
    this.Moving = input.LengthSquared() > 0.01f;
    float target = this.Moving ? 1f : 0f;
    this.SpeedBlend = Mathf.MoveToward(this.SpeedBlend, target, delta * 6f);
    if (this.Moving)
    {
      float speed = Input.IsPhysicalKeyPressed(Key.Shift) ? RunSpeed : WalkSpeed;
      this.SpeedFactor = speed / WalkSpeed;
      var dir = new Vector3(input.X, 0f, input.Y).Normalized()
        .Rotated(Vector3.Up, cameraYaw);
      var next = this.Position + dir * speed * delta;
      next = PushOut(next);
      this.Position = next;
      float wantYaw = Mathf.Atan2(dir.X, dir.Z);
      this.Yaw = Mathf.LerpAngle(this.Yaw, wantYaw, Mathf.Min(1f, delta * 10f));
    }
    if (this.GunDrawn)
    {
      this.Yaw = Mathf.LerpAngle(this.Yaw, cameraYaw + Mathf.Pi, Mathf.Min(1f, delta * 12f));
    }
    this.Rotation = new Vector3(0f, this.Yaw, this.Roll);
    this.Pose(delta);
  }

  // Nearest wall/furniture distance along a shot ray
  // (owner, 2027-01-02: a shot at the window killed an
  // NPC behind the player). The movement solids double
  // as shot blockers; the counter block is waist high,
  // walls and furniture stand taller. Picks.
  private const float CounterBlockHeight = 1.19f;
  private const float SolidBlockHeight = 2.6f;
  private const float StoolBlockHeight = 0.88f;

  public static float ShotBlockDistance(Vector3 from, Vector3 dir)
  {
    float best = float.MaxValue;
    for (int i = 0; i < Solids.Length; i++)
    {
      var box = Solids[i];
      float height = i == 0 ? CounterBlockHeight : SolidBlockHeight;
      float t = RayBox(from, dir, new Vector3(box.X, 0f, box.Z), new Vector3(box.Y, height, box.W));
      if (t > 0.1f && t < best)
      {
        best = t;
      }
    }
    foreach (var stool in StoolCentres)
    {
      float t = RayBox(from, dir,
        new Vector3(stool.X - StoolRadius, 0f, stool.Z - StoolRadius),
        new Vector3(stool.X + StoolRadius, StoolBlockHeight, stool.Z + StoolRadius));
      if (t > 0.1f && t < best)
      {
        best = t;
      }
    }
    return best;
  }

  private static float RayBox(Vector3 from, Vector3 dir, Vector3 lo, Vector3 hi)
  {
    float tMin = 0f;
    float tMax = float.MaxValue;
    for (int axis = 0; axis < 3; axis++)
    {
      float o = axis switch { 0 => from.X, 1 => from.Y, _ => from.Z };
      float d = axis switch { 0 => dir.X, 1 => dir.Y, _ => dir.Z };
      float mn = axis switch { 0 => lo.X, 1 => lo.Y, _ => lo.Z };
      float mx = axis switch { 0 => hi.X, 1 => hi.Y, _ => hi.Z };
      if (Mathf.Abs(d) < 0.0001f)
      {
        if (o < mn || o > mx)
        {
          return -1f;
        }
        continue;
      }
      float t1 = (mn - o) / d;
      float t2 = (mx - o) / d;
      if (t1 > t2)
      {
        (t1, t2) = (t2, t1);
      }
      tMin = Mathf.Max(tMin, t1);
      tMax = Mathf.Min(tMax, t2);
      if (tMin > tMax)
      {
        return -1f;
      }
    }
    return tMin;
  }

  private static Vector3 PushOut(Vector3 p)
  {
    p.X = Mathf.Clamp(p.X, RoomBounds.X, RoomBounds.Y);
    p.Z = Mathf.Clamp(p.Z, RoomBounds.Z, RoomBounds.W);
    foreach (var box in Solids)
    {
      float cx = Mathf.Clamp(p.X, box.X, box.Y);
      float cz = Mathf.Clamp(p.Z, box.Z, box.W);
      float dx = p.X - cx;
      float dz = p.Z - cz;
      float d2 = dx * dx + dz * dz;
      if (d2 >= Radius * Radius)
      {
        continue;
      }
      if (d2 > 0.0001f)
      {
        float d = Mathf.Sqrt(d2);
        p.X = cx + dx / d * Radius;
        p.Z = cz + dz / d * Radius;
      }
      else
      {
        // Centre inside the box: leave by the nearest face.
        float left = p.X - box.X;
        float right = box.Y - p.X;
        float near = p.Z - box.Z;
        float far = box.W - p.Z;
        if (left <= right && left <= near && left <= far) { p.X = box.X - Radius; }
        else if (right <= near && right <= far) { p.X = box.Y + Radius; }
        else if (near <= far) { p.Z = box.Z - Radius; }
        else { p.Z = box.W + Radius; }
      }
    }
    foreach (var stool in StoolCentres)
    {
      var delta = new Vector2(p.X - stool.X, p.Z - stool.Z);
      float min = Radius + StoolRadius;
      if (delta.LengthSquared() < min * min && delta.LengthSquared() > 0.0001f)
      {
        delta = delta.Normalized() * min;
        p.X = stool.X + delta.X;
        p.Z = stool.Z + delta.Y;
      }
    }
    return p;
  }
}

