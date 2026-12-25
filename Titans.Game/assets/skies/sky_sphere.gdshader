shader_type spatial;

// Sphere sky container (owner, 2026-12-24): the painted
// panorama rides an inverted sphere mesh centred on the
// camera instead of the Environment sky dome. The colour
// is a function of direction only, so the container shape
// alone cannot remove the equirect pole pinch - the top
// row of the texture is stretched around the zenith by
// the mapping itself, on a sphere exactly as on a dome.
// Converting to a cubemap does not remove it either:
// the pinch is baked into the source art, so it lands in
// the centre of the top cubemap face (measured on the
// vendor's own py face - same radial streaks, softer).
// Games avoid the spot by authoring the sky as a cubemap
// or procedurally in the first place, so no pole exists
// in the source. The equivalent fix for a supplied
// equirect is an inpainted pole cap: inside the blend
// band the streaked texels are replaced by the panorama's
// own low-frequency colour (galaxy glow continuity) plus
// sharp procedural nebula and star detail at screen
// resolution - no blur blob, no convergence point.
// Away from the poles the panorama is sampled untouched.

// Depth draw off, depth test on: world surfaces occlude
// the sphere normally. Its radius sits just inside the
// camera far plane, so the only fragments it can win
// against are backdrop apron past that radius - a ring
// about a pixel tall at the horizon edge (measured:
// at radius 2000 the apron horizon visibly curved).
render_mode unshaded, cull_front, depth_draw_never, fog_disabled;

uniform sampler2D panorama : source_color, filter_linear_mipmap, repeat_enable;
// The Environment background energy the dome path used
// (theme.ini lunar_sky_energy on Babylon): a mesh does
// not get BackgroundEnergyMultiplier, so it rides here.
uniform float energy : hint_range(0.0, 3.0) = 1.0;
// Pole cap blend band in |direction.y| (theme.ini [world]
// sky_sphere_pole_blend_start/end): 0.80 is about 37
// degrees from the pole, 0.92 about 23 degrees. Inside
// the band the inpainted cap takes over fully.
// Off when the source pole is authored clean: real
// texels at the zenith, no cap.
uniform bool pole_cap_enabled = false;
uniform float pole_blend_start : hint_range(0.0, 1.0) = 0.80;
uniform float pole_blend_end : hint_range(0.0, 1.0) = 0.92;
// Horizon haze (owner, 2026-12-24): the nebula panorama
// has no horizon line of its own, so the colourful sky
// met the white snow in one sharp switch. The sky blends
// toward a pale snow haze colour as a simple LINEAR
// gradient in elevation angle (owner, 2026-12-25: not
// radial, not band, no power/smoothstep/exponential
// curve - the earlier power curve read as most opaque
// at the centre of the gradient, fading above and
// below). The band is the TOTAL gradient height above
// the VISIBLE horizon line: bottom opaque at the
// snowline, fading linearly to full transparency at
// the band top, so decreasing the band compresses the
// whole gradient into a smaller area. Anchoring the
// bottom at the true horizon (elevation 0) instead
// left a flat full-strength plateau between the
// visible snowline and eye level - the backdrop apron
// edge sits below eye level by the dip angle, and that
// plateau's height did not depend on the band at all,
// so a smaller band only lowered the top edge and cut
// the gradient off (owner, 2026-12-25). horizon_dip
// (radians, set per frame from camera height over the
// apron) shifts the gradient bottom down to the
// visible snowline. Strength 0 turns the haze off.
// theme.ini [world] sky_sphere_horizon_haze_color /
// _band / _strength.
uniform vec3 horizon_haze_color : source_color = vec3(0.70, 0.76, 0.90);
uniform float horizon_band : hint_range(0.001, 0.5) = 0.05;
uniform float horizon_strength : hint_range(0.0, 1.0) = 1.0;
uniform float horizon_dip : hint_range(0.0, 0.2) = 0.0;
// Shapeless fog cover (owner, 2026-12-25): a uniform
// linear band still ends in a straight primitive line
// where it meets the black starfield - other maps hide
// this because their sky at the horizon is already
// pale and close to the fog/terrain colour, and they
// run volumetric fog. Here the band HEIGHT and its
// density near the top vary with azimuth by fbm noise
// glued to sky direction, so the fog top edge is an
// irregular, wispy cover instead of a ruled line.
// Amount 0 restores the straight band. theme.ini
// [world] sky_sphere_horizon_noise_amount / _scale.
uniform float horizon_noise_amount : hint_range(0.0, 1.0) = 0.9;
uniform float horizon_noise_scale : hint_range(0.5, 8.0) = 3.5;

varying vec3 dir;

void vertex() {
	// Local position on the unit sphere is the direction;
	// the mesh is never rotated and its centre rides the
	// camera, so this is the view direction to the surface.
	dir = normalize(VERTEX);
}

