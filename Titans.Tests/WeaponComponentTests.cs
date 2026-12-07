using Titans.Core;
using Titans.Definitions;
using Xunit;

namespace Titans.Tests;

// The weapon component's clock, pinned to the game's
// behaviour (step 3, phase 3c): a fitted weapon starts
// ready, firing starts its own Def.Cooldown, the clock
// counts down and clamps at ready, reset readies at once.
public class WeaponComponentTests
{
  [Fact]
  public void StartsReadyAndFiresOnItsOwnCooldown()
  {
    var gun = new WeaponComponent(WeaponCatalog.Autocannon, 5);
    Assert.True(gun.Ready);
    gun.StartCooldown();
    Assert.False(gun.Ready);
    Assert.Equal(WeaponCatalog.Autocannon.Cooldown, gun.CooldownRemaining, 3);
  }

  [Fact]
  public void TickCountsDownAndClampsAtReady()
  {
    var gun = new WeaponComponent(WeaponCatalog.MediumLaser, 5);
    gun.StartCooldown();
    gun.Tick(0.2f);
    Assert.False(gun.Ready);
    gun.Tick(1f);
    Assert.True(gun.Ready);
    Assert.Equal(0f, gun.CooldownRemaining, 3);
  }

  [Fact]
  public void ResetReadiesImmediately()
  {
    var gun = new WeaponComponent(WeaponCatalog.Lrm, 5);
    gun.StartCooldown();
    gun.Reset();
    Assert.True(gun.Ready);
  }

  [Fact]
  public void RestoreCooldownAdoptsARunningClock()
  {
    var gun = new WeaponComponent(WeaponCatalog.Autocannon, 5);
    gun.RestoreCooldown(0.5f);
    Assert.False(gun.Ready);
    Assert.Equal(0.5f, gun.CooldownRemaining, 3);
    gun.RestoreCooldown(-1f);
    Assert.True(gun.Ready);
  }

  [Fact]
  public void ClocksArePerWeapon()
  {
    var fast = new WeaponComponent(WeaponCatalog.MachineGun, 5);
    var slow = new WeaponComponent(WeaponCatalog.HeavyCannon, 5);
    fast.StartCooldown();
    slow.StartCooldown();
    fast.Tick(0.5f);
    slow.Tick(0.5f);
    Assert.True(fast.Ready);
    Assert.False(slow.Ready);
  }
}
