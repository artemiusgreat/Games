using Godot;
using Titans.Definitions;

namespace Titans;

// The heightfield (step 3, phase 5): the baked grid and
// its bilinear sampler as an owned object - the data
// Main.HeightAt has always served, built from the active
// map's RawHeight recipe at the world's size and segment
// count. Main keeps the static facade (the gait, the hit
// model and the debris sim all call it); the grid itself
// lives here, held by the world's MapNode.
public sealed class Heightfield
{
  private readonly float[] _grid;
  private readonly int _size;
  private readonly int _segs;

  public Heightfield(MapDef map, int size, int segs)
  {
    this._size = size;
    this._segs = segs;
    int n = segs + 1;
    this._grid = new float[n * n];
    float half = size / 2f;
    float step = (float)size / segs;
    for (int j = 0; j < n; j++)
    {
      for (int i = 0; i < n; i++)
      {
        this._grid[j * n + i] = map.RawHeight(-half + i * step, -half + j * step);
      }
    }
  }

  private int GridN => this._segs + 1; // sample points per side

  // Terrain height: bilinear sample of the grid (constant
  // outside the world, clamped to the rim). Called
  // constantly - keep it allocation-free.
  public float Sample(float x, float z)
  {
    float half = this._size / 2f;
    float scale = this._segs / (float)this._size;
    float gx = Mathf.Clamp((x + half) * scale, 0f, this._segs - 0.001f);
    float gz = Mathf.Clamp((z + half) * scale, 0f, this._segs - 0.001f);
    int ix = (int)gx, iz = (int)gz;
    float fx = gx - ix, fz = gz - iz;
    int i0 = iz * this.GridN + ix;
    float a = this._grid[i0], b = this._grid[i0 + 1], c = this._grid[i0 + this.GridN], d = this._grid[i0 + this.GridN + 1];
    return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
  }

  // The stored analytic height at a grid node (the
  // terrain mesh builder and the verification hook).
  public float NodeHeight(int i, int j) => this._grid[j * this.GridN + i];

  public Vector3 NodeNormal(int i, int j, float step)
  {
    int il = Mathf.Max(i - 1, 0), ir = Mathf.Min(i + 1, this.GridN - 1);
    int jd = Mathf.Max(j - 1, 0), ju = Mathf.Min(j + 1, this.GridN - 1);
    float dhdx = (this._grid[j * this.GridN + ir] - this._grid[j * this.GridN + il]) / ((ir - il) * step);
    float dhdz = (this._grid[ju * this.GridN + i] - this._grid[jd * this.GridN + i]) / ((ju - jd) * step);
    return new Vector3(-dhdx, 1f, -dhdz).Normalized();
  }
}
