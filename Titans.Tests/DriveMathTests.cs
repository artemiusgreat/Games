using System;
using Titans.Core;
using Xunit;

namespace Titans.Tests;

// The command-to-drive conversion (step 3, phase 4a),
// pinned to the game's numbers: the player turns at 1.35
// rad/s scaled by leg condition, NPC steering clamps at
// 0.7 rad/s unscaled, run triples forward pace, reverse
// walks at 0.55.
public class DriveMathTests
{
  private static float Wrap(float a)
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

  [Fact]
  public void TurnStepScalesWithLegFactorForThePlayer()
  {
    Assert.Equal(1.35f * 0.1f, DriveMath.TurnStep(1f, 1.35f, 1f, 0.1f), 3);
    Assert.Equal(1.35f * 0.55f * 0.1f, DriveMath.TurnStep(1f, 1.35f, 0.55f, 0.1f), 3);
    Assert.Equal(0f, DriveMath.TurnStep(0f, 1.35f, 1f, 0.1f), 3);
  }

  [Fact]
  public void TurnAxisTowardSaturatesAtTheRateCap()
  {
    // A full radian of bearing error at the NPC rate is a
    // full-axis turn; a small error is proportional.
    Assert.Equal(1f, DriveMath.TurnAxisToward(1f, 0f, 0.7f, 0.1f, Wrap), 3);
    Assert.Equal(-1f, DriveMath.TurnAxisToward(-1f, 0f, 0.7f, 0.1f, Wrap), 3);
    Assert.Equal(0.035f / 0.07f, DriveMath.TurnAxisToward(0.035f, 0f, 0.7f, 0.1f, Wrap), 3);
  }

  [Fact]
  public void TurnAxisTowardWrapsAcrossTheSeam()
  {
    // Desired just past -pi, current just before +pi: the
    // short way around is positive, never the long way
    // through zero. A 0.1 rad gap saturates the 0.07 step;
    // a 0.02 rad gap is proportional.
    Assert.Equal(1f, DriveMath.TurnAxisToward(-MathF.PI + 0.05f, MathF.PI - 0.05f, 0.7f, 0.1f, Wrap), 3);
    Assert.Equal(0.02f / 0.07f, DriveMath.TurnAxisToward(-MathF.PI + 0.01f, MathF.PI - 0.01f, 0.7f, 0.1f, Wrap), 3);
  }

  [Fact]
  public void SpeedForRunsTheLadder()
  {
    Assert.Equal(4f, DriveMath.SpeedFor(1f, false, 4f, 3f, 0.55f), 3);
    Assert.Equal(12f, DriveMath.SpeedFor(1f, true, 4f, 3f, 0.55f), 3);
    Assert.Equal(-4f * 0.55f, DriveMath.SpeedFor(-1f, true, 4f, 3f, 0.55f), 3); // reverse never runs
    Assert.Equal(0f, DriveMath.SpeedFor(0f, true, 4f, 3f, 0.55f), 3);
    Assert.Equal(2f, DriveMath.SpeedFor(0.5f, false, 4f, 3f, 0.55f), 3);
  }

  [Fact]
  public void ThrottleForIsTheFractionOfTheCap()
  {
    Assert.Equal(0.55f, DriveMath.ThrottleFor(2.2f, 4f), 3);
    Assert.Equal(1f, DriveMath.ThrottleFor(4f, 4f), 3);
    Assert.Equal(1f, DriveMath.ThrottleFor(9f, 4f), 3); // pace never exceeds the cap; clamp keeps the axis sane regardless
    Assert.Equal(0f, DriveMath.ThrottleFor(1f, 0f), 3);
  }
}
