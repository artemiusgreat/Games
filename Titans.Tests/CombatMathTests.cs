using Titans.Definitions;
using Xunit;

namespace Titans.Tests;

// The shield rules (spec rev. 6): the class ladder off
// tonnage, shield capacities, the base-weapon resistance
// column keyed on the weapon's type against the defender's
// house, and shield-first absorption.
public class CombatMathTests
{
  [Fact]
  public void ClassOfMatchesTheSpecRoster()
  {
    Assert.Equal(3, CombatMath.ClassOf(65f));   // Amadeus
    Assert.Equal(5, CombatMath.ClassOf(75f));   // Enyo, Hades
    Assert.Equal(7, CombatMath.ClassOf(85f));   // Ares
    Assert.Equal(8, CombatMath.ClassOf(90f));   // Amadeus
    Assert.Equal(9, CombatMath.ClassOf(95f));   // Theseus
    Assert.Equal(10, CombatMath.ClassOf(100f)); // Demeter, Demeter
  }

  // Owner, 2026-12-12: weapons, shields and riders
  // all run classes 1..10 - not 5. The rider ladder
  // clamps at both ends; classes 1-2 (55t, 60t) wait
  // for future light riders.
  [Fact]
  public void ClassLadderSpansOneToTen()
  {
    Assert.Equal(1, CombatMath.MinClass);
    Assert.Equal(10, CombatMath.MaxClass);
    Assert.Equal(1, CombatMath.ClassOf(55f));
    Assert.Equal(2, CombatMath.ClassOf(60f));
    Assert.Equal(10, CombatMath.ClassOf(100f));
    Assert.Equal(1, CombatMath.ClassOf(40f));   // below the ladder clamps to 1
    Assert.Equal(10, CombatMath.ClassOf(120f)); // above the ladder clamps to 10
  }

  // Owner, 2026-12-29: rider height by class, class
  // 10 = 15 (100%), -5% per lower class to class 1 =
  // 55% (8.25). Not final until owner review.
  [Fact]
  public void RiderHeightScalesByClass()
  {
    Assert.Equal(15f, CombatMath.RiderHeight(10));
    Assert.Equal(14.25f, CombatMath.RiderHeight(9));
    Assert.Equal(13.5f, CombatMath.RiderHeight(8));
    Assert.Equal(12.75f, CombatMath.RiderHeight(7));
    Assert.Equal(11.25f, CombatMath.RiderHeight(5));
    Assert.Equal(8.25f, CombatMath.RiderHeight(1));
  }

  // Shield capacity keys to the shield's own class,
  // not the rider carrying it: the full 1..10 shield
  // ladder is 150..600 in steps of 50.
  [Fact]
  public void ShieldCapacityKeysToTheShieldClass()
  {
    for (int c = CombatMath.MinClass; c <= CombatMath.MaxClass; c++)
    {
      Assert.Equal(50f * (c + 2), CombatMath.ShieldCapacity(c));
    }

    Assert.Equal(150f, CombatMath.ShieldCapacity(1));
    Assert.Equal(350f, CombatMath.ShieldCapacity(5));  // Enyo's factory shield
    Assert.Equal(600f, CombatMath.ShieldCapacity(10)); // Demeter's factory shield
  }

  [Fact]
  public void HullCapacityIsTheSpecLadder()
  {
    Assert.Equal(300f, CombatMath.HullCapacity(1));
    Assert.Equal(500f, CombatMath.HullCapacity(3));   // Amadeus
    Assert.Equal(700f, CombatMath.HullCapacity(5));   // Enyo, Hades
    Assert.Equal(900f, CombatMath.HullCapacity(7));   // Ares
    Assert.Equal(1000f, CombatMath.HullCapacity(8));  // Amadeus
    Assert.Equal(1100f, CombatMath.HullCapacity(9));  // Theseus
    Assert.Equal(1200f, CombatMath.HullCapacity(10)); // Demeter, Demeter
  }

  [Fact]
  public void GroupVolleyDamageIsSixPerClass()
  {
    Assert.Equal(6f, CombatMath.GroupVolleyDamage(1));
    Assert.Equal(30f, CombatMath.GroupVolleyDamage(5));
    Assert.Equal(60f, CombatMath.GroupVolleyDamage(10));
  }

