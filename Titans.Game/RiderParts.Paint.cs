using Godot;

namespace Titans;

// RiderParts paint: surfaces whose model material is named
// Camo wear the navy/cyan procedural line paint (owner,
// 2026-12-19: Ares lines style #1 from the Blender
// preview - 3D Voronoi distance-to-edge circuit seams,
// dark navy panels, cyan emission); Cover surfaces wear
// the same dark navy panel paint without lines (owner
// correction, same day). The preview pattern
// lives in Generated (per-object bounding box) space, so
// it cannot be baked into the model's shared tiling UVs:
// one shared texture would repeat the pattern at UV
// density and cut every line at a UV seam. The same
// Voronoi runs in a shader on model-space position
// instead, continuous across each part. Only Camo and
// Cover surfaces are replaced - Bone, Weapon, Tube and
// Glass keep their authored materials untouched. Values
// are [rider_paint] in theme.ini.
public sealed partial class RiderParts
{
  private const string LinePaintMaterialName = "Camo";
  private const string CoverPaintMaterialName = "Cover";
  private const float LinesOn = 1.0f;
  private const float LinesOff = 0.0f;
  private static Shader PaintShader;

  // The paint material for one imported Camo/Cover surface,
  // or null when the surface keeps its authored material.
  // Cover runs the same shader with line strength zero, so
  // its navy panel shading matches Camo exactly and only
  // the lines and their emission are absent.
  // The imported metallic/normal maps ride along as
  // shader uniforms, as they did in the preview.
  private static ShaderMaterial PaintMaterial(StandardMaterial3D source)
  {
    bool lined = source.ResourceName == LinePaintMaterialName;
    if (!lined && source.ResourceName != CoverPaintMaterialName)
    {
      return null;
    }

    PaintShader ??= new Shader { Code = PaintShaderCode };
    var mat = new ShaderMaterial { Shader = PaintShader };
    mat.SetShaderParameter("navy_dark", GameTheme.RiderPaint.NavyDark);
    mat.SetShaderParameter("navy_light", GameTheme.RiderPaint.NavyLight);
    mat.SetShaderParameter("line_color", GameTheme.RiderPaint.LineColor);
    mat.SetShaderParameter("emission_color", GameTheme.RiderPaint.EmissionColor);
    mat.SetShaderParameter("emission_energy", GameTheme.RiderPaint.EmissionEnergy);
    mat.SetShaderParameter("pattern_scale", GameTheme.RiderPaint.PatternScale);
    mat.SetShaderParameter("line_width", GameTheme.RiderPaint.LineWidth);
    mat.SetShaderParameter("line_strength", lined ? LinesOn : LinesOff);
    mat.SetShaderParameter("roughness_value", GameTheme.RiderPaint.Roughness);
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
uniform vec4 navy_dark : source_color;
uniform vec4 navy_light : source_color;
uniform vec4 line_color : source_color;
uniform vec4 emission_color : source_color;
uniform float emission_energy = 2.0;
uniform float pattern_scale = 6.5;
uniform float line_width = 0.02;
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

void vertex() {
  paint_pos = VERTEX;
}

void fragment() {
  vec3 p = paint_pos * pattern_scale;
  vec3 cell = floor(p);
  float f1 = 8.0;
  float f2 = 8.0;
  vec3 nearest = vec3(0.0);
  for (int x = -1; x <= 1; x++) {
    for (int y = -1; y <= 1; y++) {
      for (int z = -1; z <= 1; z++) {
        vec3 c = cell + vec3(float(x), float(y), float(z));
        // Randomness 0.85, as in the Blender preview.
        vec3 point = c + 0.5 + (paint_hash(c) - 0.5) * 0.85;
        float d = distance(p, point);
        if (d < f1) {
          f2 = f1;
          f1 = d;
          nearest = c;
        } else if (d < f2) {
          f2 = d;
        }
      }
    }
  }
  float edge = (f2 - f1) * 0.5;
  float line = (1.0 - smoothstep(0.0, line_width, edge)) * line_strength;
  float panel = paint_hash(nearest).x;
  vec3 base = mix(navy_dark.rgb, navy_light.rgb, panel);
  ALBEDO = mix(base, line_color.rgb, line);
  EMISSION = emission_color.rgb * line * emission_energy;
  ROUGHNESS = roughness_value;
  METALLIC = metallic_value * texture(metallic_tex, UV).r;
  NORMAL_MAP = texture(normal_tex, UV).rgb;
  NORMAL_MAP_DEPTH = 0.25;
}
";
}
