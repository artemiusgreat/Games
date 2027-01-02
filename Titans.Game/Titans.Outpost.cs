using Godot;
using Titans.Definitions;

namespace Titans;

// Outpost service (phase 3b, owner 2026-12-09): a
// welcoming outpost repairs the driven rider's hull and
// restores a dead shield. A camp offers service when it
// is not the mission objective and the player is welcome
// there - a rogue camp (House.None) always, a house camp
// when the standing with that house is not negative.
// The Citadel is the objective, so it never offers
// service. Free for the prototype; pricing lands with
// credits (phase 3c). No design pattern applies - this
// is a proximity rule plus a key press, not a state
// machine or a strategy.
public partial class Titans
{
  // Whether the player currently stands on a service
  // outpost's ground (drives the one-time feed prompt).
  private bool OutpostInRange;

  // A camp offers service when it is not the objective
  // and the player is welcome there.
  private static bool OffersService(Babylon.Site camp)
  {
    if (camp.Objective)
    {
      return false;
    }

    return camp.House == House.None || Reputation.IsWelcome(camp.House);
  }

  // The service camp whose ground the player stands on,
  // or -1. Babylon only - other missions have no camps.
  private int ServiceOutpostIndex()
  {
    if (!WorldConfig.IsMission || WorldConfig.Map != MapKind.Babylon || this.Player == null)
    {
      return -1;
    }

    var p = this.Player.RootPos;
    for (int i = 0; i < Babylon.Camps.Length; i++)
    {
      var camp = Babylon.Camps[i];
      if (!OffersService(camp))
      {
        continue;
      }

      float dx = p.X - camp.C.X;
      float dz = p.Z - camp.C.Y;
      if (dx * dx + dz * dz <= camp.R * camp.R)
      {
        return i;
      }
    }

    return -1;
  }

  // The driven rider needs the outpost when its hull is
  // damaged or its shield is below capacity (a dead
  // shield sits at 0 and never regenerates on its own).
  private bool NeedsRepair()
  {
    return this.HpPlayer < this.PlayerSpec.MaxHp || this.ShieldPlayer < this.PlayerSpec.ShieldCapacity;
  }

  // Repair at the service outpost under the player: hull
  // and shield to full. Returns false when there is no
  // service outpost here or nothing to repair.
  private bool RepairAtOutpost()
  {
    int idx = this.ServiceOutpostIndex();
    if (idx < 0 || !this.NeedsRepair())
    {
      return false;
    }

    this.HpPlayer = this.PlayerSpec.MaxHp;
    this.ShieldPlayer = this.PlayerSpec.ShieldCapacity;
    this.LastHitPlayerT = this.CombatClock;
    Dbg.Print($"OUTPOST repaired at camp {idx} (hull + shield to full)");
    this.AddFeed("Outpost repair complete - hull and shield restored.");
    return true;
  }

  // Per-frame prompt (called from _Process): when the
  // player steps onto a service outpost's ground while
  // damaged, the feed says so once; stepping off clears
  // the flag so the next entry announces again.
  private void UpdateOutpostPrompt()
  {
    int idx = this.ServiceOutpostIndex();
    bool inRange = idx >= 0;
    if (inRange && !this.OutpostInRange)
    {
      string repair = this.NeedsRepair() ? "repair and " : "";
      this.AddFeed($"Outpost in range - press E to {repair}enter the bar.");
    }

    this.OutpostInRange = inRange;
  }
}
