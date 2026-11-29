using Stateless;
using Xunit;

namespace Titans.Tests;

// Phase-0 smoke test: proves the xUnit project runs and the
// Stateless package restores and executes inside Titans.Core's
// target framework. The real locomotion machine lands in
// phase 1 and gets its own tests beside it.
public class StatelessSmokeTests
{
  private enum SmokeState
  {
    Off,
    On,
  }

  private enum SmokeTrigger
  {
    Toggle,
  }

  [Fact]
  public void MachineTransitionsBetweenTwoStates()
  {
    var machine = new StateMachine<SmokeState, SmokeTrigger>(SmokeState.Off);
    machine.Configure(SmokeState.Off).Permit(SmokeTrigger.Toggle, SmokeState.On);
    machine.Configure(SmokeState.On).Permit(SmokeTrigger.Toggle, SmokeState.Off);
    machine.Fire(SmokeTrigger.Toggle);
    Assert.Equal(SmokeState.On, machine.State);
    machine.Fire(SmokeTrigger.Toggle);
    Assert.Equal(SmokeState.Off, machine.State);
  }
}
