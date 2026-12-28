using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: terrain, props, destructibles, debris chunks, collisions.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  // Sphere sky container (owner, 2026-12-24): "use sphere
  // as a skybox container instead of boxes or triangles"
  // for the zenith pinch spot. The panorama rides this
  // inverted sphere, centred on the camera every frame
  // (UpdateCamera), sampled by direction in
  // sky_sphere.gdshader with an inpainted pole cap - the
  // cap is what removes the pinch; direction-only sampling
  // pinches identically on any container shape. Radius
  // 3900 sits just inside the camera far plane (4000)
  // and past every gameplay surface; it writes far depth
  // so transparent beams draw over it (depth_draw_never
  // erased skyward lasers, owner 2026-12-27), and the
  // backdrop apron ring beyond the
  // radius is about a pixel tall at the apron edge.
  // 64x32 segments (~2k triangles) keep the direction
  // interpolation error far below a pixel.
  private const float SkySphereRadius = 3900f;
  private const int SkySphereRadialSegments = 64;
  private const int SkySphereRings = 32;
  // Behind-sphere fallback if the mesh is ever culled:
  // the Babylon panorama's dark pole colour, near enough.
  private static readonly Color SkySphereFallbackColor = new(0.04f, 0.04f, 0.05f);

  private void ApplyMapSky(Environment env, DirectionalLight3D sun)
  {
    var path = WorldConfig.SkyTex;
    if (string.IsNullOrEmpty(path))
    {
      return;
    }

    var tex = ResourceLoader.Load<Texture2D>(path);
    if (tex == null) { Dbg.Err($"SKY texture missing: {path}"); return; }
    // Sphere container (owner, 2026-12-24, Babylon): the
    // panorama on an inverted sphere mesh with a pole
    // cap, instead of the Environment dome. The dome
    // sky resource stays set for reflected light; the
    // background itself is a flat fallback colour the
    // sphere always covers.
    if (WorldConfig.SkySphere
        && ResourceLoader.Load<Shader>(Paths.SkySphereShader) is Shader sphereShader)
    {
      var sm = new ShaderMaterial { Shader = sphereShader };
      sm.SetShaderParameter("panorama", tex);
      sm.SetShaderParameter("pole_cap_enabled", WorldConfig.SkyPoleCap);
      sm.SetShaderParameter("pole_blend_start", GameTheme.World.SkySpherePoleBlendStart);
      sm.SetShaderParameter("pole_blend_end", GameTheme.World.SkySpherePoleBlendEnd);
      this.SkySphere = new MeshInstance3D
      {
        Mesh = new SphereMesh
        {
          Radius = Titans.SkySphereRadius,
          Height = Titans.SkySphereRadius * 2f,
          RadialSegments = Titans.SkySphereRadialSegments,
          Rings = Titans.SkySphereRings
        },
        MaterialOverride = sm,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        GIMode = GeometryInstance3D.GIModeEnum.Disabled,
        IgnoreOcclusionCulling = true
      };
      this.AddChild(this.SkySphere);
      env.Sky = new Sky { SkyMaterial = new PanoramaSkyMaterial { Panorama = tex } };
      env.BackgroundMode = Environment.BGMode.Color;
      env.BackgroundColor = Titans.SkySphereFallbackColor;
      TunePaintedSky(env, sun);
      // A mesh gets no BackgroundEnergyMultiplier: the
      // tuned sky energy rides the shader instead, so
      // theme.ini lunar_sky_energy keeps its meaning.
      sm.SetShaderParameter("energy", env.BackgroundEnergyMultiplier);
      Dbg.Print($"SKY sphere container applied: {path} (pole cap {(WorldConfig.SkyPoleCap ? "on" : "off")})");
      return;
    }
    env.Sky = new Sky { SkyMaterial = new PanoramaSkyMaterial { Panorama = tex } };
    TunePaintedSky(env, sun);
    Dbg.Print($"SKY map panorama applied: {path}");
  }

  // The lighting tune every painted sky shares:
  // darker sky than the lit scene, ambient decoupled from
  // the sky, moonlight sun, fog kept off the sky itself.
  // Painted-sky lighting tune (naming pass, 2026-11-27).

  // Lunar day (owner, 2026-12-06, after the Tripo lunar
  // shooter's look): airless noon - one hard sun, ambient
  // down to a whisper so shade goes truly black, no
  // atmosphere (no fog at all - owner, 2026-12-25:
  // horizon fog removed, airless), SDFGI bounce
  // cut to ground-bounce strength, and the nebula sky
  // held against the bright ground. Applied last in
  // TunePaintedSky, over both the moonlight tune above and
  // PhotoEnv.Tune's biome fog, for LunarDay contracts only.

  private static void TunePaintedSky(Environment env, DirectionalLight3D sun)
  {
    // Godot maps the panorama's center to +Z; the paintings
    // are composed to be looked AT, so turn the composition
    // to -Z (the direction of advance on most maps).
    env.SkyRotation = new Vector3(0f, 180f, 0f);
    // Painted sky darker than the lit scene (owner); 0.48 nets
    // ~0.6 after the 1.25 exposure lift.
    env.BackgroundEnergyMultiplier = GameTheme.World.PaintedSkyEnergy;
    env.AmbientLightSource = Environment.AmbientSource.Color; // decouple ambient from the darkened sky, else the scene dims with it
    env.AmbientLightColor = GameTheme.World.MoonAmbientColor; // bright moonlight ambient (owner: game brighter)
    env.TonemapExposure = GameTheme.World.PaintedSkyExposure; // overall scene lift; the sky stays darker via BackgroundEnergyMultiplier 0.7 (net 0.88)
    env.AmbientLightEnergy = GameTheme.World.MoonAmbientEnergy;
    sun.LightEnergy = GameTheme.World.MoonSunEnergy;
    sun.ShadowOpacity = GameTheme.World.PaintedSkyShadowOpacity; // real shade depth (owner round 6: rider's shadow was too bright)
    sun.LightColor = GameTheme.World.MoonSunColor;
    env.FogLightColor = GameTheme.World.NightHazeColor;
    // The painting carries its own atmosphere: distance fog
    // must not wash the sky itself out (at mission far-plane
    // depths the exponential fog would otherwise replace
    // ~80% of the painting with flat fog color). Fog still
    // applies to terrain and buildings normally.
    env.FogSkyAffect = 0f;
    env.VolumetricFogAlbedo = GameTheme.World.NightHazeColor;
    if (WorldConfig.LunarDay)
    {
      sun.LightEnergy = GameTheme.World.LunarSunEnergy;
      sun.LightColor = GameTheme.World.LunarSunColor;
      env.AmbientLightColor = GameTheme.World.LunarAmbientColor;
      env.AmbientLightEnergy = GameTheme.World.LunarAmbientEnergy;
      env.TonemapExposure = GameTheme.World.LunarExposure;
      env.BackgroundEnergyMultiplier = GameTheme.World.LunarSkyEnergy;
      env.SdfgiEnergy = GameTheme.World.LunarSdfgiEnergy;
      // No fog on the lunar map (owner, 2026-12-25:
      // horizon fog removed): airless - both the plain
      // fog the build enables and PhotoEnv.Tune's
      // volumetric fog are switched off here, last, so
      // nothing hazes the terrain at any distance.
      // Other maps keep their fog untouched.
      env.FogEnabled = false;
      env.VolumetricFogEnabled = false;
      Dbg.Print("SKY lunar day: hard sun, near-zero ambient, no fog");
    }
  }

}

