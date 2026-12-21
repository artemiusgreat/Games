using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// RiderParts paint: the house paints (owner, 2026-12-20;
// material mapping updated 2026-12-21).
// Scorpions wear navy/cyan, Hounds off-white/orange and
// Shadows charcoal/gold, all as dashed traces - wave bands
// gated by noise, the V5 style of the 2026-12-19 palette
// sheet. Only surfaces whose model material is named Cover
// carry the lines; Camo surfaces wear the same house
// background (panel-cell variation, no lines) - owner item
// 5, superseding the 2026-12-19 Ares arrangement where Camo
// carried the lines. Harpies and Dragons keep the camo
// authored in their blends (Enyo red, Demeter green), baked
// into composite base-colour textures at export, so their
// Camo surfaces keep the authored material untouched.
// The pattern runs in a shader on rest-pose (bind)
// position at one shared world scale (the walker's
// normalisation factor
// converts), so line spacing is identical on arms, torso
// and legs and across model files of different raw size -
// never per-object Generated coordinates (owner correction,
// 2026-12-19) and never the shared tiling UVs, which would
// cut every line at a UV seam. Rest position and normal
// ride in the CUSTOM0 / CUSTOM1 vertex channels, written
// at load (RiderParts.RestPose.cs), so the pattern is
// glued to the plates and does not swim across moving
// limbs (owner pick, 2026-12-21). Values are
// [rider_paint] in
// theme.ini. Bone, Weapon, Tube and Glass surfaces keep
// their authored materials untouched.
public sealed partial class RiderParts
{
  private const string PlainPaintMaterialName = "Camo";
  private const string LinedPaintMaterialName = "Cover";
  private const float LinesOn = 1.0f;
  private const float LinesOff = 0.0f;
  private static Shader PaintShaderCache;
  private static Shader CamoShaderCache;
  private static Texture2D HarpiesCamoTextureCache;

  private static Shader PaintShader => PaintShaderCache ??= new Shader { Code = PaintShaderCode };
  private static Shader CamoShader => CamoShaderCache ??= new Shader { Code = CamoShaderCode };
  private static Texture2D HarpiesCamoTexture =>
    HarpiesCamoTextureCache ??= GD.Load<Texture2D>(Paths.HarpiesCamo);

  // Which paint one surface wears. The kind is part of the
  // material cache key in MakeMaterialsDoubleSided: one
  // imported material can paint two ways on one rider
  // (Hermes, below).
  private enum PaintKind { None, Plain, Lined, HarpiesCamo }

  // The paint kind for one mesh surface of this rider.
  // Blend riders name their armour Camo (plain) and Cover
  // (lined). The two riders not in the 2026-12-20 archive
  // keep their existing models and map by equivalent armour
  // material: Medea's Material.001 (torso, tower, cabin,
  // cannon, shield) and LimbSlate leg armour wear the
  // Harpies red camo, her JointDark/Gunmetal staying dark;
  // Hermes carries one HermesBody material on every mesh,
  // so his pod and head meshes are the Cover equivalent
  // (lined) and his torso, shoulders, hips and shins the
  // Camo equivalent (plain navy), his cannons, feet and
  // pelvis keeping the authored texture. That equivalence
  // dates from the 2026-12-20 mapping; the updated
  // 2026-12-21 blends put Ares' torso, shoulders, hips and
  // shins on Cover and his pods and head on Camo, so
  // whether Hermes flips to match is the owner's call -
  // he is kept as before until then.
  private PaintKind KindFor(string meshName, StandardMaterial3D source)
  {
    var house = RiderSpecs.ById(this.RiderId).House;
    if (house == House.Harpies)
    {
      bool medeaArmour = this.RiderId == RiderId.Medea
        && (source.ResourceName == "Material.001"
          || source.ResourceName.StartsWith("LimbSlate", System.StringComparison.Ordinal));
      return medeaArmour ? PaintKind.HarpiesCamo : PaintKind.None;
    }

    if (GameTheme.RiderPaint.ForHouse(house) == null)
    {
      return PaintKind.None;
    }

    if (source.ResourceName == LinedPaintMaterialName)
    {
      return PaintKind.Lined;
    }

    if (source.ResourceName == PlainPaintMaterialName)
    {
      return PaintKind.Plain;
    }

    if (this.RiderId == RiderId.Hermes && source.ResourceName == "HermesBody")
    {
      if (meshName is "tripo_part_34" or "tripo_part_4")
      {
        return PaintKind.Lined;
      }

      bool unpainted = meshName is "Left_Cannon" or "Right_Cannon"
        or "Left_Foot" or "Right_Foot" or "Pelvis";
      return unpainted ? PaintKind.None : PaintKind.Plain;
    }

    return PaintKind.None;
  }

