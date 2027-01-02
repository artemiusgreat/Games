using Godot;
using Titans.Definitions;

namespace Titans;

// NPC detour steering around map solids (owner bug,
// 2026-12-14: Hades could not walk around Outpost C -
// every brain steered straight at its target and the
// building push-out only slides along walls, so a rider
// whose straight line crossed a U pinned on it forever).
// The shared brains ask TryDetourYaw before their normal
// steering: when the straight segment to the target
// crosses a solid footprint, steer to the committed
// waypoint around it instead. The waypoint is held until
// the direct segment clears (hysteresis - no side
// flip-flop), replanned on arrival or target change, and
// a replan that lands back at the rider's feet cools
// down instead of looping. The pinned-gait freeze is
// untouched: the desired yaw changes, the root moves,
// Pinned clears on its own. Zero allocation: the query
// is plain loops over the map's solid table.
public partial class Titans
{
  // One rider's committed detour (Ally/Foe records and
  // the enemy seat each carry one).
  private struct DetourState
  {
    public bool Active;
    public Vector2 Point;
    public Vector2 PrevPoint;
    public Vector2 Target;
    public float Cooldown;
  }

  private const float DetourArriveDist = 7f;    // waypoint counts as reached inside this
  private const float DetourRetargetDist = 25f; // target moved this far: replan from scratch
  private const float DetourMinTargetDist = 20f; // closer than this, wall slide finishes the approach
  private const float DetourCooldownSeconds = 5f; // after a no-progress replan, steer direct this long
  // NPCs keep this distance from buildings (owner,
  // 2027-01-02), team members included - unless the
  // destination itself sits inside the clearance
  // (following the player beside a building), when
  // the plain rider radius applies: the only way.
  private const float BuildingClearance = 7f;

  private static bool TryDetourYaw(RiderWalker w, RiderSpec spec, Vector3 targetPos,
      ref DetourState state, float dt, out float desiredYaw)
  {
    desiredYaw = 0f;
    var from = new Vector2(w.RootPos.X, w.RootPos.Z);
    var to = new Vector2(targetPos.X, targetPos.Z);
    if (state.Cooldown > 0f)
    {
      state.Cooldown -= dt;
      state.Active = false;
      return false;
    }

    if (from.DistanceTo(to) < DetourMinTargetDist)
    {
      state.Active = false;
      return false;
    }

    if (state.Active && state.Target.DistanceTo(to) > DetourRetargetDist)
    {
      state.Active = false;
    }

    float steerRadius = Maps.Active.PointInSolid(to, spec.Radius + BuildingClearance)
      ? spec.Radius
      : spec.Radius + BuildingClearance;
    if (!Maps.Active.SegmentBlocked(from, to, steerRadius,
          state.Active ? state.PrevPoint : from, out var waypoint))
    {
      state.Active = false;
      return false;
    }

    if (!state.Active || from.DistanceTo(state.Point) < DetourArriveDist)
    {
      if (from.DistanceTo(waypoint) < DetourArriveDist)
      {
        // The best way around starts where the rider
        // already stands and the direct line is still
        // blocked: no progress to make here - cool down
        // and let the normal steering (and wall slide)
        // work instead of orbiting the waypoint.
        state.Active = false;
        state.Cooldown = DetourCooldownSeconds;
        return false;
      }

      if (!state.Active)
      {
        Dbg.Print($"DETOUR {w.Name} around solid via ({waypoint.X:F0},{waypoint.Y:F0})");
      }

      state.PrevPoint = state.Active ? state.Point : from;
      state.Active = true;
      state.Point = waypoint;
      state.Target = to;
    }

    var toPoint = state.Point - from;
    desiredYaw = RiderWalker.YawOf(new Vector3(toPoint.X, 0f, toPoint.Y).Normalized());
    return true;
  }
}
