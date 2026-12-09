using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Story campaign progression (owner, 2026-11-13, revised
// the same day to NON-LINEAR): all three planets are visible
// from the start, but each planet shows only its first
// mission. Completing a mission unlocks the next mission ON
// THAT PLANET - the planets progress independently, in any
// order the player chooses. Progress persists between
// sessions in user://story_progress.cfg (one unlocked-count
// per planet, comma-separated).
public static class StoryProgress
{
  private const int MissionMaskBits = 31; // completed-mission bitmask width (mission indices 0..30)
  private const string SavePath = Paths.StoryProgressSave;
  private const string DonePath = Paths.StoryCompletedSave;
  private static int[] CountsCache; // per planet; null = not loaded
  private static int[] Done;   // per planet: bitmask of completed missions

  private static int[] DoneMasks
  {
    get
    {
      if (Done != null)
      {
        return Done;
      }

      Done = new int[PlanetCount];
      var f = FileAccess.Open(DonePath, FileAccess.ModeFlags.Read);
      if (f != null)
      {
        var parts = f.GetAsText().Trim().Split(',');
        f.Close();
        if (parts.Length == PlanetCount)
        {
          for (int p = 0; p < PlanetCount; p++)
          {
            if (!int.TryParse(parts[p], out Done[p]))
            {
              Done[p] = 0;
            }
          }
        }
      }
      return Done;
    }
  }

  private static void SaveDone()
  {
    var f = FileAccess.Open(DonePath, FileAccess.ModeFlags.Write);
    if (f != null)
    {
      f.StoreString(string.Join(",", DoneMasks));
      f.Close();
    }
  }

  // A completed contract is done for good (owner,
  // 2026-11-16): it stays visible in the offers but can no
  // longer be signed again.
  public static bool IsCompleted(int planet, int mission)
      => planet >= 0 && planet < PlanetCount && mission >= 0 && mission < MissionMaskBits
         && (DoneMasks[planet] & (1 << mission)) != 0;

  private static int PlanetCount => MissionCatalog.Planets.Count;

  private static int[] Counts
  {
    get
    {
      if (CountsCache != null)
      {
        return CountsCache;
      }

      CountsCache = new int[PlanetCount];
      for (int p = 0; p < PlanetCount; p++)
      {
        CountsCache[p] = 1;
      }

      var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
      if (f != null)
      {
        string text = f.GetAsText().Trim();
        f.Close();
        var parts = text.Split(',');
        if (parts.Length == PlanetCount)
        {
          for (int p = 0; p < PlanetCount; p++)
          {
            if (int.TryParse(parts[p], out int v))
            {
              CountsCache[p] = Mathf.Clamp(v, 1, MissionCatalog.Planets[p].Missions.Count);
            }
          }
        }
        else if (int.TryParse(text, out int legacy))
        {
          // Migration from the first build's single
          // linear-chain count: unfold it back into
          // per-planet counts so no progress is lost.
          int left = legacy;
          for (int p = 0; p < PlanetCount && left > 0; p++)
          {
            int take = Mathf.Min(left, MissionCatalog.Planets[p].Missions.Count);
            CountsCache[p] = Mathf.Max(1, take);
            left -= take;
          }
        }
      }
      return CountsCache;
    }
  }

  private static void Save()
  {
    var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
    if (f != null)
    {
      f.StoreString(string.Join(",", Counts));
      f.Close();
    }
  }

  public static int UnlockedIn(int planet)
  {
    if (planet < 0 || planet >= PlanetCount)
    {
      return 0;
    }

    return Counts[planet];
  }

  // Whether a contract can be signed right now: unlocked,
  // and not completed - unless the contract is always
  // available (owner, 2026-11-20: a designated test
  // contract stays signable so its map can be re-tested
  // after a win; Babylon is New York's).
  public static bool CanSign(int planet, int mission)
      => IsUnlocked(planet, mission)
         && (!IsCompleted(planet, mission)
             || (planet >= 0 && planet < PlanetCount
                 && mission >= 0 && mission < MissionCatalog.Planets[planet].Missions.Count
                 && MissionCatalog.Planets[planet].Missions[mission].AlwaysAvailable));

  public static bool IsUnlocked(int planet, int mission)
      => planet >= 0 && planet < PlanetCount
         && mission >= 0
         && (mission < Counts[planet]
             || (mission < MissionCatalog.Planets[planet].Missions.Count
                 && MissionCatalog.Planets[planet].Missions[mission].AlwaysAvailable));

  // The unlocked mission indices of a planet, in catalog
  // order (the front-end's selectors, offer lists and bar
  // patrons all cycle exactly this set).
  public static List<int> UnlockedList(int planet)
  {
    var list = new List<int>();
    if (planet < 0 || planet >= PlanetCount)
    {
      return list;
    }

    for (int m = 0; m < MissionCatalog.Planets[planet].Missions.Count; m++)
    {
      if (IsUnlocked(planet, m))
      {
        list.Add(m);
      }
    }

    return list;
  }

  public static int FirstUnlocked(int planet)
  {
    var u = UnlockedList(planet);
    return u.Count > 0 ? u[0] : 0;
  }

  // Mark a mission complete: unlocks the NEXT mission on
  // the same planet. Replays never shrink the unlocked set,
  // and other planets are untouched. A completed contract
  // also raises standing with the employer's house (phase
  // 3a: reputation gain = 5 per threat level) - and settles
  // the rider losses tallied during the run (owner,
  // 2026-12-09): reputation changes only at completion.
  // The gain is once-only (first completion); the losses
  // settle on every completion, so a replay's destruction
  // counts too.
  public static void Complete(int planet, int mission)
  {
    if (planet < 0 || planet >= PlanetCount)
    {
      return;
    }

    if (mission >= 0 && mission < MissionMaskBits && !IsCompleted(planet, mission))
    {
      DoneMasks[planet] |= 1 << mission;
      SaveDone();
      var m = MissionCatalog.Planets[planet].Missions[mission];
      Reputation.ApplyContract(m.House, m.Threat);
    }
    Reputation.SettlePendingLosses();
    int cap = MissionCatalog.Planets[planet].Missions.Count;
    int want = Mathf.Min(mission + 2, cap);
    if (want > Counts[planet])
    {
      Counts[planet] = want;
      Save();
      Dbg.Print($"STORY progress: completed planet {planet} mission {mission}; that planet now has {want}/{cap} unlocked");
    }
  }

  public static void Reset()
  {
    for (int p = 0; p < PlanetCount; p++)
    {
      Counts[p] = 1;
    }

    Save();
    for (int p = 0; p < PlanetCount; p++)
    {
      DoneMasks[p] = 0;
    }

    SaveDone();
    Dbg.Print("STORY progress reset: every planet back to its first mission");
  }
}
