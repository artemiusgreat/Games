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
  // The class ladder (owner, 2026-12-12): weapons,
  // shields and riders all run classes 1..10. Rider
  // class (spec section 4, RULED) is
  // (tonnage - 55) / 5 + 1, in 5-tonne steps; the
  // current roster occupies 3..10, classes 1-2 are
  // reserved for future light riders.
  public const int MinClass = 1;
  public const int MaxClass = 10;
  public const float ClassTonnageBase = 55f;
  public const float ClassTonnageStep = 5f;
  // Shield capacity (spec section 2, RULED): 50 x (class + 2),
  // half the hull line. The pool offset is the spec's own
  // stretch constant, shared with the hull ladder.
  public const float ShieldPerClassStep = 50f;
  public const int PoolClassOffset = 2;
  // Hull capacity (spec section 2, RULED): 100 x (class + 2).
  public const float HullPerClassStep = 100f;
  // Group volley damage (spec section 1, RULED, lowered
  // 2026-12-10 by the owner: at 30 x class one missile
  // salvo took ~50% of a same-class shield and up to 100%
  // of a lower-class one, so the volley is now 6 x class -
  // a round value, raised from 5 x class the same day at
  // the owner's "slightly increase damage" - the highest
  // whole step that still keeps a same-class shield at
  // 5+ LRM salvos: the ceiling is 6.857 at class 10, so
  // step 7 would drop it to 4.9 salvos and break the rule.
  // A same-class shield now holds at least 5 direct hits
  // of a same-class weapon at every class, including the
  // LRM, whose 3.5 s cooldown makes each salvo carry
  // 1.75x the group budget (the binding case).
  // A weapon group's volley deals 6 x class in total - the
  // weapons in the group share the budget.
  public const float VolleyDamagePerClassStep = 6f;
  // Per-family direct-fire steps (owner, 2026-12-11
  // and again 2026-12-12 "Increase damage for lasers
  // and cannons"): each named family rises one round
  // step per ask. Lasers (the PPC rides along as the
  // other energy beam) are 11 x class, cannons 12 x
  // class; the machine gun was not mentioned and stays
  // at 8 x class on its own step, missiles stay at
  // the base 6 x class. The 5-hit rule still holds
  // with room at every class: the hardest laser-family
  // hit is the PPC at 11 x 1.4 / 2 = 7.7 x class a
  // shot, so a same-class shield holds 600 / 77 =
  // 7.79 hits at class 10 (the ceiling would be step
  // 17); the hardest cannon hit is the heavy cannon
  // at 12 x 1.6 / 2 = 9.6 x class a shot, 600 / 96 =
  // 6.25 hits at class 10 (ceiling step 15, exactly
  // 5 hits). Sustained damage is the step halved per
  // class per second: lasers 5.5, cannons 6, machine
  // gun 4, missiles 3.
  public const float LaserVolleyStep = 11f;
  public const float CannonVolleyStep = 12f;
  public const float MachineGunVolleyStep = 8f;
  // The spec's fight-length model fires one group volley
  // every 2 seconds (spec sections 1/2) - the reference
  // cycle a weapon's own cooldown is measured against when
  // its per-shot share of the budget is computed.
  public const float VolleyCycleSeconds = 2f;
  // Resistance (spec section 3, RULED): a resisted base weapon
  // type deals half damage to the shield's house, never zero.
  public const float ResistedFactor = 0.5f;
  // Regeneration (spec section 2, RULED starting values): 1%
  // of capacity per second, starting at once after a hit
  // (owner, 2026-12-10: the 5 s delay is removed - regen
  // starts immediately). A shield at 0 is dead and does
  // not regenerate - only an outpost restores it (the
  // game side enforces the dead half).
  public const float RegenRatePerSecond = 0.01f;
  // The no-delay experiment (2026-12-07) was reverted by
  // the owner the next day, then removed for good on
  // 2026-12-10: the delay is 0, kept as a tunable.
  public const float RegenDelaySeconds = 0f;

  public static int ClassOf(float tonnage) =>
    Math.Clamp((int)((tonnage - ClassTonnageBase) / ClassTonnageStep) + 1, MinClass, MaxClass);

  // Rider height by class (owner, 2026-12-29): class 10
  // is 15 units (100%), every lower class 5% smaller -
  // class 1 is 55% (8.25). Sizes are not final; the
  // owner finalizes them after review.
  public const float MaxRiderHeight = 15f;
  public const float RiderHeightPercentBase = 50f;
  public const float RiderHeightPercentPerClass = 5f;
  public const float PercentWhole = 100f;

  public static float RiderHeight(int riderClass) =>
    MaxRiderHeight * (RiderHeightPercentBase + RiderHeightPercentPerClass * Math.Clamp(riderClass, MinClass, MaxClass)) / PercentWhole;

  // Capacity keys to the shield's own class (owner,
  // 2026-12-12): a class-8 shield on a class-5 rider
  // holds the class-8 pool. Factory fits carry a
  // shield of the rider's class, so balance is
  // unchanged until trading fits a different one.
  public static float ShieldCapacity(int shieldClass) =>
    ShieldPerClassStep * (shieldClass + PoolClassOffset);

  // Shield tonnage (owner, 2026-12-12: the shield
  // reads like a weapon in the lab - icon, name,
  // metrics): a round 2 t per class, C1 2 t to
  // C10 20 t. Display only for now - it does not
  // count against the chassis weapon budget, whose
  // slot caps already sum to the full tonnage, so
  // counting it would break every factory fit.
  public const float ShieldWeightPerClassStep = 2f;

  public static float ShieldWeight(int shieldClass) =>
    ShieldWeightPerClassStep * shieldClass;

  // Thruster classes (owner, 2026-12-12): thrusters
  // run the same 1..10 ladder as weapons and
  // shields; class changes power (climb speed and
  // acceleration) and recharge speed. The scaling
  // is anchored at the reference class 5, where it
  // reproduces the tuned feel exactly - climb
  // 10.5 u/s, accel 34, 2.2 s burn, 5 s recharge -
  // so a factory fit on a class-5 rider (Enyo, the
  // jump-capable main) flies as before. Each class
  // up adds 1 u/s of climb and 2 of accel and
  // shaves 0.5 s off the recharge; burn time is
  // the same at every class. Tonnage is a round
  // 1 t per class, display only like the shield's.
  public const int ThrusterReferenceClass = 5;
  public const float ThrusterBurnSeconds = 2.2f;
  public const float ThrusterClimbBase = 5.5f;
  public const float ThrusterClimbPerClass = 1f;
  public const float ThrusterAccelBase = 24f;
  public const float ThrusterAccelPerClass = 2f;
  public const float ThrusterRechargeBase = 7.5f;
  public const float ThrusterRechargePerClass = 0.5f;
  public const float ThrusterWeightPerClassStep = 1f;

  public static float ThrusterClimbSpeed(int thrusterClass) =>
    ThrusterClimbBase + ThrusterClimbPerClass * thrusterClass;

  public static float ThrusterAccel(int thrusterClass) =>
    ThrusterAccelBase + ThrusterAccelPerClass * thrusterClass;

  public static float ThrusterRechargeSeconds(int thrusterClass) =>
    ThrusterRechargeBase - ThrusterRechargePerClass * thrusterClass;

  public static float ThrusterWeight(int thrusterClass) =>
    ThrusterWeightPerClassStep * thrusterClass;

  public static float HullCapacity(int riderClass) =>
    HullPerClassStep * (riderClass + PoolClassOffset);

  public static float GroupVolleyDamage(int weaponClass) =>
    VolleyDamagePerClassStep * weaponClass;

  // The typed volley: each damage family volleys on
  // its own step (missiles on the base step). The
  // weapon's family - data on its definition - decides
  // the step, never its identity.
  public static float GroupVolleyDamage(DamageFamily family, int weaponClass) => family switch
  {
    DamageFamily.Laser => LaserVolleyStep * weaponClass,
    DamageFamily.Cannon => CannonVolleyStep * weaponClass,
    DamageFamily.MachineGun => MachineGunVolleyStep * weaponClass,
    _ => GroupVolleyDamage(weaponClass),
  };

  // One shot's damage (owner's ruling, 2026-12-07: every
  // fitted weapon carries its own class, at most its
  // rider's). The group's budget is a RATE - its step
  // x class per VolleyCycleSeconds (6 missiles, 11
  // lasers, 12 cannons, 8 machine gun) - so a shot
  // carries the share its own cooldown spans, divided
  // across the fitted weapons of its firing family:
  // sustained damage is half the step x class per
  // second whatever the cooldown mix, and a homogeneous
  // volley totals exactly the budget.
  public static float ShotDamage(DamageFamily family, int weaponClass, float cooldown, int familySize) =>
    GroupVolleyDamage(family, weaponClass) * cooldown / VolleyCycleSeconds / Math.Max(1, familySize);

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
