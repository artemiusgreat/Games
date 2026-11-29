using System;
using System.Numerics;

namespace Titans.Core;

// The solved ballistic arc for one rocket (step 3, phase 3:
// the fire models' math lives in Core; the game layer owns
// the nodes, the casts and the FX). The solve is the game's
// standing rule: the lob is solved for the TRUE aim point at
// any range - what is capped is the TIME OF FLIGHT, not the
// range, so the rocket passes exactly through the aim point
// and long shots simply fly faster.
public readonly struct ArcSolution
{
  public ArcSolution(Vector3 velocity, float speed, float timeOfFlight, float gravity)
  {
    this.Velocity = velocity;
    this.Speed = speed;
    this.TimeOfFlight = timeOfFlight;
    this.Gravity = gravity;
  }

  // Launch velocity along the solved (unperturbed) direction.
  public Vector3 Velocity { get; }

  // Scalar launch speed: distance / time of flight.
  public float Speed { get; }

  public float TimeOfFlight { get; }

  public float Gravity { get; }

  // The same arc flown along a perturbed direction (the
  // per-pack dispersion cone): same speed, same up-compensation.
  public Vector3 VelocityAlong(Vector3 direction) =>
    direction * this.Speed + Vector3.UnitY * (0.5f * this.Gravity * this.TimeOfFlight);
}

public static class Ballistics
{
  public static ArcSolution Solve(Vector3 from, Vector3 to, float baseSpeed, float gravity, float tofMax, float minDistance = 0f)
  {
    var delta = to - from;
    float dist = Math.Max(delta.Length(), minDistance);
    float tof = Math.Min(dist / baseSpeed, tofMax);
    float speed = dist / tof;
    var velocity = delta.Length() > 0f
      ? (delta / delta.Length()) * speed + Vector3.UnitY * (0.5f * gravity * tof)
      : Vector3.UnitY * (0.5f * gravity * tof);
    return new ArcSolution(velocity, speed, tof, gravity);
  }
}