  // The paint material for one surface, or null when the
  // surface keeps its authored material. Plain and lined
  // run the same shader with line strength zero or one, so
  // the background panel shading matches exactly and only
  // the lines and their emission differ. The imported
  // metallic/normal maps ride along as shader uniforms.
  private ShaderMaterial PaintMaterial(PaintKind kind, StandardMaterial3D source)
  {
    if (kind == PaintKind.None)
    {
      return null;
    }

    if (kind == PaintKind.HarpiesCamo)
    {
      var camo = new ShaderMaterial { Shader = CamoShader };
      camo.SetShaderParameter("camo_tex", HarpiesCamoTexture);
      camo.SetShaderParameter("camo_scale",
        GameTheme.RiderPaint.CamoScale * this.Walker.ModelScale);
      camo.SetShaderParameter("roughness_value", GameTheme.RiderPaint.CamoRoughness);
      camo.SetShaderParameter("metallic_value", source.Metallic);
      if (source.NormalTexture != null)
      {
        camo.SetShaderParameter("normal_tex", source.NormalTexture);
      }

      return camo;
    }

    var palette = GameTheme.RiderPaint.ForHouse(RiderSpecs.ById(this.RiderId).House);
    var mat = new ShaderMaterial { Shader = PaintShader };
    mat.SetShaderParameter("background_dark", palette.BackgroundDark);
    mat.SetShaderParameter("background_light", palette.BackgroundLight);
    mat.SetShaderParameter("line_color", palette.LineColor);
    mat.SetShaderParameter("emission_color", palette.EmissionColor);
    mat.SetShaderParameter("emission_energy", palette.EmissionEnergy);
    mat.SetShaderParameter("pattern_scale",
      GameTheme.RiderPaint.PatternScale * this.Walker.ModelScale);
    mat.SetShaderParameter("noise_scale",
      GameTheme.RiderPaint.NoiseScale * this.Walker.ModelScale);
    mat.SetShaderParameter("panel_scale",
      GameTheme.RiderPaint.PanelScale * this.Walker.ModelScale);
    mat.SetShaderParameter("line_width", palette.LineWidth);
    mat.SetShaderParameter("line_strength", kind == PaintKind.Lined ? LinesOn : LinesOff);
    mat.SetShaderParameter("roughness_value", palette.Roughness);
    mat.SetShaderParameter("metallic_value", source.Metallic);
    if (source.MetallicTexture != null)
    {
      mat.SetShaderParameter("metallic_tex", source.MetallicTexture);
    }

    if (source.NormalTexture != null)
    {
      mat.SetShaderParameter("normal_tex", source.NormalTexture);
    }

    return mat;
  }

