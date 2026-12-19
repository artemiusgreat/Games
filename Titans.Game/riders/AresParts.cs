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
    // Grouped re-import (owner's Ares.blend, 2026-12-19,
    // superseding the 2026-12-17 Camo.blend import; the
    // first AresGroup.fbx export lost the base-colour
    // textures, so the model is re-exported from the .blend
    // with the Cover/Bone Mix-node colours baked into
    // composite base-colour textures - black joints,
    // feet, pelvis and guns, glass cabin - while Camo
    // surfaces wear the navy/cyan procedural line paint
    // and Cover surfaces the same dark navy without
    // lines, RiderParts.Paint.cs):
    // the pieces of each part are separate objects grouped
    // with CTRL+P under the part's root object instead of
    // joined with CTRL+J, for easier painting (materials by
    // object group) and more accurate destruction. Part
    // names are the same as before, plus the new groups:
    // Left_Pod and Right_Pod (the two missile launchers on
    // the back), LeftFrontCannon and RightFrontCannon (the
    // chest gun) and Head as its own group. The FBX
    // exporter flattens the group
    // hierarchy under the armature, so the group membership
    // is listed by mesh name here (Godot writes the dots in
    // Blender's .001 suffixes as underscores). No carving
    // (owner, 2026-12-17): if something falls off, only an
    // existing part group falls off - the head is no longer
    // split out of the Torso mesh. Each group is rigidly
    // bound to one bone in the file (pods to the clavicles,
    // handguns to the elbows, chest gun and head to the
    // torso, leg pieces to hip/knee/ankle), and the leg
    // bones sit 0.025 lower with the lowered leg groups.
    // No arm adjustment: the arms are modelled bent,
    // handguns forward.
    parts.AddPart(PartId.Torso, "TORSO", 0f, byName,
      "Cube", "Torso", "tripo_part_0_001", "tripo_part_12", "tripo_part_13", "tripo_part_142", "tripo_part_145", "tripo_part_147", "tripo_part_148",
      "tripo_part_158", "tripo_part_167", "tripo_part_182", "tripo_part_183", "tripo_part_185", "tripo_part_186", "tripo_part_190", "tripo_part_210",
      "tripo_part_210_001", "tripo_part_211", "tripo_part_212", "tripo_part_35", "tripo_part_36", "tripo_part_37", "tripo_part_38", "tripo_part_41",
      "tripo_part_50", "tripo_part_69", "tripo_part_70", "tripo_part_71", "Cylinder", "Cylinder_001", "Pelvis", "tripo_part_80");
    parts.AddPart(PartId.PodL, "LEFT LAUNCHER", 45f, byName,
      "Left_Pod", "Right_Pod_004", "Right_Pod_005", "tripo_part_118_002", "tripo_part_170_001", "tripo_part_194_002", "tripo_part_202_002",
      "tripo_part_33_003", "tripo_part_34_002", "tripo_part_35_001", "tripo_part_36_001", "tripo_part_37_001", "tripo_part_38_001",
      "tripo_part_88_002");
    parts.AddPart(PartId.PodR, "RIGHT LAUNCHER", 45f, byName,
      "Right_Pod", "Right_Pod_001", "Right_Pod_002", "tripo_part_118_001", "tripo_part_170_002", "tripo_part_194_003", "tripo_part_202_001",
      "tripo_part_33_002", "tripo_part_34_001", "tripo_part_35_002", "tripo_part_36_002", "tripo_part_37_002", "tripo_part_38_002",
      "tripo_part_88_001");
    parts.AddPart(PartId.Head, "HEAD", 50f, byName,
      "Head", "Sphere");
    parts.AddPart(PartId.ArmL, "LEFT ARM", 90f, byName,
      "Left_Shoulder", "Left_Shoulder_001", "tripo_part_134_001", "tripo_part_135_001", "tripo_part_173_001", "tripo_part_18_001",
      "tripo_part_184_001", "tripo_part_33_001", "tripo_part_67_001", "tripo_part_76_001", "tripo_part_81_001", "Left_Cannon", "tripo_part_131",
      "tripo_part_139", "tripo_part_15", "tripo_part_157", "tripo_part_16", "tripo_part_170", "tripo_part_201", "tripo_part_220", "tripo_part_28",
      "tripo_part_78");
    parts.AddPart(PartId.ArmR, "RIGHT ARM", 90f, byName,
      "Right_Shoulder", "tripo_part_1_002", "tripo_part_141_002", "tripo_part_17_001",
      "tripo_part_3_002",
      "tripo_part_42_002", "Right_Cannon", "tripo_part_1_003", "tripo_part_138_001", "tripo_part_187_001", "tripo_part_193_001", "tripo_part_20_001",
      "tripo_part_22_001", "tripo_part_27_001", "tripo_part_3_003", "tripo_part_60_001", "tripo_part_61_001", "tripo_part_68_001",
      "tripo_part_72_001", "tripo_part_79_001");
    // Two chest cannons, not one (owner, 2026-12-17):
    // each cannon group is its own part and slot, inner
    // barrel paired by measured centroid (LeftFrontCannon
    // and InnerBarrel_001 share x +0.063, RightFrontCannon
    // and InnerBarrel share x -0.039 in the model). HP 35
    // each splits the old single Gun's 65, rounded.
    parts.AddPart(PartId.GunL, "LEFT CHEST CANNON", 35f, byName,
      "LeftFrontCannon", "InnerBarrel_001");
    parts.AddPart(PartId.GunR, "RIGHT CHEST CANNON", 35f, byName,
      "RightFrontCannon", "InnerBarrel");
    parts.AddPart(PartId.LegL, "LEFT LEG", 90f, byName,
      "Left_Hip", "tripo_part_175", "tripo_part_26", "Left_Shin", "tripo_part_108", "tripo_part_110", "tripo_part_163", "tripo_part_178",
      "tripo_part_179", "tripo_part_24", "tripo_part_53", "tripo_part_66", "Left_Foot");
    parts.AddPart(PartId.LegR, "RIGHT LEG", 90f, byName,
      "Right_Hip", "tripo_part_174", "tripo_part_29", "Right_Shin", "tripo_part_105", "tripo_part_106", "tripo_part_161", "tripo_part_176",
      "tripo_part_177", "tripo_part_23", "tripo_part_51", "tripo_part_65", "Right_Foot");
    parts.AttachDebris(byName);
  }
}
