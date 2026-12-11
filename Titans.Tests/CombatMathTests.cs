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
    Assert.Equal(3, CombatMath.ClassOf(65f));   // Prometheus
    Assert.Equal(5, CombatMath.ClassOf(75f));   // Enyo, Hermes, Hades
    Assert.Equal(7, CombatMath.ClassOf(85f));   // Medea, Ares
    Assert.Equal(8, CombatMath.ClassOf(90f));   // Amadeus
    Assert.Equal(9, CombatMath.ClassOf(95f));   // Theseus
    Assert.Equal(10, CombatMath.ClassOf(100f)); // Hector, Demeter
  }

  [Fact]
  public void HullCapacityIsTheSpecLadder()
  {
    Assert.Equal(300f, CombatMath.HullCapacity(1));
    Assert.Equal(500f, CombatMath.HullCapacity(3));   // Prometheus
    Assert.Equal(700f, CombatMath.HullCapacity(5));   // Enyo, Hermes, Hades
    Assert.Equal(900f, CombatMath.HullCapacity(7));   // Medea, Ares
    Assert.Equal(1000f, CombatMath.HullCapacity(8));  // Amadeus
    Assert.Equal(1100f, CombatMath.HullCapacity(9));  // Theseus
    Assert.Equal(1200f, CombatMath.HullCapacity(10)); // Hector, Demeter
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
  // is stated on the base (missile) step: direct-fire
  // volleys at 7 x class kill two up in 150 / 7 = 21.4
  // volleys = 43 s.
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

  // Direct fire volleys one round step above missiles
  // (owner, 2026-12-10: "slightly increase damage but
  // only for lasers and cannons"): 7 x class for energy
  // and ballistic, 6 x class for missiles.
  [Fact]
  public void DirectFireVolleyDamageIsSevenPerClass()
  {
    Assert.Equal(7f, CombatMath.GroupVolleyDamage(WeaponSlotType.Energy, 1));
    Assert.Equal(35f, CombatMath.GroupVolleyDamage(WeaponSlotType.Ballistic, 5));
    Assert.Equal(70f, CombatMath.GroupVolleyDamage(WeaponSlotType.Energy, 10));
    Assert.Equal(6f, CombatMath.GroupVolleyDamage(WeaponSlotType.Missile, 1));
    Assert.Equal(60f, CombatMath.GroupVolleyDamage(WeaponSlotType.Missile, 10));
  }

  // The owner's rule (2026-12-10) for the raised
  // direct-fire step: a same-class shield survives at
  // least 5 direct hits of a same-class laser or cannon
  // at every class. The heavy cannon is the hardest
  // direct-fire hit (5.6 x class a shot), worst at
  // class 10: 600 / 56 = 10.714 hits - the step is
  // slight, not the ceiling (step 15 would still hold
  // exactly 5).
  [Fact]
  public void SameClassShieldHoldsFiveDirectFireHits()
  {
    foreach (var def in WeaponCatalog.All)
    {
      if (def.Type == WeaponSlotType.Missile)
      {
        continue;
      }

      for (int c = 1; c <= 10; c++)
      {
        float shot = CombatMath.ShotDamage(def.Type, c, def.Cooldown, 1);
        Assert.True(CombatMath.ShieldCapacity(c) >= 5f * shot, $"{def.Name} class {c}");
      }
    }

    float worstShot = CombatMath.ShotDamage(WeaponSlotType.Ballistic, 10, WeaponCatalog.HeavyCannon.Cooldown, 1);
    Assert.Equal(10.714f, CombatMath.ShieldCapacity(10) / worstShot, 3);
  }

  // The budget is a rate: a missile family's sustained
  // damage is 3 x class per second and a direct-fire
  // family's 3.5 x class per second, whatever its
  // cooldown mix, so a homogeneous volley of n identical
  // weapons totals the budget share its cycle spans.
  [Fact]
  public void ShotDamageSharesTheBudgetAcrossTheFamily()
  {
    // Solo Large Laser, class 10: 70 x 0.45 / 2 = 15.75 a shot.
    Assert.Equal(15.75f, CombatMath.ShotDamage(WeaponSlotType.Energy, 10, 0.45f, 1));
    // Four of them fitted: each beam carries a quarter.
    Assert.Equal(3.9375f, CombatMath.ShotDamage(WeaponSlotType.Energy, 10, 0.45f, 4));
    // A class-5 machine gun alone: 35 x 0.12 / 2 = 2.1 a shot -
    // the stream still sums to the same 17.5 damage a second.
    Assert.Equal(2.1f, CombatMath.ShotDamage(WeaponSlotType.Ballistic, 5, 0.12f, 1), 3);
    // Missiles are unchanged: a class-10 LRM salvo is still
    // 60 x 3.5 / 2 = 105.
    Assert.Equal(105f, CombatMath.ShotDamage(WeaponSlotType.Missile, 10, 3.5f, 1));
    // Family size never divides by zero.
    Assert.Equal(15.75f, CombatMath.ShotDamage(WeaponSlotType.Energy, 10, 0.45f, 0));
  }

  [Fact]
  public void ShieldCapacityIsHalfTheHullLine()
  {
    Assert.Equal(150f, CombatMath.ShieldCapacity(1));
    Assert.Equal(250f, CombatMath.ShieldCapacity(3));
    Assert.Equal(350f, CombatMath.ShieldCapacity(5));
    Assert.Equal(600f, CombatMath.ShieldCapacity(10));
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