  private const string PaintShaderCode = @"
shader_type spatial;
render_mode cull_disabled;
uniform vec4 background_dark : source_color;
uniform vec4 background_light : source_color;
uniform vec4 line_color : source_color;
uniform vec4 emission_color : source_color;
uniform float emission_energy = 1.6;
uniform float pattern_scale = 0.35;
uniform float noise_scale = 0.24;
uniform float panel_scale = 0.16;
uniform float line_width = 0.06;
uniform float line_strength = 1.0;
uniform float roughness_value = 0.38;
uniform float metallic_value = 1.0;
uniform sampler2D metallic_tex : filter_linear_mipmap, repeat_enable, hint_default_white;
uniform sampler2D normal_tex : filter_linear_mipmap, repeat_enable, hint_normal;
varying vec3 paint_pos;

vec3 paint_hash(vec3 cell) {
  vec3 p = vec3(
    dot(cell, vec3(127.1, 311.7, 74.7)),
    dot(cell, vec3(269.5, 183.3, 246.1)),
    dot(cell, vec3(113.5, 271.9, 124.6)));
  return fract(sin(p) * 43758.5453);
}

float paint_noise(vec3 p) {
  vec3 cell = floor(p);
  vec3 f = fract(p);
  vec3 u = f * f * (3.0 - 2.0 * f);
  float a = paint_hash(cell).x;
  float b = paint_hash(cell + vec3(1.0, 0.0, 0.0)).x;
  float c = paint_hash(cell + vec3(0.0, 1.0, 0.0)).x;
  float d = paint_hash(cell + vec3(1.0, 1.0, 0.0)).x;
  float e = paint_hash(cell + vec3(0.0, 0.0, 1.0)).x;
  float g = paint_hash(cell + vec3(1.0, 0.0, 1.0)).x;
  float h = paint_hash(cell + vec3(0.0, 1.0, 1.0)).x;
  float i = paint_hash(cell + vec3(1.0, 1.0, 1.0)).x;
  return mix(mix(mix(a, b, u.x), mix(c, d, u.x), u.y),
    mix(mix(e, g, u.x), mix(h, i, u.x), u.y), u.z);
}

void vertex() {
  // Rest-pose position (CUSTOM0, written at load), not
  // the skinned VERTEX: the traces stay glued to the
  // plates while limbs move.
  paint_pos = CUSTOM0.xyz;
}

void fragment() {
  // Background panel variation: one Voronoi cell hash per
  // panel, the preview's charcoal/navy/off-white ramp.
  vec3 p = paint_pos * panel_scale;
  vec3 cell = floor(p);
  float f1 = 8.0;
  vec3 nearest = vec3(0.0);
  for (int x = -1; x <= 1; x++) {
    for (int y = -1; y <= 1; y++) {
      for (int z = -1; z <= 1; z++) {
        vec3 c = cell + vec3(float(x), float(y), float(z));
        vec3 point = c + 0.5 + (paint_hash(c) - 0.5) * 0.85;
        float d = distance(p, point);
        if (d < f1) {
          f1 = d;
          nearest = c;
        }
      }
    }
  }
  float panel = paint_hash(nearest).x;
  vec3 base = mix(background_dark.rgb, background_light.rgb, panel);
  // Dashed traces: sine wave bands along the lateral axis,
  // a narrow ramp at the band centre, gated by noise so
  // each trace breaks into dashes.
  float wave = 0.5 + 0.5 * sin(6.2831853 * paint_pos.x * pattern_scale);
  float trace = 1.0 - smoothstep(0.0, line_width, abs(wave - 0.5));
  float gate_noise = paint_noise(paint_pos * noise_scale) * 0.67
    + paint_noise(paint_pos * noise_scale * 2.0) * 0.33;
  float gate = smoothstep(0.48, 0.52, gate_noise);
  float line = trace * gate * line_strength;
  ALBEDO = mix(base, line_color.rgb, line);
  EMISSION = emission_color.rgb * line * emission_energy;
  ROUGHNESS = roughness_value;
  METALLIC = metallic_value * texture(metallic_tex, UV).r;
  NORMAL_MAP = texture(normal_tex, UV).rgb;
  NORMAL_MAP_DEPTH = 0.25;
}
";

