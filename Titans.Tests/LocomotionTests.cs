using System.Collections.Generic;
using Titans.Core;
using Xunit;

namespace Titans.Tests;

// The locomotion machine's transition rules, pinned to the
// game's behaviour: run only from walking, flight only
// behind the caller's capability guard, death from anywhere
// and final, limp/crawl as factors rather than states.
public class LocomotionTests
{
  private sealed class Recorder : ILocomotionObserver
  {
    public List<string> Seen { get; } = new List<string>();

    public void OnLocomotionChanged(LocomotionState source, LocomotionState destination) => this.Seen.Add($"{source}->{destination}");
  }

  private static LocomotionMachine Grounded() => new LocomotionMachine(() => false);

  private static LocomotionMachine FlightCapable() => new LocomotionMachine(() => true);

  [Fact]
  public void WalkRunAndStopFollowTheGameRules()
  {
    var machine = Grounded();
    Assert.Equal(LocomotionState.Idle, machine.State);
    Assert.False(machine.Fire(LocomotionTrigger.EngageRun));
    Assert.True(machine.Fire(LocomotionTrigger.StartMoving));
    Assert.Equal(LocomotionState.Walking, machine.State);
    Assert.True(machine.Fire(LocomotionTrigger.EngageRun));
    Assert.Equal(LocomotionState.Running, machine.State);
    Assert.True(machine.Fire(LocomotionTrigger.ReleaseRun));
    Assert.Equal(LocomotionState.Walking, machine.State);
    Assert.True(machine.Fire(LocomotionTrigger.StopMoving));
    Assert.Equal(LocomotionState.Idle, machine.State);
  }

  [Fact]
  public void LiftoffNeedsTheCapabilityGuard()
  {
    var grounded = Grounded();
    Assert.False(grounded.Fire(LocomotionTrigger.Liftoff));
    Assert.Equal(LocomotionState.Idle, grounded.State);
    var flying = FlightCapable();
    Assert.True(flying.Fire(LocomotionTrigger.Liftoff));
    Assert.Equal(LocomotionState.Airborne, flying.State);
    Assert.True(flying.Fire(LocomotionTrigger.Touchdown));
    Assert.Equal(LocomotionState.Idle, flying.State);
  }

  [Fact]
  public void DeathIsReachableFromAnyStateAndIsFinal()
  {
    var machine = FlightCapable();
    machine.Fire(LocomotionTrigger.StartMoving);
    Assert.True(machine.Fire(LocomotionTrigger.Die));
    Assert.Equal(LocomotionState.Dead, machine.State);
    Assert.False(machine.Fire(LocomotionTrigger.StartMoving));
    Assert.False(machine.Fire(LocomotionTrigger.Die));
  }

  [Fact]
  public void LegConditionScalesSpeedWithoutChangingState()
  {
    Assert.Equal(1f, LocomotionMachine.SpeedFactorFor(LegCondition.BothIntact));
    Assert.Equal(0.55f, LocomotionMachine.SpeedFactorFor(LegCondition.OneWrecked));
    Assert.Equal(0.25f, LocomotionMachine.SpeedFactorFor(LegCondition.BothWrecked));
  }

  [Fact]
  public void ObserversHearTransitionsAndCanUnsubscribe()
  {
    var machine = Grounded();
    var recorder = new Recorder();
    machine.Subscribe(recorder);
    machine.Fire(LocomotionTrigger.StartMoving);
    Assert.Equal(new[] { "Idle->Walking" }, recorder.Seen);
    machine.Unsubscribe(recorder);
    machine.Fire(LocomotionTrigger.StopMoving);
    Assert.Single(recorder.Seen);
  }
}