float hash12(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float value_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash12(cell);
	float b = hash12(cell + vec2(1.0, 0.0));
	float c = hash12(cell + vec2(0.0, 1.0));
	float d = hash12(cell + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// Nebula variation for the cap, three octaves of value
// noise in cap-planar coordinates (direction x/z, so the
// pattern is glued to the sky, not the screen).
float nebula(vec2 p) {
	return 0.55 * value_noise(p)
		+ 0.28 * value_noise(p * 2.13 + 5.0)
		+ 0.17 * value_noise(p * 4.7 + 9.0);
}

// One star per grid cell, present with the given density.
// Radius is in cap-planar units (about 0.14 degrees), so
// stars stay a few pixels wide at normal FOV and magnify
// with the scope like the painted ones.
float star_layer(vec2 p, float scale, float density, float brightness) {
	vec2 grid = p * scale;
	vec2 cell = floor(grid);
	if (hash12(cell + 13.0) >= density) {
		return 0.0;
	}
	vec2 centre = vec2(hash12(cell), hash12(cell + 7.0));
	float dist = length(grid - cell - centre);
	float magnitude = 0.35 + 0.65 * pow(hash12(cell + 29.0), 2.0);
	return magnitude * exp(-dist * dist * 220.0) * brightness;
}

void fragment() {
	vec3 d = normalize(dir);
	// Equirect mapping matched to the dome path by
	// measurement against its captures (zenith, slope
	// vista and slope close headings; sky-region
	// correlation 0.99, frame mean-abs-diff about 1):
	// the built-in panorama material under
	// TunePaintedSky's 180-degree SkyRotation nets out
	// to -atan(x, z) + 53 degrees, not the star-layer
	// shader's atan(x, -z). The 53-degree offset is the
	// fitted value that reproduces the dome headings.
	vec2 uv = vec2(fract(-atan(d.x, d.z) / 6.2831853 + 0.1472),
			acos(clamp(d.y, -1.0, 1.0)) / 3.1415927);
	// Explicit gradients with the longitude wrap folded
	// out: the atan discontinuity otherwise spikes the
	// mip level along one meridian (a dashed seam line).
	vec2 grad_x = dFdx(uv);
	vec2 grad_y = dFdy(uv);
	grad_x.x -= round(grad_x.x);
	grad_y.x -= round(grad_y.x);
	vec3 col = textureGrad(panorama, uv, grad_x, grad_y).rgb;
	float pole = pole_cap_enabled ? smoothstep(pole_blend_start, pole_blend_end, abs(d.y)) : 0.0;
	if (pole > 0.0) {
		// Inpainted cap: the panorama's low-frequency
		// colour at this direction (coarse mip, so the
		// galaxy glow entering the cap continues across
		// it) plus sharp detail the source art cannot
		// carry at the pole - nebula variation tinted to
		// the sky's purple and two star layers matched
		// to the surrounding star density.
		vec3 cap = textureLod(panorama, uv, 6.0).rgb;
		vec2 cap_p = vec2(d.x, d.z);
		float neb = nebula(cap_p * 6.0 + 3.0) - 0.5;
		cap += neb * 0.35 * cap; // variation in the sky's own tint
		float stars = star_layer(cap_p, 90.0, 0.55, 0.85)
			+ star_layer(cap_p, 170.0, 0.35, 0.5);
		cap += stars * vec3(0.9, 0.92, 1.0);
		col = mix(col, cap, pole);
	}
	// Horizon haze: simple linear gradient in elevation
	// angle, anchored at the visible horizon line
	// (elevation -horizon_dip, the apron-edge snowline).
	// Maximum (full strength) at that line, fading
	// linearly to zero one band above it - the band is
	// the whole gradient height, so a smaller band
	// compresses the gradient instead of cutting it.
	float elevation = asin(clamp(d.y, -1.0, 1.0));
	float band_angle = asin(clamp(horizon_band, 0.001, 1.0));
	float above = elevation + horizon_dip;
	float haze = 0.0;
	if (above < band_angle * 2.0) {
		// Azimuth noise on the unit circle: seamless all
		// the way around, glued to the sky. Two samples
		// at different scales break both the top edge
		// height and the density just under it.
		vec2 az = normalize(d.xz + vec2(0.0001));
		float n_edge = nebula(az * horizon_noise_scale + 11.0);
		float n_wisp = nebula(az * horizon_noise_scale * 2.7
			+ vec2(above * 18.0, 4.0));
		float local_band = band_angle
			* (1.0 + horizon_noise_amount * (n_edge - 0.5) * 2.0);
		float t = clamp(above / max(local_band, 0.0001), 0.0, 1.0);
		haze = horizon_strength * (1.0 - t);
		// Wispy density toward the top, solid at the
		// snowline (t=0 keeps full strength so the fog
		// colour still meets the fogged apron).
		haze *= mix(1.0, 0.30 + 0.95 * n_wisp,
			horizon_noise_amount * t);
	}
	col = mix(col, horizon_haze_color, haze);
	ALBEDO = col * energy;
}
