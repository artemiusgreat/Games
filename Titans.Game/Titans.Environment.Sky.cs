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

  // Sphere sky container (owner, 2026-12-24): "use sphere
  // as a skybox container instead of boxes or triangles"
  // for the zenith pinch spot. The panorama rides this
  // inverted sphere, centred on the camera every frame
  // (UpdateCamera), sampled by direction in
  // sky_sphere.gdshader with an inpainted pole cap - the
  // cap is what removes the pinch; direction-only sampling
  // pinches identically on any container shape. Radius
  // 3900 sits just inside the camera far plane (4000)
  // and past every gameplay surface; depth is never
  // written, and the backdrop apron ring beyond the
  // radius is about a pixel tall at the horizon edge.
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
    // Sphere container (owner, 2026-12-24, Babylon): the
    // panorama on an inverted sphere mesh with a pole
    // cap, instead of the Environment dome. The dome
    // sky resource stays set for reflected light; the
    // background itself is a flat fallback colour the
    // sphere always covers. Procedural stars stay
    // disabled above - this path never adds them.
    if (WorldConfig.SkySphere
        && ResourceLoader.Load<Shader>(Paths.SkySphereShader) is Shader sphereShader)
    {
      var sm = new ShaderMaterial { Shader = sphereShader };
      sm.SetShaderParameter("panorama", tex);
      sm.SetShaderParameter("pole_cap_enabled", WorldConfig.SkyPoleCap);
      sm.SetShaderParameter("pole_blend_start", GameTheme.World.SkySpherePoleBlendStart);
      sm.SetShaderParameter("pole_blend_end", GameTheme.World.SkySpherePoleBlendEnd);
      sm.SetShaderParameter("horizon_haze_color", GameTheme.World.SkySphereHorizonHazeColor);
      sm.SetShaderParameter("horizon_band", GameTheme.World.SkySphereHorizonBand);
      sm.SetShaderParameter("horizon_strength", GameTheme.World.SkySphereHorizonStrength);
      sm.SetShaderParameter("horizon_noise_amount", GameTheme.World.SkySphereHorizonNoiseAmount);
      sm.SetShaderParameter("horizon_noise_scale", GameTheme.World.SkySphereHorizonNoiseScale);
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
      this.SkySphereMaterial = sm;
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
  // atmosphere (volumetric fog off, a whisper of distance
  // haze since 2026-12-24), SDFGI bounce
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
      // Procedural depth fog (owner, 2026-12-25): the
      // sky-shader horizon gradient alone cannot blur the
      // horizon LINE, because that line is geometry - the
      // backdrop apron ends (far-plane clip) against the
      // sky in one pixel step, whatever the gradient above
      // it does. Depth fog fades the far terrain and apron
      // themselves into the horizon colour over distance,
      // so by the edge there is no contrast left to draw a
      // line with; the sky gradient then only has to carry
      // that same colour upward. This replaces the earlier
      // exponential whisper (2026-12-24), which at any
      // density that spared the mid-ground left the apron
      // edge mostly unfogged. Fog is a per-fragment mix in
      // the standard material pipeline - no volumetric
      // pass (that stays off), no extra draw calls, so the
      // cost is negligible. FogSkyAffect stays 0 so the
      // panorama itself is never fogged. Begin past the
      // bound restores the airless look.
      env.FogMode = Environment.FogModeEnum.Depth;
      env.FogDepthBegin = GameTheme.World.LunarFogDepthBegin;
      env.FogDepthEnd = GameTheme.World.LunarFogDepthEnd;
      env.FogDepthCurve = GameTheme.World.LunarFogDepthCurve;
      env.FogLightColor = GameTheme.World.LunarFogColor;
      env.VolumetricFogEnabled = false;
      Dbg.Print("SKY lunar day: hard sun, near-zero ambient, depth fog to horizon");
    }
  }

}

