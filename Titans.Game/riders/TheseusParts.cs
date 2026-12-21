using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Theseus: breakable-part layout - which meshes form which
// part and the per-part HP. One file per rider (owner,
// 2026-11-27), structured like the maps; RiderParts keeps
// only the shared part machinery and calls this through
// the RiderLayouts factory.
public static class TheseusParts
{
  public static void Build(RiderParts parts, Dictionary<string, MeshInstance3D> byName)
  {
    // Grouped replacement from the owner's Theseus.blend
    // (2026-12-20 archive): the torso carve is gone - every
    // upper-body group hangs under Torso in the file and is
    // claimed by its own name here: shoulder cannons are
    // PodL/PodR, chest cannons GunL/GunR, Cabin the head,
    // arm cannons with their shoulders the arms (the
    // shin-joint mirrors split into their legs). Hounds
    // off-white/orange paint: this blend has no Cover
    // material, so no surface carries the orange lines and
    // Camo wears the plain off-white (owner item 5: only
    // Cover can have lines). No carving.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName, "Chest_Plate", "Chest_Vents", "Large_Turbines", "Pelvis",
      "Pelvis_001", "Pelvis_002", "Shoulder_Vents", "Side_Vents", "Top_Vent", "Torso", "TorsoPin", "Turbines");
    parts.AddPart(PartId.PodL, "LEFT POD", 45f, byName, "Left_Shoulder_Cannon");
    parts.AddPart(PartId.PodR, "RIGHT POD", 45f, byName, "Right_Shoulder_Cannon");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName, "Cabin");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 95f, byName, "Left_Cannon", "Left_Shoulder", "Left_Shoulder_Joint",
      "Left_Shoulder_Joint_001");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 95f, byName, "Right_Cannon", "Right_Shoulder", "Right_Shoulder_Joint",
      "Right_Shoulder_Joint_001");
    parts.AddPart(PartId.GunL, "LEFT CHEST CANNON", 35f, byName, "Left_Chest_Cannon");
    parts.AddPart(PartId.GunR, "RIGHT CHEST CANNON", 35f, byName, "Right_Chest_Cannon");
    parts.AddPart(PartId.LegL, "LEFT LEG", 95f, byName, "Left_Foot", "Left_Hip", "Left_Shin", "Left_Shin_001",
      "Left_Shin_002", "Left_Shin_Joint_001_L", "Left_Shin_Joint_L", "Right_Shin_Joint_001_L", "Right_Shin_Joint_L",
      "ToeBack1_L", "ToeBack2_L", "ToeFL1_L", "ToeFL2_L", "ToeFR1_L", "ToeFR2_L");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 95f, byName, "Left_Shin_Joint_001_R", "Left_Shin_Joint_R", "Right_Foot",
      "Right_Hip", "Right_Shin", "Right_Shin_001", "Right_Shin_002", "Right_Shin_Joint_001_R", "Right_Shin_Joint_R",
      "ToeBack1_R", "ToeBack2_R", "ToeFL1_R", "ToeFL2_R", "ToeFR1_R", "ToeFR2_R");
  }
}
