using Godot;
using Titans.Definitions;

namespace Titans;

// Duel battery phase (2026-12-07, houses/shields phase 1):
// the shield rules end to end through the real ApplyDamage
// path - the matrix halves the weapon type the enemy's
// house resists, the shield absorbs a hit before the hull
// AND the parts, a dead shield stays dead, and a live
// shield regenerates at once (the owner's no-delay
// experiment, 2026-12-07). Runs after AIM, before the
// proof Captures. The
// resisted/open types are read off the enemy's own house
// data, so the phase follows the roster, not a fixture.
public partial class Titans
{
  private enum ShieldStep { Matrix, BrokenWait, RegenStart, RegenRun }
  private ShieldStep ShieldStepNow;
  private float ShieldStepT;
  private float ShieldHullAfterBurn;

  private const float ShieldProbeDamage = 100f;
  private const float ShieldBurnThrough = 50f; // hull damage the burn hit leaves behind
  private const float ShieldRegenSeed = 100f;
  private const float ShieldBrokenWaitSeconds = 7f; // a long wait: a dead shield must not move at all
  private const float ShieldRegenFirstCheckSeconds = 3f; // regen starts at once: 3 s of it by the first check
  private const float ShieldRegenCheckSeconds = 5f; // 5 s more regen by the second check
  private const float ShieldValueTolerance = 0.6f;
  private const float ShieldRegenTolerance = 4f;

  private void ShieldFail(string why)
  {
    Dbg.Err($"DUEL SHIELD FAIL: {why}");
    this.GetTree().Quit(1);
  }

  private void DuelShield(float delta)
  {
    this.ShieldStepT += delta;
    switch (this.ShieldStepNow)
    {
      case ShieldStep.Matrix:
        this.ShieldMatrixStep();
        break;
      case ShieldStep.BrokenWait:
        if (this.ShieldStepT > ShieldBrokenWaitSeconds)
        {
          if (Mathf.Abs(this.ShieldEnemy) > ShieldValueTolerance || Mathf.Abs(this.HpEnemy - this.ShieldHullAfterBurn) > ShieldValueTolerance)
          {
            this.ShieldFail($"dead shield moved (shield={this.ShieldEnemy:F1} hp={this.HpEnemy:F1})");
            return;
          }

          this.ShieldEnemy = ShieldRegenSeed;
          this.LastHitEnemyT = this.CombatClock;
          this.ShieldStepNow = ShieldStep.RegenStart;
          this.ShieldStepT = 0f;
        }

        break;
      case ShieldStep.RegenStart:
        if (this.ShieldStepT > ShieldRegenFirstCheckSeconds)
        {
          float cap0 = this.EnemySpec.ShieldCapacity;
          float want0 = ShieldRegenSeed + cap0 * CombatMath.RegenRatePerSecond * ShieldRegenFirstCheckSeconds;
          if (Mathf.Abs(this.ShieldEnemy - want0) > ShieldRegenTolerance)
          {
            this.ShieldFail($"shield did not regenerate at once (shield={this.ShieldEnemy:F1}, want ~{want0:F1})");
            return;
          }

          this.ShieldStepNow = ShieldStep.RegenRun;
          this.ShieldStepT = 0f;
        }

        break;
      case ShieldStep.RegenRun:
        if (this.ShieldStepT > ShieldRegenCheckSeconds)
        {
          float cap = this.EnemySpec.ShieldCapacity;
          float regenSeconds = ShieldRegenFirstCheckSeconds + ShieldRegenCheckSeconds;
          float want = ShieldRegenSeed + cap * CombatMath.RegenRatePerSecond * regenSeconds;
          if (this.ShieldEnemy < want - ShieldRegenTolerance || this.ShieldEnemy > want + ShieldRegenTolerance || this.ShieldEnemy >= cap)
          {
            this.ShieldFail($"regen off the rule (shield={this.ShieldEnemy:F1}, want ~{want:F1} of {cap:F0})");
            return;
          }

          Dbg.Print("DUEL SHIELD PASS matrix halves the resisted type, shield absorbs before hull and parts,"
            + $" dead shield stays dead, live shield regens at once (regen to {this.ShieldEnemy:F1})");
          this.SetPhase(DuelPhase.Captures);
        }

        break;
    }
  }

  private void ShieldMatrixStep()
  {
    this.HpEnemy = this.EnemySpec.MaxHp;
    this.ShieldEnemy = this.EnemySpec.ShieldCapacity;
    this.PartsEnemy.RestoreAll();
    float cap = this.EnemySpec.ShieldCapacity;
    var resisted = WeaponSlotType.Energy;
    var open = WeaponSlotType.Ballistic;
    foreach (var t in new[] { WeaponSlotType.Energy, WeaponSlotType.Ballistic, WeaponSlotType.Missile })
    {
      if (CombatMath.Resists(this.EnemySpec.House, t))
      {
        resisted = t;
      }
      else if (t != open)
      {
        open = t;
      }
    }

    // Resisted hit on the arm: the shield halves it and the
    // arm itself takes nothing - the shield covers the parts.
    var armHit = new HitModel.Result
    {
      Hit = true,
      Target = Roles.Enemy,
      Zone = HitZone.Torso,
      Part = PartId.ArmL,
      Point = this.PartsEnemy.PartAimPoint(PartId.ArmL)
    };
    this.ApplyDamage(this.Enemy, ShieldProbeDamage, armHit, Roles.Player, "", resisted);
    float wantShield = cap - ShieldProbeDamage * CombatMath.ResistedFactor;
    if (Mathf.Abs(this.ShieldEnemy - wantShield) > ShieldValueTolerance
        || Mathf.Abs(this.HpEnemy - this.EnemySpec.MaxHp) > ShieldValueTolerance
        || this.PartsEnemy.HpOf(PartId.ArmL) < this.PartsEnemy.GetPart(PartId.ArmL).MaxHp)
    {
      this.ShieldFail($"resisted hit leaked (shield={this.ShieldEnemy:F1} want {wantShield:F1}, hp={this.HpEnemy:F1})");
      return;
    }

    // Open-type hit: full damage, still all on the shield.
    this.ApplyDamage(this.Enemy, ShieldProbeDamage, DummyHit(this.Enemy, Roles.Enemy), Roles.Player, "", open);
    wantShield -= ShieldProbeDamage;
    if (Mathf.Abs(this.ShieldEnemy - wantShield) > ShieldValueTolerance || Mathf.Abs(this.HpEnemy - this.EnemySpec.MaxHp) > ShieldValueTolerance)
    {
      this.ShieldFail($"open hit leaked (shield={this.ShieldEnemy:F1} want {wantShield:F1}, hp={this.HpEnemy:F1})");
      return;
    }

    // The burn: exactly the shield that's left, plus a
    // through remainder the hull must feel.
    this.ApplyDamage(this.Enemy, wantShield + ShieldBurnThrough, DummyHit(this.Enemy, Roles.Enemy), Roles.Player, "", open);
    this.ShieldHullAfterBurn = this.EnemySpec.MaxHp - ShieldBurnThrough;
    if (Mathf.Abs(this.ShieldEnemy) > ShieldValueTolerance || Mathf.Abs(this.HpEnemy - this.ShieldHullAfterBurn) > ShieldValueTolerance)
    {
      this.ShieldFail($"burn-through wrong (shield={this.ShieldEnemy:F1}, hp={this.HpEnemy:F1} want {this.ShieldHullAfterBurn:F1})");
      return;
    }

    this.ShieldStepNow = ShieldStep.BrokenWait;
    this.ShieldStepT = 0f;
  }
}
