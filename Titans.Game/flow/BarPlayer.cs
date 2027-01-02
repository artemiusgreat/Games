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
  public Node3D GunMount { get; private set; }

  private Skeleton3D Skeleton;
  private readonly Dictionary<string, int> Bones = new();
  private readonly Dictionary<int, Quaternion> Rest = new();
  private float WalkPhase;
  private float SpeedBlend;

  private const float PlayerScale = 1.8f;
  private const float WalkSpeed = 2.2f;
  private const float RunSpeed = 3.6f;
  private const float Radius = 0.32f;
  private const float WalkCycleRate = 7.0f;
  private const float LegSwing = 0.55f;
  private const float KneeBend = 0.7f;
  private const float ArmSwing = 0.4f;
  private const float ArmDown = 1.15f;
  private const float IdleBob = 0.012f;
  private const float WalkBob = 0.035f;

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
  };
  private static readonly Vector3[] StoolCentres =
  {
    new(-1.5f, 0f, 5.9f), new(-1.5f, 0f, 1.9f),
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
    this.WalkPhase += delta * WalkCycleRate * this.SpeedBlend;
    float swing = Mathf.Sin(this.WalkPhase) * this.SpeedBlend;
    float bob = Mathf.Abs(Mathf.Sin(this.WalkPhase)) * WalkBob * this.SpeedBlend
      + Mathf.Sin(Time.GetTicksMsec() * 0.0016f) * IdleBob;
    this.Rotate("Hips", Vector3.Right, 0f);
    int hips = this.Bone("Hips");
    if (hips >= 0)
    {
      var rest = this.Skeleton.GetBoneRest(hips);
      this.Skeleton.SetBonePosePosition(hips, rest.Origin + new Vector3(0f, bob / PlayerScale, 0f));
    }
    this.Rotate("LeftUpLeg", Vector3.Right, swing * LegSwing);
    this.Rotate("RightUpLeg", Vector3.Right, -swing * LegSwing);
    this.Rotate("LeftLeg", Vector3.Right, Mathf.Max(0f, -Mathf.Cos(this.WalkPhase)) * KneeBend * this.SpeedBlend);
    this.Rotate("RightLeg", Vector3.Right, Mathf.Max(0f, Mathf.Cos(this.WalkPhase)) * KneeBend * this.SpeedBlend);
    this.Rotate("LeftArm", Vector3.Right, -ArmDown);
    this.Rotate("LeftArm", Vector3.Right, -swing * ArmSwing);
    if (this.GunDrawn)
    {
      // Right arm forward, level: aim pose.
      this.Rotate("RightArm", Vector3.Back, -ArmDown * 0.15f);
      this.Rotate("RightArm", Vector3.Right, -1.35f);
      this.Rotate("RightForeArm", Vector3.Right, -0.12f);
    }
    else
    {
      this.Rotate("RightArm", Vector3.Back, -ArmDown);
      this.Rotate("RightArm", Vector3.Right, swing * ArmSwing);
      this.Rotate("RightForeArm", Vector3.Right, -0.15f);
    }
    this.Rotate("LeftForeArm", Vector3.Right, -0.2f - Mathf.Abs(swing) * 0.2f);
    this.Rotate("Spine", Vector3.Right, 0.05f * this.SpeedBlend);
    this.FlushPose();
  }

  // WASD in camera space; the soldier turns to face his
  // movement, or the camera yaw while the gun is drawn.
  public void Step(float delta, float cameraYaw, bool popupOpen)
  {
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
    this.Rotation = new Vector3(0f, this.Yaw, 0f);
    this.Pose(delta);
  }

  private static Vector3 PushOut(Vector3 p)
  {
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
