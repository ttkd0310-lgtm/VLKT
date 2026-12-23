using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace VLKT.Core;

/// <summary>Các lớp dữ liệu địa hình của map (mảng theo đỉnh lưới, hàng 0 ở phía nam).</summary>
public sealed class TerrainLayers
{
    public required int CellsX { get; init; }
    public required int CellsY { get; init; }
    public int Width => CellsX + 1;
    public int Height => CellsY + 1;
    public required float[] GroundHeight { get; init; }
    public required float[] WaterLevel { get; init; }
    public required byte[] GroundTexture { get; init; }
    public required byte[] GroundVariation { get; init; }
    public required byte[] CliffTexture { get; init; }
    public required byte[] LayerHeight { get; init; }
    public required byte[] Flags { get; init; }
    public byte[]? ShadowMap { get; init; }

    public static TerrainLayers Allocate(int cellsX, int cellsY, bool shadow)
    {
        int n = (cellsX + 1) * (cellsY + 1);
        return new TerrainLayers
        {
            CellsX = cellsX, CellsY = cellsY,
            GroundHeight = new float[n], WaterLevel = new float[n], GroundTexture = new byte[n], GroundVariation = new byte[n],
            CliffTexture = new byte[n], LayerHeight = new byte[n], Flags = new byte[n],
            ShadowMap = shadow ? new byte[cellsX * cellsY * 16] : null,
        };
    }
}

/// <summary>Cây, đá, cỏ trồng thêm trên địa hình nối: chép kiểu và tỉ lệ của vật thể gốc số <see cref="Template"/>.</summary>
public readonly record struct SeamlessProp(int Template, float X, float Y, float Z, float Angle);

/// <summary>
/// Dựng map theo <see cref="WorldLayout"/>: chép nguyên các vùng sang chỗ mới và sinh địa hình nối (núi, thung lũng có đường đi,
/// sông). Mọi phép sinh đều tất định, nên host và client tự dựng ra cùng một thế giới từ cùng dữ liệu gốc.
/// </summary>
public static class SeamlessTerrain
{
    /// <summary>Bề dày dải đất quanh các vùng (ô); ngoài dải này là biên đen như map gốc.</summary>
    public const double RimTiles = 20;
    /// <summary>Bề rộng mặt biển quanh đảo, rộng hơn để từ bờ không nhìn thấy biên.</summary>
    public const double SeaTiles = 32;
    /// <summary>Khe rộng tới 2 × (RimTiles + GapFillTiles) giữa hai vùng được lấp kín.</summary>
    private const double GapFillTiles = 10;
    /// <summary>Bãi cạn từ mép đảo ra tới đáy biển.</summary>
    private const double BeachTiles = 7;
    /// <summary>Bề dày sườn núi hai bên lối đi và lòng sông khi chúng đi xa các vùng.</summary>
    public const double RoadsideTiles = 12;
    public const double RiverHalfWidth = 5;
    /// <summary>Nửa bề rộng lối mở qua hàng rào của map gốc.</summary>
    public const double GateHalfWidth = 1.75;

    private const byte WaterFlag = 4, BoundaryFlags = 24;
    private const float WaterLevel = -217.6f, RiverBed = -262f;
    // Đồng cỏ Dương Môn nằm ở -213, chỉ cao hơn mặt nước 5 cm: thấp hơn mức này mới là nước.
    private const float WaterBank = -216f, RoadFloor = -208f;
    private const byte Walkable = 64, Blocked = 206;

    // ---------------- hình học dùng chung cho địa hình và vật cản ----------------

