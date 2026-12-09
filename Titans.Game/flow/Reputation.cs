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

  // A destroyed rider of a house lowers standing by the
  // rider's class.
  public static void ApplyRiderLoss(House house, int riderClass)
  {
    if (house == House.None)
    {
      return;
    }

    State.ApplyRiderLoss(house, riderClass);
    Save();
    Dbg.Print($"REPUTATION {house} -{ReputationMath.RiderLoss(riderClass)} (rider destroyed) -> {State.Get(house)}");
  }

  public static void Reset()
  {
    StateCache = new ReputationState();
    Save();
    Dbg.Print("REPUTATION reset: every house back to neutral");
  }
}
