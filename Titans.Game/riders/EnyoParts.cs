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
    // Grouped replacement from the owner's Enyo.blend
    // (2026-12-20 archive): the torso carve is gone - pods,
    // chest cannons and head are their own CTRL+P groups.
    // The pod and chest-cannon groups are single mirrored
    // meshes in the file; the export bakes the mirror and
    // splits each pair by side so PodL/PodR and GunL/GunR
    // break separately (the shin-joint mirrors split the
    // same way into their legs). Cabin is the head. Harpies
    // red camo as authored, baked to a composite texture.
    // No carving: only existing groups fall off.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName, "Pelvis", "Pelvis_001", "Pelvis_002", "Torso", "TorsoPin");
    parts.AddPart(PartId.PodL, "LEFT POD", 45f, byName, "Left_Pod_001_L", "Left_Pod_L");
    parts.AddPart(PartId.PodR, "RIGHT POD", 45f, byName, "Left_Pod_001_R", "Left_Pod_R");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName, "Cabin");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 90f, byName, "Elbow_L", "Left_Cannon", "Left_Shoulder", "ShoulderPad_L",
      "UpperArm_L", "WeaponERPPC_L");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 90f, byName, "Elbow_R", "Right_Cannon", "Right_Shoulder", "ShoulderPad_R",
      "UpperArm_R", "WeaponERPPC_R");
    parts.AddPart(PartId.GunL, "LEFT CHEST CANNON", 35f, byName, "Right_Chest_Cannon_L");
    parts.AddPart(PartId.GunR, "RIGHT CHEST CANNON", 35f, byName, "Right_Chest_Cannon_R");
    parts.AddPart(PartId.LegL, "LEFT LEG", 90f, byName, "Left_Foot", "Left_Hip", "Left_Shin", "Left_Shin_001",
      "Left_Shin_002", "Left_Shin_Joint_001_L", "Left_Shin_Joint_L", "Right_Shin_Joint_001_L", "Right_Shin_Joint_L",
      "ToeBack1_L", "ToeBack2_L", "ToeFL1_L", "ToeFL2_L", "ToeFR1_L", "ToeFR2_L");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 90f, byName, "Left_Shin_Joint_001_R", "Left_Shin_Joint_R", "Right_Foot",
      "Right_Hip", "Right_Shin", "Right_Shin_001", "Right_Shin_002", "Right_Shin_Joint_001_R", "Right_Shin_Joint_R",
      "ToeBack1_R", "ToeBack2_R", "ToeFL1_R", "ToeFL2_R", "ToeFR1_R", "ToeFR2_R");
  }
}
