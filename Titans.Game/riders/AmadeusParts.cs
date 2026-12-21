using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Amadeus: breakable-part layout - which meshes form which
// part and the per-part HP. One file per rider (owner,
// 2026-11-27), structured like the maps; RiderParts keeps
// only the shared part machinery and calls this through
// the RiderLayouts factory.
public static class AmadeusParts
{
  public static void Build(RiderParts parts, Dictionary<string, MeshInstance3D> byName)
  {
    // Grouped replacement from the owner's Amadeus.blend
    // (2026-12-20 archive): 215 meshes (20 empty objects in
    // the file dropped) in CTRL+P groups on the file's own
    // 13-bone game rig. Two back pods, arm cannons, and a
    // chest cannon plus chest laser per side grouped as
    // GunL/GunR; the Cabin group is the head. Shadows
    // charcoal/gold dashed traces on Cover surfaces, plain
    // charcoal on Camo (RiderParts.Paint.cs). No carving:
    // only existing groups fall off, each rigidly bound to
    // one bone.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName, "Pelvis", "Torso", "Torso_001", "tripo_part_10",
      "tripo_part_103", "tripo_part_104", "tripo_part_106", "tripo_part_12", "tripo_part_124", "tripo_part_126",
      "tripo_part_141", "tripo_part_144", "tripo_part_147", "tripo_part_148", "tripo_part_169", "tripo_part_179",
      "tripo_part_180", "tripo_part_181", "tripo_part_185", "tripo_part_187", "tripo_part_191", "tripo_part_192",
      "tripo_part_193", "tripo_part_195", "tripo_part_213", "tripo_part_216", "tripo_part_217", "tripo_part_218",
      "tripo_part_219", "tripo_part_220", "tripo_part_221", "tripo_part_31", "tripo_part_32", "tripo_part_83_001",
      "tripo_part_83_002");
    parts.AddPart(PartId.PodL, "LEFT POD", 45f, byName, "Left_Pod", "Left_Pod_001", "Left_Pod_002",
      "tripo_part_118_001", "tripo_part_159_001", "tripo_part_170_001", "tripo_part_194_001", "tripo_part_202_001",
      "tripo_part_33_001", "tripo_part_34_001", "tripo_part_35_001", "tripo_part_36_001", "tripo_part_37_001",
      "tripo_part_38_001", "tripo_part_88_001");
    parts.AddPart(PartId.PodR, "RIGHT POD", 45f, byName, "Right_Pod", "Right_Pod_001", "Right_Pod_002",
      "tripo_part_118", "tripo_part_159", "tripo_part_170", "tripo_part_194", "tripo_part_202", "tripo_part_33",
      "tripo_part_34", "tripo_part_35", "tripo_part_36", "tripo_part_37", "tripo_part_38", "tripo_part_88");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName, "Cabin", "Cabin_Net", "tripo_part_155", "tripo_part_156",
      "tripo_part_71");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 90f, byName, "Left_Cannon", "Left_Shoulder", "tripo_part_102_001",
      "tripo_part_108", "tripo_part_128", "tripo_part_131", "tripo_part_134", "tripo_part_143", "tripo_part_174_001",
      "tripo_part_176", "tripo_part_183", "tripo_part_188", "tripo_part_2_003", "tripo_part_2_005", "tripo_part_205",
      "tripo_part_210", "tripo_part_215", "tripo_part_22_001", "tripo_part_224_001", "tripo_part_253_001",
      "tripo_part_51", "tripo_part_6", "tripo_part_60", "tripo_part_98");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 90f, byName, "Right_Cannon", "Right_Shoulder", "tripo_part_102_002",
      "tripo_part_108_001", "tripo_part_128_001", "tripo_part_131_001", "tripo_part_133", "tripo_part_143_001",
      "tripo_part_174_002", "tripo_part_176_001", "tripo_part_183_001", "tripo_part_188_001", "tripo_part_2_002",
      "tripo_part_2_004", "tripo_part_204", "tripo_part_210_001", "tripo_part_215_001", "tripo_part_22_002",
      "tripo_part_224_002", "tripo_part_253_002", "tripo_part_51_001", "tripo_part_6_001", "tripo_part_60_001",
      "tripo_part_98_001");
    parts.AddPart(PartId.GunL, "LEFT CHEST CANNON", 35f, byName, "Left_Chest_Cannon", "Left_Chest_Laser",
      "tripo_part_116", "tripo_part_142", "tripo_part_146", "tripo_part_178", "tripo_part_43", "tripo_part_44",
      "tripo_part_45", "tripo_part_93");
    parts.AddPart(PartId.GunR, "RIGHT CHEST CANNON", 35f, byName, "Right_Chest_Cannon", "Right_Chest_Laser",
      "tripo_part_116_001", "tripo_part_142_001", "tripo_part_146_001", "tripo_part_178_001", "tripo_part_43_001",
      "tripo_part_44_001", "tripo_part_45_001", "tripo_part_93_001");
    parts.AddPart(PartId.LegL, "LEFT LEG", 90f, byName, "Left_Foot", "Left_Hip", "Left_Shin", "tripo_part_0_004",
      "tripo_part_113_001", "tripo_part_123_001", "tripo_part_130_001", "tripo_part_136_001", "tripo_part_138_001",
      "tripo_part_14_001", "tripo_part_150_001", "tripo_part_151_001", "tripo_part_153_001", "tripo_part_167_001",
      "tripo_part_168_001", "tripo_part_17_001", "tripo_part_196_001", "tripo_part_200_001", "tripo_part_201_001",
      "tripo_part_212_001", "tripo_part_228_001", "tripo_part_239_001", "tripo_part_249_001", "tripo_part_26_001",
      "tripo_part_41_001", "tripo_part_42_001", "tripo_part_48_001", "tripo_part_5_004", "tripo_part_52_001",
      "tripo_part_55_001", "tripo_part_56_001", "tripo_part_58_001", "tripo_part_61_001", "tripo_part_62_001",
      "tripo_part_77_001", "tripo_part_80_001", "tripo_part_86_001", "tripo_part_96_001", "tripo_part_97_001");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 90f, byName, "Right_Foot", "Right_Hip", "Right_Shin", "tripo_part_0_002",
      "tripo_part_113_002", "tripo_part_123_002", "tripo_part_130_002", "tripo_part_136_002", "tripo_part_138_002",
      "tripo_part_14_002", "tripo_part_150_002", "tripo_part_151_002", "tripo_part_153_002", "tripo_part_167_002",
      "tripo_part_168_002", "tripo_part_17_002", "tripo_part_200_002", "tripo_part_201_002", "tripo_part_212_002",
      "tripo_part_228_002", "tripo_part_239_002", "tripo_part_249_002", "tripo_part_26_002", "tripo_part_41_002",
      "tripo_part_42_002", "tripo_part_48_002", "tripo_part_5_001", "tripo_part_52_002", "tripo_part_55_002",
      "tripo_part_56_002", "tripo_part_58_002", "tripo_part_61_002", "tripo_part_62_002", "tripo_part_77_002",
      "tripo_part_80_002", "tripo_part_86_002", "tripo_part_96_002", "tripo_part_97_002");
  }
}
