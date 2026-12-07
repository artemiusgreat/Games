using Titans.Definitions;
using Xunit;

namespace Titans.Tests;

// The shield rules (spec rev. 6): the class ladder off
// tonnage, shield capacities, the base-weapon resistance
// column keyed on the weapon's type against the defender's
// house, and shield-first absorption.
public class ShieldMathTests
{
  [Fact]
  public void ClassOfMatchesTheSpecRoster()
  {
    Assert.Equal(3, ShieldMath.ClassOf(65f));   // Prometheus
    Assert.Equal(5, ShieldMath.ClassOf(75f));   // Enyo, Hermes, Hades
    Assert.Equal(7, ShieldMath.ClassOf(85f));   // Medea, Ares
    Assert.Equal(8, ShieldMath.ClassOf(90f));   // Amadeus
    Assert.Equal(9, ShieldMath.ClassOf(95f));   // Theseus
    Assert.Equal(10, ShieldMath.ClassOf(100f)); // Hector, Demeter
  }

  [Fact]
  public void ShieldCapacityIsHalfTheHullLine()
  {
    Assert.Equal(150f, ShieldMath.ShieldCapacity(1));
    Assert.Equal(250f, ShieldMath.ShieldCapacity(3));
    Assert.Equal(350f, ShieldMath.ShieldCapacity(5));
    Assert.Equal(600f, ShieldMath.ShieldCapacity(10));
  }

  [Fact]
  public void EachHouseResistsItsSpecWeaponType()
  {
    Assert.True(ShieldMath.Resists(House.Harpies, WeaponSlotType.Ballistic));
    Assert.True(ShieldMath.Resists(House.Scorpions, WeaponSlotType.Energy));
    Assert.True(ShieldMath.Resists(House.Hounds, WeaponSlotType.Energy));
    Assert.True(ShieldMath.Resists(House.Shadows, WeaponSlotType.Missile));
    Assert.True(ShieldMath.Resists(House.Dragons, WeaponSlotType.Ballistic));
  }

  [Fact]
  public void ResistanceIsOneTypeOnlyAndNeverForTheUnaffiliated()
  {
    Assert.False(ShieldMath.Resists(House.Harpies, WeaponSlotType.Energy));
    Assert.False(ShieldMath.Resists(House.Harpies, WeaponSlotType.Missile));
    Assert.False(ShieldMath.Resists(House.Shadows, WeaponSlotType.Ballistic));
    Assert.False(ShieldMath.Resists(House.None, WeaponSlotType.Ballistic));
    Assert.False(ShieldMath.Resists(House.None, WeaponSlotType.Energy));
    Assert.False(ShieldMath.Resists(House.None, WeaponSlotType.Missile));
  }

  [Fact]
  public void MultiplierHalvesResistedDamageOnly()
  {
    Assert.Equal(0.5f, ShieldMath.Multiplier(WeaponSlotType.Ballistic, House.Harpies));
    Assert.Equal(0.5f, ShieldMath.Multiplier(WeaponSlotType.Energy, House.Hounds));
    Assert.Equal(1f, ShieldMath.Multiplier(WeaponSlotType.Energy, House.Harpies));
    Assert.Equal(1f, ShieldMath.Multiplier(WeaponSlotType.Missile, House.Dragons));
  }

  [Fact]
  public void AbsorbBurnsTheShieldBeforeTheHull()
  {
    Assert.Equal(70f, ShieldMath.Absorb(100f, 30f, out float through));
    Assert.Equal(0f, through);
    Assert.Equal(0f, ShieldMath.Absorb(100f, 150f, out through));
    Assert.Equal(50f, through);
    Assert.Equal(0f, ShieldMath.Absorb(0f, 40f, out through));
    Assert.Equal(40f, through);
  }
}
