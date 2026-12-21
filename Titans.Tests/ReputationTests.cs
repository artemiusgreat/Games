using Titans.Definitions;
using Xunit;

namespace Titans.Tests;

// The reputation rules (owner, 2026-12-09; phase 3a):
// standing is a signed integer per house starting at 0
// (neutral), a contract gains 5 per threat level, a
// destroyed rider loses its class, and a house outpost
// refuses once standing goes negative.
public class ReputationTests
{
  [Fact]
  public void ContractGainIsFivePerThreat()
  {
    Assert.Equal(5, ReputationMath.ContractGain(1));
    Assert.Equal(10, ReputationMath.ContractGain(2));
    Assert.Equal(20, ReputationMath.ContractGain(4)); // Babylon
    Assert.Equal(25, ReputationMath.ContractGain(5));
  }

  [Fact]
  public void RiderLossIsTheRidersClass()
  {
    Assert.Equal(1, ReputationMath.RiderLoss(1));
    Assert.Equal(5, ReputationMath.RiderLoss(5)); // Enyo, Hermes, Hades
    Assert.Equal(10, ReputationMath.RiderLoss(10)); // Demeter, Demeter
  }

  [Fact]
  public void WelcomeGateIsNonNegative()
  {
    Assert.True(ReputationMath.IsWelcome(0));
    Assert.True(ReputationMath.IsWelcome(20));
    Assert.False(ReputationMath.IsWelcome(-1));
  }

  [Fact]
  public void StandingStartsNeutralForEveryHouse()
  {
    var state = new ReputationState();
    Assert.Equal(0, state.Get(House.Harpies));
    Assert.Equal(0, state.Get(House.Scorpions));
    Assert.Equal(0, state.Get(House.Hounds));
    Assert.Equal(0, state.Get(House.Shadows));
    Assert.Equal(0, state.Get(House.Dragons));
  }

  [Fact]
  public void ContractGainAndRiderLossCompose()
  {
    var state = new ReputationState();
    state.ApplyContract(House.Harpies, 4); // Babylon: +20
    Assert.Equal(20, state.Get(House.Harpies));
    state.ApplyRiderLoss(House.Harpies, 5); // one class-5 rider: -5
    Assert.Equal(15, state.Get(House.Harpies));
    Assert.Equal(0, state.Get(House.Dragons)); // other houses untouched
  }

  [Fact]
  public void FourDestroyedRidersUndoOneBabylonContract()
  {
    var state = new ReputationState();
    state.ApplyContract(House.Harpies, 4); // +20
    for (int i = 0; i < 4; i++)
    {
      state.ApplyRiderLoss(House.Harpies, 5); // -5 each
    }
    Assert.Equal(0, state.Get(House.Harpies));
    Assert.True(state.IsWelcome(House.Harpies));
    state.ApplyRiderLoss(House.Harpies, 5); // one more: -5
    Assert.Equal(-5, state.Get(House.Harpies));
    Assert.False(state.IsWelcome(House.Harpies));
  }

  [Fact]
  public void RogueHouseCarriesNoStanding()
  {
    var state = new ReputationState();
    state.ApplyContract(House.None, 4);
    state.ApplyRiderLoss(House.None, 10);
    Assert.Equal(0, state.Get(House.None));
    Assert.True(state.IsWelcome(House.None));
  }
}
