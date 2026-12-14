using Godot;
using Titans.Core;

namespace Titans;

// Titans module: Follow formation stations and the walk-to-
// station steering (split from Titans.TeamAi.cs, 2026-12-11,
// when the arrival easing outgrew that file's line cap).
public partial class Titans
{
  // The ally's station when it is not engaging: a loose
  // echelon behind the leader, spread by team position.
  // Widened 2026-11-18 (owner): more minimum distance
  // between all riders of the team under Follow me -
  // leader to follower ~26-31u, follower to follower
  // ~34u (was ~17-22u / 22u).
  private Vector3 FormationPoint(Ally a)
  {
    var f = new Vector3(-Mathf.Sin(this.PlayerYaw), 0f, -Mathf.Cos(this.PlayerYaw)); // leader forward
    var r = new Vector3(-f.Z, 0f, f.X);                                       // leader right
    int idx = this.Allies.IndexOf(a);
    float side = 0f;
    if (idx == 0) { side = -FormationSideOffset; }
    else if (idx == 1) { side = FormationSideOffset; }
    float back = idx == 2 ? FormationBackOffsetRear : FormationBackOffset;
    return this.Player.RootPos + r * side - f * back;
  }

  // Walk to a point and stop there - the patrol steering
  // idiom (turn-clamped heading, torso on the walk bearing).
  private void MoveToward(Ally a, Vector3 point, float dt)
  {
    var w = a.Walker;
    var to = new Vector3(point.X - w.RootPos.X, 0f, point.Z - w.RootPos.Z);
    float dist = to.Length();
    if (dist < FormationStopDist)
    {
      Titans.ApplyDriveCommand(w, a.Parts, a.Spec, RiderCommand.Neutral, dt,
          NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: false);
      return;
    }
    float yawTo = RiderWalker.YawOf(to.Normalized());
    // Movement under an explicit order is RUN (owner,
    // 2026-12-06; supersedes the 2026-12-05 rule that the
    // team runs only when the player runs): a teammate
    // travelling to its station runs, never walks. Full
    // walk throttle with the run flag set - the shared
    // drive applies RunFactor, the leader's own x3.
    // Arrival easing (owner, 2026-12-11: "why sometimes
    // team members keep walking in circles? Look at the
    // footprints. Can they stay stand still?"): at full
    // run the turn radius is ~18u (12.5u/s at the 0.7
    // rad/s steering clamp), far wider than the 7u stop
    // disc - an ally arriving off-axis missed the disc,
    // the station went behind it, and it arced around
    // the point in a ring of footprints. Pace now eases
    // down across the last FormationArrivalRange so the
    // turn radius shrinks below the remaining distance
    // and the ally spirals in and stands still; far
    // regrouping still runs at full pace.
    float arrival = Mathf.Clamp(
        (dist - FormationStopDist) / FormationArrivalRange,
        FormationMinPaceFraction, 1f);
    bool run = true;
    float pace = a.Spec.MaxSpeed * arrival;
    // Hold the universal separation (owner, 2026-11-15):
    // never steer into another rider's space, the leader's
    // above all - the formation stop radius alone let a
    // follower end its approach inside the leader's
    // separation and grind against the collision pass.
    // When the way to the station is blocked, sidestep
    // around the rider at the boundary instead of halting
    // nose-first: the station may lie straight past him.
    // The sidestep used to SNAP the legs yaw to the offset
    // in one tick; on the command path (step 3, phase 4d)
    // the offset names the desired yaw and the shared
    // steering clamp arcs the legs onto it - the avoidance
    // is the same, the turn is the standard NPC turn.
    float desiredYaw = yawTo;
    // Route around buildings on the way to the station
    // (owner bug, 2026-12-14); the torso still faces the
    // station point.
    if (Titans.TryDetourYaw(w, a.Spec, point, ref a.Detour, dt, out float detourYaw))
    {
      desiredYaw = detourYaw;
    }

    float turnedYaw = a.Yaw + DriveMath.TurnStep(
        DriveMath.TurnAxisToward(yawTo, a.Yaw, NpcTurnRate, dt), NpcTurnRate, 1f, dt);
    if (this.RiderAhead(w, turnedYaw))
    {
      if (!this.RiderAhead(w, turnedYaw + SidestepAngle)) { desiredYaw += SidestepAngle; }
      else if (!this.RiderAhead(w, turnedYaw - SidestepAngle)) { desiredYaw -= SidestepAngle; }
      else
      {
        pace = 0f;
      }
    }
    var cmd = Titans.AiDriveCommand(desiredYaw, a.Yaw, pace, a.Spec.MaxSpeed, yawTo, dt, run);
    a.Yaw = Titans.ApplyDriveCommand(w, a.Parts, a.Spec, cmd, dt,
        NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: true);
  }

}