  // The spec's governing check (section 1/2), re-based
  // 2026-12-10 when the owner lowered the volley to 5 x
  // class so a same-class shield holds 5 direct hits,
  // then raised it to 6 x class the same day ("slightly
  // increase damage") - the highest whole step keeping
  // the 5-salvo rule: sustained volleys every 2 s, two
  // classes up kills in 25 volleys = 50 s at every class
  // - the floor binds there by construction. The floor
  // is stated on the base (missile) step: laser volleys
  // at 10 x class kill two up in 15 volleys and cannon
  // volleys at 11 x class in 150 / 11 = 13.64.
  [Fact]
  public void TwoClassesUpIsExactlyTheFiftySecondFloor()
  {
    for (int c = 1; c <= 8; c++)
    {
      float pool = CombatMath.HullCapacity(c) + CombatMath.ShieldCapacity(c);
      float volley = CombatMath.GroupVolleyDamage(c + 2);
      Assert.Equal(25f, pool / volley);
    }
  }

  // The owner's rule (2026-12-10): a same-class shield
  // survives at least 5 direct hits of a same-class weapon.
  // The LRM is the binding case - its 3.5 s cooldown makes
  // each salvo carry 1.75x the group budget, so a full
  // two-pod salvo is the hardest single hit in the game.
  // At step 6 the worst case is class 10 at 600 / 105 =
  // 5.714 salvos (ceiling step 6.857, so 7 would fail).
  [Fact]
  public void SameClassShieldHoldsFiveLrmSalvos()
  {
    for (int c = 1; c <= 10; c++)
    {
      float salvo = CombatMath.GroupVolleyDamage(c) * WeaponCatalog.Lrm.Cooldown / CombatMath.VolleyCycleSeconds;
      Assert.True(CombatMath.ShieldCapacity(c) >= 5f * salvo);
    }

    float worstSalvo = CombatMath.GroupVolleyDamage(10) * WeaponCatalog.Lrm.Cooldown / CombatMath.VolleyCycleSeconds;
    Assert.Equal(5.714f, CombatMath.ShieldCapacity(10) / worstSalvo, 3);
  }

  // Per-family steps (owner, 2026-12-11 and
  // 2026-12-12): lasers 11 x class, cannons 12 x
  // class, the machine gun (not mentioned) stays at
  // 8 x class, missiles at the base 6 x class.
  [Fact]
  public void FamilyVolleyDamageSteps()
  {
    Assert.Equal(11f, CombatMath.GroupVolleyDamage(DamageFamily.Laser, 1));
    Assert.Equal(55f, CombatMath.GroupVolleyDamage(DamageFamily.Laser, 5));
    Assert.Equal(110f, CombatMath.GroupVolleyDamage(DamageFamily.Laser, 10));
    Assert.Equal(12f, CombatMath.GroupVolleyDamage(DamageFamily.Cannon, 1));
    Assert.Equal(60f, CombatMath.GroupVolleyDamage(DamageFamily.Cannon, 5));
    Assert.Equal(120f, CombatMath.GroupVolleyDamage(DamageFamily.Cannon, 10));
    Assert.Equal(8f, CombatMath.GroupVolleyDamage(DamageFamily.MachineGun, 1));
    Assert.Equal(80f, CombatMath.GroupVolleyDamage(DamageFamily.MachineGun, 10));
    Assert.Equal(6f, CombatMath.GroupVolleyDamage(DamageFamily.Missile, 1));
    Assert.Equal(60f, CombatMath.GroupVolleyDamage(DamageFamily.Missile, 10));
  }

  // The owner's rule (2026-12-10) at the raised steps: a
  // same-class shield survives at least 5 direct hits of
  // a same-class weapon at every class. The heavy cannon
  // is the hardest direct-fire hit (12 x 1.6 / 2 = 9.6 x
  // class a shot), worst at class 10: 600 / 96 = 6.25
  // hits - under the ceiling (step 15 would hold exactly
  // 5). The hardest laser-family hit is the PPC
  // (11 x 1.4 / 2 = 7.7 x class): 600 / 77 = 7.792 hits
  // at class 10, ceiling step 17.
  [Fact]
  public void SameClassShieldHoldsFiveDirectFireHits()
  {
    foreach (var def in WeaponCatalog.All)
    {
      if (def.VolleyFamily == DamageFamily.Missile)
      {
        continue;
      }

      for (int c = 1; c <= 10; c++)
      {
        float shot = CombatMath.ShotDamage(def.VolleyFamily, c, def.Cooldown, 1);
        Assert.True(CombatMath.ShieldCapacity(c) >= 5f * shot, $"{def.Name} class {c}");
      }
    }

    float worstCannon = CombatMath.ShotDamage(DamageFamily.Cannon, 10, WeaponCatalog.HeavyCannon.Cooldown, 1);
    Assert.Equal(6.25f, CombatMath.ShieldCapacity(10) / worstCannon, 3);
    float worstLaser = CombatMath.ShotDamage(DamageFamily.Laser, 10, WeaponCatalog.Ppc.Cooldown, 1);
    Assert.Equal(7.792f, CombatMath.ShieldCapacity(10) / worstLaser, 3);
  }