  // Medea's Harpies red camo: the Enyo.blend camo composite
  // triplanar-sampled in rest-pose space at one world
  // scale, so the camo reads the same size on torso and
  // legs despite her per-part atlas UVs and stays glued
  // to the plates while limbs move (CUSTOM0 position,
  // CUSTOM1 normal, written at load).
  private const string CamoShaderCode = @"
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D camo_tex : filter_linear_mipmap, repeat_enable, source_color;
uniform float camo_scale = 0.35;
uniform float roughness_value = 0.5;
uniform float metallic_value = 0.0;
uniform sampler2D normal_tex : filter_linear_mipmap, repeat_enable, hint_normal;
varying vec3 paint_pos;
varying vec3 paint_normal;

void vertex() {
  paint_pos = CUSTOM0.xyz;
  paint_normal = CUSTOM1.xyz;
}

void fragment() {
  vec3 weights = abs(normalize(paint_normal));
  weights = weights / (weights.x + weights.y + weights.z);
  vec3 p = paint_pos * camo_scale;
  vec3 camo = texture(camo_tex, p.zy).rgb * weights.x
    + texture(camo_tex, p.xz).rgb * weights.y
    + texture(camo_tex, p.xy).rgb * weights.z;
  ALBEDO = camo;
  ROUGHNESS = roughness_value;
  METALLIC = metallic_value;
  NORMAL_MAP = texture(normal_tex, UV).rgb;
  NORMAL_MAP_DEPTH = 0.25;
}
";
  // Every rider's materials render double-sided. The
  // fused-miniature builds are cut from one shell, so
  // their parts have open seams; with backface culling
  // on, a seam reads as a see-through hole (owner report,
  // 2026-11-01). The kit builds have the same problem at
  // part-loss wounds: a carved pod leaves an opening in
  // the hollow torso shell, and with culling on the
  // player sees straight through the rider (owner
  // report, 2026-12-14, Enyo's pod; Amadeus shared
  // the single-sided path, the other eight riders were
  // already double-sided). Double-sided, a seam or wound
  // shows the part's dark interior instead of the sky.
  // (The old socket-plug cap for carved pods never
  // rendered - its surface was rejected as an invalid
  // array format - and is deleted with this change.)
  private void MakeMaterialsDoubleSided()
  {
    var dupCache = new Dictionary<(Material, PaintKind), Material>();
    foreach (var part in this.Parts.Values)
    {
      foreach (var rec in part.Meshes)
      {
        var mesh = rec.Mi.Mesh;
        if (mesh == null)
        {
          continue;
        }

        // House paint (RiderParts.Paint.cs): Cover carries
        // the dashed lines, Camo the plain background;
        // the rest keeps its authored material. A mesh
        // with any painted surface is first swapped for
        // its rest-pose duplicate (RiderParts.RestPose.cs)
        // so the pattern is glued to the plates instead of
        // swimming across moving limbs.
        var kinds = new PaintKind[mesh.GetSurfaceCount()];
        var painted = new bool[mesh.GetSurfaceCount()];
        bool anyPainted = false;
        for (int si = 0; si < mesh.GetSurfaceCount(); si++)
        {
          var mat = rec.Mi.GetSurfaceOverrideMaterial(si) ?? mesh.SurfaceGetMaterial(si);
          kinds[si] = mat is StandardMaterial3D sm
            ? this.KindFor(rec.Mi.Name, sm)
            : PaintKind.None;
          painted[si] = kinds[si] != PaintKind.None;
          anyPainted |= painted[si];
        }

        if (anyPainted)
        {
          mesh = this.RestPoseMesh(mesh, painted);
          rec.Mi.Mesh = mesh;
        }

        for (int si = 0; si < mesh.GetSurfaceCount(); si++)
        {
          var mat = rec.Mi.GetSurfaceOverrideMaterial(si) ?? mesh.SurfaceGetMaterial(si);
          if (mat is not StandardMaterial3D sm)
          {
            continue;
          }

          // The cache keys on paint kind too (Hermes
          // paints two ways).
          var kind = kinds[si];
          if (!dupCache.TryGetValue((sm, kind), out var dup))
          {
            dup = this.PaintMaterial(kind, sm);
            if (dup == null)
            {
              dup = (StandardMaterial3D)sm.Duplicate();
              ((StandardMaterial3D)dup).CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            }

            dupCache[(sm, kind)] = dup;
          }
          rec.Mi.SetSurfaceOverrideMaterial(si, dup);
        }
      }
    }

    if (this.RestPaintedMeshes > 0)
    {
      Dbg.Print($"PAINT {this.RiderId} rest-pose meshes={this.RestPaintedMeshes}"
        + $" paintedVerts={this.RestPaintedVerts}");
    }
  }

}
