using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Titans.Definitions;

namespace Titans;

// Titans module: firing, projectiles, damage and part consequences.
// (Aiming - the aim ray and reticle - lives in Combat/Titans.Aiming.cs;
// this file is part of the Combat folder: everything that aims or shoots.)
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void FireSelected(Vector3 aimPoint)
  {
    if (this.PlayerDead || this.Groups.Count == 0)
    {
      return;
    }

    var grp = this.Groups[Mathf.Clamp(this.WeaponSel, 0, this.Groups.Count - 1)];
    var las = new List<(PartId Slot, WeaponDef Def, int Class)>();
    var can = new List<(PartId Slot, WeaponDef Def, int Class)>();
    var podL = new List<(PartId Slot, WeaponDef Def, int Class)>();
    var podR = new List<(PartId Slot, WeaponDef Def, int Class)>();
    var firedGuns = new List<WpnGun>();
    bool anyAlive = false;
    foreach (var g in grp.Guns)
    {
      if (!this.PartsPlayer.Alive(g.Slot))
      {
        continue;
      }

      anyAlive = true;
      if (!g.Component.Ready)
      {
        continue; // still cooling: sits this volley out
      }

      firedGuns.Add(g);
      var t = (g.Slot, g.Def, g.Component.Class);
      if (g.Path == FirePath.Energy)
      {
        las.Add(t);
      }
      else if (g.Path == FirePath.Cannon)
      {
        can.Add(t);
      }
      else if (g.Path == FirePath.PodL)
      {
        podL.Add(t);
      }
      else
      {
        podR.Add(t);
      }
    }
    if (!anyAlive)
    {
      grp.DenyT = GameTheme.Fx.DenyFlashSeconds;
      Dbg.Print($"WPN DENIED group {grp.Num} (mounting parts destroyed)");
      return;
    }
    if (firedGuns.Count == 0)
    {
      return; // alive but all cooling
    }

    if (las.Count > 0)
    {
      this.FireLaserVolley(aimPoint, las, this.FamilySize(FirePath.Energy));
    }

    if (can.Count > 0)
    {
      this.FireCannonVolley(aimPoint, can, this.FamilySize(FirePath.Cannon));
    }

    if (podL.Count > 0 || podR.Count > 0)
    {
      this.FireSalvoVolley(aimPoint, podL, podR, this.AimLockWalker(),
        this.FamilySize(FirePath.PodL) + this.FamilySize(FirePath.PodR));
    }

    foreach (var g in firedGuns)
    {
      g.Component.StartCooldown();
    }
  }

  // The firing family a shot's damage share is divided
  // across (spec section 1: the weapons in a group share
  // its budget): every alive fitted weapon of the path,
  // across all of the player's fire groups.
  private int FamilySize(FirePath path)
  {
    int n = 0;
    foreach (var grp in this.Groups)
    {
      foreach (var g in grp.Guns)
      {
        if (g.Path == path && this.PartsPlayer.Alive(g.Slot))
        {
          n++;
        }
      }
    }

    return n;
  }

  private Vector3 MuzzleForSlot(PartId slot) => MuzzleFor(this.Player, this.PartsPlayer, slot);

  // When the selected weapon is destroyed, fall to the next live one.
  private void AutoSwitchWeapon()
  {
    if (this.PartsPlayer == null || this.WeaponAlive(this.WeaponSel))
    {
      return;
    }

    for (int i = 1; i <= this.Groups.Count; i++)
    {
      int cand = (this.WeaponSel + i) % this.Groups.Count;
      if (this.WeaponAlive(cand)) { this.WeaponSel = cand; return; }
    }
  }

  // Recompute a walker's leg state from its parts. Owner's rule
  // (current): a destroyed leg never falls off and never fells or
  // kills the rider - it stays attached, darkened and deformed, and
  // the rider LIMPS: one wrecked leg = 55% speed with a lean and the
  // wrecked leg keeps stepping at the throttled pace; both legs
  // wrecked = a 25% crawl.
  // Death comes only from the HP pool reaching zero.

}
