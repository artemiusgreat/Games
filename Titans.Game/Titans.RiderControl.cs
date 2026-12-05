using Godot;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Titans module: the ONE drive consumer (step 3, phase 4).
// Every rider - the player's and every NPC - is driven by
// a RiderCommand through ApplyDriveCommand; controllers
// (PlayerController in Titans.Player.cs, the AI brains)
// only EMIT commands. The per-controller tunings arrive as
// parameters: the turn rate (the player's 1.35 rad/s vs
// the NPC steering clamp 0.7), whether leg damage scales
// the turn (the player's turns slow with a wrecked leg;
// NPC steering never scaled), and whether the torso lags
// when the head is gone (an NPC aiming trait; the player's
// mouse bearing always snaps). The rider-side outcome -
// yaw integration, the speed ladder, the drive and thrust
// calls - is this single implementation.
public partial class Titans
{
  private static float ApplyDriveCommand(RiderWalker w, RiderParts parts, RiderSpec spec, in RiderCommand cmd,
      float dt, float turnRate, bool legScaledTurn, bool torsoHeadLag, bool applyTorso)
  {
    float legFactor = legScaledTurn ? w.SpeedFactor : 1f;
    float yaw = w.LegsYaw + DriveMath.TurnStep(cmd.Turn, turnRate, legFactor, dt);
    float spd = DriveMath.SpeedFor(cmd.Throttle, cmd.RunHeld, spec.MaxSpeed, RunFactor, ReverseSpeedFactor);
    if (cmd.Throttle > 0f && w.Thrusting)
    {
      spd += ThrusterForwardBonus; // jets burning + forward: the thrusters push the rider too (owner)
    }

    w.SetDrive(yaw, spd);
    // Thrust is set AFTER the speed reads the walker's live
    // thrust state - the same order the input path always
    // had (the bonus keys off last tick's burn).
    w.SetThrust(cmd.ThrusterHeld);
    if (applyTorso)
    {
      float desired = RiderWalker.WrapAngle(cmd.TorsoYaw - yaw);
      if (torsoHeadLag && parts != null && !parts.Alive(PartId.Head))
      {
        // Head destroyed: the twist closes at the headless
        // rate - a visible, measurable lag (the NPC trait
        // TrackTorso always had).
        float step = Mathf.Clamp(RiderWalker.WrapAngle(desired - w.TorsoTwist),
            -HeadlessTorsoRate * dt, HeadlessTorsoRate * dt);
        w.TorsoTwist = w.TorsoTwist + step;
      }
      else
      {
        w.TorsoTwist = desired;
      }

      w.TorsoPitch = cmd.TorsoPitch;
    }

    return yaw;
  }

  // The NPC steering idiom as a command (step 3, phase
  // 4c): turn toward the desired yaw at the NPC clamp,
  // drive at the pace as a fraction of the chassis cap,
  // torso on the target bearing. The brains (patrol
  // points, the range game, formation stations, the
  // orders layer) decide desiredYaw / speed / torsoYaw;
  // the emission is this one shape for every NPC.
  private static RiderCommand AiDriveCommand(float desiredYaw, float currentYaw, float speed, float maxSpeed, float torsoYaw, float dt, bool run = false)
  {
    float turn = DriveMath.TurnAxisToward(desiredYaw, currentYaw, NpcTurnRate, dt);
    float throttle = DriveMath.ThrottleFor(speed, maxSpeed);
    return new RiderCommand(throttle, turn, torsoYaw, 0f, false, 0, false, run);
  }
}
