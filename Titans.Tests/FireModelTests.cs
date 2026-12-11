using System;
using System.Numerics;
using Titans.Core;
using Titans.Definitions;
using Xunit;

namespace Titans.Tests;

// The fire models' math, pinned to the game's behaviour
// (step 3, phase 3a): the rocket solve passes exactly
// through the aim point with only the time of flight
// capped; the guidance blend lands the rocket ON the
// solved arc with the arc's own velocity; the salvo plan
// interleaves the pods with staggered delays.
public class FireModelTests
{
  private const float Tolerance = 0.001f;

  private static Vector3 ArcPosition(Vector3 from, ArcSolution arc, float t) =>
    from + arc.Velocity * t - Vector3.UnitY * (0.5f * arc.Gravity * t * t);

  [Fact]
  public void SolvePassesThroughTheAimPoint()
  {
    var from = new Vector3(3f, 12f, -8f);
    var to = new Vector3(100f, 5f, 40f);
    var arc = Ballistics.Solve(from, to, 36f, 11f, 2.2f, 1f);
    var atArrival = ArcPosition(from, arc, arc.TimeOfFlight);
    Assert.True(Vector3.Distance(atArrival, to) < Tolerance, $"arrived at {atArrival}, aimed at {to}");
  }

  [Fact]
  public void SolveCapsTimeOfFlightNotRange()
  {
    var from = Vector3.Zero;
    var to = new Vector3(1500f, 0f, 0f);
    var arc = Ballistics.Solve(from, to, 36f, 11f, 2.2f, 1f);
    Assert.Equal(2.2f, arc.TimeOfFlight, 3);
    Assert.Equal(1500f / 2.2f, arc.Speed, 3);
    var atArrival = ArcPosition(from, arc, arc.TimeOfFlight);
    Assert.True(Vector3.Distance(atArrival, to) < 0.01f, $"arrived at {atArrival}, aimed at {to}");
  }

  [Fact]
  public void VelocityAlongKeepsSpeedAndUpCompensation()
  {
    var arc = Ballistics.Solve(Vector3.Zero, new Vector3(80f, 10f, 0f), 46f, 9f, 1.6f, 1f);
    var solvedDir = new Vector3(80f, 10f, 0f);
    solvedDir = Vector3.Normalize(solvedDir);
    var along = arc.VelocityAlong(solvedDir);
    Assert.True(Vector3.Distance(along, arc.Velocity) < Tolerance, $"{along} != {arc.Velocity}");
  }

  [Fact]
  public void BlendStartsOnThePodArcAndEndsOnTheSolvedArc()
  {
    var start = new Vector3(2f, 10f, 0f);
    var origin = new Vector3(0f, 11f, 0f);
    var vel0 = new Vector3(30f, 8f, 0f);
    var delta = origin - start;
    float dur = Guidance.InitialDuration(1.4f);
    Assert.Equal(start, Guidance.Position(start, vel0, 11f, 0f, delta, Guidance.Blend(0f, dur)));
    float betaEnd = Guidance.Blend(dur, dur);
    Assert.Equal(1f, betaEnd, 3);
    var blended = Guidance.Position(start, vel0, 11f, dur, delta, betaEnd);
    var arcPos = origin + vel0 * dur - Vector3.UnitY * (0.5f * 11f * dur * dur);
    Assert.True(Vector3.Distance(blended, arcPos) < Tolerance, $"{blended} != {arcPos}");
    var velEnd = Guidance.Velocity(vel0, 11f, dur, delta, Guidance.BlendRate(dur, dur));
    var arcVel = vel0 - Vector3.UnitY * (11f * dur);
    Assert.True(Vector3.Distance(velEnd, arcVel) < Tolerance, $"{velEnd} != {arcVel}");
  }

  [Fact]
  public void BlendDurationsCarryTheirFloors()
  {
    Assert.Equal(0.55f, Guidance.InitialDuration(0.5f), 3);
    Assert.Equal(1f, Guidance.InitialDuration(1f), 3);
    Assert.Equal(0.3f, Guidance.ResolveDuration(0.2f), 3);
    Assert.Equal(2f, Guidance.ResolveDuration(2f), 3);
  }

  [Fact]
  public void BlendConvergesOnlyAtTheAimPoint()
  {
    // Two pods, one aim point (owner, 2026-12-10): the
    // blend window IS the flight, so each rocket rides
    // its own offset path and the salvo meets only at
    // the target - never merged into one line halfway
    // there. The offset from a rocket's solved arc is
    // (1 - beta) * its pod offset, so it is still
    // measurable at 80% of the flight (the old merge
    // point, where it was exactly zero) and vanishes
    // only on arrival, at the aim point itself.
    var aim = new Vector3(100f, 5f, 40f);
    var axisOrigin = new Vector3(0f, 12f, 0f);
    var axisDir = Vector3.Normalize(aim - axisOrigin);
    var muzzles = new[] { new Vector3(2f, 10f, -1.5f), new Vector3(2f, 10f, 1.5f) };
    foreach (var muzzle in muzzles)
    {
      float tPod = Vector3.Dot(muzzle - axisOrigin, axisDir);
      var solveFrom = axisOrigin + axisDir * tPod;
      var delta = solveFrom - muzzle;
      var arc = Ballistics.Solve(solveFrom, aim, 36f, 11f, 2.2f, 1f);
      float tof = arc.TimeOfFlight;
      float dur = Guidance.InitialDuration(tof);
      Assert.Equal(tof, dur, 3);
      Vector3 blendedAt(float t) => Guidance.Position(muzzle, arc.Velocity, 11f, t, delta, Guidance.Blend(t, dur));
      Vector3 arcAt(float t) => ArcPosition(solveFrom, arc, t);
      float offArc = Vector3.Distance(blendedAt(tof * 0.8f), arcAt(tof * 0.8f));
      Assert.True(offArc > 0.1f, $"still merged at 80% of flight: {offArc:F3}u off the arc");
      Assert.True(Vector3.Distance(blendedAt(tof), aim) < Tolerance, $"arrived at {blendedAt(tof)}, aimed at {aim}");
    }
  }

  [Fact]
  public void SalvoInterleavesPodsWithStagger()
  {
    var plan = SalvoPlan.Order(new[] { WeaponCatalog.Lrm }, new[] { WeaponCatalog.Lrm }, 0.05f);
    Assert.Equal(8, plan.Count);
    for (int i = 0; i < plan.Count; i++)
    {
      Assert.Equal(i % 2 == 0, plan[i].Left);
      Assert.Equal(i * 0.05f, plan[i].Delay, 3);
    }
  }

  [Fact]
  public void SalvoHandlesOnePodAndMultiPackPods()
  {
    var onePod = SalvoPlan.Order(Array.Empty<WeaponDef>(), new[] { WeaponCatalog.Srm }, 0.05f);
    Assert.Equal(3, onePod.Count);
    Assert.All(onePod, shot => Assert.False(shot.Left));
    var multi = SalvoPlan.Order(new[] { WeaponCatalog.Srm, WeaponCatalog.Lrm }, Array.Empty<WeaponDef>(), 0.05f);
    Assert.Equal(7, multi.Count);
    Assert.Equal(WeaponId.Srm, multi[0].Def.Id);
    Assert.Equal(WeaponId.Lrm, multi[3].Def.Id);
  }

  [Fact]
  public void CatalogResolvesEveryWeaponById()
  {
    foreach (var def in WeaponCatalog.All)
    {
      Assert.Same(def, WeaponCatalog.ById(def.Id));
    }
  }
}
