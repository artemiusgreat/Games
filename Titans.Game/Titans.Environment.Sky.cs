using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: terrain, props, destructibles, debris chunks, collisions.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  // The tiled sky's base repeat count (the shader's own
  // default is also 3.0): set explicitly on the material
  // at build, because an unset shader parameter reads
  // back as 0, not as the shader default. The star layer's
  // base scale is set the same way, for the same reason.
  // (A sniper-zoom counter-scale on these values lived
  // here 2026-11-30..12-05; the owner removed it: the
  // per-frame rescale cost frames and made the sky swim
  // while zooming - the sky now magnifies with the scope
  // like everything else in it.)
  private const float TiledSkyRepeats = 3f;
  private const float StarLayerBaseScale = 1f;

  private static void ApplyMapSky(Environment env, DirectionalLight3D sun)
  {

    // Tiled sky (owner, 2026-11-25): Babylon trials his
    // seamless star tile - the triplanar tiled-sky shader
    // repeats it over the dome at one uniform scale, so
    // nothing stretches and the zenith does not streak.
    // Takes precedence over the painted panorama; the
    // lighting tune below is shared by both paths.
    var tilePath = WorldConfig.SkyTile;
    if (!string.IsNullOrEmpty(tilePath)
        && ResourceLoader.Load<Texture2D>(tilePath) is Texture2D tileTex
        && ResourceLoader.Load<Shader>(Paths.TiledSkyShader) is Shader tileShader)
    {
      var tm = new ShaderMaterial { Shader = tileShader };
      tm.SetShaderParameter("tile", tileTex);
      tm.SetShaderParameter("repeats", Titans.TiledSkyRepeats);
      env.Sky = new Sky { SkyMaterial = tm };
      TunePaintedSky(env, sun);
      Dbg.Print($"SKY tiled sky applied: {tilePath}");
      return;
    }
    var path = WorldConfig.SkyTex;
    if (string.IsNullOrEmpty(path))
    {
      return;
    }

    var tex = ResourceLoader.Load<Texture2D>(path);
    if (tex == null) { Dbg.Err($"SKY texture missing: {path}"); return; }
    // Hybrid sky (owner's pick, 2026-11-13): where the
    // contract asks for it, the painted panorama is sampled
    // by a sky shader that adds a procedural star layer -
    // the photo keeps the nebula, the stars go sharp. Any
    // other painted sky keeps the plain panorama material.
    bool starsOn = false;
    Material skyMat;
    if (WorldConfig.SkyStars && ResourceLoader.Load<Shader>(Paths.StarLayerShader) is Shader starShader)
    {
      var sm = new ShaderMaterial { Shader = starShader };
      sm.SetShaderParameter("panorama", tex);
      sm.SetShaderParameter("star_scale", StarLayerBaseScale);
      skyMat = sm;
      starsOn = true;
    }
    else
    {
      skyMat = new PanoramaSkyMaterial { Panorama = tex };
    }

    env.Sky = new Sky { SkyMaterial = skyMat };
    TunePaintedSky(env, sun);
    Dbg.Print($"SKY map panorama applied: {path}");
    if (starsOn)
    {
      Dbg.Print("SKY star layer: procedural stars over the photo (hybrid)");
    }
  }

  // The lighting tune every painted/tiled sky shares:
  // darker sky than the lit scene, ambient decoupled from
  // the sky, moonlight sun, fog kept off the sky itself.
  // Painted-sky lighting tune (naming pass, 2026-11-27).
  private const float PaintedSkyEnergy = 0.48f;    // background energy: the painted sky darker than the lit scene
  private static readonly Color MoonAmbientColor = new(0.62f, 0.72f, 0.95f);
  private const float PaintedSkyExposure = 1.25f;
  private const float MoonAmbientEnergy = 0.9f;
  private const float MoonSunEnergy = 1.1f;
  private const float PaintedSkyShadowOpacity = 0.55f;
  private static readonly Color MoonSunColor = new(0.62f, 0.72f, 1.0f);

  // Lunar day (owner, 2026-12-06, after the Tripo lunar
  // shooter's look): airless noon - one hard sun, ambient
  // down to a whisper so shade goes truly black, no
  // atmosphere (fog and volumetric fog off), SDFGI bounce
  // cut to ground-bounce strength, and the star sky held
  // dark against the bright ground. Applied last in
  // TunePaintedSky, over both the moonlight tune above and
  // PhotoEnv.Tune's biome fog, for LunarDay contracts only.
  private const float LunarSunEnergy = 2.0f;
  private static readonly Color LunarSunColor = new(1.0f, 0.98f, 0.94f);
  private static readonly Color LunarAmbientColor = new(0.45f, 0.52f, 0.68f);
  private const float LunarAmbientEnergy = 0.15f;
  private const float LunarExposure = 0.55f;
  private const float LunarSkyEnergy = 0.35f;
  private const float LunarSdfgiEnergy = 0.3f;

  private static void TunePaintedSky(Environment env, DirectionalLight3D sun)
  {
    // Godot maps the panorama's center to +Z; the paintings
    // are composed to be looked AT, so turn the composition
    // to -Z (the direction of advance on most maps).
    env.SkyRotation = new Vector3(0f, 180f, 0f);
    env.BackgroundEnergyMultiplier = PaintedSkyEnergy; // painted sky darker than the lit scene (owner); 0.48 nets ~0.6 after the 1.25 exposure lift
    env.AmbientLightSource = Environment.AmbientSource.Color; // decouple ambient from the darkened sky, else the scene dims with it
    env.AmbientLightColor = MoonAmbientColor; // bright moonlight ambient (owner: game brighter)
    env.TonemapExposure = PaintedSkyExposure; // overall scene lift; the sky stays darker via BackgroundEnergyMultiplier 0.7 (net 0.88)
    env.AmbientLightEnergy = MoonAmbientEnergy;
    sun.LightEnergy = MoonSunEnergy;
    sun.ShadowOpacity = PaintedSkyShadowOpacity; // real shade depth (owner round 6: rider's shadow was too bright)
    sun.LightColor = MoonSunColor;
    env.FogLightColor = NightHazeColor;
    // The painting carries its own atmosphere: distance fog
    // must not wash the sky itself out (at mission far-plane
    // depths the exponential fog would otherwise replace
    // ~80% of the painting with flat fog color). Fog still
    // applies to terrain and buildings normally.
    env.FogSkyAffect = 0f;
    env.VolumetricFogAlbedo = NightHazeColor;
    if (WorldConfig.LunarDay)
    {
      sun.LightEnergy = LunarSunEnergy;
      sun.LightColor = LunarSunColor;
      env.AmbientLightColor = LunarAmbientColor;
      env.AmbientLightEnergy = LunarAmbientEnergy;
      env.TonemapExposure = LunarExposure;
      env.BackgroundEnergyMultiplier = LunarSkyEnergy;
      env.SdfgiEnergy = LunarSdfgiEnergy;
      env.FogDensity = 0f;
      env.VolumetricFogEnabled = false;
      Dbg.Print("SKY lunar day: hard sun, near-zero ambient, no atmosphere");
    }
  }

}

