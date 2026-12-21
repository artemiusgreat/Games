using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Demeter: breakable-part layout - which meshes form which
// part and the per-part HP. One file per rider (owner,
// 2026-11-27), structured like the maps; RiderParts keeps
// only the shared part machinery and calls this through
// the RiderLayouts factory.
public static class DemeterParts
{
  public static void Build(RiderParts parts, Dictionary<string, MeshInstance3D> byName)
  {
    // Updated Demeter.blend (2026-12-21 archive): same 55
    // meshes, groups and rig as the 2026-12-20 build; only the
    // material mapping changed. Torso, shoulders, hips and
    // shins are now Cover, head, launchers and toes Camo;
    // since 2026-12-21 both wear the Dragons Voronoi paint
    // (bright green sampled from this blend's camo, pale
    // mint lines on Cover) instead of the camo texture.
    // The mirrored
    // Missile_Launcher group splits by side into PodL/PodR and
    // the shin-joint mirrors into their legs (the .001 hip
    // cylinder bound to the hip bone). The armature object
    // sits at x=-11 in the file; the export puts it at the
    // origin. No carving.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName, "Back_Bolts", "Back_Plates", "Pelvis", "Pelvis_001",
      "Pelvis_002", "Side_Bolts", "Torso", "Torso_001", "Torso_002", "Torso_003", "Torso_004", "TorsoPin");
    parts.AddPart(PartId.PodL, "LEFT POD", 45f, byName, "Missile_Launcher_001_L", "Missile_Launcher_002_L",
      "Missile_Launcher_003_L", "Missile_Launcher_L");
    parts.AddPart(PartId.PodR, "RIGHT POD", 45f, byName, "Missile_Launcher_001_R", "Missile_Launcher_002_R",
      "Missile_Launcher_003_R", "Missile_Launcher_R");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName, "Beard", "Head", "Inner_Bottom_Cover", "Inner_Top_Cover", "Nose");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 95f, byName, "Elbow_R_002", "Elbow_R_003", "Left_Cannon", "Left_Shoulder");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 95f, byName, "Elbow_R", "Elbow_R_001", "Right_Cannon", "Right_Shoulder");
    parts.AddPart(PartId.LegL, "LEFT LEG", 95f, byName, "Left_Foot", "Left_Hip", "Left_Shin", "Left_Shin_001",
      "Left_Shin_002", "Left_Shin_Joint_001_L", "Left_Shin_Joint_L", "Right_Shin_Joint_001_L", "Right_Shin_Joint_L",
      "ToeBack1_L", "ToeBack2_L", "ToeFL1_L", "ToeFL2_L", "ToeFR1_L", "ToeFR2_L");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 95f, byName, "Left_Shin_Joint_001_R", "Left_Shin_Joint_R", "Right_Foot",
      "Right_Hip", "Right_Shin", "Right_Shin_001", "Right_Shin_002", "Right_Shin_Joint_001_R", "Right_Shin_Joint_R",
      "ToeBack1_R", "ToeBack2_R", "ToeFL1_R", "ToeFL2_R", "ToeFR1_R", "ToeFR2_R");
  }
}
