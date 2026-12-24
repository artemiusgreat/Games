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

  // Skybox test (owner, 2026-12-24): hide the procedural
  // stars while Babylon trials the supplied night skybox,
  // without deleting the star layer, the tiled star sky, or
  // Babylon's mission flags. Flip this one constant back to
  // true to re-enable both exactly as before.
  private const bool ProceduralStarsEnabled = false;

  private static void ApplyMapSky(Environment env, DirectionalLight3D sun)
  {

    // Tiled sky (owner, 2026-11-25): Babylon trials his
    // seamless star tile - the triplanar tiled-sky shader
    // repeats it over the dome at one uniform scale, so
    // nothing stretches and the zenith does not streak.
    // Takes precedence over the painted panorama; the
    // lighting tune below is shared by both paths.
    var tilePath = WorldConfig.SkyTile;
    if (Titans.ProceduralStarsEnabled && !string.IsNullOrEmpty(tilePath)
        && ResourceLoader.Load<Texture2D>(tilePath) is Texture2D tileTex
        && ResourceLoader.Load<Shader>(Paths.TiledSkyShader) is Shader tileShader)
    {
      var tm = new ShaderMaterial { Shader = tileShader };
      tm.SetShaderParameter("tile", tileTex);
      tm.SetShaderParameter("repeats", GameTheme.World.TiledSkyRepeats);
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
    if (Titans.ProceduralStarsEnabled && WorldConfig.SkyStars && ResourceLoader.Load<Shader>(Paths.StarLayerShader) is Shader starShader)
    {
      var sm = new ShaderMaterial { Shader = starShader };
      sm.SetShaderParameter("panorama", tex);
      sm.SetShaderParameter("star_scale", GameTheme.World.StarLayerBaseScale);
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

  // Lunar day (owner, 2026-12-06, after the Tripo lunar
  // shooter's look): airless noon - one hard sun, ambient
  // down to a whisper so shade goes truly black, no
  // atmosphere (fog and volumetric fog off), SDFGI bounce
  // cut to ground-bounce strength, and the star sky held
  // dark against the bright ground. Applied last in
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
      env.FogDensity = 0f;
      env.VolumetricFogEnabled = false;
      Dbg.Print("SKY lunar day: hard sun, near-zero ambient, no atmosphere");
    }
  }

}

