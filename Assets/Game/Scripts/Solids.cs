using System;
using System.Collections.Generic;
using UnityEngine;

/// Rocks and tree trunks the cars can hit: rotated boxes on the ground, in a grid for quick lookup.
/// Coordinates are in the demo's space (see Track). The list is filled by DesertBuilder.
public class Solids : MonoBehaviour
{
    public enum Kind { Rock, Tree, Bump }
    [Serializable] public class Item
    {
        public float x, z, yaw, a, b; // centre, heading, half sizes to the side and forward
        public Kind kind;
        [NonSerialized] public float fx, fz, radius;
    }
    public Item[] items = Array.Empty<Item>();

    const float Cell = 8;
    static readonly Dictionary<int, List<Item>> grid = new();
    static int Key(int i, int j) => i * 4096 + j;

    // Each circuit has its own list, and is switched on when it is chosen.
    void OnEnable() => Fill(items);

    public static void Fill(IEnumerable<Item> list)
    {
        grid.Clear();
        foreach (var o in list)
        {
            o.fx = Mathf.Sin(o.yaw); o.fz = Mathf.Cos(o.yaw); o.radius = Mathf.Sqrt(o.a * o.a + o.b * o.b);
            int key = Key(Mathf.FloorToInt(o.x / Cell), Mathf.FloorToInt(o.z / Cell));
            if (!grid.TryGetValue(key, out var l)) grid[key] = l = new();
            l.Add(o);
        }
    }

    /// Lets the car touch everything close to it. Each item sits in one cell, so the search
    /// covers the car's reach (2.6 m) plus the largest rock.
    public static void Near(float x, float z, CarSim car)
    {
        int a = Mathf.FloorToInt(x / Cell), b = Mathf.FloorToInt(z / Cell);
        for (int i = a - 1; i <= a + 1; i++) for (int j = b - 1; j <= b + 1; j++)
            if (grid.TryGetValue(Key(i, j), out var l)) foreach (var o in l) car.Touch(o);
    }
}
