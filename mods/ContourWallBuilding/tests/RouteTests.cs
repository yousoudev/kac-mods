using System;
using System.Collections.Generic;
using System.Diagnostics;
using ContourWallBuilding;

internal static class RouteTests
{
    private sealed class Tile
    {
        public int X, Z;
        public Tile(int x, int z) { X = x; Z = z; }
    }

    private sealed class Grid : IWallGraph<Tile>
    {
        public readonly Tile[,] Tiles;
        public int Queries;
        public Grid(int w, int h) { Tiles = new Tile[w, h]; }
        public Tile Wall(int x, int z) { return Tiles[x, z] = new Tile(x, z); }
        public bool IsWall(Tile t) { return Get(t.X, t.Z) == t; }
        private Tile Get(int x, int z)
        {
            return x >= 0 && z >= 0 && x < Tiles.GetLength(0) && z < Tiles.GetLength(1) ? Tiles[x, z] : null;
        }
        public void Neighbors(Tile t, Tile[] result)
        {
            Queries++;
            result[0] = Get(t.X + 1, t.Z);
            result[1] = Get(t.X, t.Z + 1);
            result[2] = Get(t.X - 1, t.Z);
            result[3] = Get(t.X, t.Z - 1);
        }
    }

    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    private static void Main()
    {
        var g = new Grid(8, 8);
        var route = new ContourRoute<Tile>(g);
        for (int x = 0; x < 6; x++) g.Wall(x, 0);
        for (int z = 1; z < 5; z++) g.Wall(5, z);
        var start = g.Tiles[0, 0];
        route.Begin(start);
        route.Trace(g.Tiles[4, 0]);
        Check(route.Tiles.Count == 5 && route.Tiles[2] == g.Tiles[2, 0], "straight wall");
        route.Trace(g.Tiles[5, 4]);
        Check(route.Tiles.Count == 10 && route.Tiles[5] == g.Tiles[5, 0], "L-shaped wall");
        var branch = g.Wall(4, 2);
        route.Trace(branch);
        Check(route.Tiles.Count == 9 && route.Tiles[7] == g.Tiles[5, 2], "change branch without retaining old tail");
        route.Trace(g.Tiles[2, 0]);
        Check(route.Tiles.Count == 3, "backtrack");
        Tile diagonal = g.Wall(3, 3);
        route.Trace(diagonal);
        Check(route.Detached == diagonal && route.Tiles.Count == 3, "no diagonal shortcut");
        route.Trace(new Tile(7, 7));
        Check(route.Detached != null && route.Tiles.Count == 3, "off-wall cursor");
        route.Trace(g.Tiles[3, 0]);
        Check(route.Detached == null && route.Tiles.Count == 4, "resume a connected route");

        var ring = new Grid(3, 3);
        for (int x = 0; x < 3; x++)
            for (int z = 0; z < 3; z++)
                if (x != 1 || z != 1) ring.Wall(x, z);
        route = new ContourRoute<Tile>(ring);
        route.Begin(ring.Tiles[0, 0]);
        route.Trace(ring.Tiles[0, 1]);
        route.Trace(ring.Tiles[2, 2]);
        Check(route.Tiles.Count == 5 && route.Tiles[1] == ring.Tiles[0, 1], "cursor chooses part of a closed wall");
        route.Trace(ring.Tiles[2, 0]);
        route.Trace(ring.Tiles[1, 0]);
        route.Trace(ring.Tiles[0, 0]);
        Check(route.Tiles.Count == 8 && new HashSet<Tile>(route.Tiles).Count == 8, "close a complete loop once");

        var large = new Grid(301, 61);
        var ordered = new List<Tile>();
        for (int row = 0; row < 31; row++)
        {
            for (int n = 0; n < 301; n++)
                ordered.Add(large.Wall(row % 2 == 0 ? n : 300 - n, row * 2));
            if (row < 30) ordered.Add(large.Wall(row % 2 == 0 ? 300 : 0, row * 2 + 1));
        }
        route = new ContourRoute<Tile>(large);
        route.Begin(ordered[0]);
        var watch = Stopwatch.StartNew();
        route.Trace(ordered[ordered.Count - 1]);
        watch.Stop();
        Check(route.Tiles.Count == ordered.Count && large.Queries <= ordered.Count + 1, "long zigzag visits each connected tile at most once per search");
        for (int i = 0; i < ordered.Count; i++) if (route.Tiles[i] != ordered[i]) throw new Exception("zigzag order");
        int before = large.Queries;
        route.Trace(ordered[ordered.Count - 1]);
        Check(before == large.Queries, "stationary cursor does not repeat a graph search");
        Console.WriteLine(ordered.Count + " tiles in " + watch.Elapsed.TotalMilliseconds.ToString("0.00") + " ms (route only)");
    }
}