  // The budget is a rate: sustained damage is half the
  // family step x class per second (missiles 3, lasers
  // 5.5, cannons 6, machine gun 4), whatever the
  // cooldown mix, so a homogeneous volley of n identical
  // weapons totals the budget share its cycle spans.
  [Fact]
  public void ShotDamageSharesTheBudgetAcrossTheFamily()
  {
    // Solo Large Laser, class 10: 110 x 0.45 / 2 = 24.75 a shot.
    Assert.Equal(24.75f, CombatMath.ShotDamage(DamageFamily.Laser, 10, 0.45f, 1));
    // Four of them fitted: each beam carries a quarter.
    Assert.Equal(6.1875f, CombatMath.ShotDamage(DamageFamily.Laser, 10, 0.45f, 4));
    // Solo Heavy Cannon, class 10: 120 x 1.6 / 2 = 96 a shot.
    Assert.Equal(96f, CombatMath.ShotDamage(DamageFamily.Cannon, 10, 1.6f, 1));
    // A class-5 machine gun alone: 40 x 0.12 / 2 = 2.4 a shot -
    // the stream still sums to the same 20 damage a second.
    Assert.Equal(2.4f, CombatMath.ShotDamage(DamageFamily.MachineGun, 5, 0.12f, 1), 3);
    // Missiles are unchanged: a class-10 LRM salvo is still
    // 60 x 3.5 / 2 = 105.
    Assert.Equal(105f, CombatMath.ShotDamage(DamageFamily.Missile, 10, 3.5f, 1));
    // Family size never divides by zero.
    Assert.Equal(24.75f, CombatMath.ShotDamage(DamageFamily.Laser, 10, 0.45f, 0));
  }

  // Explicit fitted class (owner, 2026-12-12): a PPC
  // fitted at class 5 on a class-8 rider deals class-5
  // damage - the weapon's own class, never the rider's
  // and never the maximum. Solo PPC: step 11 x class x
  // cooldown 1.4 / cycle 2 = 7.7 x class a shot.
  [Fact]
  public void FittedClassKeysTheDamageNotTheRiderClass()
  {
    var ppc = WeaponCatalog.Ppc;
    Assert.Equal(38.5f, CombatMath.ShotDamage(ppc.VolleyFamily, 5, ppc.Cooldown, 1));
    Assert.Equal(61.6f, CombatMath.ShotDamage(ppc.VolleyFamily, 8, ppc.Cooldown, 1), 3);
    Assert.Equal(77f, CombatMath.ShotDamage(ppc.VolleyFamily, 10, ppc.Cooldown, 1));
  }

  [Fact]
  public void ShieldCapacityIsHalfTheHullLine()
  {
    Assert.Equal(150f, CombatMath.ShieldCapacity(1));
    Assert.Equal(250f, CombatMath.ShieldCapacity(3));
    Assert.Equal(350f, CombatMath.ShieldCapacity(5));
    Assert.Equal(600f, CombatMath.ShieldCapacity(10));
  }

  // Shield tonnage (owner, 2026-12-12): 2 t per
  // class for the lab metrics line, display only.
  [Fact]
  public void ShieldWeightIsTwoTonnesPerClass()
  {
    for (int c = CombatMath.MinClass; c <= CombatMath.MaxClass; c++)
    {
      Assert.Equal(2f * c, CombatMath.ShieldWeight(c));
    }

    Assert.Equal(2f, CombatMath.ShieldWeight(1));
    Assert.Equal(10f, CombatMath.ShieldWeight(5));  // Enyo's factory shield
    Assert.Equal(20f, CombatMath.ShieldWeight(10)); // Demeter's factory shield
  }

