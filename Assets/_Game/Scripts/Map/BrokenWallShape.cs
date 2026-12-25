using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Map
{
    // Triangles under construction (no Unity objects: worked out anywhere).
    public sealed class MeshLists
    {
        public readonly List<Vector3> Vertices = new(), Normals = new();
        public readonly List<Vector2> Uv = new(), Metres = new();
        public readonly List<int> Triangles = new();

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ma, Vector2 mb, Vector2 mc)
        {
            var cross = Vector3.Cross(b - a, c - a);
            if (cross.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(cross, normal) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); (mb, mc) = (mc, mb); }
            var n = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
            normal = normal.normalized;
            Normals.Add(normal); Normals.Add(normal); Normals.Add(normal);
            Uv.Add(ua); Uv.Add(ub); Uv.Add(uc);
            Metres.Add(ma); Metres.Add(mb); Metres.Add(mc);
            Triangles.Add(n); Triangles.Add(n + 1); Triangles.Add(n + 2);
        }
    }

    // The two layers of a damaged stretch of wall, as geometry: the plaster (a skin with the piece that fell off cut
    // out of it, and split along a crack) and, where it is gone, the masonry behind it, brick by brick on a tile grid.
    // Local space as MapBuilder's boxes have it: x through the wall, y up, z along it, the origin in the middle.
    public sealed class BrokenWallShape
    {
        public const float Cell = 0.125f;         // plaster grid
        public const float Skin = 0.03f;          // plaster thickness
        public const float Joint = 0.046f;        // depth of the mortar between the bricks
        public const float Pit = 0.12f;           // depth where a brick is missing
        public const float Core = 0.2f;           // how deep the masonry is modelled
        public const int Atlas = 8;               // the masonry texture: 8 x 8 patches (BrokenWall.Texture)
        public const int MortarRow = 6, RimRow = 7;

        public readonly MeshLists Plaster = new(), Masonry = new();

        private readonly float length, height, thickness, front;
        private readonly PlanBreak hurt;
        private readonly float at;                // middle of the damage, from the start of this stretch
        private readonly bool rough;              // big grey blocks instead of bricks
        private readonly int tone;                // first patch row of the masonry
        private readonly int face;                // seed of what only this side has
        private readonly float brickW, brickH;

        private int i0, i1, j0, j1;               // the plaster window, in cells
        private bool[,] gone;
        private int crackFrom, crackTo, crackWay;
        private int[] crack;                      // per row: the grid line the crack runs up

        // `front`: +1 when the side to be seen looks along local +x. `at`: where the damage is along this stretch.
        public BrokenWallShape(float length, float height, float thickness, float front, PlanBreak hurt, float at, bool rough, int tone)
        {
            this.length = length; this.height = height; this.thickness = thickness; this.front = front;
            this.hurt = hurt; this.at = at; this.rough = rough; this.tone = tone;
            face = unchecked(hurt.Seed * 31 + (front > 0f ? 1 : 2));
            brickW = rough ? 0.5f : 0.25f;
            brickH = rough ? 0.25f : 0.125f;
            Window();
            Crack();
            PlasterSkin();
            Shell();
            Bricks();
        }

        // ---------- randomness: by place, not by order ----------

        private static float Rand(int seed, int a, int b, int c)
        {
            unchecked
            {
                var h = (uint)seed;
                h = (h ^ (uint)a) * 2654435761u; h ^= h >> 15;
                h = (h ^ (uint)b) * 2246822519u; h ^= h >> 13;
                h = (h ^ (uint)c) * 3266489917u; h ^= h >> 16;
                h *= 2654435761u; h ^= h >> 15;
                return (h & 0xffffff) / 16777216f;
            }
        }

        private float Noise(float u, float v, float size)
        {
            float x = u / size, y = v / size;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float R(int a, int b) => Rand(face, a, b, 9);
            return Mathf.Lerp(Mathf.Lerp(R(xi, yi), R(xi + 1, yi), fx), Mathf.Lerp(R(xi, yi + 1), R(xi + 1, yi + 1), fx), fy);
        }

        // ---------- the hole ----------

        private float Shift(int row) => (row & 1) != 0 ? brickW / 2f : 0f;
        private Rect Brick(int row, int col) => new(col * brickW - Shift(row), row * brickH, brickW, brickH);

        // Is this brick knocked right out of the wall? Both sides of the wall ask, and get the same answer.
        public bool Open(int row, int col)
        {
            if (!hurt.Through || row < 0) return false;
            var c = Brick(row, col).center;
            float u = Mathf.Abs(c.x - at), v = c.y;
            switch (hurt.Tile)
            {
                case WallTile.Breach:
                {
                    // 1.5 m wide and 2.25 m high whatever the dice say (creatures come through), ragged beyond
                    var half = hurt.Narrow ? 0.8f : 0.876f;
                    const float straight = 2.25f;
                    var top = straight + 0.3f + 0.25f * Rand(hurt.Seed, 1, 0, 0);
                    if (v <= straight) return u <= half;
                    if (v >= top) return false;
                    var k = (v - straight) / (top - straight);
                    return u <= half * Mathf.Sqrt(1f - k * k) * (0.75f + 0.25f * Rand(hurt.Seed, row, c.x < at ? 1 : 2, 1));
                }
                case WallTile.Crawl:
                {
                    // (0.75 to 0.88 m high: too low to walk through for a mole of 0.93 m)
                    if (v < 0.75f) return u <= hurt.HalfWidth;
                    return v < 0.875f && u <= hurt.HalfWidth * 0.6f && Rand(hurt.Seed, row, col, 2) < 0.7f;
                }
                default:
                {
                    // one brick each from two or three courses, a stair of 12.5 cm slots: an eye and a nose get through,
                    // the flattest mole (0.2 m) does not
                    var first = Mathf.FloorToInt(hurt.Y / brickH);
                    var step = row - first;
                    if (step < 0 || step > (Rand(hurt.Seed, 3, 0, 0) < 0.5f ? 1 : 2)) return false;
                    var start = Brick(first, Mathf.FloorToInt((at + Shift(first)) / brickW)).center.x;
                    return Mathf.Abs(c.x - start - (Rand(hurt.Seed, 4, 0, 0) < 0.5f ? 1 : -1) * step * brickW / 2f) < 0.01f;
                }
            }
        }

        // How much of an end of a brick beside a hole has broken off (the same for both sides of the wall).
        private float Stub(int row, int col, int end) => hurt.Tile != WallTile.Peephole && Open(row, col + end) && !Open(row, col) ? (hurt.Narrow ? 0.05f : 0.09f) * Rand(hurt.Seed, row, col, 4 + end) : 0f;

        private bool Missing(int row, int col)
        {
            if (hurt.Tile == WallTile.Cracked || Open(row, col)) return false;
            var r = Brick(row, col);
            // only where the plaster is off all of it, and not on the floor (nothing to trip a foot)
            for (var u = r.xMin + 0.03f; u < r.xMax; u += 0.06f)
                for (var v = r.yMin + 0.03f; v < r.yMax; v += 0.06f)
                    if (!Bare(u, v)) return false;
            return Rand(face, row, col, 6) < (hurt.Tile == WallTile.Chipped ? 0.12f + 0.06f * hurt.Wear : 0.12f);
        }

        private bool Bare(float u, float v)
        {
            int i = Mathf.FloorToInt(u / Cell), j = Mathf.FloorToInt(v / Cell);
            return i >= i0 && i < i1 && j >= j0 && j < j1 && gone[i - i0, j - j0];
        }

        // ---------- the plaster ----------

        private void Window()
        {
            float up, down, side;
            switch (hurt.Tile)
            {
                case WallTile.Breach: down = 0f; up = 3f; side = 1.5f; break;
                case WallTile.Crawl: down = 0f; up = 1.75f; side = 1.25f; break;
                case WallTile.Peephole: down = hurt.Y - 0.7f; up = hurt.Y + 0.8f; side = 0.8f; break;
                default: down = hurt.Y - hurt.HalfHeight - 0.4f; up = hurt.Y + hurt.HalfHeight + 0.6f; side = hurt.HalfWidth + 0.35f; break;
            }
            int across = Mathf.RoundToInt(length / Cell), tall = Mathf.RoundToInt(height / Cell);
            i0 = Mathf.Clamp(Mathf.FloorToInt((at - side) / Cell), 0, across);
            i1 = Mathf.Clamp(Mathf.CeilToInt((at + side) / Cell), 0, across);
            j0 = Mathf.Clamp(Mathf.FloorToInt(down / Cell), 0, tall);
            j1 = Mathf.Clamp(Mathf.CeilToInt(up / Cell), 0, tall);
            gone = new bool[i1 - i0, j1 - j0];
            if (hurt.Tile == WallTile.Cracked) return;
            var open = new List<Rect>();
            if (hurt.Through)
                for (var row = 0; row * brickH < height; row++)
                    for (var col = 0; col * brickW <= length + brickW; col++)
                        if (Open(row, col)) open.Add(Brick(row, col));
            for (var i = i0; i < i1; i++)
                for (var j = j0; j < j1; j++)
                {
                    var c = new Vector2((i + 0.5f) * Cell, (j + 0.5f) * Cell);
                    bool off;
                    if (hurt.Through)
                    {
                        var d = float.MaxValue;
                        foreach (var r in open)
                        {
                            var dx = Mathf.Max(0f, Mathf.Max(r.xMin - c.x, c.x - r.xMax));
                            var dy = Mathf.Max(0f, Mathf.Max(r.yMin - c.y, c.y - r.yMax));
                            d = Mathf.Min(d, dx * dx + dy * dy);
                        }
                        d = Mathf.Sqrt(d);
                        off = d < 0.1f || d < 0.08f + 0.34f * Noise(c.x, c.y, 0.33f);
                    }
                    else
                    {
                        float x = (c.x - at) / hurt.HalfWidth, y = (c.y - hurt.Y) / hurt.HalfHeight;
                        off = Mathf.Sqrt(x * x + y * y) + (Noise(c.x, c.y, 0.3f) - 0.5f) * 0.9f < 0.95f;
                    }
                    // the edge of the window stays (it joins the flat wall around it), except along the floor
                    var edge = i == i0 || i == i1 - 1 || j == j1 - 1 || j == j0 && j0 > 0;
                    gone[i - i0, j - j0] = off && !edge;
                }
            // no crumbs of plaster hanging in the air
            for (var pass = 0; pass < 2; pass++)
                for (var i = 1; i < i1 - i0 - 1; i++)
                    for (var j = 0; j < j1 - j0 - 1; j++)
                    {
                        if (gone[i, j]) continue;
                        var n = (gone[i - 1, j] ? 1 : 0) + (gone[i + 1, j] ? 1 : 0) + (gone[i, j + 1] ? 1 : 0) + (j > 0 && gone[i, j - 1] ? 1 : 0);
                        if (n >= 3) gone[i, j] = true;
                    }
        }

        // One line up the wall through the middle of the damage, along the grid, leaning one way.
        private void Crack()
        {
            crack = new int[j1 - j0];
            crackWay = Rand(face, 0, 0, 20) < 0.5f ? 1 : -1;
            crackFrom = j0 + 1;
            crackTo = j1 - 1;                                    // rows crackFrom .. crackTo - 1
            var steps = new int[j1 - j0];
            var total = 0;
            for (var j = crackFrom; j < crackTo; j++)
            {
                var r = Rand(face, j, 0, 21);
                steps[j - j0] = r < 0.45f ? 0 : r < 0.85f ? 1 : 2;
                total += steps[j - j0];
            }
            var x = Mathf.RoundToInt(at / Cell) - crackWay * (total / 2);
            for (var j = crackFrom; j < crackTo; j++)
            {
                x += crackWay * steps[j - j0];
                crack[j - j0] = Mathf.Clamp(x, i0 + 1, i1 - 1);
            }
        }

        // -1 left of the crack, +1 right of it, 0 above or below it.
        private int SideOf(int i, int j) => j < crackFrom || j >= crackTo ? 0 : i < crack[j - j0] ? -1 : 1;

        private bool OnCrack(int i, int j)
        {
            if (j <= crackFrom || j >= crackTo) return false;
            int a = crack[j - 1 - j0], b = crack[j - j0];
            return i >= Mathf.Min(a, b) && i <= Mathf.Max(a, b);
        }

        // A grid point as the cell on side `side` of the crack has it.
        private Vector2 Corner(int i, int j, int side)
        {
            var p = new Vector2(i * Cell, j * Cell);
            var inside = i > i0 && i < i1 && j < j1 && (j > j0 || j0 == 0);
            if (!inside) return p;
            const float jitter = 0.042f;
            p.x += (Rand(face, i, j, 30) - 0.5f) * 2f * jitter;
            if (j > 0) p.y += (Rand(face, i, j, 31) - 0.5f) * 2f * jitter;
            if (side != 0 && OnCrack(i, j))
            {
                var t = (j - crackFrom) / (float)(crackTo - crackFrom);
                var w = (hurt.Tile == WallTile.Cracked ? 0.021f : 0.014f) * Mathf.Min(1f, 4f * t * (1f - t) + 0.1f) * (0.6f + 0.4f * Rand(face, j, i, 32));
                p.x += side * w;
                p.y -= side * crackWay * w;
            }
            return p;
        }

        private bool Has(int i, int j)
        {
            if (i < i0 || j < j0 || i >= i1 || j >= j1) return true;   // the flat wall around the window
            return !gone[i - i0, j - j0];
        }

        private void PlasterSkin()
        {
            for (var i = i0; i < i1; i++)
                for (var j = j0; j < j1; j++)
                {
                    if (!Has(i, j)) continue;
                    var s = SideOf(i, j);
                    Vector2 a = Corner(i, j, s), b = Corner(i + 1, j, s), c = Corner(i + 1, j + 1, s), d = Corner(i, j + 1, s);
                    Face(a, b, c);
                    Face(a, c, d);
                    // the broken edge of the plaster
                    Rim(b, a, i, j, i, j - 1, s);
                    Rim(c, b, i, j, i + 1, j, s);
                    Rim(d, c, i, j, i, j + 1, s);
                    Rim(a, d, i, j, i - 1, j, s);
                }
            // the flat wall around the window, sharing its edge points
            float u0 = i0 * Cell, u1 = i1 * Cell, v0 = j0 * Cell, v1 = j1 * Cell;
            var left = new List<Vector2> { new(u0, 0f) };
            var right = new List<Vector2> { new(u1, 0f) };
            for (var j = Mathf.Max(j0, 1); j <= j1; j++)
            {
                if (j * Cell >= height - 0.001f) break;
                left.Add(new Vector2(u0, j * Cell));
                right.Add(new Vector2(u1, j * Cell));
            }
            left.Add(new Vector2(u0, height));
            right.Add(new Vector2(u1, height));
            if (u0 > 0.001f) { left.Add(new Vector2(0f, height)); Fan(new Vector2(0f, 0f), left); }
            if (u1 < length - 0.001f) { right.Add(new Vector2(length, height)); Fan(new Vector2(length, 0f), right); }
            var top = new List<Vector2>();
            var bottom = new List<Vector2>();
            for (var i = i0; i <= i1; i++) { top.Add(new Vector2(i * Cell, v1)); bottom.Add(new Vector2(i * Cell, v0)); }
            if (v1 < height - 0.001f) { top.Add(new Vector2(u1, height)); Fan(new Vector2(u0, height), top); }
            if (v0 > 0.001f) { bottom.Add(new Vector2(u1, 0f)); Fan(new Vector2(u0, 0f), bottom); }
        }

        private void Fan(Vector2 apex, List<Vector2> points)
        {
            for (var k = 0; k + 1 < points.Count; k++) Face(apex, points[k], points[k + 1]);
        }

        private void Rim(Vector2 a, Vector2 b, int i, int j, int ni, int nj, int side)
        {
            if (nj < 0) return;
            if (Has(ni, nj) && (ni < i0 || ni >= i1 || nj < j0 || nj >= j1 || SideOf(ni, nj) == side || SideOf(ni, nj) == 0 || side == 0)) return;
            // out of the cell: away from its middle
            var along = b - a;
            var n = new Vector2(along.y, -along.x);
            var middle = new Vector2((i + 0.5f) * Cell, (j + 0.5f) * Cell);
            if (Vector2.Dot(n, (a + b) / 2f - middle) < 0f) n = -n;
            Patch(Local(a, 0f), Local(b, 0f), Local(b, Skin), Local(a, Skin), Way(n.x, n.y, 0f), RimRow, (i * 5 + j * 3) & 7, 0.125f, 0.03f);
        }

        // ---------- the rest of the box ----------

        private void Shell()
        {
            void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) { Flat(a, b, c, n); Flat(a, c, d, n); }
            Vector2 p00 = Vector2.zero, p10 = new(length, 0f), p11 = new(length, height), p01 = new(0f, height);
            Side(Local(p00, 0f), Local(p01, 0f), Local(p01, thickness), Local(p00, thickness), Way(-1f, 0f, 0f));
            Side(Local(p10, 0f), Local(p11, 0f), Local(p11, thickness), Local(p10, thickness), Way(1f, 0f, 0f));
            Side(Local(p01, 0f), Local(p11, 0f), Local(p11, thickness), Local(p01, thickness), Way(0f, 1f, 0f));
            if (j0 > 0) Side(Local(p00, 0f), Local(p10, 0f), Local(p10, thickness), Local(p00, thickness), Way(0f, -1f, 0f));
            // (through a hole one looks into the other half of the wall)
            if (!hurt.Through) Side(Local(p00, thickness), Local(p10, thickness), Local(p11, thickness), Local(p01, thickness), Way(0f, 0f, 1f));
        }

        // ---------- the masonry ----------

        private bool Shown(Rect r)
        {
            const float margin = 0.09f;
            int a = Mathf.FloorToInt((r.xMin - margin) / Cell), b = Mathf.FloorToInt((r.xMax + margin) / Cell);
            int c = Mathf.FloorToInt((r.yMin - margin) / Cell), d = Mathf.FloorToInt((r.yMax + margin) / Cell);
            for (var i = Mathf.Max(a, i0); i <= Mathf.Min(b, i1 - 1); i++)
                for (var j = Mathf.Max(c, j0); j <= Mathf.Min(d, j1 - 1); j++)
                {
                    if (gone[i - i0, j - j0]) return true;
                    if (j < crackFrom || j >= crackTo) continue;
                    // (a horizontal stretch of the crack opens the cells above and below it)
                    int x = crack[j - j0], from = x, to = x;
                    if (j > crackFrom) { from = Mathf.Min(from, crack[j - 1 - j0]); to = Mathf.Max(to, crack[j - 1 - j0]); }
                    if (j + 1 < crackTo) { from = Mathf.Min(from, crack[j + 1 - j0]); to = Mathf.Max(to, crack[j + 1 - j0]); }
                    if (i >= from - 1 && i <= to) return true;
                }
            return false;
        }

        // Nothing solid (or less of it) there: the bricks next to it show their sides.
        private bool Hollow(int row, int col) => Open(row, col) || Missing(row, col) || Stub(row, col, -1) > 0f || Stub(row, col, 1) > 0f;

        private void Bricks()
        {
            var deep = Mathf.Min(Core, thickness);
            for (var row = 0; row * brickH < height - 0.001f; row++)
                for (var col = 0; col * brickW - Shift(row) < length - 0.001f; col++)
                {
                    var whole = Brick(row, col);
                    if (Open(row, col)) continue;
                    float x0 = Mathf.Max(0f, whole.xMin), x1 = Mathf.Min(length, whole.xMax), y0 = whole.yMin, y1 = Mathf.Min(height, whole.yMax);
                    if (x1 - x0 < 0.02f || !Shown(Rect.MinMaxRect(x0, y0, x1, y1))) continue;
                    var patch = tone + (Rand(face, row, col, 40) < 0.5f ? 0 : 1);
                    var pick = (int)(Rand(face, row, col, 41) * 7.999f);
                    if (Missing(row, col))
                    {
                        Patch(Local(new Vector2(x0, y0), Pit), Local(new Vector2(x1, y0), Pit), Local(new Vector2(x1, y1), Pit), Local(new Vector2(x0, y1), Pit), Way(0f, 0f, -1f), MortarRow, pick, x1 - x0, y1 - y0);
                        continue;
                    }
                    x0 += Stub(row, col, -1);
                    x1 -= Stub(row, col, 1);
                    // the block the brick sits in: its mortar face, and its sides where the neighbour is gone
                    Patch(Local(new Vector2(x0, y0), Joint), Local(new Vector2(x1, y0), Joint), Local(new Vector2(x1, y1), Joint), Local(new Vector2(x0, y1), Joint), Way(0f, 0f, -1f), MortarRow, pick, x1 - x0, y1 - y0);
                    void Side(Vector2 a, Vector2 b, float nx, float ny) =>
                        Patch(Local(a, Joint), Local(b, Joint), Local(b, deep), Local(a, deep), Way(nx, ny, 0f), patch, pick, (b - a).magnitude, deep - Joint);
                    if (Hollow(row, col - 1) || Stub(row, col, -1) > 0f) Side(new Vector2(x0, y0), new Vector2(x0, y1), -1f, 0f);
                    if (Hollow(row, col + 1) || Stub(row, col, 1) > 0f) Side(new Vector2(x1, y0), new Vector2(x1, y1), 1f, 0f);
                    if (HollowOver(row + 1, x0, x1)) Side(new Vector2(x0, y1), new Vector2(x1, y1), 0f, 1f);
                    if (row > 0 && HollowOver(row - 1, x0, x1)) Side(new Vector2(x0, y0), new Vector2(x1, y0), 0f, -1f);
                    // the brick itself, standing a centimetre out of the joints, none quite like the next
                    const float gap = 0.006f;
                    var top = Skin + 0.001f + 0.01f * Rand(face, row, col, 42);
                    float bx0 = x0 + gap, bx1 = x1 - gap, by0 = y0 + gap, by1 = y1 - gap;
                    if (bx1 - bx0 < 0.02f) continue;
                    Vector2 p = new(bx0, by0), q = new(bx1, by0), r = new(bx1, by1), s = new(bx0, by1);
                    Patch(Local(p, top), Local(q, top), Local(r, top), Local(s, top), Way(0f, 0f, -1f), patch, pick, bx1 - bx0, by1 - by0);
                    Patch(Local(p, top), Local(q, top), Local(q, Joint), Local(p, Joint), Way(0f, -1f, 0f), patch, pick, bx1 - bx0, 0.02f);
                    Patch(Local(s, top), Local(r, top), Local(r, Joint), Local(s, Joint), Way(0f, 1f, 0f), patch, pick, bx1 - bx0, 0.02f);
                    Patch(Local(p, top), Local(s, top), Local(s, Joint), Local(p, Joint), Way(-1f, 0f, 0f), patch, pick, by1 - by0, 0.02f);
                    Patch(Local(q, top), Local(r, top), Local(r, Joint), Local(q, Joint), Way(1f, 0f, 0f), patch, pick, by1 - by0, 0.02f);
                }
        }

        private bool HollowOver(int row, float x0, float x1)
        {
            var first = Mathf.FloorToInt((x0 + Shift(row) + 0.001f) / brickW);
            var last = Mathf.FloorToInt((x1 + Shift(row) - 0.001f) / brickW);
            for (var col = first; col <= last; col++) if (Hollow(row, col)) return true;
            return false;
        }

        // ---------- into the wall's own space ----------

        private Vector3 Local(Vector2 p, float depth) => new(front * (thickness / 2f - depth), p.y - height / 2f, p.x - length / 2f);
        private Vector3 Way(float along, float up, float deep) => new(-front * deep, up, along);

        private void Face(Vector2 a, Vector2 b, Vector2 c) => Flat(Local(a, 0f), Local(b, 0f), Local(c, 0f), Way(0f, 0f, -1f));

        // A piece of the box's own surface: UVs as the unit cube has them, and in metres as SurfaceLibrary.WorldCube does.
        private void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            Vector2 M(Vector3 p)
            {
                var v = new Vector3(p.x + thickness / 2f, p.y + height / 2f, p.z + length / 2f);
                if (Mathf.Abs(n.x) > 0.5f) return new Vector2(n.x > 0f ? -v.z : v.z, v.y);
                if (Mathf.Abs(n.y) > 0.5f) return new Vector2(v.x, v.z);
                return new Vector2(n.z > 0f ? -v.x : v.x, v.y);
            }
            Vector2 U(Vector2 m) => Mathf.Abs(n.x) > 0.5f ? new Vector2(m.x / length, m.y / height)
                : Mathf.Abs(n.y) > 0.5f ? new Vector2(m.x / thickness, m.y / length) : new Vector2(m.x / thickness, m.y / height);
            Vector2 ma = M(a), mb = M(b), mc = M(c);
            Plaster.Triangle(a, b, c, n, U(ma), U(mb), U(mc), ma, mb, mc);
        }

        private void Patch(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, int row, int col, float w, float h) => Quad(Masonry, a, b, c, d, n, row, col, w, h);

        // A quad a-b-c-d (a to b is `w` metres, b to c `h`) on one patch of the masonry texture, at its true scale.
        public static void Quad(MeshLists lists, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, int row, int col, float w, float h)
        {
            const float pad = 0.05f, metres = 0.5f;     // a patch is half a metre across
            var u = pad + (1f - 2f * pad) * Mathf.Min(1f, w / metres);
            var v = pad + (1f - 2f * pad) * Mathf.Min(1f, h / metres);
            Vector2 T(float x, float y) => new((col + x) / Atlas, (row + y) / Atlas);
            Vector2 ta = T(pad, pad), tb = T(u, pad), tc = T(u, v), td = T(pad, v);
            lists.Triangle(a, b, c, n, ta, tb, tc, ta, tb, tc);
            lists.Triangle(a, c, d, n, ta, tc, td, ta, tc, td);
        }

        // ---------- what fell out ----------

        // Bricks and halves of them on the floor along the foot of a wall. `spots`: x along, y out of the wall, z a
        // turn in radians, w the size (1 a whole brick); the origin is on the floor at the wall's face, z along the wall.
        public static MeshLists Rubble(List<Vector4> spots, bool rough, int tone, int seed)
        {
            var lists = new MeshLists();
            for (var k = 0; k < spots.Count; k++)
            {
                var s = spots[k];
                var small = s.w < 0.3f;                                                    // a flake of plaster
                var size = small ? new Vector3(0.06f + 0.2f * s.w, 0.014f, 0.09f + 0.3f * s.w) : new Vector3(rough ? 0.15f : 0.11f, rough ? 0.11f : 0.1f, (rough ? 0.3f : 0.24f) * s.w);
                float c = Mathf.Cos(s.z), n = Mathf.Sin(s.z);
                var tilt = small ? 0f : (Rand(seed, k, 0, 50) - 0.5f) * 0.5f;
                float ct = Mathf.Cos(tilt), st = Mathf.Sin(tilt);
                Vector3 Turn(Vector3 v)
                {
                    v = new Vector3(v.x, v.y * ct - v.z * st, v.y * st + v.z * ct);
                    return new Vector3(v.x * c + v.z * n, v.y, -v.x * n + v.z * c);
                }
                // corners, knocked about a little
                var p = new Vector3[8];
                var low = float.MaxValue;
                for (var i = 0; i < 8; i++)
                {
                    var q = Vector3.Scale(size / 2f, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    var knock = small ? new Vector3(0.3f, 0f, 0.3f) : new Vector3(0.16f, 0.1f, 0.2f);
                    q.x *= 1f - knock.x * Rand(seed, k, i, 51);
                    q.y *= 1f - knock.y * Rand(seed, k, i, 52);
                    q.z *= 1f - knock.z * Rand(seed, k, i, 53);
                    p[i] = Turn(q);
                    low = Mathf.Min(low, p[i].y);
                }
                var middle = new Vector3(s.y, -low, s.x);
                var row = small ? RimRow : tone + (k & 1);
                var col = (int)(Rand(seed, k, 0, 54) * 7.999f);
                void Side(int a, int b, int d, int e)
                {
                    var normal = Vector3.Cross(p[b] - p[a], p[d] - p[a]);
                    if (Vector3.Dot(normal, p[a] + p[b] + p[d] + p[e]) < 0f) normal = -normal;
                    Quad(lists, middle + p[a], middle + p[b], middle + p[d], middle + p[e], normal, row, col, (p[b] - p[a]).magnitude, (p[d] - p[b]).magnitude);
                }
                Side(0, 4, 6, 2); Side(1, 5, 7, 3);
                Side(0, 4, 5, 1); Side(2, 6, 7, 3);
                Side(0, 1, 3, 2); Side(4, 5, 7, 6);
            }
            return lists;
        }
    }
}
