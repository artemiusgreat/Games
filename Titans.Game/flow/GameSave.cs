using Godot;
using Titans.Definitions;

namespace Titans;

// The single save file (owner, 2026-12-09): all player
// data lives in one user://save.cfg in Godot ConfigFile
// (.ini-style) format - readable, editable, one file to
// back up. Sections: [reputation] one key per house,
// [story] unlocked/completed per planet, [credits]
// balance and [inventory] owned gear (phase 3c). The
// store is shared: Reputation and StoryProgress read
// and write their own sections through here, so a save
// never clobbers the other's section.
public static class GameSave
{
  public const string ReputationSection = "reputation";
  public const string StorySection = "story";
  public const string StoryUnlockedKey = "unlocked";
  public const string StoryCompletedKey = "completed";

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
        Dbg.Print("SAVE save.cfg is unreadable; starting fresh");
        Loaded = new ConfigFile();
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
  // and she already approved resetting them to 0.
  private static ConfigFile MigrateOrDefault()
  {
    var cfg = new ConfigFile();
    string unlocked = ReadOldText(Paths.StoryProgressSave);
    if (unlocked != null)
    {
      cfg.SetValue(StorySection, StoryUnlockedKey, unlocked);
    }

    string completed = ReadOldText(Paths.StoryCompletedSave);
    if (completed != null)
    {
      cfg.SetValue(StorySection, StoryCompletedKey, completed);
    }

    cfg.Save(SavePath);
    RenameOldToBackup(Paths.StoryProgressSave);
    RenameOldToBackup(Paths.StoryCompletedSave);
    RenameOldToBackup(Paths.ReputationSave);
    Dbg.Print("SAVE migrated to titans_data.cfg (story carried over, reputation reset to neutral)");
    return cfg;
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
