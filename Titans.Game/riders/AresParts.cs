using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Ares: breakable-part layout - which meshes form which
// part and the per-part HP. One file per rider (owner,
// 2026-11-27), structured like the maps; RiderParts keeps
// only the shared part machinery and calls this through
// the RiderLayouts factory.
public static class AresParts
{
  public static void Build(RiderParts parts, Dictionary<string, MeshInstance3D> byName)
  {
    // Updated Ares.blend (owner, 2026-12-29): the two
    // shoulder pod launchers are replaced by one chest
    // launcher (Left/Right_Chest_Launcher tubes, split
    // into PodL/PodR parts for five slots, owner
    // 2026-12-29, missiles leave from each tube) and the
    // two chest cannons by one central Chest_Cannon
    // (Gun part). Earlier: new pelvis
    // shape with Cover material reference, so the pelvis
    // carries the Scorpions Voronoi lines; two new Bone
    // sphere joints (Sphere_001/Sphere_002) are children of
    // the Pelvis group and ride the pelvis bone in Torso,
    // replacing Cylinder_001 and tripo_part_80. Cylinder
    // lost its Pelvis parent in the blend and is claimed
    // explicitly on the pelvis bone. Moving parts, Mixamo
    // rig and all other meshes unchanged. No carving: only
    // existing groups fall off, each rigidly bound to one
    // bone.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName, "Cube", "Cylinder", "Pelvis", "Sphere_001", "Sphere_002", "Torso",
      "tripo_part_0_001", "tripo_part_12", "tripo_part_13", "tripo_part_142", "tripo_part_145", "tripo_part_147",
      "tripo_part_148", "tripo_part_158", "tripo_part_167", "tripo_part_182", "tripo_part_183", "tripo_part_185",
      "tripo_part_186", "tripo_part_190", "tripo_part_210", "tripo_part_210_001", "tripo_part_211", "tripo_part_212",
      "tripo_part_35", "tripo_part_36", "tripo_part_37", "tripo_part_38", "tripo_part_41", "tripo_part_50",
      "tripo_part_69", "tripo_part_70", "tripo_part_71");
    parts.AddPart(PartId.PodL, "LEFT CHEST LAUNCHER", 45f, byName, "Left_Chest_Launcher",
      "tripo_part_45", "tripo_part_55", "tripo_part_57", "tripo_part_62");
    parts.AddPart(PartId.PodR, "RIGHT CHEST LAUNCHER", 45f, byName, "Right_Chest_Launcher",
      "tripo_part_45_001", "tripo_part_55_001", "tripo_part_57_001", "tripo_part_62_001");
    parts.AddPart(PartId.Gun, "CHEST CANNON", 35f, byName, "Chest_Cannon", "tripo_part_169", "tripo_part_50_001",
      "tripo_part_64");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName, "Head", "Sphere");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 90f, byName, "Left_Cannon", "Left_Shoulder", "Left_Shoulder_001",
      "tripo_part_131", "tripo_part_134_001", "tripo_part_135_001", "tripo_part_139", "tripo_part_15",
      "tripo_part_157", "tripo_part_16", "tripo_part_170", "tripo_part_173_001", "tripo_part_18_001",
      "tripo_part_184_001", "tripo_part_201", "tripo_part_220", "tripo_part_28", "tripo_part_33_001",
      "tripo_part_67_001", "tripo_part_76_001", "tripo_part_78", "tripo_part_81_001");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 90f, byName, "Right_Cannon", "Right_Shoulder", "tripo_part_1_002",
      "tripo_part_1_003", "tripo_part_138_001", "tripo_part_141_002", "tripo_part_17_001", "tripo_part_187_001",
      "tripo_part_193_001", "tripo_part_20_001", "tripo_part_22_001", "tripo_part_27_001", "tripo_part_3_002",
      "tripo_part_3_003", "tripo_part_42_002", "tripo_part_60_001", "tripo_part_61_001", "tripo_part_68_001",
      "tripo_part_72_001", "tripo_part_79_001");
    parts.AddPart(PartId.LegL, "LEFT LEG", 90f, byName, "Left_Foot", "Left_Hip", "Left_Shin", "tripo_part_108",
      "tripo_part_110", "tripo_part_163", "tripo_part_175", "tripo_part_178", "tripo_part_179", "tripo_part_24",
      "tripo_part_26", "tripo_part_53", "tripo_part_66");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 90f, byName, "Right_Foot", "Right_Hip", "Right_Shin", "tripo_part_105",
      "tripo_part_106", "tripo_part_161", "tripo_part_174", "tripo_part_176", "tripo_part_177", "tripo_part_23",
      "tripo_part_29", "tripo_part_51", "tripo_part_65");
  }
}
