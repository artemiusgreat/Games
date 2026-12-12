using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Titans.Definitions;

namespace Titans;

// Photoreal probe environment (owner ask, 2026-10-29): the duel's
// world rebuilt from CC0 photogrammetry - Poly Haven texture sets
// splat-blended over the SAME heightfield, scanned tree/rock models
// at the SAME prop positions, an instanced grass field, and a
// mountain backdrop. Everything here is visual only: HeightAt,
// colliders, hit cylinders and destructible registration in
// Titans are untouched, so the duel plays identically. Assets
// live in res://photo/ (see fetch_photo_assets.py and
// decimate_models.py there; Poly Haven content is CC0).
public static partial class PhotoEnv
{
  private const string Root = "res://photo/";
  private static readonly Dictionary<string, Texture2D> TexCache = new();
  private static readonly Dictionary<string, PackedScene> Scenes = new();

  // The ground apron plane sits this far below the origin,
  // under every heightfield, so its edge never z-fights the
  // terrain it extends.

  // Biome tint palette (C# side only - the terrain
  // shader's own literals are NOT touched by this pass:
  // a silent shader compile failure once hid for weeks).
  // Renderer tuning for Tune() - exact current values.
  // Grass scatter: spot acceptance rules and placement.
  // Backdrop: apron and ring placement.

  private static Texture2D Tex(string set, string kind)
  {
    string key = set + "/" + kind;
    if (TexCache.TryGetValue(key, out var t))
    {
      return t;
    }

    t = ResourceLoader.Load<Texture2D>($"{Root}textures/{set}/{set}_{kind}_2k.jpg");
    TexCache[key] = t;
    return t;
  }

  private static PackedScene Scene(string id)
  {
    if (Scenes.TryGetValue(id, out var s))
    {
      return s;
    }

    s = ResourceLoader.Load<PackedScene>($"{Root}models/{id}/{id}.gltf");
    Scenes[id] = s;
    return s;
  }

  // Merged world-space AABB of every mesh under a node, measured in
  // the node's own local space (before its own transform is set).
  private static Aabb LocalAabb(Node3D root)
  {
    var box = new Aabb();
    bool first = true;
    var stack = new Stack<(Node Node, Transform3D Xf)>();
    stack.Push((root, Transform3D.Identity));
    while (stack.Count > 0)
    {
      var (node, xf) = stack.Pop();
      if (node is MeshInstance3D mi && mi.Mesh != null)
      {
        var b = xf * mi.GetAabb();
        if (first) { box = b; first = false; }
        else
        {
          box = box.Merge(b);
        }
      }
      foreach (var child in node.GetChildren())
      {
        if (child is Node3D n3)
        {
          stack.Push((n3, xf * n3.Transform));
        }
      }
    }
    return box;
  }

  // ---- Terrain: splat shader over the shared heightfield ----

