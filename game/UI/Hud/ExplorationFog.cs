using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Màn sương trên bản đồ nhỏ: vùng chưa tới dày, đã tới mỏng, đã lên vọng cảnh thì hết.</summary>
public sealed class ExplorationFog
{
    private const int Step = 8;
    private const float Unvisited = .82f, Visited = .35f, Road = .3f;
    private static readonly Color Mist = new(.13f, .19f, .22f);

    private string? _key;
    public Texture2D? Texture { get; private set; }

    public void Update(WorldLayout layout, ExplorationMap map, ProgressionState p)
    {
        string key = p.Exploration.Visited.Count + "|" + map.Regions.Count(r => ExplorationRules.VistaOpen(p, r));
        if (key == _key) return;
        _key = key;
        var blocks = layout.Blocks.Select(b => (Block: b, Alpha: Alpha(map, p, b.Id))).ToArray();
        int w = layout.TilesX / Step, h = layout.TilesY / Step, land = WorldLayout.SourceTiles / Step;
        var image = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (int y = land; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Càng gần vùng nào càng theo sương của vùng đó, để mép không thành đường thẳng.
                double sum = Road * .02, weight = .02;
                foreach (var (b, a) in blocks)
                {
                    double d = WorldLayout.RectDistance(b, (x + .5) * Step, (y + .5) * Step);
                    double k = 1 / Math.Pow(1 + d, 2);
                    sum += a * k;
                    weight += k;
                }
                image.SetPixel(x, h - 1 - y, new Color(Mist, (float)(sum / weight)));
            }
        Texture = ImageTexture.CreateFromImage(image);
    }

    private static float Alpha(ExplorationMap map, ProgressionState p, string id)
        => map.Region(id) is { } r && ExplorationRules.VistaOpen(p, r) ? 0 : p.Exploration.Visited.Contains(id) ? Visited : Unvisited;
}
