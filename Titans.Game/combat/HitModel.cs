using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Shared hit model for every weapon in the duel (hitscan and projectiles
// alike), so a laser, an autocannon shell and a rocket all agree on what
// they hit:
//   - riders   = vertical cylinders (duel collision radius, full height
//               standing on the terrain under the root) with legs/torso/
//               head zones by height fraction -- the zone is what the
//               breakable-parts step will consume later.
//   - props   = vertical cylinders (circle + base height + height) for
//               trees.
//   - terrain = segment sampling against Main.HeightAt every
//               TerrainStep units, bisected for a decent contact point.
// Built surfaces (roofs, ramps, discs) are NOT hit-tested here any
// more (owner, 2026-11-25: buildings and platforms left the maps;
// Main still keeps those registries for walker ground height, but
// weapons no longer collide with them). Exception (2026-12-05): a
// map that supplies its own geometry (Babylon's FBX scene) hooks
// WorldRay below, and its buildings ARE hit-tested - exactly.
// Rays are unit-direction + max distance; projectiles call the same entry
// with their per-step segment length, which makes the test swept (no
// tunneling at 60 u/s).
public sealed class HitModel
{
  // Shared zero-guard for the quadratic / squared-length
  // tests (owner, 2026-11-25: one named constant for the
  // value, not a literal per site).
  private const float Epsilon = 1e-8f;
  // The ray must be genuinely descending before the flat
  // top-disc test applies.
  private const float DescentEpsilon = 1e-6f;
  // Slack on a cylinder's height band, so a hit exactly at
  // the sole or the cap still counts.
  private const float HeightTolerance = 0.001f;
  // Terrain sampling step and bisection refinement count.
  private const float TerrainStep = 0.4f;
  private const int TerrainRefineSteps = 7;
  // Rider hit zones by height fraction: below LegsZoneTop
  // is legs, below TorsoZoneTop is torso, above is head.
  private const float LegsZoneTop = 0.42f;
  private const float TorsoZoneTop = 0.86f;
  // A breakable part embedded in the torso (Ares' chest
  // cannons) sits inside the rider capsule, so the
  // capsule entry is ahead of the part's own box and the
  // box attribution would be discarded. Within this
  // reach behind the capsule entry, the part box wins
  // the attribution - the shot visibly struck the part.
  // Measured on Ares: capsule entry 1.63u ahead of the
  // chest cannon's box entry on a frontal ray.
  private const float PartBoxReach = 2.0f;
  public struct Result
  {
    public bool Hit { get; set; }
    public float T { get; set; }
    public Vector3 Point { get; set; }
    public string Target { get; set; }   // rider id (Roles.Player/Roles.Enemy), Roles.Prop, Roles.Terrain, "" = nothing
    public HitZone Zone { get; set; }    // rider hits only: Legs / Torso / Head (Splash stamped by damage)
    public float ZoneFrac { get; set; }  // rider hits only: 0 at the sole, 1 at the top
    public PartId Part { get; set; }     // rider hits only: breakable part id (via PartResolver), None if unset
  }

  // Optional breakable-parts hook: (rider id, world hit point) -> part id.
  // Set by the duel once the part registries exist; null in other scenes.
  public Func<string, Vector3, PartId> PartResolver { get; set; }

  // Optional breakable-parts ray hook: (rider id, origin, unit dir,
  // maxDist) -> (t, partId) of the nearest part-volume box hit along
  // the ray, t < 0 when none. Parts protrude outside the rider capsule
  // (arms, LRM pods), so aimed fire at them can only register through
  // the boxes; the capsule alone would sail past. Null in other scenes.
  public Func<string, Vector3, Vector3, float, (float T, PartId Part)> PartRayCast { get; set; }

  // Optional world-mesh ray hook: (origin, unit dir,
  // maxDist) -> nearest hit distance against the active
  // map's own geometry, < 0 when none. Set on maps that
  // supply their meshes (Babylon's authored FBX scene);
  // while set it REPLACES the heightfield terrain test,
  // so shots meet the exact surface - buildings, roofs
  // and crests included (owner, 2026-12-05). Null on
  // heightfield maps.
  public Func<Vector3, Vector3, float, float> WorldRay { get; set; }

  public sealed class PropCyl
  {
    public Vector2 P { get; set; }
    public float R { get; set; }
    public float BaseY { get; set; }
    public float Height { get; set; }
  }

  public sealed class RiderCap
  {
    public string Id { get; set; }
    public Func<Vector3> Root { get; set; } // live root position provider
    public float Radius { get; set; }
    public float Height { get; set; }
    // Live state provider (owner, 2026-12-05): a destroyed
    // rider's remains do not intercept weapons - shots and
    // splash pass over the wreck to whatever stands behind
    // it. Null means always solid (props of the table).
    public Func<bool> Alive { get; set; }
  }

  public List<PropCyl> Props { get; }
  public List<RiderCap> Riders { get; }

  public HitModel()
  {
    this.Props = new();
    this.Riders = new();
  }

  // inflateProps widens PROP cylinders for this cast only (the
  // laser's hit thickness - the beam visual stays hair-thin).
  public Result Ray(Vector3 from, Vector3 dir, float maxDist, string ignoreId, float inflateProps = 0f,
      HashSet<string> ignoreIds = null)
  {
    dir = dir.Normalized();
    var best = new Result { Hit = false, T = maxDist, Target = "", Zone = HitZone.None, ZoneFrac = 0f, Part = PartId.None };
    float tt = this.WorldRay != null ? this.WorldRay(from, dir, maxDist) : RayTerrain(from, dir, maxDist);
    if (tt >= 0f) { best.Hit = true; best.T = tt; best.Target = Roles.Terrain; }
    foreach (var p in this.Props)
    {
      float t = RayCylinder(from, dir, p.P, p.R + inflateProps, p.BaseY, p.Height, best.T);
      if (t >= 0f) { best.Hit = true; best.T = t; best.Target = Roles.Prop; }
    }
    foreach (var m in this.Riders)
    {
      if (m.Id == ignoreId || (ignoreIds != null && ignoreIds.Contains(m.Id)))
      {
        continue;
      }

      if (m.Alive != null && !m.Alive())
      {
        continue; // a wreck: no weapon collision (see RiderCap.Alive)
      }

      var root = m.Root();
      // The capsule stands on the rider's LIVE sole level
      // (its root), not the terrain: on a deck the root is
      // at deck height while HeightAt still says ground -
      // the capsule used to stay buried under the platform
      // and shots at the visible rider sailed over it.
      float baseY = root.Y;
      float t = RayCylinder(from, dir, new Vector2(root.X, root.Z), m.Radius, baseY, m.Height, best.T);
      PartId boxPart = PartId.None;
      if (this.PartRayCast != null)
      {
        var (tb, pb) = this.PartRayCast(m.Id, from, dir, best.T);
        if (tb >= 0f && (t < 0f || tb < t)) { t = tb; boxPart = pb; }
        else if (tb >= 0f && pb != PartId.Torso && tb <= t + PartBoxReach) { boxPart = pb; }
      }
      if (t >= 0f)
      {
        best.Hit = true; best.T = t; best.Target = m.Id;
        float y = from.Y + dir.Y * t;
        best.ZoneFrac = Mathf.Clamp((y - baseY) / m.Height, 0f, 1f);
        best.Zone = HitZone.Head;
        if (best.ZoneFrac < LegsZoneTop) { best.Zone = HitZone.Legs; }
        else if (best.ZoneFrac < TorsoZoneTop) { best.Zone = HitZone.Torso; }
        best.Part = boxPart;
        if (boxPart == PartId.None && this.PartResolver != null) { best.Part = this.PartResolver(m.Id, from + dir * t); }
      }
    }
    if (best.Hit)
    {
      best.Point = from + dir * best.T;
    }
    else
    {
      best.Point = from + dir * maxDist;
    }

    return best;
  }

  // Ray vs a vertical cylinder (flat top cap included). maxT rejects
  // anything farther than the current best hit. Returns t or -1.
  private static float RayCylinder(Vector3 from, Vector3 dir, Vector2 c, float r,
      float baseY, float height, float maxT)
  {
    float topY = baseY + height;
    float best = -1f;
    float ox = from.X - c.X, oz = from.Z - c.Y;
    float a = dir.X * dir.X + dir.Z * dir.Z;
    if (a > Epsilon)
    {
      float b = ox * dir.X + oz * dir.Z;
      float cc = ox * ox + oz * oz - r * r;
      float disc = b * b - a * cc;
      if (disc >= 0f)
      {
        float t = (-b - Mathf.Sqrt(disc)) / a;
        if (t < 0f && cc < 0f)
        {
          t = 0f; // origin inside the circle
        }

        if (t >= 0f && t <= maxT)
        {
          float y = from.Y + dir.Y * t;
          if (y >= baseY - HeightTolerance && y <= topY + HeightTolerance)
          {
            best = t;
          }
        }
      }
    }
    // Descending onto the flat top disc.
    if (dir.Y < -DescentEpsilon)
    {
      float t = (topY - from.Y) / dir.Y;
      if (t >= 0f && t <= maxT && (best < 0f || t < best))
      {
        float px = from.X + dir.X * t - c.X, pz = from.Z + dir.Z * t - c.Y;
        if (px * px + pz * pz <= r * r)
        {
          best = t;
        }
      }
    }
    return best;
  }

  private static float RayTerrain(Vector3 from, Vector3 dir, float maxDist)
  {
    float prevT = 0f;
    if (from.Y <= Main.HeightAt(from.X, from.Z))
    {
      return 0f;
    }

    for (float t = TerrainStep; t <= maxDist; t += TerrainStep)
    {
      var p = from + dir * t;
      if (p.Y <= Main.HeightAt(p.X, p.Z))
      {
        float lo = prevT, hi = t;
        for (int i = 0; i < TerrainRefineSteps; i++)
        {
          float mid = (lo + hi) * 0.5f;
          var mp = from + dir * mid;
          if (mp.Y <= Main.HeightAt(mp.X, mp.Z))
          {
            hi = mid;
          }
          else
          {
            lo = mid;
          }
        }
        return hi;
      }
      prevT = t;
    }
    return -1f;
  }

  // Distance from a point to a rider's capsule surface (0 when touching):
  // point-to-axis-segment distance minus the radius. Used for splash.
  public float DistanceToRiderSurface(Vector3 point, string id)
  {
    foreach (var m in this.Riders)
    {
      if (m.Id != id)
      {
        continue;
      }

      if (m.Alive != null && !m.Alive())
      {
        return float.MaxValue; // a wreck eats no splash either
      }

      var root = m.Root();
      float baseY = root.Y; // live sole level, as in Ray
      var a = new Vector3(root.X, baseY, root.Z);
      var b = new Vector3(root.X, baseY + m.Height, root.Z);
      var ab = b - a;
      float tt = ab.LengthSquared() > Epsilon
          ? Mathf.Clamp((point - a).Dot(ab) / ab.LengthSquared(), 0f, 1f) : 0f;
      var closest = a + ab * tt;
      return Mathf.Max(point.DistanceTo(closest) - m.Radius, 0f);
    }
    return float.MaxValue;
  }
}
