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
  public void GroupVolleyDamageIsTwentyFivePerClass()
  {
    Assert.Equal(25f, CombatMath.GroupVolleyDamage(1));
    Assert.Equal(125f, CombatMath.GroupVolleyDamage(5));
    Assert.Equal(250f, CombatMath.GroupVolleyDamage(10));
  }

  // The spec's governing check (section 1/2), re-based
  // 2026-12-09 when the owner raised the volley to 25 x
  // class: sustained volleys every 2 s, two classes up
  // kills in 6 volleys = 12 s at every class - the
  // floor binds there by construction.
  [Fact]
  public void TwoClassesUpIsExactlyTheTwelveSecondFloor()
  {
    for (int c = 1; c <= 8; c++)
    {
      float pool = CombatMath.HullCapacity(c) + CombatMath.ShieldCapacity(c);
      float volley = CombatMath.GroupVolleyDamage(c + 2);
      Assert.Equal(6f, pool / volley);
    }
  }

  // The budget is a rate: a family's sustained damage is
  // 12.5 x class per second whatever its cooldown mix, so a
  // homogeneous volley of n identical weapons totals the
  // budget share its cycle spans.
  [Fact]
  public void ShotDamageSharesTheBudgetAcrossTheFamily()
  {
    // Solo Large Laser, class 10: 250 x 0.45 / 2 = 56.25 a shot.
    Assert.Equal(56.25f, CombatMath.ShotDamage(10, 0.45f, 1));
    // Four of them fitted: each beam carries a quarter.
    Assert.Equal(14.0625f, CombatMath.ShotDamage(10, 0.45f, 4));
    // A class-5 machine gun alone: 125 x 0.12 / 2 = 7.5 a shot -
    // the stream still sums to the same 62.5 damage a second.
    Assert.Equal(7.5f, CombatMath.ShotDamage(5, 0.12f, 1));
    // Family size never divides by zero.
    Assert.Equal(56.25f, CombatMath.ShotDamage(10, 0.45f, 0));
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
