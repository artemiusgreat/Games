using Godot;
using System.Globalization;
using Titans.Definitions;

namespace Titans;

// The player's standing with the houses, persisted
// between sessions (owner, 2026-12-09; phase 3a). The
// rules live in Titans.Core (ReputationMath /
// ReputationState); this is only the store: one
// comma-separated standing per house in
// user://reputation.cfg, in House enum order (None,
// Harpies, Scorpions, Hounds, Shadows, Dragons).
public static class Reputation
{
  private const string SavePath = Paths.ReputationSave;
  private static ReputationState StateCache;

  private static ReputationState State
  {
    get
    {
      if (StateCache != null)
      {
        return StateCache;
      }

      StateCache = new ReputationState();
      var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
      if (f != null)
      {
        var parts = f.GetAsText().Trim().Split(',');
        f.Close();
        if (parts.Length == ReputationState.HouseCount)
        {
          for (int h = 0; h < ReputationState.HouseCount; h++)
          {
            if (long.TryParse(parts[h], out long v))
            {
              StateCache.Set((House)h, v);
            }
          }
        }
      }
      return StateCache;
    }
  }

  private static void Save()
  {
    var parts = new string[ReputationState.HouseCount];
    for (int h = 0; h < ReputationState.HouseCount; h++)
    {
      parts[h] = State.Get((House)h).ToString(CultureInfo.InvariantCulture);
    }

    var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
    if (f != null)
    {
      f.StoreString(string.Join(",", parts));
      f.Close();
    }
  }

  // Rider losses tallied during the current mission
  // (owner, 2026-12-09): reputation changes ONLY when
  // a contract completes, never mid-mission - so a
  // destroyed rider is recorded here and settled at
  // completion (SettlePendingLosses). A mission that is
  // never completed costs nothing; the tally is dropped
  // when the next mission is entered (ClearPendingLosses).
  // Indexed by House; the value is the summed class of
  // the destroyed riders of that house (a rider's loss
  // is its class, so the sum is the total loss).
  private static readonly int[] PendingLossByHouse = new int[ReputationState.HouseCount];

  public static long Standing(House house) => State.Get(house);

  public static bool IsWelcome(House house) => State.IsWelcome(house);

  // A completed contract raises standing with the
  // employer's house by the contract's gain.
  public static void ApplyContract(House house, int threat)
  {
    if (house == House.None)
    {
      return;
    }

    State.ApplyContract(house, threat);
    Save();
    Dbg.Print($"REPUTATION {house} +{ReputationMath.ContractGain(threat)} (contract) -> {State.Get(house)}");
  }

  // A rider destroyed during a mission is TALLIED, not
  // applied: the standing changes only at completion.
  // Rogue riders (House.None) carry no standing and are
  // never tallied.
  public static void RecordRiderLoss(House house, int riderClass)
  {
    if (house == House.None)
    {
      return;
    }

    PendingLossByHouse[(int)house] += riderClass;
    Dbg.Print($"REPUTATION {house} -{ReputationMath.RiderLoss(riderClass)} tallied (rider destroyed, settles at completion)");
  }

  // Settle the mission's tallied rider losses (owner,
  // 2026-12-09): called when the contract completes, so
  // the standing moves once, at the end. Clears the
  // tally; a mission with no destruction saves nothing.
  public static void SettlePendingLosses()
  {
    bool any = false;
    for (int h = 0; h < ReputationState.HouseCount; h++)
    {
      int loss = PendingLossByHouse[h];
      if (loss > 0)
      {
        var house = (House)h;
        State.ApplyRiderLoss(house, loss);
        Dbg.Print($"REPUTATION {house} -{loss} (riders destroyed) -> {State.Get(house)}");
        any = true;
      }
    }
    ClearPendingLosses();
    if (any)
    {
      Save();
    }
  }

  // Drop the tally without applying it: a mission that
  // ends without completion costs nothing, and a fresh
  // mission starts with an empty tally.
  public static void ClearPendingLosses()
  {
    for (int h = 0; h < ReputationState.HouseCount; h++)
    {
      PendingLossByHouse[h] = 0;
    }
  }

  public static void Reset()
  {
    StateCache = new ReputationState();
    Save();
    Dbg.Print("REPUTATION reset: every house back to neutral");
  }
}
