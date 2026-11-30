using Godot;
using System;
using System.Collections.Generic;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// The Rider scene root (owner's step-3 tree, 2026-11-28):
// a CharacterBody3D shell that composes one rider - the
// StateMachine node hosting the Core locomotion machine,
// the Model (the RiderWalker, gait and skeleton as today),
// and one WeaponMount per spec slot, hung on a
// BoneAttachment3D at the part's aim bone.
//
// Phase 2a scope, stated plainly: the shell owns COMPOSITION
// (machine, mounts, part registry). The walker's transform
// stays with the walker - the gait code reads and writes
// its own Position/Rotation/Scale in too many places to
// move transform ownership in the same step; that moves
// when the gait becomes a component. The body never calls
// MoveAndSlide (owner's decision: procedural gait over the
// analytic heightfield, no physics locomotion) and carries
// no collision shape yet - presence queries do not exist
// today, and a shape parented here would sit at the world
// origin while the walker moves, which is worse than none.
public partial class RiderNode : CharacterBody3D
{
  private readonly Dictionary<PartId, Marker3D> Mounts = new();

  public RiderNode()
  {
    this.Machine = null;
    this.Walker = null;
    this.Parts = null;
  }

  // The Core locomotion machine for this rider. Its fly
  // guard reads the walker's live JumpJets flag (the
  // loadout applies it after construction).
  public LocomotionMachine Machine { get; private set; }

  public RiderWalker Walker { get; private set; }

  public RiderParts Parts { get; private set; }

  // Called by the construction seam (BuildRider) once the
  // walker exists and is inside this node: builds the
  // StateMachine shell (one child node per state - pure
  // composition shells in this phase; the transition rules
  // live in the Core machine) and the machine itself.
  public void InitShell(RiderWalker walker)
  {
    this.Walker = walker;
    this.Machine = new LocomotionMachine(this.CanFly);
    var machineNode = new Node { Name = "StateMachine" };
    this.AddChild(machineNode);
    var states = Enum.GetNames<LocomotionState>();
    for (int i = 0; i < states.Length; i++)
    {
      machineNode.AddChild(new Node { Name = states[i] });
    }
  }

  // Called by RiderParts at the end of its construction
  // (every rider build path constructs its parts exactly
  // once, so every rider gets its mounts exactly once):
  // one WeaponMount per distinct spec slot, on a
  // BoneAttachment3D at the part's aim bone. A part with
  // no slot in the spec gets no mount - the spec flag the
  // owner asked for.
  public void BuildMounts(RiderParts parts, RiderSpec spec)
  {
    this.Parts = parts;
    var skel = this.Walker.Skeleton;
    if (skel == null)
    {
      return;
    }

    var seen = new HashSet<PartId>();
    foreach (var slot in spec.Slots)
    {
      if (!seen.Add(slot.Id) || this.Mounts.ContainsKey(slot.Id))
      {
        continue;
      }

      int bone = parts.AimBone(slot.Id);
      if (bone < 0)
      {
        Dbg.Print($"MOUNT {spec.Id} {slot.Id}: no posed volume, mount skipped");
        continue;
      }

      var attach = new BoneAttachment3D { BoneName = skel.GetBoneName(bone), Name = $"{slot.Id}Attach" };
      skel.AddChild(attach);
      var mount = new Marker3D { Name = "WeaponMount", Position = parts.AimCenterB(slot.Id) };
      attach.AddChild(mount);
      this.Mounts[slot.Id] = mount;
      Dbg.Print($"MOUNT {spec.Id} {slot.Id}: bone={attach.BoneName}");
    }
  }

  public bool TryGetMount(PartId part, out Marker3D mount) => this.Mounts.TryGetValue(part, out mount);

  // World position of a part's mount, for verification
  // against the walker's own bone math.
  public Vector3 MountWorld(PartId part) => this.Mounts[part].GlobalPosition;

  private bool CanFly() => this.Walker.JumpJets;
}
