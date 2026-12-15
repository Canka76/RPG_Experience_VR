using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Spells
{

/// <summary>Provides deterministic rune fixtures for the sandbox and editor validation.</summary>
public static class RuneExampleStrokes
{
    // Independent input fixtures shared by the visible example buttons and smoke checks.
    public static List<Vector2> Create(int kind)
    {
        var points = new List<Vector2>();
        if (kind == 1)
        {
            for (int i = 0; i <= 96; i++)
            {
                float a = i * Mathf.PI * 2 / 96;
                points.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f);
            }
            return points;
        }

        Vector2[] corners = kind == 2
            ? new[] { new Vector2(-.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, -.5f), new Vector2(-.5f, -.5f) }
            : new[] { new Vector2(-.5f, .4f), new Vector2(.5f, .4f), new Vector2(0, -.4f) };
        for (int edge = 0; edge < corners.Length; edge++)
            for (int step = 0; step < 32; step++)
            {
                Vector2 p = Vector2.Lerp(corners[edge], corners[(edge + 1) % corners.Length], step / 32f);
                points.Add(kind == 3 ? new Vector2(p.x, -p.y) : p);
            }
        points.Add(points[0]);
        return points;
    }
}
}
