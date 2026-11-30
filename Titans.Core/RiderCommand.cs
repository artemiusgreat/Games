namespace Titans.Core;

// One tick of intent for a rider, from any controller
// (owner, 2026-11-28: player and NPC riders are the same
// implementation - input and AI are two controllers over
// this one command set). The rider component consumes
// commands; it never asks where they came from.
public readonly struct RiderCommand
{
  public RiderCommand(float throttle, float turn, float torsoYaw, float torsoPitch, bool fireHeld, int fireGroup, bool thrusterHeld, bool runHeld = false)
  {
    this.Throttle = throttle;
    this.Turn = turn;
    this.TorsoYaw = torsoYaw;
    this.TorsoPitch = torsoPitch;
    this.FireHeld = fireHeld;
    this.FireGroup = fireGroup;
    this.ThrusterHeld = thrusterHeld;
    this.RunHeld = runHeld;
  }

  // The standing-still command: no throttle, no turn, no fire.
  public static RiderCommand Neutral => new RiderCommand(0f, 0f, 0f, 0f, false, 0, false);

  // -1 (reverse) .. 1 (forward), the W/S axis.
  public float Throttle { get; }

  // -1 .. 1, the A/D leg-turn axis.
  public float Turn { get; }

  // World torso yaw target in radians (mouse aim for the
  // player, target bearing for the AI).
  public float TorsoYaw { get; }

  // World torso pitch target in radians.
  public float TorsoPitch { get; }

  // The fire control is held this tick (LMB for the player).
  public bool FireHeld { get; }

  // Which firing group FireHeld applies to (the 1-6 groups).
  public int FireGroup { get; }

  // Thrusters held this tick (SPACE for the player); flight
  // itself is still gated by the locomotion machine's guard.
  public bool ThrusterHeld { get; }

  // Run held this tick (SHIFT / Caps Lock for the player):
  // forward drive at the run factor instead of walk pace.
  // Reverse never runs. NPC controllers never set it -
  // their pace already folds the march factor in.
  public bool RunHeld { get; }
}

// A source of rider commands. Two implementations are the
// design (PlayerController at the Node layer, AiController
// in Core) - the sanctioned multi-implementation seam next
// to IGameLogger.
public interface IRiderController
{
  RiderCommand NextCommand(float deltaSeconds);
}
