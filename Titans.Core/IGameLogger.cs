namespace Titans.Core;

// The one sanctioned boundary interface (AGENTS.md sec. 6):
// POCO components never call the Godot-side Dbg wrapper; they
// log through this seam, or throw. The game project supplies
// the implementation that forwards to Dbg.
public interface IGameLogger
{
  void Print(object message);

  void Err(object message);
}
