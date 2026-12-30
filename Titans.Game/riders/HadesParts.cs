using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Hades: breakable-part layout - which meshes form which
// part and the per-part HP. One file per rider (owner,
// 2026-11-27), structured like the maps; RiderParts keeps
// only the shared part machinery and calls this through
// the RiderLayouts factory.
public static class HadesParts
{
  public static void Build(RiderParts parts, Dictionary<string, MeshInstance3D> byName)
  {
    // Updated Hades.blend (owner, 2026-12-29): the chest
    // cannon group moved outside the torso - Chest_Cannon
    // plus tripo_part_50 (formerly a Torso child) is its
    // own breakable Gun part, no slot; everything else
    // stays as is. The chest cannon pair is renamed
    // Left/Right_Chest_Launcher in the blend, same
    // geometry and GunL/GunR slots. Earlier: new pelvis
    // shape with Camo material reference (the blend carries
    // no Cover material, so all plates wear the Dragons
    // camo as referenced); two new Bone sphere joints
    // (Sphere_001/Sphere_002) are children of the Pelvis
    // group and ride the pelvis bone in Torso, replacing
    // Cylinder_001 and tripo_part_80. Cylinder lost its
    // Pelvis parent in the blend and is claimed explicitly
    // on the pelvis bone. The earlier grouping fix stands:
    // tripo_part_110_001 sits in LegR on knee_R. Moving
    // parts and Mixamo rig unchanged. No carving: only
    // existing groups fall off.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName, "Cylinder", "Pelvis", "Sphere_001", "Sphere_002", "Torso", "tripo_part_111",
      "tripo_part_124", "tripo_part_13", "tripo_part_135", "tripo_part_138", "tripo_part_147", "tripo_part_159",
      "tripo_part_169", "tripo_part_171", "tripo_part_172", "tripo_part_190", "tripo_part_206", "tripo_part_208",
      "tripo_part_209", "tripo_part_210", "tripo_part_211", "tripo_part_216", "tripo_part_217", "tripo_part_218",
      "tripo_part_219", "tripo_part_223", "tripo_part_224", "tripo_part_225", "tripo_part_226", "tripo_part_227",
      "tripo_part_228", "tripo_part_229", "tripo_part_230", "tripo_part_231", "tripo_part_232", "tripo_part_236",
      "tripo_part_243", "tripo_part_244", "tripo_part_245", "tripo_part_246", "tripo_part_247", "tripo_part_248",
      "tripo_part_249", "tripo_part_35", "tripo_part_40", "tripo_part_40_001", "tripo_part_64",
      "tripo_part_9");
    parts.AddPart(PartId.PodL, "LEFT POD", 45f, byName, "Left_Shoulder", "tripo_part_142_002", "tripo_part_154_002",
      "tripo_part_197_002", "tripo_part_204_002", "tripo_part_24_001", "tripo_part_89_002");
    parts.AddPart(PartId.PodR, "RIGHT POD", 45f, byName, "Right_Shoulder", "tripo_part_142_001", "tripo_part_154_001",
      "tripo_part_197_001", "tripo_part_204_001", "tripo_part_24_002", "tripo_part_89_001");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName, "Head", "Windows");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 90f, byName, "Left_Cannon", "Left_Cannon_Barrel", "tripo_part_137_002",
      "tripo_part_78_002");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 90f, byName, "Right_Cannon", "Right_Cannon_Barrel", "tripo_part_137_001",
      "tripo_part_78_001");
    parts.AddPart(PartId.Gun, "CHEST CANNON", 35f, byName, "Chest_Cannon", "tripo_part_50");
    parts.AddPart(PartId.GunL, "LEFT CHEST CANNON", 35f, byName, "Left_Chest_Launcher", "tripo_part_45",
      "tripo_part_55", "tripo_part_57", "tripo_part_62");
    parts.AddPart(PartId.GunR, "RIGHT CHEST CANNON", 35f, byName, "Right_Chest_Launcher", "tripo_part_45_001",
      "tripo_part_55_001", "tripo_part_57_001", "tripo_part_62_001");
    parts.AddPart(PartId.LegL, "LEFT LEG", 90f, byName, "Left_Foot", "Left_Hip", "Left_Shin", "tripo_part_108",
      "tripo_part_110", "tripo_part_163", "tripo_part_175", "tripo_part_178", "tripo_part_179", "tripo_part_24",
      "tripo_part_26", "tripo_part_53", "tripo_part_66");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 90f, byName, "Right_Foot", "Right_Hip", "Right_Shin", "tripo_part_105",
      "tripo_part_106", "tripo_part_110_001", "tripo_part_161", "tripo_part_174", "tripo_part_176",
      "tripo_part_177", "tripo_part_23", "tripo_part_29", "tripo_part_51", "tripo_part_65");
  }
}
