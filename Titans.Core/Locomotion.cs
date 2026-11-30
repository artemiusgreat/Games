using Stateless;
using System;
using System.Collections.Generic;

namespace Titans.Core;

// The rider locomotion states (owner's tree, 2026-11-28,
// minus Shutdown: shutdown is not a game mechanic - owner's
// word). Limp and crawl are NOT states: they are speed
// modifiers derived from leg condition, exactly as the game
// applies them today in its part-consequences pass.
public enum LocomotionState
{
  Idle,
  Walking,
  Running,
  Airborne,
  Dead,
}

public enum LocomotionTrigger
{
  StartMoving,
  StopMoving,
  EngageRun,
  ReleaseRun,
  Liftoff,
  Touchdown,
  Die,
}

// Leg condition feeds the speed modifier; it never drives a
// state transition by itself (a rider with two wrecked legs
// still walks - at crawl factor).
public enum LegCondition
{
  BothIntact,
  OneWrecked,
  BothWrecked,
}

// Observer for locomotion state changes (owner: Observer for
// subscriptions and notifications). Subscribers are objects
// with a named method - no lambdas, matching the project's
// signal discipline at the Node layer.
public interface ILocomotionObserver
{
  void OnLocomotionChanged(LocomotionState source, LocomotionState destination);
}

// The locomotion state machine: Stateless inside, the game's
// transition rules as data. Invalid triggers are refused
// (Fire returns false) rather than throwing - a game loop
// asks every tick, it does not negotiate exceptions.
public class LocomotionMachine
{
  // Part-consequence factors (owner's rules, lifted from the
  // game's Titans.Weapons constants; the game file's copies
  // are deleted when phase 2 wires this machine in).
  public const float LimpSpeedFactor = 0.55f;
  public const float CrawlSpeedFactor = 0.25f;

  private readonly StateMachine<LocomotionState, LocomotionTrigger> Machine;
  private readonly List<ILocomotionObserver> Observers;
  private readonly Func<bool> CanFly;

  public LocomotionMachine(Func<bool> canFly)
  {
    this.CanFly = canFly;
    this.Observers = new List<ILocomotionObserver>();
    this.Machine = new StateMachine<LocomotionState, LocomotionTrigger>(LocomotionState.Idle);
    this.Machine.OnTransitioned(this.OnTransitioned);
    this.Machine.Configure(LocomotionState.Idle)
      .Permit(LocomotionTrigger.StartMoving, LocomotionState.Walking)
      .PermitIf(LocomotionTrigger.Liftoff, LocomotionState.Airborne, this.FlyGuard)
      .Permit(LocomotionTrigger.Die, LocomotionState.Dead);
    this.Machine.Configure(LocomotionState.Walking)
      .Permit(LocomotionTrigger.StopMoving, LocomotionState.Idle)
      .Permit(LocomotionTrigger.EngageRun, LocomotionState.Running)
      .PermitIf(LocomotionTrigger.Liftoff, LocomotionState.Airborne, this.FlyGuard)
      .Permit(LocomotionTrigger.Die, LocomotionState.Dead);
    this.Machine.Configure(LocomotionState.Running)
      .Permit(LocomotionTrigger.ReleaseRun, LocomotionState.Walking)
      .Permit(LocomotionTrigger.StopMoving, LocomotionState.Idle)
      .PermitIf(LocomotionTrigger.Liftoff, LocomotionState.Airborne, this.FlyGuard)
      .Permit(LocomotionTrigger.Die, LocomotionState.Dead);
    this.Machine.Configure(LocomotionState.Airborne)
      .Permit(LocomotionTrigger.Touchdown, LocomotionState.Idle)
      .Permit(LocomotionTrigger.Die, LocomotionState.Dead);
    this.Machine.Configure(LocomotionState.Dead);
  }

  public LocomotionState State => this.Machine.State;

  public bool Fire(LocomotionTrigger trigger)
  {
    if (!this.Machine.CanFire(trigger))
    {
      return false;
    }

    this.Machine.Fire(trigger);
    return true;
  }

  public void Subscribe(ILocomotionObserver observer) => this.Observers.Add(observer);

  public void Unsubscribe(ILocomotionObserver observer) => this.Observers.Remove(observer);

  // The speed modifier for a leg condition: both intact is
  // full speed, one wrecked leg limps, two wrecked legs crawl.
  public static float SpeedFactorFor(LegCondition legs)
  {
    if (legs == LegCondition.BothWrecked)
    {
      return CrawlSpeedFactor;
    }

    if (legs == LegCondition.OneWrecked)
    {
      return LimpSpeedFactor;
    }

    return 1f;
  }

  private bool FlyGuard() => this.CanFly();

  private void OnTransitioned(StateMachine<LocomotionState, LocomotionTrigger>.Transition transition)
  {
    for (int i = 0; i < this.Observers.Count; i++)
    {
      this.Observers[i].OnLocomotionChanged(transition.Source, transition.Destination);
    }
  }
}
