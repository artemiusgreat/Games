using Godot;
using Titans.Definitions;

namespace Titans;

// Entering the outpost bar (owner, 2027-01-01): E at a
// welcoming outpost repairs the rider (phase 3b rule,
// kept) and opens the walkable bar sub-game as an
// overlay while the duel pauses behind it. Q in the
// bar returns to the rider, mouse recaptured. Deploy
// also starts in the selected outpost's bar (owner,
// 2027-01-02), the rider waiting outside it.
public partial class Titans
{
  private BarGame Bar;
  private const int BarLayerIndex = 50;
  // Deploy parking spot: this fraction of the camp's
  // ground radius out from its centre, toward the
  // landing - outside the buildings, on service ground
  // so E re-enters the bar after leaving.
  private const float StartOutpostParkFraction = 0.8f;

  private bool BarOpen => this.Bar != null && IsInstanceValid(this.Bar);

  private void EnterBarAtOutpost()
  {
    int idx = this.ServiceOutpostIndex();
    if (idx < 0 || this.BarOpen)
    {
      return;
    }
    this.RepairAtOutpost();
    this.OpenBar(idx);
  }

  // First deploy with an outpost selected on the
  // outpost screen: park the team outside that outpost
  // and open its bar. The selection is consumed, so
  // redeploying from the lab later never teleports.
  private void StartInSelectedOutpostBar()
  {
    int idx = WorldConfig.StartOutpostIndex;
    WorldConfig.StartOutpostIndex = -1;
    if (idx < 0 || idx >= Babylon.Camps.Length || this.BarOpen
      || !WorldConfig.IsMission || WorldConfig.Map != MapKind.Babylon
      || this.Player == null || !OffersService(Babylon.Camps[idx]))
    {
      return;
    }
    var camp = Babylon.Camps[idx];
    var towardLanding = (Babylon.Spawn - camp.C).Normalized();
    var park = camp.C + towardLanding * camp.R * StartOutpostParkFraction;
    float yaw = Mathf.Atan2(camp.C.X - park.X, camp.C.Y - park.Y);
    this.Player.Teleport(PadPos(park), yaw);
    this.PlayerYaw = yaw;
    this.TorsoWorldYaw = yaw + this.Player.TorsoTwist;
    this.PrevPlayerRoot = this.Player.RootPos;
    this.PlayerVel = Vector3.Zero;
    int k = 0;
    foreach (var ally in this.Allies)
    {
      if (ally.Guard || ally.Dead || ally.Walker == null)
      {
        continue;
      }
      k++;
      float ang = k * MusterRingStep;
      var pos = PadPos(park) + new Vector3(Mathf.Sin(ang) * MusterRingRadius, 0f, Mathf.Cos(ang) * MusterRingRadius);
      pos.Y = Main.HeightAt(pos.X, pos.Z);
      ally.Walker.Teleport(pos, yaw);
      ally.Yaw = yaw;
      ally.PrevRoot = pos;
      ally.Vel = Vector3.Zero;
    }
    Dbg.Print($"BAR deploy start in {camp.Name}, rider parked outside at {park}");
    this.OpenBar(idx);
  }

  private void OpenBar(int idx)
  {
    var camp = Babylon.Camps[idx];
    var layer = new CanvasLayer { Layer = BarLayerIndex };
    this.AddChild(layer);
    this.Bar = new BarGame { OutpostName = camp.Name };
    this.Bar.OnExit = () =>
    {
      layer.QueueFree();
      this.Bar = null;
      this.GetTree().Paused = false;
      this.RecaptureMouse();
    };
    layer.AddChild(this.Bar);
    this.GetTree().Paused = true;
    Dbg.Print($"BAR enter {camp.Name}");
  }
}
