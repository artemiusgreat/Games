using Godot;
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
    if (this._playerDead || this._groups.Count == 0)
    {
      return;
    }

    var grp = this._groups[Mathf.Clamp(this._weaponSel, 0, this._groups.Count - 1)];
    var las = new System.Collections.Generic.List<(PartId Slot, WeaponDef Def)>();
    var can = new System.Collections.Generic.List<(PartId Slot, WeaponDef Def)>();
    var podL = new System.Collections.Generic.List<(PartId Slot, WeaponDef Def)>();
    var podR = new System.Collections.Generic.List<(PartId Slot, WeaponDef Def)>();
    var firedGuns = new System.Collections.Generic.List<WpnGun>();
    bool anyAlive = false;
    foreach (var g in grp.Guns)
    {
      if (!this._partsPlayer.Alive(g.Slot))
      {
        continue;
      }

      anyAlive = true;
      if (!g.Component.Ready)
      {
        continue; // still cooling: sits this volley out
      }

      firedGuns.Add(g);
      var t = (g.Slot, g.Def);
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
      grp.DenyT = DenyFlashSeconds;
      Dbg.Print($"WPN DENIED group {grp.Num} (mounting parts destroyed)");
      return;
    }
    if (firedGuns.Count == 0)
    {
      return; // alive but all cooling
    }

    if (las.Count > 0)
    {
      this.FireLaserVolley(aimPoint, las);
    }

    if (can.Count > 0)
    {
      this.FireCannonVolley(aimPoint, can);
    }

    if (podL.Count > 0 || podR.Count > 0)
    {
      this.FireSalvoVolley(aimPoint, podL, podR, this.AimLockWalker());
    }

    foreach (var g in firedGuns)
    {
      g.Component.StartCooldown();
    }
  }

  private Vector3 MuzzleForSlot(PartId slot) => MuzzleFor(this._player, slot);

  // When the selected weapon is destroyed, fall to the next live one.
  private void AutoSwitchWeapon()
  {
    if (this._partsPlayer == null || this.WeaponAlive(this._weaponSel))
    {
      return;
    }

    for (int i = 1; i <= this._groups.Count; i++)
    {
      int cand = (this._weaponSel + i) % this._groups.Count;
      if (this.WeaponAlive(cand)) { this._weaponSel = cand; return; }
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
