using System;

namespace Titans.Core;

// The command-to-drive conversion every rider shares
// (step 3, phase 4): a controller's axes become the legs'
// yaw step and the drive speed. The numbers that differ
// per controller (turn rate, whether leg damage scales the
// turn, the run and reverse factors) arrive as parameters
// from the game layer, which owns those tunings; the shape
// of the conversion is one implementation for the player
// and every NPC.
public static class DriveMath
{
  // One tick of leg turn: the axis (-1..1) scaled by the
  // controller's turn rate and, for the player, by the
  // rider's leg condition (a wrecked leg turns slower by
  // the same factor it walks slower - the SpeedFactor).
  // NPC steering passes legFactor 1: their clamp never
  // scaled with leg state.
  public static float TurnStep(float turnAxis, float turnRate, float legFactor, float deltaSeconds)
  {
    float axis = Math.Clamp(turnAxis, -1f, 1f);
    return axis * turnRate * legFactor * deltaSeconds;
  }

  // Wrap an angle to [-pi, pi]: the same while-loop wrap
  // the game's RiderWalker.WrapAngle performs, so a Core
  // steering decision and the game's own math agree at the
  // seam bit for bit.
  public static float WrapAngle(float a)
  {
    while (a > MathF.PI)
    {
      a -= MathF.Tau;
    }

    while (a < -MathF.PI)
    {
      a += MathF.Tau;
    }

    return a;
  }

  // The steering axis that turns the legs from the current
  // yaw toward a desired yaw at the controller's rate: the
  // NPC brains' rate-capped clamp, expressed as a command
  // axis (the fraction of this tick's full turn step the
  // bearing error needs, saturated at 1).
  public static float TurnAxisToward(float desiredYaw, float currentYaw, float turnRate, float deltaSeconds)
  {
    float step = turnRate * deltaSeconds;
    if (step <= 0f)
    {
      return 0f;
    }

    float dy = WrapAngle(desiredYaw - currentYaw);
    return Math.Clamp(dy / step, -1f, 1f);
  }

  // Drive speed from the throttle axis: forward at walk
  // pace (run factor when RunHeld), reverse at the reverse
  // factor. The thruster bonus is the caller's addition -
  // it depends on the walker's live thrust state.
  public static float SpeedFor(float throttle, bool runHeld, float maxSpeed, float runFactor, float reverseFactor)
  {
    if (throttle > 0f)
    {
      return throttle * maxSpeed * (runHeld ? runFactor : 1f);
    }

    if (throttle < 0f)
    {
      return throttle * maxSpeed * reverseFactor;
    }

    return 0f;
  }

  // The throttle axis that requests an absolute speed: the
  // NPC brains think in pace (never above the chassis cap),
  // the command speaks in fractions of it.
  public static float ThrottleFor(float speed, float maxSpeed)
  {
    if (maxSpeed <= 0f)
    {
      return 0f;
    }

    return Math.Clamp(speed / maxSpeed, -1f, 1f);
  }
}
