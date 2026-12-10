using Godot;
using System;
using Titans.Definitions;

namespace Titans;

// The single save file (owner, 2026-12-09): all player
// data lives in one user://titans_data.ini in Godot
// ConfigFile (.ini-style) format - readable, editable,
// one file to back up. Every value is one key, so the
// file is clear enough to edit by hand (owner, 2026-12-09:
// Freelancer-style INI, not JSON - a typo on one line
// cannot break the whole file, and comments are allowed).
// Sections: [reputation] one key per house,
// [story] one unlocked-count and one completed-bitmask
// key per planet (yorkshire_unlocked, newyork_completed
// ...), [credits] balance and [inventory] owned gear
// (phase 3c). The store is shared: Reputation and
// StoryProgress read and write their own sections
// through here, so a save never clobbers the other's
// section.
public static class GameSave
{
  public const string ReputationSection = "reputation";
  public const string StorySection = "story";

  // The INI key prefix for a planet's story entries,
  // from its catalog name (Yorkshire -> "yorkshire",
  // New York -> "newyork"): readable in the file, and
  // derived from the data so a rename follows the catalog.
  public static string StoryPlanetKey(int planet)
  {
    string name = MissionCatalog.Planets[planet].Name;
    return name.ToLowerInvariant().Replace(" ", "");
  }

  public static string StoryUnlockedKey(int planet) => StoryPlanetKey(planet) + "_unlocked";
  public static string StoryCompletedKey(int planet) => StoryPlanetKey(planet) + "_completed";

  private const string SavePath = Paths.TitansSave;
  private static ConfigFile Loaded;

  // The shared ConfigFile, loaded once. On first run
  // (no save.cfg yet) the old comma-separated files
  // are migrated in and kept as .bak.
  public static ConfigFile Config
  {
    get
    {
      if (Loaded != null)
      {
        return Loaded;
      }

      Loaded = new ConfigFile();
      if (FileAccess.FileExists(SavePath))
      {
        if (Loaded.Load(SavePath) == Error.Ok)
        {
          return Loaded;
        }

        // Unreadable (corrupt) - start fresh in memory
        // and let the next save overwrite it. The file
        // itself is left alone in case it can be recovered.
        Dbg.Print("SAVE titans_data.ini is unreadable; starting fresh");
        Loaded = new ConfigFile();
        return Loaded;
      }

      // Carry-over from the .cfg name (owner, 2026-12-10:
      // all configs use .ini now): a save written before
      // the rename is read once and written as .ini, so
      // no progress is lost; the old file is kept as .bak.
      if (FileAccess.FileExists(Paths.LegacyTitansSave) && Loaded.Load(Paths.LegacyTitansSave) == Error.Ok)
      {
        Loaded.Save(SavePath);
        RenameOldToBackup(Paths.LegacyTitansSave);
        Dbg.Print("SAVE carried titans_data.cfg over to titans_data.ini");
        return Loaded;
      }

      Loaded = MigrateOrDefault();
      return Loaded;
    }
  }

  // Persist the in-memory ConfigFile to disk.
  public static void Save()
  {
    if (Loaded == null)
    {
      return;
    }

    Loaded.Save(SavePath);
  }

  // First run: carry the story over from the old files,
  // start reputation at neutral, then save the new file.
  // Reputation is NOT carried over (owner, 2026-12-09):
  // the old values are the polluted pre-fix negatives,
  // and she already approved resetting them to 0. The
  // story is written as one key per planet (clean INI),
  // parsed out of the old comma-separated files.
  private static ConfigFile MigrateOrDefault()
  {
    var cfg = new ConfigFile();
    int[] unlocked = ParseOldStory(ReadOldText(Paths.StoryProgressSave), 1);
    for (int p = 0; p < unlocked.Length; p++)
    {
      cfg.SetValue(StorySection, StoryUnlockedKey(p), unlocked[p]);
    }

    int[] completed = ParseOldStory(ReadOldText(Paths.StoryCompletedSave), 0);
    for (int p = 0; p < completed.Length; p++)
    {
      cfg.SetValue(StorySection, StoryCompletedKey(p), completed[p]);
    }

    cfg.Save(SavePath);
    RenameOldToBackup(Paths.StoryProgressSave);
    RenameOldToBackup(Paths.StoryCompletedSave);
    RenameOldToBackup(Paths.ReputationSave);
    Dbg.Print("SAVE migrated to titans_data.ini (story carried over, reputation reset to neutral)");
    return cfg;
  }

  // Parse an old story file's text into one value per
  // planet: the comma-separated per-planet list, or the
  // first build's single linear-chain count unfolded
  // back into per-planet counts. Empty when there is no
  // file (fresh install) or it is empty.
  private static int[] ParseOldStory(string text, int fallback)
  {
    if (text == null)
    {
      return Array.Empty<int>();
    }

    int count = MissionCatalog.Planets.Count;
    var values = new int[count];
    for (int p = 0; p < count; p++)
    {
      values[p] = fallback;
    }

    var parts = text.Split(',');
    if (parts.Length == count)
    {
      for (int p = 0; p < count; p++)
      {
        if (int.TryParse(parts[p], out int v))
        {
          values[p] = v;
        }
      }

      return values;
    }

    if (int.TryParse(text, out int legacy))
    {
      int left = legacy;
      for (int p = 0; p < count && left > 0; p++)
      {
        int take = Mathf.Min(left, MissionCatalog.Planets[p].Missions.Count);
        values[p] = Mathf.Max(1, take);
        left -= take;
      }
    }

    return values;
  }

  private static string ReadOldText(string path)
  {
    var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
    if (f == null)
    {
      return null;
    }

    string text = f.GetAsText().Trim();
    f.Close();
    return text.Length > 0 ? text : null;
  }

  // Rename an old file to .bak so it is clearly a backup
  // and never read again. A failed rename is not fatal -
  // the file just stays, and the new code ignores it.
  private static void RenameOldToBackup(string path)
  {
    if (!FileAccess.FileExists(path))
    {
      return;
    }

    using var dir = DirAccess.Open("user://");
    if (dir == null)
    {
      return;
    }

    string name = path.Substring(path.LastIndexOf('/') + 1);
    Error err = dir.Rename(name, name + ".bak");
    if (err != Error.Ok)
    {
      Dbg.Print($"SAVE could not back up {name} ({err}); leaving it in place");
    }
  }
}
