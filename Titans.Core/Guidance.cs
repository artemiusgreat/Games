using System;
using System.Numerics;

namespace Titans.Core;

// Rocket guidance blend (step 3, phase 3): a rocket launched
// from an off-axis pod opens on its own pod arc and blends
// onto the solved arc over the whole flight. The position is
// an explicit smoothstep blend between the pod-launched arc
// and the axis arc - the two differ by the constant offset
// (origin - start), so the blend is the pod arc shifted by
// beta * offset - and the velocity is that blend's exact
// derivative. At the end of the window the rocket sits ON
// the solved arc with the arc's own velocity, so the
// ballistic continuation is the exact solution.
public static class Guidance
{
  // The blend runs over this fraction of the flight. It is
  // the WHOLE flight (owner, 2026-12-10): at 0.8 the blend
  // finished at 80% of the flight, so the two pods' rockets
  // had already merged onto the one solved arc and flew
  // the last stretch as a single straight file - the
  // screenshot's line halfway to the target. With the
  // window equal to the flight, beta reaches 1 only at
  // arrival: the rockets ride their own offset paths and
  // meet exactly at the aim point, never before it.
  public const float BlendFlightFraction = 1.0f;

  // Floor for the INITIAL blend window (a fresh launch).
  public const float InitialBlendMin = 0.55f;

  // Floor for a mid-flight RE-SOLVE window (a locked salvo
  // steering onto a moved target).
  public const float ResolveBlendMin = 0.3f;

  // Below this time-of-flight a locked salvo stops steering
  // and flies out its arc.
  public const float MinSteerTof = 0.05f;

  public static float InitialDuration(float tof) => Math.Max(InitialBlendMin, tof * BlendFlightFraction);

  public static float ResolveDuration(float tof) => Math.Max(ResolveBlendMin, tof * BlendFlightFraction);

  // Smoothstep blend factor at a point in the window.
  public static float Blend(float time, float duration)
  {
    float u = Math.Clamp(time / duration, 0f, 1f);
    return u * u * (3f - 2f * u);
  }

  // The blend factor's time derivative (0 once the window ends).
  public static float BlendRate(float time, float duration)
  {
    if (time >= duration)
    {
      return 0f;
    }

    float u = Math.Clamp(time / duration, 0f, 1f);
    return 6f * u * (1f - u) / duration;
  }

  public static Vector3 Position(Vector3 start, Vector3 vel0, float gravity, float time, Vector3 delta, float beta) =>
    start + vel0 * time - Vector3.UnitY * (0.5f * gravity * time * time) + delta * beta;

  public static Vector3 Velocity(Vector3 vel0, float gravity, float time, Vector3 delta, float betaRate) =>
    vel0 - Vector3.UnitY * (gravity * time) + delta * betaRate;
}
