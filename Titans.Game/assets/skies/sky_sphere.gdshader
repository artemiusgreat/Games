shader_type spatial;

// Sphere sky container (owner, 2026-12-24): the painted
// panorama rides an inverted sphere mesh centred on the
// camera instead of the Environment sky dome. The colour
// is a function of direction only, so the container shape
// alone cannot remove the equirect pole pinch - the top
// row of the texture is stretched around the zenith by
// the mapping itself, on a sphere exactly as on a dome.
// What removes the pinch is the pole fade below: near a
// pole the sample blends to a coarse mip (the angular
// average of the streaks) and then to the pole row's own
// average colour, so the radial convergence spot dissolves
// into a smooth nebula glow in the pole's true colour.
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
// Pole fade band in |direction.y| (theme.ini [world]
// sky_sphere_pole_blend_start/end): 0.85 is about 32
// degrees from the pole, 0.98 about 11 degrees.
uniform float pole_blend_start : hint_range(0.0, 1.0) = 0.85;
uniform float pole_blend_end : hint_range(0.0, 1.0) = 0.98;

varying vec3 dir;

void vertex() {
	// Local position on the unit sphere is the direction;
	// the mesh is never rotated and its centre rides the
	// camera, so this is the view direction to the surface.
	dir = normalize(VERTEX);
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
	float pole = smoothstep(pole_blend_start, pole_blend_end, abs(d.y));
	if (pole > 0.0) {
		// Coarse mip: one texel averages a wide span of
		// longitude, so the radial streaks average out.
		vec3 averaged = textureLod(panorama, uv, 7.0).rgb;
		col = mix(col, averaged, pole);
		// The exact pole: the pole row's average colour
		// (max mip of the top/bottom row), no convergence
		// point left at all.
		float pole_v = d.y > 0.0 ? 0.0 : 1.0;
		vec3 pole_col = textureLod(panorama, vec2(0.5, pole_v), 10.0).rgb;
		col = mix(col, pole_col, smoothstep(0.96, 0.999, abs(d.y)));
	}
	ALBEDO = col * energy;
}
