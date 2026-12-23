using Godot;
using VLKT.Core;
using VLKT.World;

namespace VLKT.Presentation;

/// <summary>Địa hình đổi liên tục dù người chơi vẫn ở cùng một ZoneId.</summary>
internal sealed class WorldClimate
{
    private Vector2 _last = new(float.PositiveInfinity, float.PositiveInfinity);
    private float _coldTarget;
    private float _dryTarget;
    private float _snow;
    private float _dry;
    private string _zone = "";
    private bool _snap;
    public bool Outside { get; private set; }
    public bool Overworld { get; private set; }
    public float Cold => _snow;
    public float Aridity => _dry;
    public float Mist { get; private set; }

    public void Enter(string id, bool instant)
    {
        _zone = id;
        Overworld = ZoneSpace.IsOverworld(id);
        Outside = Overworld || id is "tang_kiem_son_trang" or "thai_hu_huyen_canh"
            or "thien_mon_tran" or "thu_vien_thach_co" or "luong_son_bac"
            or "nhat_pham_duong" or "quang_minh_dinh";
        _snap = instant;
        _last = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
    }

    private static float Near(Vector2 p, float x, float z, float r) =>
        1f - Mathf.SmoothStep(r*.62f,r,p.DistanceTo(SeamlessWorldSwitch.Map(x,z)));

    public void Update(TerrainData? terrain, Vector3 focus, float dt)
    {
        var point = new Vector2(focus.X,focus.Z);
        float moved = point.DistanceSquaredTo(_last);
        if (moved > .36f)
        {
            _last = point;
            float snow = 0f, dry = 0f, weight = 0f;
            if (Outside && terrain != null)
            {
                var m = terrain.Meta;
                float u = (focus.X / TerrainData.Wc3ToGodotScale - m.OffsetX) / m.TileSize;
                float v = (-focus.Z / TerrainData.Wc3ToGodotScale - m.OffsetY) / m.TileSize;
                int cx = Mathf.RoundToInt(u), cy = Mathf.RoundToInt(v);
                // Lấy mẫu trong vòng 16 m để đường lát đá giữa núi tuyết vẫn có tuyết.
                for (int y = cy-8; y <= cy+8; ++y)
                for (int x = cx-8; x <= cx+8; ++x)
                {
                    if ((uint)x >= m.Width || (uint)y >= m.Height) continue;
                    float k = 1f - ((x-u)*(x-u) + (y-v)*(y-v)) / 64f;
                    if (k <= 0) continue;
                    var tile = terrain.GroundTexture[y*m.Width+x];
                    if (tile >= m.GroundTiles.Length) continue;
                    weight += k;
                    switch (m.GroundTiles[tile])
                    {
                        case "cIc1": case "Idki": snow += k; break;
                        case "Ldrt": case "Ldro": case "Fdrg": dry += k; break;
                    }
                }
            }
            _coldTarget = Mathf.SmoothStep(.055f,.36f,snow/Mathf.Max(weight,1));
            _dryTarget = Mathf.SmoothStep(.24f,.84f,dry/Mathf.Max(weight,1));
            if (Overworld)
            {
                _coldTarget = Mathf.Max(_coldTarget,Near(point,203,-151,42)); // Côn Lôn
                _dryTarget = Mathf.Max(_dryTarget,Near(point,100,-72,68));   // Phượng Tường
            }
            Mist = _zone switch {
                "thai_hu_huyen_canh" => .88f,
                "luong_son_bac" => .75f,
                "thieu_lam_son" => .52f,
                _ => Overworld ? Mathf.Max(Near(point,-71,326,62), Near(point,324,143,54))*.6f : 0f
            };
        }
        bool snap = _snap || !Outside || moved is > 2500f and < float.PositiveInfinity;
        _snap = false;
        _snow = snap ? _coldTarget : Mathf.MoveToward(_snow,_coldTarget,dt*.74f);
        _dry = snap ? _dryTarget : Mathf.MoveToward(_dry,_dryTarget,dt*.68f);
    }
}
