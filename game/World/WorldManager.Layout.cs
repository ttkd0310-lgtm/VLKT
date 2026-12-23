using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.World;

/// <summary>Đưa vật thể, quái và NPC của map gốc sang vị trí mới khi bật bố cục "thế giới liền mạch".</summary>
public partial class WorldManager
{
    /// <summary>Doodad hiệu ứng cổng bước-vào.</summary>
    private const string PortalDoodadId = "D069";
    private const double PortalDoodadRadius = 5;

    private static readonly ZoneDefinition[] OriginalZones = (ZoneDefinition[])Zones.Clone();

    private void ApplyWorldLayout()
    {
        SeamlessWorldSwitch.Apply();
        for (int i = 0; i < Zones.Length; i++)
        {
            // Tính từ bảng gốc, vì cảnh có thể được nạp lại với bố cục khác trong cùng một lần chạy.
            var origin = OriginalZones[i].DefaultSpawnGodot;
            var (x, z) = MapPoint(origin.X, origin.Z);
            Zones[i] = OriginalZones[i] with { DefaultSpawnGodot = new Vector3(x, 0f, z) };
        }
        CurrentZone = Zones[0];
    }

    private static (float x, float z) MapPoint(float x, float z)
    {
        var p = SeamlessWorldSwitch.Map(x, z);
        return (p.X, p.Y);
    }

    /// <summary>Toạ độ map gốc (x, z) → vị trí đang dùng, gọi được từ GDScript.</summary>
    public Vector2 MapPointFlat(Vector2 p) => SeamlessWorldSwitch.Map(p.X, p.Y);

    private void MoveAssetsToLayout()
    {
        if (WorldLayout.Active is not { } layout) return;
        if (_doodadData != null) MoveDoodads(_doodadData.Doodads, layout);
        if (_worldSpawnsData != null)
            foreach (var s in _worldSpawnsData.Npcs.Concat(_worldSpawnsData.WorldCreeps).Concat(_worldSpawnsData.WorldBosses)) MoveSpawn(s);
        if (_spawnsData != null)
            foreach (var s in _spawnsData.Spawns) MoveSpawn(s);
    }

    private static void MoveSpawn(SpawnEntry s) => (s.X, s.Y) = MoveWc3(s.X, s.Y);

    private static (float x, float y) MoveWc3(float wx, float wy)
    {
        var (x, z) = WorldLayout.Map(wx / 64.0, -wy / 64.0);
        return ((float)(x * 64.0), (float)(-z * 64.0));
    }

    private void MoveDoodads(List<DoodadEntry> doodads, WorldLayout layout)
    {
        var closedGates = MapPortals.LoadRawPoints(RawDataDir)
            .Where(p => layout.RemovedPortals.Contains(p.Id)).ToList();
        doodads.RemoveAll(d => d.Id == PortalDoodadId && closedGates.Any(g =>
            double.Hypot(d.X / 64.0 - g.SrcX, -d.Y / 64.0 - g.SrcZ) <= PortalDoodadRadius));

        // Chọn mẫu cây đá theo vị trí gốc, trước khi dời.
        if (Terrain?.Layers is { } layers && _doodadTypes != null)
        {
            var source = doodads.Select(d => (
                _doodadTypes.TryGetValue(d.Id, out var t) ? SeamlessTerrain.KindOf(t.Name) : SeamlessTerrain.PropKind.None,
                d.Id, (double)d.X, (double)d.Y)).ToList();
            var added = SeamlessTerrain.BuildProps(layers, layout, source).ConvertAll(p => new DoodadEntry
            {
                Id = doodads[p.Template].Id, Variation = doodads[p.Template].Variation, Scale = doodads[p.Template].Scale,
                X = p.X, Y = p.Y, Z = p.Z, Angle = p.Angle,
            });
            foreach (var d in doodads) (d.X, d.Y) = MoveWc3(d.X, d.Y);
            doodads.RemoveAll(d => SeamlessTerrain.InOpenedGate(layout, (d.X / 64.0 + WorldLayout.HalfExtent) / WorldLayout.TileMeters,
                (d.Y / 64.0 + WorldLayout.HalfExtent) / WorldLayout.TileMeters));
            doodads.AddRange(added);
            GD.Print($"[VLKT] Seamless layout: {added.Count} trees/rocks added on the joining land, {closedGates.Count} gates replaced by roads");
        }
    }
}
