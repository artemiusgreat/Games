using System;

namespace Titans.Definitions;

// House affiliation and the combat ladders (owner's House
// Weapons and Shields specification, rev. 6, 2026-12-06;
// implementation authorized 2026-12-07). Pure data and math -
// no engine references, like the weapon catalog.

/// <summary>The five houses. RiderSpec carries one per rider;
/// the player is a free agent (House.None) until the
/// reputation phase gives him a standing.</summary>
public enum House { None, Harpies, Scorpions, Hounds, Shadows, Dragons }

public static class CombatMath
{
  // Rider class ladder (spec section 4, RULED): class =
  // (tonnage - 55) / 5 + 1, in 5-tonne steps.
  public const float ClassTonnageBase = 55f;
  public const float ClassTonnageStep = 5f;
  // Shield capacity (spec section 2, RULED): 50 x (class + 2),
  // half the hull line. The pool offset is the spec's own
  // stretch constant, shared with the hull ladder.
  public const float ShieldPerClassStep = 50f;
  public const int PoolClassOffset = 2;
  // Hull capacity (spec section 2, RULED): 100 x (class + 2).
  public const float HullPerClassStep = 100f;
  // Group volley damage (spec section 1, RULED): a weapon
  // group's volley deals 10 x class in total - the weapons
  // in the group share the budget.
  public const float VolleyDamagePerClassStep = 10f;
  // Resistance (spec section 3, RULED): a resisted base weapon
  // type deals half damage to the shield's house, never zero.
  public const float ResistedFactor = 0.5f;
  // Regeneration (spec section 2, RULED starting values): 1%
  // of capacity per second, starting 5 s after the last hit.
  // A shield at 0 is dead and does not regenerate - only an
  // outpost restores it (the game side enforces the dead half).
  public const float RegenRatePerSecond = 0.01f;
  public const float RegenDelaySeconds = 5f;

  public static int ClassOf(float tonnage) =>
    Math.Max(1, (int)((tonnage - ClassTonnageBase) / ClassTonnageStep) + 1);

  public static float ShieldCapacity(int riderClass) =>
    ShieldPerClassStep * (riderClass + PoolClassOffset);

  public static float HullCapacity(int riderClass) =>
    HullPerClassStep * (riderClass + PoolClassOffset);

  public static float GroupVolleyDamage(int weaponClass) =>
    VolleyDamagePerClassStep * weaponClass;

  // The matrix's base-weapon column (spec section 3, RULED,
  // assigned by each shield's character): Harpies Kinetic
  // resists cannon, Scorpions Grounding and Hounds Prismatic
  // resist laser (energy), Shadows Thermal resists missiles,
  // Dragons Phase resists cannon. Keying (owner, 2026-12-07):
  // the WEAPON's type against the DEFENDER's house - base
  // weapons carry no house tag, so the house columns engage
  // only when house-tagged special weapons land.
  public static bool Resists(House house, WeaponSlotType type) => house switch
  {
    House.Harpies => type == WeaponSlotType.Ballistic,
    House.Scorpions => type == WeaponSlotType.Energy,
    House.Hounds => type == WeaponSlotType.Energy,
    House.Shadows => type == WeaponSlotType.Missile,
    House.Dragons => type == WeaponSlotType.Ballistic,
    _ => false,
  };

  public static float Multiplier(WeaponSlotType type, House defender) =>
    Resists(defender, type) ? ResistedFactor : 1f;

  // The shield absorbs damage first (spec section 2): returns
  // the shield left, with the through damage (what reaches the
  // hull and the parts) in the out parameter.
  public static float Absorb(float shield, float dmg, out float through)
  {
    float absorbed = Math.Min(shield, dmg);
    through = dmg - absorbed;
    return shield - absorbed;
  }
}
