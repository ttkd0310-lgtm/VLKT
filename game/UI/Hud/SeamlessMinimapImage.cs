using Godot;
using VLKT.Core;
using VLKT.World;

namespace VLKT.UI;

/// <summary>Ghép ảnh bản đồ nhỏ cho bố cục "thế giới liền mạch": 1 điểm ảnh = 1 ô địa hình, bắc ở trên.</summary>
public static class SeamlessMinimapImage
{
    private const byte BoundaryFlags = 24;
    private const float WaterSurface = -231f;
    private static readonly Color Void = new(0.03f, 0.07f, 0.08f);

    public static Texture2D Compose(Texture2D original, WorldLayout layout, TerrainData terrain)
    {
        const int n = WorldLayout.SourceTiles;
        var src = original.GetImage();
        if (src.IsCompressed()) src.Decompress();
        src.Convert(Image.Format.Rgba8);
        src.Resize(n, n, Image.Interpolation.Bilinear);

        var dst = Image.CreateEmpty(layout.TilesX, layout.TilesY, false, Image.Format.Rgba8);
        dst.Fill(Void);
        PaintJoiningLand(dst, terrain, n);
        dst.BlitRect(src, new Rect2I(0, 0, n, n), new Vector2I(0, layout.TilesY - n));
        foreach (var b in layout.Blocks)
        {
            dst.FillRect(new Rect2I(b.SrcX, layout.TilesY - b.SrcY - b.Height, b.Width, b.Height), Void);
            dst.BlitRect(src, new Rect2I(b.SrcX, n - b.SrcY - b.Height, b.Width, b.Height),
                new Vector2I(b.DstX, layout.TilesY - b.DstY - b.Height));
        }
        return ImageTexture.CreateFromImage(dst);
    }

    private static void PaintJoiningLand(Image image, TerrainData t, int fromRow)
    {
        var m = t.Meta;
        for (int y = fromRow; y < m.CellsY; y++)
            for (int x = 0; x < m.CellsX; x++)
            {
                int i = y * m.Width + x;
                if ((t.Flags[i] & BoundaryFlags) != 0) continue;
                // Sáng tối theo độ dốc hướng tây bắc để nhận ra núi.
                float slope = Mathf.Clamp((t.GroundHeight[i + 1] - t.GroundHeight[i + m.Width]) / 260f, -.35f, .35f);
                Color c = t.GroundHeight[i] < WaterSurface ? new Color(.12f, .25f, .36f) : TileColor(m.GroundTiles[t.GroundTexture[i]]);
                image.SetPixel(x, m.CellsY - 1 - y, c.Lightened(Mathf.Max(0, slope)).Darkened(Mathf.Max(0, -slope)));
            }
    }

    private static Color TileColor(string tile) => tile switch
    {
        "cVc2" => new Color(.62f, .56f, .42f),
        "cAc1" => new Color(.33f, .28f, .20f),
        _ => new Color(.24f, .34f, .16f),
    };
}
