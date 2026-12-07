using System;
using Titans.Definitions;

namespace Titans.Core;

// One fitted weapon (step 3, phase 3c): the weapon's data
// plus its cooldown clock - the per-weapon state that used
// to live as a bare float on the game's gun record. The
// clock is the whole state: a fired weapon cools on its
// own Def.Cooldown, a cooling weapon sits its volley out,
// and the HUD bar reads the same remaining time the fire
// control checks. Which fire model executes the shot
// (beam / shell / salvo) is decided from the Def by the
// game layer this phase; the models' math is in Ballistics,
// Guidance and SalvoPlan.
public sealed class WeaponComponent
{
  public WeaponComponent(WeaponDef def, int fittedClass)
  {
    this.Def = def;
    this.Class = fittedClass;
    this.CooldownRemaining = 0f;
  }

  public WeaponDef Def { get; }

  // The class this fitted weapon carries (owner's ruling,
  // 2026-12-07): its own rung of the weapon ladder, never
  // above its rider's class - the carry gate refuses the
  // fit otherwise. Shot damage derives from it (CombatMath).
  public int Class { get; }

  // Seconds until the weapon can fire again; 0 = ready.
  public float CooldownRemaining { get; private set; }

  public bool Ready => this.CooldownRemaining <= 0f;

  public void Tick(float deltaSeconds)
  {
    this.CooldownRemaining = Math.Max(this.CooldownRemaining - deltaSeconds, 0f);
  }

  // A fired weapon starts its own clock (owner: cooldowns
  // are per weapon, never per group).
  public void StartCooldown()
  {
    this.CooldownRemaining = this.Def.Cooldown;
  }

  public void Reset()
  {
    this.CooldownRemaining = 0f;
  }

  // Adopt a running clock (a re-picked weapon inheriting
  // the cooldown its predecessor had left).
  public void RestoreCooldown(float remainingSeconds)
  {
    this.CooldownRemaining = Math.Max(remainingSeconds, 0f);
  }
}