    private static double Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffffff) / (double)0x1000000;
        }
    }

    /// <summary>Nhiễu mượt trong [-1, 1].</summary>
    public static double Noise(double x, double y, int seed)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
        double fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        double a = Hash(ix, iy, seed) + (Hash(ix + 1, iy, seed) - Hash(ix, iy, seed)) * fx;
        double b = Hash(ix, iy + 1, seed) + (Hash(ix + 1, iy + 1, seed) - Hash(ix, iy + 1, seed)) * fx;
        return (a + (b - a) * fy) * 2 - 1;
    }

    private static double Smooth(double a, double b, double v)
    {
        double t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static (WorldBlock block, double distance) Nearest(WorldLayout l, double tx, double ty)
    {
        var best = l.Blocks[0];
        double bd = double.MaxValue;
        foreach (var b in l.Blocks)
        {
            double d = WorldLayout.RectDistance(b, tx, ty);
            if (d < bd) { bd = d; best = b; }
        }
        return (best, bd);
    }

    /// <summary>Khoảng cách (ô) tới mép lối đi: âm = trong lối đi. Mép lượn theo nhiễu.</summary>
    public static double RoadEdge(WorldLayout l, double tx, double ty)
    {
        double d = double.MaxValue;
        foreach (var r in l.Roads) d = Math.Min(d, r.Distance(tx, ty) - r.HalfWidth);
        return d - 1.6 * Noise(tx / 5, ty / 5, 11);
    }

    private static double RiverDistance(WorldLayout l, double tx, double ty)
    {
        double d = double.MaxValue;
        foreach (var r in l.Rivers) d = Math.Min(d, WorldLayout.SegmentDistance(tx, ty, r.X1, r.Y1, r.X2, r.Y2));
        return d + .8 * Noise(tx / 4, ty / 4, 23);
    }

    /// <summary>Khoảng cách (ô) từ bờ biển vào phía đất liền: biển là phần đất nối gần đảo hơn mọi vùng khác. Âm = ngoài biển.</summary>
    private static double Inland(WorldLayout l, double tx, double ty)
    {
        double island = double.MaxValue, land = double.MaxValue;
        foreach (var b in l.Blocks)
        {
            double d = WorldLayout.RectDistance(b, tx, ty);
            if (b.Island) island = Math.Min(island, d); else land = Math.Min(land, d);
        }
        return island == double.MaxValue ? double.MaxValue : (island - land) / 2 + 2 * Noise(tx / 8, ty / 8, 91);
    }

    /// <summary>Khoảng cách (ô) tới vùng gần nhất, tính gần hơn ở giữa hai vùng để khe giữa chúng không bị thủng thành khoảng đen.</summary>
    private static double LandDistance(WorldLayout l, double tx, double ty)
    {
        double first = double.MaxValue, second = double.MaxValue;
        foreach (var b in l.Blocks)
        {
            if (b.Island) continue;
            double d = WorldLayout.RectDistance(b, tx, ty);
            if (d < first) (first, second) = (d, first);
            else second = Math.Min(second, d);
        }
        return Math.Min(first, (first + second) / 2 - GapFillTiles);
    }

    private static double IslandDistance(WorldLayout l, double tx, double ty)
        => l.Blocks.Where(b => b.Island).Select(b => WorldLayout.RectDistance(b, tx, ty)).DefaultIfEmpty(double.MaxValue).Min();

    /// <summary>Khoảng cách (ô) vượt ra ngoài dải đất: dương thì để biên đen.</summary>
    private static double BeyondLand(double block, double island, double road, double river)
        => Math.Min(Math.Min(block - RimTiles, island - SeaTiles), Math.Min(road - RoadsideTiles, river - RiverHalfWidth - RoadsideTiles));

    // ---------------- địa hình ----------------

    public static TerrainLayers Build(TerrainLayers src, WorldLayout l, IReadOnlyList<string> groundTiles)
    {
        var dst = TerrainLayers.Allocate(l.TilesX, l.TilesY, src.ShadowMap != null);
        int sw = src.Width, dw = dst.Width;
        Array.Fill(dst.WaterLevel, WaterLevel);
        Array.Fill(dst.GroundHeight, -160f);
        Array.Fill(dst.CliffTexture, (byte)15);
        Array.Fill(dst.Flags, (byte)(WaterFlag | 8));

        for (int y = 0; y < src.Height; y++)
            CopyVertices(src, y * sw, dst, y * dw, sw);
        foreach (var b in l.Blocks)
        {
            for (int y = 0; y <= b.Height; y++)
            {
                int from = (b.SrcY + y) * sw + b.SrcX, to = (b.DstY + y) * dw + b.DstX;
                CopyVertices(src, from, dst, to, b.Width + 1);
                for (int x = 0; x <= b.Width; x++) dst.Flags[to + x] &= unchecked((byte)~BoundaryFlags);
                // Chỗ cũ thành khoảng trống
                for (int x = 0; x <= b.Width; x++) dst.Flags[from / sw * dw + from % sw + x] |= 8;
            }
        }
        if (src.ShadowMap != null) CopyCells(src.ShadowMap, src.CellsX * 4, dst.ShadowMap!, l, 0);

        FillGap(dst, l, groundTiles);
        return dst;
    }

    private static void CopyVertices(TerrainLayers a, int from, TerrainLayers b, int to, int count)
    {
        Array.Copy(a.GroundHeight, from, b.GroundHeight, to, count);
        Array.Copy(a.WaterLevel, from, b.WaterLevel, to, count);
        Array.Copy(a.GroundTexture, from, b.GroundTexture, to, count);
        Array.Copy(a.GroundVariation, from, b.GroundVariation, to, count);
        Array.Copy(a.CliffTexture, from, b.CliffTexture, to, count);
        Array.Copy(a.LayerHeight, from, b.LayerHeight, to, count);
        Array.Copy(a.Flags, from, b.Flags, to, count);
    }

    /// <summary>Chép lưới 4 ô nhỏ mỗi ô địa hình (bóng nướng, vật cản): map cũ, rồi các vùng sang chỗ mới và lấp chỗ cũ.</summary>
    private static void CopyCells(byte[] src, int srcWidth, byte[] dst, WorldLayout l, byte vacated)
    {
        int dw = l.TilesX * 4, rows = src.Length / srcWidth;
        for (int y = 0; y < rows; y++) Array.Copy(src, y * srcWidth, dst, y * dw, srcWidth);
        foreach (var b in l.Blocks)
            for (int y = 0; y < b.Height * 4; y++)
            {
                Array.Copy(src, (b.SrcY * 4 + y) * srcWidth + b.SrcX * 4, dst, (b.DstY * 4 + y) * dw + b.DstX * 4, b.Width * 4);
                Array.Fill(dst, vacated, (b.SrcY * 4 + y) * dw + b.SrcX * 4, b.Width * 4);
            }
    }

    private static void FillGap(TerrainLayers t, WorldLayout l, IReadOnlyList<string> groundTiles)
    {
        int margin = (int)(l.Blocks.Any(b => b.Island) ? SeaTiles : RimTiles) + 4;
        int x0 = Math.Max(0, l.Blocks.Min(b => b.DstX) - margin), x1 = Math.Min(t.CellsX, l.Blocks.Max(b => b.DstX + b.Width) + margin);
        int y0 = Math.Max(WorldLayout.SourceTiles + 1, l.Blocks.Min(b => b.DstY) - margin);
        int y1 = Math.Min(t.CellsY, l.Blocks.Max(b => b.DstY + b.Height) + margin);
        int w = x1 - x0 + 1, h = y1 - y0 + 1, tw = t.Width;
        var fixedPoint = new bool[w * h];
        var height = new float[w * h];
        var wet = new bool[w * h];     // mép vùng gần nhất là nước: sông / hồ chảy tiếp ra ngoài
        var inland = new double[w * h];

        // Từng ô tính độc lập nên chạy song song vẫn ra cùng một kết quả trên mọi máy.
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int tx = x0 + x, ty = y0 + y, i = y * w + x;
                var (b, d) = Nearest(l, tx, ty);
                // Lệch theo nhiễu để bờ nước lượn tự nhiên thay vì kéo thẳng một vạch từ góc vùng ra ngoài.
                double bend = Smooth(0, 6, d);
                int ex = (int)Math.Round(Math.Clamp(tx + 4 * bend * Noise(tx / 5.0, ty / 5.0, 97), b.DstX, b.DstX + b.Width));
                int ey = (int)Math.Round(Math.Clamp(ty + 4 * bend * Noise(tx / 5.0, ty / 5.0, 101), b.DstY, b.DstY + b.Height));
                height[i] = t.GroundHeight[ey * tw + ex];
                fixedPoint[i] = d == 0;
                inland[i] = Inland(l, tx, ty);
                if (d > 0 && inland[i] < 0)
                {
                    fixedPoint[i] = true;
                    height[i] += (float)((RiverBed - height[i]) * Smooth(0, BeachTiles, Math.Min(d, IslandDistance(l, tx, ty))));
                }
                wet[i] = d > 0 && height[i] < WaterBank;
            }
        });

        // Mặt phẳng căng giữa các mép vùng: khớp đúng độ cao ở mép, ở giữa chuyển dần.
        for (int pass = 0; pass < 500; pass++)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (fixedPoint[i]) continue;
                    float s = height[y * w + Math.Max(0, x - 1)] + height[y * w + Math.Min(w - 1, x + 1)]
                        + height[Math.Max(0, y - 1) * w + x] + height[Math.Min(h - 1, y + 1) * w + x];
                    height[i] = s * .25f;
                }

        int Tile(string code) => Math.Max(0, IndexOf(groundTiles, code));
        byte grass = (byte)Tile("Adrg"), path = (byte)Tile("cVc2"), scrub = (byte)Tile("Zdrg"), rock = (byte)Tile("cAc1");
        byte[] variations = { 0, 0, 4, 8, 12, 16, 17 };

        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x, tx = x0 + x, ty = y0 + y, o = ty * tw + tx;
                var (b, d) = Nearest(l, tx, ty);
                if (d == 0) continue;
                t.GroundTexture[o] = rock;
                double road = RoadEdge(l, tx, ty), river = RiverDistance(l, tx, ty);
                if (BeyondLand(LandDistance(l, tx, ty), IslandDistance(l, tx, ty), road, river) > 2.5 * Noise(tx / 7.0, ty / 7.0, 5)) continue;   // để nguyên biên đen

                double ridge = 1 - Math.Abs(Noise(tx / 9.0, ty / 9.0, 31));
                double open = 1 - Smooth(0, 5, road);
                double valley = wet[i] ? 1 - open : 0;
                double mountain = (1 - open) * Smooth(0, 7, d) * Smooth(RiverHalfWidth, RiverHalfWidth + 6, river) * (1 - valley) * Smooth(0, 8, inland[i]);
                double hgt = height[i]
                    + mountain * (170 + 330 * ridge + 45 * Noise(tx / 2.5, ty / 2.5, 41))
                    + 9 * Noise(tx / 4.0, ty / 4.0, 43) * Smooth(0, 4, d);
                double bank = Smooth(RiverHalfWidth - 1.5, RiverHalfWidth + 2.5, river);
                hgt = RiverBed + (hgt - RiverBed) * bank;
                if (wet[i] && road > 1) hgt = Math.Min(hgt, RiverBed + 12 * Smooth(0, 6, d));
                if (road < 0 && river > RiverHalfWidth + 2) hgt = Math.Max(hgt, RoadFloor);   // đường luôn khô

                t.GroundHeight[o] = (float)hgt;
                t.Flags[o] = WaterFlag;
                // Đường mòn giữa lối đi, sườn núi đất đá, còn lại là cỏ.
                double center = l.Roads.Min(r => r.Distance(tx + 2.2 * Noise(tx / 9.0, ty / 9.0, 57), ty + 2.2 * Noise(tx / 9.0, ty / 9.0, 59)))
                    + .7 * Noise(tx / 3.0, ty / 3.0, 53);
                double patch = Noise(tx / 6.0, ty / 6.0, 61);
                byte tile = inland[i] < 0 ? path
                    : center < 1.5 ? path
                    : mountain > .55 ? (patch > -.2 ? rock : scrub)
                    : patch > .45 ? scrub
                    : grass;
                t.GroundTexture[o] = tile;
                t.GroundVariation[o] = variations[(int)(Hash(tx, ty, 71) * variations.Length)];
                // Sườn dốc dùng vật liệu vách đá: shader bật vách khi hai đỉnh kề khác bậc.
                t.LayerHeight[o] = (byte)(mountain > .3 ? (tx + ty) & 1 : 0);
            }
        });
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
        return -1;
    }

    // ---------------- vật cản ----------------

    /// <summary>Lưới đi bộ (4 × 4 ô nhỏ mỗi ô địa hình) của bố cục mới.</summary>
    public static byte[] BuildPathing(byte[] src, WorldLayout l)
    {
        int dw = l.TilesX * 4, dh = l.TilesY * 4;
        var dst = new byte[dw * dh];
        Array.Fill(dst, Blocked);
        CopyCells(src, WorldLayout.SourceTiles * 4, dst, l, Blocked);
        // Đất đi được chỉ có quanh các lối đi
        foreach (var r in l.Roads)
        {
            int pad = (int)r.HalfWidth + 4;
            int ax = (int)((Math.Min(r.X1, r.X2) - pad) * 4), bx = (int)((Math.Max(r.X1, r.X2) + pad) * 4);
            int ay = (int)((Math.Min(r.Y1, r.Y2) - pad) * 4), by = (int)((Math.Max(r.Y1, r.Y2) + pad) * 4);
            Parallel.For(ay, by, cy =>
            {
                for (int cx = ax; cx < bx; cx++)
                {
                    double tx = (cx + .5) / 4, ty = (cy + .5) / 4;
                    if (InOpenedGate(l, tx, ty) || (Nearest(l, tx, ty).distance > 0 && IsOpen(l, tx, ty))) dst[cy * dw + cx] = Walkable;
                }
            });
        }
        return dst;
    }

    /// <summary>Chỗ rào của map gốc phải bỏ để đường đi ra khỏi vùng (ô, vị trí mới).</summary>
    public static bool InOpenedGate(WorldLayout l, double tx, double ty)
        => l.Roads.Any(r => r.OpensGate && r.Distance(tx, ty) < GateHalfWidth) && Nearest(l, tx, ty).distance == 0;

    private static bool IsOpen(WorldLayout l, double tx, double ty)
        => RoadEdge(l, tx, ty) < 0 && RiverDistance(l, tx, ty) > RiverHalfWidth + 2;

    // ---------------- cây, đá ----------------

    /// <summary>Loại cây chiếm ít nhất chừng này số cây của vùng mới được trồng thêm.</summary>
    private const double CommonTreeShare = .15;

    public enum PropKind { None, Tree, Rock, Plant }

    /// <summary>
    /// Rải cây và đá trên phần núi, cỏ hoa thưa trên lối đi. Mỗi điểm chép kiểu của một vật thể thật trong vùng gần nhất.
    /// </summary>
    public static List<SeamlessProp> BuildProps(TerrainLayers t, WorldLayout l, IReadOnlyList<(PropKind Kind, string Type, double Wc3X, double Wc3Y)> source)
    {
        var pool = new Dictionary<(string, PropKind), List<int>>();
        for (int i = 0; i < source.Count; i++)
        {
            var (kind, _, wx, wy) = source[i];
            if (kind == PropKind.None) continue;
            double tx = (wx / 64 + WorldLayout.HalfExtent) / 2, ty = (wy / 64 + WorldLayout.HalfExtent) / 2;
            if (l.Blocks.FirstOrDefault(b => b.ContainsSrc(tx, ty)) is not { } block) continue;
            if (!pool.TryGetValue((block.Id, kind), out var list)) pool[(block.Id, kind)] = list = new();
            list.Add(i);
        }

        // Loại cây hiếm trong vùng là cổ thụ đặt làm cảnh, rất to: trồng ven đường sẽ che mất nhân vật.
        foreach (var ((_, kind), list) in pool)
        {
            if (kind != PropKind.Tree) continue;
            var common = list.GroupBy(i => source[i].Type).Where(g => g.Count() >= CommonTreeShare * list.Count).Select(g => g.Key).ToHashSet();
            if (common.Count > 0) list.RemoveAll(i => !common.Contains(source[i].Type));
        }

        var props = new List<SeamlessProp>();
        int margin = (int)RimTiles;   // biển quanh đảo không trồng gì
        for (int ty = l.Blocks.Min(b => b.DstY) - margin; ty < l.Blocks.Max(b => b.DstY + b.Height) + margin; ty++)
            for (int tx = l.Blocks.Min(b => b.DstX) - margin; tx < l.Blocks.Max(b => b.DstX + b.Width) + margin; tx++)
            {
                double px = tx + Hash(tx, ty, 81), py = ty + Hash(tx, ty, 82);
                var (b, d) = Nearest(l, px, py);
                double road = RoadEdge(l, px, py);
                if (d < .6 || Inland(l, px, py) < 0 || BeyondLand(LandDistance(l, px, py), double.MaxValue, road, RiverDistance(l, px, py)) > -2) continue;
                double z = SampleHeight(t, px, py);
                if (z < WaterBank) continue;
                if (l.Roads.Min(r => r.Distance(px, py)) < 2.6) continue;   // chừa đường mòn
                double roll = Hash(tx, ty, 83);
                // Sát mép lối đi trồng dày hơn để thấy rõ đâu là chỗ đi được.
                double edge = 1 - Smooth(1, 5, Math.Min(Math.Max(road, 0), d));
                PropKind kind = road > .8
                    ? roll < .06 + .08 * edge ? PropKind.Tree : roll < .10 + .16 * edge ? PropKind.Rock : roll < .20 ? PropKind.Plant : PropKind.None
                    : road < 0 && roll < .07 ? PropKind.Plant : PropKind.None;
                if (kind == PropKind.None || !pool.TryGetValue((b.Id, kind), out var list)) continue;
                int template = list[(int)(Hash(tx, ty, 84) * list.Count)];
                props.Add(new SeamlessProp(template, (float)((px * 2 - WorldLayout.HalfExtent) * 64), (float)((py * 2 - WorldLayout.HalfExtent) * 64),
                    (float)z, (float)(Hash(tx, ty, 85) * Math.Tau)));
            }
        return props;
    }

    public static PropKind KindOf(string? name)
    {
        string n = (name ?? "").ToLowerInvariant();
        if (n.StartsWith("tree")) return PropKind.Tree;
        if (n.StartsWith("rock") || n.EndsWith("nrrk")) return PropKind.Rock;
        if (n.StartsWith("plant") || n.StartsWith("flower") || n.StartsWith("grass")) return PropKind.Plant;
        return PropKind.None;
    }

    public static double SampleHeight(TerrainLayers t, double tx, double ty)
    {
        int x = Math.Clamp((int)tx, 0, t.CellsX - 1), y = Math.Clamp((int)ty, 0, t.CellsY - 1), i = y * t.Width + x;
        double fx = tx - x, fy = ty - y;
        double a = t.GroundHeight[i] + (t.GroundHeight[i + 1] - t.GroundHeight[i]) * fx;
        double b = t.GroundHeight[i + t.Width] + (t.GroundHeight[i + t.Width + 1] - t.GroundHeight[i + t.Width]) * fx;
        return a + (b - a) * fy;
    }
}
