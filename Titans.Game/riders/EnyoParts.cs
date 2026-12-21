using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Enyo: breakable-part layout - which meshes form which
// part and the per-part HP. One file per rider (owner,
// 2026-11-27), structured like the maps; RiderParts keeps
// only the shared part machinery and calls this through
// the RiderLayouts factory.
public static class EnyoParts
{
  public static void Build(RiderParts parts, Dictionary<string, MeshInstance3D> byName)
  {
    // Updated Enyo.blend (2026-12-21 archive): the pod group
    // gained Left_Pod.002 (Weapon) and the torso Back_Plates
    // (Bone), Left_Pod and Torso reshaped; the pod and
    // chest-cannon groups are single mirrored meshes, baked
    // and split by side so PodL/PodR and GunL/GunR break
    // separately (shin-joint mirrors split into their legs,
    // the .001 hip cylinder bound to the hip bone). Cabin is
    // the head. Torso, shoulders, upper arms, hips and shins
    // are now Cover, pods and toes Camo; since 2026-12-21
    // both wear the Harpies Voronoi paint (bright red
    // sampled from this blend's camo, white lines on Cover)
    // instead of the authored camo texture. No carving.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName, "Back_Plates", "Pelvis", "Pelvis_001", "Pelvis_002", "Torso",
      "TorsoPin");
    parts.AddPart(PartId.PodL, "LEFT POD", 45f, byName, "Left_Pod_001_L", "Left_Pod_002_L", "Left_Pod_L");
    parts.AddPart(PartId.PodR, "RIGHT POD", 45f, byName, "Left_Pod_001_R", "Left_Pod_002_R", "Left_Pod_R");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName, "Cabin");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 90f, byName, "Elbow_L", "Left_Cannon", "Left_Shoulder", "ShoulderPad_L",
      "UpperArm_L", "WeaponERPPC_L");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 90f, byName, "Elbow_R", "Right_Cannon", "Right_Shoulder", "ShoulderPad_R",
      "UpperArm_R", "WeaponERPPC_R");
    parts.AddPart(PartId.GunL, "LEFT CHEST CANNON", 35f, byName, "Right_Chest_Cannon_L");
    parts.AddPart(PartId.GunR, "RIGHT CHEST CANNON", 35f, byName, "Right_Chest_Cannon_R");
    parts.AddPart(PartId.LegL, "LEFT LEG", 90f, byName, "Left_Foot", "Left_Hip", "Left_Shin", "Left_Shin_001",
      "Left_Shin_002", "Left_Shin_Joint_001_L", "Left_Shin_Joint_L", "ToeBack1_L", "ToeBack2_L", "ToeFL1_L",
      "ToeFL2_L", "ToeFR1_L", "ToeFR2_L");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 90f, byName, "Right_Foot", "Right_Hip", "Right_Shin", "Right_Shin_001",
      "Right_Shin_002", "Right_Shin_Joint_001_R", "Right_Shin_Joint_R", "ToeBack1_R", "ToeBack2_R", "ToeFL1_R",
      "ToeFL2_R", "ToeFR1_R", "ToeFR2_R");
  }
}
