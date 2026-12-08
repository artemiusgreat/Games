using Godot;
using Titans.Definitions;

namespace Titans;

// Shield upkeep (spec rev. 6, 2026-12-07; delay removed
// by the owner's experiment the same day): every
// combatant's shield regenerates at
// CombatMath.RegenRatePerSecond of its capacity, starting
// at once - CombatMath.RegenDelaySeconds is the gate and
// currently stands at 0. A shield at 0 is dead - it never
// regenerates; only an outpost restores it (a later phase).
// Damage itself lands in ApplyDamage (Titans.Weapons.cs);
// this file is only the per-frame tick, one rule for the
// player, the duel seats, the foe and every ally/guard
// (NPC parity, spec section 4).

public partial class Titans
{
  // The two duel seats' shield state; the foe and the allies
  // carry theirs on their records. LastHitT is the
  // CombatClock of the last hit taken - the regen delay
  // reads it.
  private float ShieldPlayer, ShieldEnemy;
  private float LastHitPlayerT, LastHitEnemyT;

  // One hit against one combatant's shield: the matrix
  // scales the damage by the weapon's type against the
  // defender's house, the shield absorbs what it can, and
  // the through damage is returned for the parts and the
  // pool. Hits with no weapon type (harness-crafted) stay
  // neutral. Taking a hit restarts the regen delay.
  private float BurnShield(bool isPlayer, bool isFoe, Ally ally, RiderSpec spec, float dmg,
      WeaponSlotType? wtype, out float shieldLeft)
  {
    float shieldNow = this.ShieldEnemy;
    if (isPlayer) { shieldNow = this.ShieldPlayer; }
    else if (isFoe) { shieldNow = this.Foe0.Shield; }
    else if (ally != null) { shieldNow = ally.Shield; }
    float scaled = wtype.HasValue ? dmg * CombatMath.Multiplier(wtype.Value, spec.House) : dmg;
    shieldLeft = CombatMath.Absorb(shieldNow, scaled, out float through);
    if (isPlayer) { this.ShieldPlayer = shieldLeft; this.LastHitPlayerT = this.CombatClock; }
    else if (isFoe) { this.Foe0.Shield = shieldLeft; this.Foe0.LastHitT = this.CombatClock; }
    else if (ally != null) { ally.Shield = shieldLeft; ally.LastHitT = this.CombatClock; }
    else { this.ShieldEnemy = shieldLeft; this.LastHitEnemyT = this.CombatClock; }
    return through;
  }

  private void TickShields(float dt)
  {
    this.ShieldPlayer = RegenShield(this.ShieldPlayer, this.PlayerSpec, this.PlayerDead, this.LastHitPlayerT, dt);
    this.ShieldEnemy = RegenShield(this.ShieldEnemy, this.EnemySpec, this.EnemyDead, this.LastHitEnemyT, dt);
    if (this.Foe0 != null)
    {
      this.Foe0.Shield = RegenShield(this.Foe0.Shield, this.Foe0.Spec, this.Foe0.Dead, this.Foe0.LastHitT, dt);
    }

    foreach (var a in this.Allies)
    {
      a.Shield = RegenShield(a.Shield, a.Spec, a.Dead, a.LastHitT, dt);
    }
  }

  private float RegenShield(float shield, RiderSpec spec, bool dead, float lastHitT, float dt)
  {
    if (dead || shield <= 0f)
    {
      return shield;
    }

    float cap = spec.ShieldCapacity;
    if (shield >= cap || this.CombatClock - lastHitT < CombatMath.RegenDelaySeconds)
    {
      return shield;
    }

    return Mathf.Min(cap, shield + cap * CombatMath.RegenRatePerSecond * dt);
  }
}
