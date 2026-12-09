namespace Titans.Definitions;

// Reputation and affiliation (owner, 2026-12-09; phase 3a):
// the player is a free agent, neutral to all houses at the
// start. Work for a house raises standing; destroying its
// riders lowers it. Standing is a signed integer per house
// (Freelancer model): negative < 0, positive > 0, neutral
// = 0. A house outpost refuses the player once standing
// goes negative; a rogue outpost accepts anyone.
//
// Scale (owner, 2026-12-09): the standing is RESCALED,
// not the raw credit amounts - the weapon and contract
// costs are only a guide to the RELATIVE value, not exact.
// One contract's gain is worth a few destroyed riders, so
// the negative gate is reachable: a contract pays for a
// full weapon fit (six weapons), and a destroyed rider
// costs about one weapon's worth of goodwill.
//
// Pure data and math - no engine references, like the
// weapon catalog and CombatMath.
public static class ReputationMath
{
  // A contract's standing gain, per threat level (the
  // mission's Threat 1..5): a threat-4 contract (Babylon)
  // gains 20, a threat-5 gains 25, a threat-1 gains 5.
  // The gain is deliberately small next to the loss below,
  // so a handful of destroyed riders can undo a contract.
  public const int ContractGainPerThreat = 5;

  // Standing gained by completing a contract for a house.
  public static int ContractGain(int threat) =>
    ContractGainPerThreat * threat;

  // Standing lost by destroying one rider of a house: the
  // rider's class (1..10). A class-5 rider costs 5, a
  // class-10 costs 10 - heavier riders are worth more
  // goodwill, matching the class ladder. Four destroyed
  // class-5 riders (-20) undo one Babylon contract (+20).
  public static int RiderLoss(int riderClass) => riderClass;

  // The outpost gate (owner, 2026-12-09): a house outpost
  // accepts the player while standing is non-negative and
  // refuses once it goes negative. Rogue outposts accept
  // anyone, so they never read this.
  public static bool IsWelcome(long standing) => standing >= 0;
}

// The player's standing with every house: one signed
// integer per House value, starting at 0 (neutral). A
// plain data object - the game layer persists it (see
// flow/Reputation.cs) and the HUD reads it.
public sealed class ReputationState
{
  private readonly long[] Standing;

  public ReputationState()
  {
    this.Standing = new long[HouseCount];
  }

  // The House enum's values (None + the five houses).
  public static int HouseCount => 6;

  public long Get(House house) => this.Standing[(int)house];

  // Direct set, for loading a persisted standing (the
  // game layer's save file). House.None carries no
  // standing and is never set.
  public void Set(House house, long value)
  {
    if (house == House.None)
    {
      return;
    }

    this.Standing[(int)house] = value;
  }

  // Completing a contract for a house raises standing by
  // the contract's gain. House.None (rogue / unaffiliated)
  // carries no standing.
  public void ApplyContract(House house, int threat)
  {
    if (house == House.None)
    {
      return;
    }

    this.Standing[(int)house] += ReputationMath.ContractGain(threat);
  }

  // Destroying a rider of a house lowers standing by the
  // rider's class. House.None (rogue riders) carries no
  // standing.
  public void ApplyRiderLoss(House house, int riderClass)
  {
    if (house == House.None)
    {
      return;
    }

    this.Standing[(int)house] -= ReputationMath.RiderLoss(riderClass);
  }

  public bool IsWelcome(House house) =>
    house == House.None || ReputationMath.IsWelcome(this.Get(house));
}
