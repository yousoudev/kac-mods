using System.Collections.Generic;

namespace ContourWallBuilding
{
    // Neighbors are supplied in the game's cardinal order. Only connected wall
    // tiles enter the queue. The cursor's previous tip breaks ties on rings.
    internal interface IWallGraph<T> where T : class
    {
        bool IsWall(T tile);
        void Neighbors(T tile, T[] result);
    }

    internal sealed class ContourRoute<T> where T : class
    {
        private readonly IWallGraph<T> graph;
        private readonly T[] neighbors = new T[4];
        private readonly Queue<T> frontier = new Queue<T>();
        private readonly Dictionary<T, T> parent = new Dictionary<T, T>();
        private readonly List<T> reverse = new List<T>();
        private readonly Dictionary<T, int> indices = new Dictionary<T, int>();
        internal readonly List<T> Tiles = new List<T>();
        internal T Detached { get; private set; }
        private T lastCursor;
        private bool closed;

        internal ContourRoute(IWallGraph<T> graph) { this.graph = graph; }

        internal void Begin(T start)
        {
            Tiles.Clear();
            indices.Clear();
            Append(start);
            lastCursor = start;
            Detached = null;
            closed = false;
        }

        // Returns the first preview slot that needs updating.
        internal int Trace(T target)
        {
            int count = Tiles.Count;
            if (target == lastCursor) return count;
            lastCursor = target;
            Detached = null;
            T tip = Tiles[count - 1];
            int index;
            if (indices.TryGetValue(target, out index))
            {
                if (index == 0 && count > 2 && Adjacent(tip, target))
                {
                    closed = true;
                    return count;
                }
                if (closed && index == count - 1) { closed = false; return count; }
                closed = false;
                Truncate(index + 1);
                return index + 1;
            }
            if (!graph.IsWall(target))
            {
                Detached = target;
                return count;
            }
            if (closed) { tip = Tiles[0]; }
            if (Adjacent(tip, target))
            {
                if (closed) Truncate(1);
                closed = false;
                int changed = Tiles.Count;
                Append(target);
                return changed;
            }

            frontier.Clear();
            parent.Clear();
            frontier.Enqueue(tip);
            parent.Add(tip, null);
            while (frontier.Count > 0 && !parent.ContainsKey(target))
            {
                T current = frontier.Dequeue();
                graph.Neighbors(current, neighbors);
                for (int i = 0; i < neighbors.Length; i++)
                {
                    T next = neighbors[i];
                    if (next == null || parent.ContainsKey(next)) continue;
                    parent.Add(next, current);
                    if (next == target) break;
                    frontier.Enqueue(next);
                }
            }
            if (!parent.ContainsKey(target))
            {
                Detached = target;
                return count;
            }

            // Rejoining a previous branch removes the abandoned tail.
            reverse.Clear();
            T junction = target;
            while (!indices.TryGetValue(junction, out index))
            {
                reverse.Add(junction);
                junction = parent[junction];
            }
            Truncate(index + 1);
            closed = false;
            for (int i = reverse.Count - 1; i >= 0; i--) Append(reverse[i]);
            return index + 1;
        }

        private bool Adjacent(T from, T to)
        {
            graph.Neighbors(from, neighbors);
            for (int i = 0; i < neighbors.Length; i++)
                if (neighbors[i] == to) return true;
            return false;
        }

        private void Append(T tile)
        {
            indices.Add(tile, Tiles.Count);
            Tiles.Add(tile);
        }

        private void Truncate(int count)
        {
            for (int i = count; i < Tiles.Count; i++) indices.Remove(Tiles[i]);
            Tiles.RemoveRange(count, Tiles.Count - count);
        }

        internal void Clear()
        {
            Tiles.Clear();
            indices.Clear();
            frontier.Clear();
            parent.Clear();
            reverse.Clear();
            lastCursor = Detached = null;
            closed = false;
        }
    }
}