  private const string TerrainShader = @"
shader_type spatial;
uniform sampler2D splat : filter_linear_mipmap, repeat_disable;
uniform sampler2D grass_diff : source_color, repeat_enable;
uniform sampler2D grass_nor : hint_normal, repeat_enable;
uniform sampler2D grass_arm : repeat_enable;
uniform sampler2D dirt_diff : source_color, repeat_enable;
uniform sampler2D dirt_nor : hint_normal, repeat_enable;
uniform sampler2D dirt_arm : repeat_enable;
uniform sampler2D rock_diff : source_color, repeat_enable;
uniform sampler2D rock_nor : hint_normal, repeat_enable;
uniform sampler2D rock_arm : repeat_enable;
uniform sampler2D asph_diff : source_color, repeat_enable;
uniform sampler2D asph_nor : hint_normal, repeat_enable;
uniform sampler2D asph_arm : repeat_enable;
uniform vec4 grass_tint : source_color = vec4(1.0);
uniform float snow_mode = 0.0;
uniform float lunar_detail = 0.0;
// Snow/rock steep remap over the splat rock weight
// (theme.ini [photo_env]; defaults mirror the file).
uniform float snow_steep_lo = 0.52;
uniform float snow_steep_hi = 1.00;
uniform float snow_steep_pow = 1.8;
uniform float snow_steep_ceil = 0.42;
// Apron fade (theme.ini [photo_env]): fractions of the
// half world size where the splat recipe dissolves to
// the plain ground channel past the rim.
uniform float apron_fade_start = 0.92;
uniform float apron_fade_end = 1.12;
uniform vec4 dirt_tint : source_color = vec4(1.0);
uniform vec4 rock_tint : source_color = vec4(1.0);
uniform vec4 asph_tint : source_color = vec4(1.0);
// Uniform ground zones (owner, 2026-11-11 round 6,
// corrected round 7: 'when I said solid color I meant it
// should look the same as the ground in other places'):
// inside a zone (xy = centre XZ, z = radius, w = strength)
// the splat's rock/grass/dirt weights freeze to the zone
// centre's own mix, so the patch and paving noise that
// read as blotches/checkerboard cannot vary the surface -
// while the detail textures, normals and road weight stay
// fully live. The ground is the same material as anywhere
// else; it just stops changing its recipe mid-valley.
uniform vec4 solid_zones[4];
varying vec3 wpos;
varying vec3 wnorm;
// The coarse detail scale is sampled through a 38-degree
// rotation (owner, 2026-11-22: the mountain texture read as
// one repeating tile): with the two scales sharing no axis,
// their composite has no short period left to recognise, and
// the blend between them also drifts per 160u cell below, so
// no two stretches of slope wear the same pattern.
vec2 rot38(vec2 p) { return vec2(0.788 * p.x + 0.616 * p.y, -0.616 * p.x + 0.788 * p.y); }
// (Was mat2(0.788, -0.616, 0.616, 0.788) * p - Godot's
// shader compiler rejects the 4-scalar mat2 constructor,
// and the failure was SILENT in play: the whole terrain
// shader fell back to a default material, which is why
// the snow material and the slope stones never showed
// from 2026-11-23 until the --stone-shot log audit.)
void vertex() {
    wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    wnorm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
float vhash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
    vec2 i = floor(p); vec2 f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(vhash(i), vhash(i + vec2(1.0, 0.0)), f.x),
               mix(vhash(i + vec2(0.0, 1.0)), vhash(i + vec2(1.0, 1.0)), f.x), f.y);
}
void fragment() {
    vec4 sp = texture(splat, wpos.xz / WORLD_SIZE + 0.5);
    float zf = 0.0; vec3 zrgb = vec3(0.0);
    for (int zi = 0; zi < 4; zi++) {
        vec4 zn = solid_zones[zi];
        if (zn.w > 0.001) {
            float dd = distance(wpos.xz, zn.xy);
            float f = zn.w * (1.0 - smoothstep(zn.z - 34.0, zn.z, dd));
            if (f > zf) { zf = f; zrgb = texture(splat, zn.xy / WORLD_SIZE + 0.5).rgb; }
        }
    }
    sp = vec4(mix(sp.rgb, zrgb, zf), sp.a);
    // Past the rim the splat clamps to its edge texels
    // (repeat_disable), so a rock-heavy rim row streaks
    // across the backdrop apron as long dark tracks
    // (owner, 2026-12-12). Dissolve the recipe to the
    // plain ground channel (grass - the snowfield under
    // snow) as the ground leaves the world square: the
    // walkable area keeps its exact splat, the apron
    // becomes clean snowfield to the horizon. Detail
    // textures keep tiling by world position, so the
    // surface character continues; only the recipe
    // stops streaking.
    float rim = max(abs(wpos.x), abs(wpos.z)) / (WORLD_SIZE * 0.5);
    float apron_k = smoothstep(apron_fade_start, apron_fade_end, rim);
    sp = mix(sp, vec4(0.0, 1.0, 0.0, 0.0), apron_k);
    float tot = max(sp.r + sp.g + sp.b + sp.a, 0.001);
    float wr = sp.r / tot, wg = sp.g / tot, wb = sp.b / tot, wa = sp.a / tot;
    // Detail fades with distance: past ~150u the fine scale
    // and the normal relief dissolve into per-pixel dither on
    // open slopes (owner's streaked-mountains screenshot,
    // 2026-11-15), so the mix leans on the coarse scale and
    // the normal depth eases off as the ground recedes. The
    // fade was too strong (owner, 2026-11-23: at gameplay
    // distance the pattern 'looks flat') - the far lean and
    // the depth ease below are softened; the dither guard
    // stays, just shallower.
    float camd = distance(wpos, CAMERA_POSITION_WORLD);
    float far_k = smoothstep(150.0, 450.0, camd);
    float detmix = mix(0.45, 0.58, far_k);
    // The blend ratio drifts on smooth noise (owner,
    // 2026-12-05 round 3: 'texture too repetitive'): it was
    // a hash of the 160u cell - constant inside the cell,
    // jumping at its border - so the two detail scales beat
    // in the same ratio across each cell and the eye caught
    // both the tiling and the grid.
    detmix = clamp(detmix + (vnoise(wpos.xz * 0.006) - 0.5) * 0.35, 0.05, 0.95);
    // Detail periods are anchored to the world (owner,
    // 2026-12-05 round 4: the texture still repeats, 'just
    // in a different place'). The scales were tuned on the
    // 260u arena and carried to Babylon unchanged, so on
    // the 1280u map the rock set tiled every 18u - a rider
    // and a half; no blend trick hides a period that
    // small, it only moves where the tiling reads. The
    // periods are now fractions of the world size (7% and
    // 20%), which reproduces the arena's values exactly
    // and gives Babylon 90u/260u features - the terrain's
    // own scale. The Y projection (the one slopes and
    // flats mostly wear) also gets a rotated twin sample
    // blended in by noise, so the tiles that remain do
    // not all wear the same orientation.
    vec2 uv1 = wpos.xz / (WORLD_SIZE * 0.07);
    vec2 uv2 = rot38(wpos.xz / (WORLD_SIZE * 0.202)) + 0.37;
    vec2 uv1zy = wpos.zy / (WORLD_SIZE * 0.07);
    vec2 uv2zy = rot38(wpos.zy / (WORLD_SIZE * 0.202)) + 0.37;
    vec2 uv1xy = wpos.xy / (WORLD_SIZE * 0.07);
    vec2 uv2xy = rot38(wpos.xy / (WORLD_SIZE * 0.202)) + 0.37;
    // Rock is TRIPLANAR (owner, 2026-11-15): the scanned rock
    // set carries strong sedimentary strata, and planar XZ
    // sampling wrapped those strata around every slope as
    // contour bands, squashed into vertical streaks on steep
    // faces. Blending the three world projections by the
    // surface normal breaks the contour wrap - the strata run
    // with the projection, not with the hillside.
    vec3 tw = pow(abs(wnorm), vec3(4.0));
    tw /= max(tw.x + tw.y + tw.z, 0.001);
    vec3 rkAlb = vec3(0.0);
    vec3 rkY = mix(texture(rock_diff, uv1).rgb, texture(rock_diff, uv2).rgb, detmix);
    rkY = mix(rkY, texture(rock_diff, vec2(-uv1.y, uv1.x) + vec2(0.37, 0.73)).rgb,
              vnoise(wpos.xz * 0.013) * 0.55);
    rkAlb += tw.y * rkY;
    rkAlb += tw.x * mix(texture(rock_diff, uv1zy).rgb, texture(rock_diff, uv2zy).rgb, detmix);
    rkAlb += tw.z * mix(texture(rock_diff, uv1xy).rgb, texture(rock_diff, uv2xy).rgb, detmix);
    // Winter rule (owner, 2026-11-23): under snow the stone
    // is GREY or the field is WHITE - the scanned set's warm
    // brown chroma reads as mossy green in the winter light.
    // The rock albedo goes value-only under snow_mode, like
    // the snowfield itself; the relief and roughness maps
    // keep all the detail. (Both the splat rock weight and
    // the snow steep mix drink from rkAlb, so this covers both.)
    if (snow_mode > 0.5) rkAlb = vec3(dot(rkAlb, vec3(0.299, 0.587, 0.114)));
    vec3 rkNor = vec3(0.0);
    rkNor += tw.y * texture(rock_nor, uv1).rgb;
    rkNor += tw.x * texture(rock_nor, uv1zy).rgb;
    rkNor += tw.z * texture(rock_nor, uv1xy).rgb;
    // Two-scale, like the albedo (owner, 2026-12-08: the
    // single-scale 90u normal tiled as quadratic patches -
    // A/B: -70% of slope edge energy lived on this path).
    vec3 rkNor2 = vec3(0.0);
    rkNor2 += tw.y * texture(rock_nor, uv2).rgb;
    rkNor2 += tw.x * texture(rock_nor, uv2zy).rgb;
    rkNor2 += tw.z * texture(rock_nor, uv2xy).rgb;
    rkNor = mix(rkNor, rkNor2, detmix);
    // Fine fracture detail (owner, 2026-12-06): the same
    // scanned normal re-sampled at fixed 24u/34u periods
    // (8u/11u until 2026-12-08, when it read as a quadratic
    // lattice), two rotated copies noise-blended, gated to
    // STEEP faces only; fades with the far range.
    if (lunar_detail > 0.5) {
        float steepW = smoothstep(0.88, 0.60, wnorm.y);
        float dmix = vnoise(wpos.xz * 0.05);
        vec3 rkDet = vec3(0.0);
        rkDet += tw.y * mix(texture(rock_nor, wpos.xz / 24.0).rgb,
                            texture(rock_nor, rot38(wpos.xz / 34.0) + 0.41).rgb, dmix);
        rkDet += tw.x * mix(texture(rock_nor, wpos.zy / 24.0).rgb,
                            texture(rock_nor, rot38(wpos.zy / 34.0) + 0.41).rgb, dmix);
        rkDet += tw.z * mix(texture(rock_nor, wpos.xy / 24.0).rgb,
                            texture(rock_nor, rot38(wpos.xy / 34.0) + 0.41).rgb, dmix);
        float detK = steepW * (1.0 - far_k * 0.6) * 1.2;
        rkNor = vec3(0.5, 0.5, 1.0) + (rkNor - vec3(0.5, 0.5, 1.0))
              + (rkDet - vec3(0.5, 0.5, 1.0)) * detK;
    }
    vec3 rkArm = vec3(0.0);
    rkArm += tw.y * texture(rock_arm, uv1).rgb;
    rkArm += tw.x * texture(rock_arm, uv1zy).rgb;
    rkArm += tw.z * texture(rock_arm, uv1xy).rgb;
    vec3 alb = vec3(0.0);
    alb += wg * grass_tint.rgb * mix(texture(grass_diff, uv1).rgb, texture(grass_diff, uv2).rgb, detmix);
    alb += wb * dirt_tint.rgb * mix(texture(dirt_diff, uv1).rgb, texture(dirt_diff, uv2).rgb, detmix);
    alb += wr * rock_tint.rgb * rkAlb;
    alb += wa * asph_tint.rgb * mix(texture(asph_diff, uv1).rgb, texture(asph_diff, uv2).rgb, detmix);
    vec3 nrm = vec3(0.5, 0.5, 1.0);
    nrm += wg * (texture(grass_nor, uv1).rgb - vec3(0.5, 0.5, 1.0));
    nrm += wb * (texture(dirt_nor, uv1).rgb - vec3(0.5, 0.5, 1.0));
    nrm += wr * (rkNor - vec3(0.5, 0.5, 1.0));
    nrm += wa * (texture(asph_nor, uv1).rgb - vec3(0.5, 0.5, 1.0));
    vec3 arm = vec3(1.0, 0.9, 0.0);
    arm *= wg * texture(grass_arm, uv1).rgb + wb * texture(dirt_arm, uv1).rgb
         + wr * rkArm + wa * texture(asph_arm, uv1).rgb;
    // Snow's own micro-surface (owner, 2026-11-23): under snow
    // cover the grass/dirt weights ARE the snowfield, and they
    // were sampling the rock set - sedimentary strata normals
    // and rock roughness tinted white, which reads as painted
    // rock. Snow gets near-flat normals (a whisper of grain),
    // its own fine-grained roughness, and full AO; the rock
    // weight keeps the stone's maps, so steeps stay exposed.
    if (snow_mode > 0.5) {
        // The snow/rock split is driven by the splat's
        // rock weight (owner, 2026-12-11: preview approved,
        // 'I don't see a disadvantage of the splat'). The
        // old driver read the mesh normal, whose faceted
        // rows drew the boundary as squares with sharp
        // edges no noise wander could break; the splat
        // dump proved the rock weight traces the ridges
        // and gullies themselves, so the boundary follows
        // the terrain. The weight saturates far earlier
        // than the normal did, hence the recalibration:
        // only the top of its range counts, shaped by the
        // power, and the ceiling leaves even the steepest
        // faces snow-dusted rather than bare. Preview
        // snow coverage matched the old look close up
        // (0.248 vs 0.243) and ran leaner in the vista
        // (0.701 vs 0.757). Constants: theme.ini
        // [photo_env] snow_steep_*.
        float steep = snow_steep_ceil * pow(smoothstep(snow_steep_lo, snow_steep_hi, wr), snow_steep_pow);
        float ws = clamp(wg + wb, 0.0, 1.0);
        ws = max(ws, 1.0 - steep);
        float grain = fract(sin(dot(floor(wpos.xz * 9.0), vec2(127.1, 311.7))) * 43758.5453);
        float grain2 = fract(sin(dot(floor(wpos.xz * 2.3 + 40.0), vec2(269.5, 183.3))) * 28001.8384);
        // The snowfield's albedo: the underlying texture kept
        // as VALUE only - its luminance becomes soft shading
        // (dips and drifts), its chroma and contrast go.
        // (v1 flattened the normals over the tinted rock
        // albedo and the field blew out to a featureless
        // white void in the ground capture.)
        float lum = clamp(dot(alb, vec3(0.3333)), 0.0, 1.3);
        vec3 snowCol = vec3(0.88, 0.925, 1.05) * (0.84 + 0.34 * lum);
        // Soft value patches at gameplay scales - v2's grain
        // cells were sub-metre and the field still read as a
        // flat white void in the ground capture.
        snowCol *= 0.895 + 0.21 * vnoise(wpos.xz * 0.021); // ~50u drifts
        snowCol *= 0.945 + 0.11 * vnoise(wpos.xz * 0.33);  // ~3u soft mottle
        // Lunar maps (owner, 2026-12-06): dim snow to regolith grey.
        snowCol *= mix(1.0, 0.7, lunar_detail);
        alb = mix(alb, snowCol, ws);
        // The snowfield's relief (owner, 2026-12-07 round 12:
        // the old flattening let the 90u rock normal's strata
        // read through as straight-edged patches). Snow wears
        // the fracture layer's fine sampling instead: same
        // normal at 24u/34u, depth 0.35 (the 8u/11u sampling
        // read as a quadratic lattice, A/B 2026-12-08).
        vec3 snwDet = mix(texture(rock_nor, wpos.xz / 24.0).rgb,
                          texture(rock_nor, rot38(wpos.xz / 34.0) + 0.41).rgb, vnoise(wpos.xz * 0.05));
        vec3 snwNor = vec3(0.5, 0.5, 1.0) + (snwDet - vec3(0.5, 0.5, 1.0)) * 0.35;
        nrm = mix(nrm, snwNor, ws * 0.9);
        arm.g = mix(arm.g, 0.42 + 0.26 * grain, ws);
        arm.r = mix(arm.r, 1.0, ws);
        // Stones show on the steeps (owner, 2026-11-23: he
        // asked for stone on the mountains and the snow had
        // buried every face): the steep factor computed at
        // the top of this branch from the splat rock
        // weight lays the stone back over the snowfield,
        // capped so the faces stay snow-dusted.
        alb = mix(alb, rock_tint.rgb * rkAlb, steep);
        // The mountains' relief (owner, 2026-12-05
        // round 5): the snowfield stays smooth, but the
        // exposed stone read as polished - where the
        // steep mix lays the rock down, its normal
        // relief is deepened by half again.
        vec3 rkNorDeep = vec3(0.5, 0.5, 1.0) + (rkNor - vec3(0.5, 0.5, 1.0)) * 1.5;
        nrm = mix(nrm, rkNorDeep, steep);
        arm.g = mix(arm.g, rkArm.g, steep);
        arm.r = mix(arm.r, rkArm.r, steep);
    }
    // Macro tonal drift (owner, 2026-12-05 round 3): a
    // +-7% value wander at ~250u scale over everything -
    // repetition is read as much in uniform brightness as
    // in pattern; no two stretches of hillside should wear
    // the same value.
    alb *= 0.93 + 0.14 * vnoise(wpos.xz * 0.004);
    ALBEDO = alb;
    NORMAL_MAP = nrm;
    NORMAL_MAP_DEPTH = 1.05 * (1.0 - far_k * 0.35);
    ROUGHNESS = clamp(arm.g, 0.05, 1.0);
    AO = arm.r;
}
";


  // Splat weights (R rock, G grass, B dirt, A asphalt) from the same
  // heightfield the game logic reads: rock takes steep faces and
  // high ground, dirt breaks the grass in noise patches, asphalt
  // follows the active map's RoadDistance exactly like the flat coloring did.
  public static Material TerrainMaterial() => TerrainMaterialWithSplat(BuildSplat());

  // The staged build's entry: the splat bake runs on a
  // background thread (see SplatAsync) instead of freezing
  // the loading ripple for the whole per-pixel pass.
  public static async Task<Material> TerrainMaterialAsync(Func<Task> nextFrame) =>
      TerrainMaterialWithSplat(await SplatAsync(nextFrame));

  private static ShaderMaterial TerrainMaterialWithSplat(ImageTexture splat)
  {
    var sh = new Shader
    {
      Code = TerrainShader.Replace("WORLD_SIZE",
        Main.TerrainSize.ToString("F1", CultureInfo.InvariantCulture))
    };
    var m = new ShaderMaterial { Shader = sh };
    m.SetShaderParameter("splat", splat);
    // Biome tints over the scanned sets: sand over the dirt
    // and grass channels in the desert; moss-dimmed grass and
    // lighter concrete in the city; Forest stays neutral.
    var (gt, dt, rt, at) = WorldConfig.Biome switch
    {
      WorldConfig.BiomeKind.Desert => (GameTheme.PhotoEnv.DesertGrassTint, GameTheme.PhotoEnv.DesertDirtTint, GameTheme.PhotoEnv.DesertRockTint,
        GameTheme.PhotoEnv.DesertAsphTint),
      WorldConfig.BiomeKind.City => (GameTheme.PhotoEnv.CityGrassTint, GameTheme.PhotoEnv.CityDirtTint, GameTheme.PhotoEnv.CityRockTint,
        GameTheme.PhotoEnv.CityAsphTint),
      _ => (Colors.White, Colors.White, Colors.White, Colors.White)
    };
    string grassSet = "leafy_grass", dirtSet = "forest_floor";
    if (WorldConfig.SnowGround)
    {
      // Snow cover (owner, corrected 2026-11-23): snow
      // replaces the GREEN only - grass and dirt lift to
      // blue-white snow - while the mountains stay grey
      // stone: the rock channel keeps a neutral stone
      // tint. (The first pass lifted every channel to
      // snow white and the whole range washed out.)
      gt = GameTheme.PhotoEnv.SnowGroundTint; dt = gt;
      rt = GameTheme.PhotoEnv.SnowRockTint;
      at = GameTheme.PhotoEnv.SnowAsphTint;
      // No green under snow (owner, 2026-11-22): the
      // grass and dirt channels sample the rock set
      // itself, so no green can show through; under the
      // snow tint it reads as snow-covered ground.
      grassSet = "aerial_rocks_02"; dirtSet = "aerial_rocks_02";
    }
    // Uniform ground zones (owner round 6, corrected
    // round 7): on mission city maps the valley floors
    // (and the Gate City disc) freeze their splat
    // recipe to the pad centre's mix in the shader -
    // same ground as everywhere else, minus the patch
    // blotches. (Round 6 first rendered them as one
    // flat colour: a blue plastic sheet. Replaced.)
    var zones = new Vector4[4];
    if (WorldConfig.IsMission && WorldConfig.Biome == WorldConfig.BiomeKind.City)
    {
      float padR = 120f;
      for (int i = 0; i < 3 && i < Main.SpawnPads.Length; i++)
      {
        zones[i] = new Vector4(Main.SpawnPads[i].X, Main.SpawnPads[i].Y, padR, 1f);
      }

      zones[3] = new Vector4(0f, 0f, CityGrid.Radius, 1f);
    }
    m.SetShaderParameter("solid_zones", zones);
    m.SetShaderParameter("snow_mode", WorldConfig.SnowGround ? 1f : 0f);
    m.SetShaderParameter("lunar_detail", WorldConfig.LunarDay ? 1f : 0f);
    m.SetShaderParameter("snow_steep_lo", GameTheme.PhotoEnv.SnowSteepLo);
    m.SetShaderParameter("snow_steep_hi", GameTheme.PhotoEnv.SnowSteepHi);
    m.SetShaderParameter("snow_steep_pow", GameTheme.PhotoEnv.SnowSteepPow);
    m.SetShaderParameter("snow_steep_ceil", GameTheme.PhotoEnv.SnowSteepCeil);
    m.SetShaderParameter("apron_fade_start", GameTheme.PhotoEnv.ApronFadeStart);
    m.SetShaderParameter("apron_fade_end", GameTheme.PhotoEnv.ApronFadeEnd);
    m.SetShaderParameter("grass_tint", gt);
    m.SetShaderParameter("dirt_tint", dt);
    m.SetShaderParameter("rock_tint", rt);
    m.SetShaderParameter("asph_tint", at);
    m.SetShaderParameter("grass_diff", Tex(grassSet, "diff"));
    m.SetShaderParameter("grass_nor", Tex(grassSet, "nor_gl"));
    m.SetShaderParameter("grass_arm", Tex(grassSet, "arm"));
    m.SetShaderParameter("dirt_diff", Tex(dirtSet, "diff"));
    m.SetShaderParameter("dirt_nor", Tex(dirtSet, "nor_gl"));
    m.SetShaderParameter("dirt_arm", Tex(dirtSet, "arm"));
    m.SetShaderParameter("rock_diff", Tex("aerial_rocks_02", "diff"));
    m.SetShaderParameter("rock_nor", Tex("aerial_rocks_02", "nor_gl"));
    m.SetShaderParameter("rock_arm", Tex("aerial_rocks_02", "arm"));
    m.SetShaderParameter("asph_diff", Tex("aerial_asphalt_01", "diff"));
    m.SetShaderParameter("asph_nor", Tex("aerial_asphalt_01", "nor_gl"));
    m.SetShaderParameter("asph_arm", Tex("aerial_asphalt_01", "arm"));
    Dbg.Print("PHOTO terrain material ready (splat 1024, 4 scanned sets)");
    return m;
  }

  // ---- Scanned props at the duel's own positions ----

}
