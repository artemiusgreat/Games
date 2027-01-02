using Godot;

namespace Titans;

// Entering the outpost bar (owner, 2027-01-01): E at a
// welcoming outpost repairs the rider (phase 3b rule,
// kept) and opens the walkable bar sub-game as an
// overlay while the duel pauses behind it. Esc in the
// bar returns to the rider, mouse recaptured.
public partial class Titans
{
  private BarGame Bar;
  private const int BarLayerIndex = 50;

  private bool BarOpen => this.Bar != null && IsInstanceValid(this.Bar);

  private void EnterBarAtOutpost()
  {
    int idx = this.ServiceOutpostIndex();
    if (idx < 0 || this.BarOpen)
    {
      return;
    }
    this.RepairAtOutpost();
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