  // Thruster classes (owner, 2026-12-12): power and
  // recharge scale with class, anchored at class 5
  // on the tuned feel - climb 10.5, accel 34, burn
  // 2.2 s, recharge 5 s.
  [Fact]
  public void ThrusterScalingAnchorsAtClassFive()
  {
    Assert.Equal(5, CombatMath.ThrusterReferenceClass);
    Assert.Equal(10.5f, CombatMath.ThrusterClimbSpeed(5));
    Assert.Equal(34f, CombatMath.ThrusterAccel(5));
    Assert.Equal(5f, CombatMath.ThrusterRechargeSeconds(5));
    Assert.Equal(2.2f, CombatMath.ThrusterBurnSeconds);
    // Ladder ends: C1 gentle and slow to recharge,
    // C10 strong and quick.
    Assert.Equal(6.5f, CombatMath.ThrusterClimbSpeed(1));
    Assert.Equal(26f, CombatMath.ThrusterAccel(1));
    Assert.Equal(7f, CombatMath.ThrusterRechargeSeconds(1));
    Assert.Equal(15.5f, CombatMath.ThrusterClimbSpeed(10));
    Assert.Equal(44f, CombatMath.ThrusterAccel(10));
    Assert.Equal(2.5f, CombatMath.ThrusterRechargeSeconds(10));
    // Every step up: more power, faster recharge.
    for (int c = CombatMath.MinClass; c < CombatMath.MaxClass; c++)
    {
      Assert.True(CombatMath.ThrusterClimbSpeed(c + 1) > CombatMath.ThrusterClimbSpeed(c));
      Assert.True(CombatMath.ThrusterAccel(c + 1) > CombatMath.ThrusterAccel(c));
      Assert.True(CombatMath.ThrusterRechargeSeconds(c + 1) < CombatMath.ThrusterRechargeSeconds(c));
      Assert.Equal(1f * (c + 1), CombatMath.ThrusterWeight(c + 1));
    }
  }

  [Fact]
  public void EachHouseResistsItsSpecWeaponType()
  {
    Assert.True(CombatMath.Resists(House.Harpies, WeaponSlotType.Ballistic));
    Assert.True(CombatMath.Resists(House.Scorpions, WeaponSlotType.Energy));
    Assert.True(CombatMath.Resists(House.Hounds, WeaponSlotType.Energy));
    Assert.True(CombatMath.Resists(House.Shadows, WeaponSlotType.Missile));
    Assert.True(CombatMath.Resists(House.Dragons, WeaponSlotType.Ballistic));
  }

  [Fact]
  public void ResistanceIsOneTypeOnlyAndNeverForTheUnaffiliated()
  {
    Assert.False(CombatMath.Resists(House.Harpies, WeaponSlotType.Energy));
    Assert.False(CombatMath.Resists(House.Harpies, WeaponSlotType.Missile));
    Assert.False(CombatMath.Resists(House.Shadows, WeaponSlotType.Ballistic));
    Assert.False(CombatMath.Resists(House.None, WeaponSlotType.Ballistic));
    Assert.False(CombatMath.Resists(House.None, WeaponSlotType.Energy));
    Assert.False(CombatMath.Resists(House.None, WeaponSlotType.Missile));
  }

  [Fact]
  public void MultiplierHalvesResistedDamageOnly()
  {
    Assert.Equal(0.5f, CombatMath.Multiplier(WeaponSlotType.Ballistic, House.Harpies));
    Assert.Equal(0.5f, CombatMath.Multiplier(WeaponSlotType.Energy, House.Hounds));
    Assert.Equal(1f, CombatMath.Multiplier(WeaponSlotType.Energy, House.Harpies));
    Assert.Equal(1f, CombatMath.Multiplier(WeaponSlotType.Missile, House.Dragons));
  }

  [Fact]
  public void AbsorbBurnsTheShieldBeforeTheHull()
  {
    Assert.Equal(70f, CombatMath.Absorb(100f, 30f, out float through));
    Assert.Equal(0f, through);
    Assert.Equal(0f, CombatMath.Absorb(100f, 150f, out through));
    Assert.Equal(50f, through);
    Assert.Equal(0f, CombatMath.Absorb(0f, 40f, out through));
    Assert.Equal(40f, through);
  }
}
