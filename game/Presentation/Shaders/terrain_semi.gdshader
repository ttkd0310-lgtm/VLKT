shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Terrain semi-realistic: thay autotile WC3 bằng vật liệu PBR lặp liền theo toạ độ thế giới.
// - Mỗi đỉnh lưới (tile_map) mang mã tile WC3 (R) và biến thể (G). tile_lut tra cặp (tile, biến thể) ra layer vật liệu,
//   vì một tile WC3 như Zsan là cả bộ sàn khác nhau (gỗ, đá phiến, gạch...). Layer 0 trong bảng = giữ ảnh WC3 gốc.
// - Đất, cỏ và mép đường lát giáp đất cỏ: trộn 3×3 đỉnh theo B-spline có nhiễu + độ cao (alpha của albedo), ranh giới lượn tự nhiên.
// - Nền nhân tạo (cờ 1) giáp nhau hoặc có dải viền: ranh giới vuông; không trộn mẫu phụ để mạch gạch không bị chồng hình.
// - Normal map theo quy ước của tools/terrain/prepare-semi-realistic-terrain-textures.py: R = +u, G = +v (hàng ảnh đi xuống).
//   Hệ trục dựng theo thế giới (u = +X, v = +Z), không phụ thuộc tangent của mesh.

uniform sampler2DArray albedo_layers : source_color, filter_linear_mipmap_anisotropic, repeat_enable; // RGB màu, A độ cao
uniform sampler2DArray normal_layers : filter_linear_mipmap_anisotropic, repeat_enable;              // RGB normal, A roughness
uniform sampler2DArray tile_atlas : source_color, filter_linear_mipmap, repeat_disable;              // atlas WC3 cho tile chưa có vật liệu
uniform sampler2D tile_map : filter_nearest, repeat_disable;
uniform sampler2D tile_lut : filter_nearest, repeat_disable;  // 18 biến thể × 16 tile: R = layer + 1, G = cờ
uniform sampler2D shadow_map : filter_linear, repeat_disable;
uniform sampler2D canopy_map : filter_linear, repeat_disable; // bóng tán cây xếp theo bố cục "Mở rộng"
uniform sampler2D border_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable; // dải viền: hoa văn chạy ngang
uniform sampler2D border_normal : filter_linear_mipmap_anisotropic, repeat_enable;

uniform float wetness = 0.0;
uniform float cloud_cover = 0.0;
uniform float rain_rate = 0.0;
uniform bool has_atlas = false;
uniform bool has_border = false;
uniform float border_width_cells = 0.32;   // bề rộng viền tính theo ô (1 ô = 2 m), như dải viền trong hình chuyển tiếp WC3
uniform float border_repeat_meters = 2.56; // dải viền lặp lại sau bao nhiêu mét dọc theo mép
uniform bool has_shadow_map = false;
uniform bool has_canopy_map = false;
uniform int cliff_layer = 8;

uniform float offset_x = -480.0;
uniform float offset_y = -480.0;
uniform float cell_size = 2.0;
uniform int cells_x = 480;
uniform int cells_y = 480;

uniform float texture_meters = 6.0;        // một lần lặp texture phủ bao nhiêu mét
uniform float cliff_texture_meters = 5.0;
uniform float cliff_slope_threshold = 0.68;
uniform float blend_bend = 1.1;            // độ uốn tầm rộng của đường chuyển tiếp (ô)
uniform float blend_jitter = 0.45;         // độ sờn của mép đường chuyển tiếp (ô)
uniform float blend_height_contrast = 0.45; // độ cao ảnh hưởng mạnh tới đâu (cỏ mọc qua khe đá)
uniform float blend_sharpness = 0.34;      // nhỏ = ranh giới gọn, lớn = loang mềm
uniform float normal_strength = 1.0;
uniform float macro_variation = 0.19;      // biến thiên sáng tối tầm rộng để che chỗ lặp
uniform float detail_mix = 0.175;           // trộn mẫu thứ hai (xoay, tỉ lệ khác) để che chỗ lặp, chỉ cho đất cỏ

varying vec3 v_world_pos;
varying vec3 v_world_normal;

const int FLAG_MAN_MADE = 1;
const int FLAG_ROTATE_90 = 2;
const int FLAG_BORDER = 4;
const int FLAG_GRASS = 8;

// ---------- nhiễu ----------
float hash12(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float value_noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), u.x),
               mix(hash12(i + vec2(0.0, 1.0)), hash12(i + vec2(1.0, 1.0)), u.x), u.y);
}

float fbm(vec2 p) {
    return value_noise(p) * 0.55 + value_noise(p * 2.03 + 17.1) * 0.30 + value_noise(p * 4.11 + 41.7) * 0.15;
}

// ---------- bảng tra vật liệu ----------
struct Corner {
    int tile;
    int variation;
    int layer;   // -1 = giữ ảnh WC3
    int flags;
    int key;     // hai góc cùng key thì cho ra cùng một bề mặt
};

Corner read_corner(vec4 texel) {
    Corner c;
    c.tile = clamp(int(round(texel.r * 255.0)), 0, 15);
    c.variation = clamp(int(round(texel.g * 255.0)), 0, 17);
    vec2 lut = texelFetch(tile_lut, ivec2(c.variation, c.tile), 0).rg;
    c.layer = int(round(lut.r * 255.0)) - 1;
    c.flags = int(round(lut.g * 255.0));
    c.key = c.layer >= 0 ? c.layer * 16 + c.flags : -1 - (c.tile * 18 + c.variation);
    return c;
}

// ---------- atlas WC3 (ô đặc theo biến thể, cùng quy tắc với terrain_pbr.gdshader) ----------
const vec2 SLOT_SIZE = vec2(0.125, 0.25);
const vec2 HALF_TEXEL = vec2(0.5 / 512.0, 0.5 / 256.0);

vec4 sample_wc3_solid(int tile_idx, int variation, vec2 world_uv) {
    int col;
    int row;
    if (variation == 16) {
        col = 3;
        row = 3;
    } else if (variation >= 17) {
        col = 0;
        row = 0;
    } else {
        col = 4 + (variation & 3);
        row = variation >> 2;
    }
    vec2 local = fract(world_uv);
    vec2 uv = vec2(float(col), float(row)) * SLOT_SIZE + HALF_TEXEL
        + clamp(local, vec2(0.008), vec2(0.992)) * (SLOT_SIZE - HALF_TEXEL * 2.0);
    return textureGrad(tile_atlas, vec3(uv, float(tile_idx)), dFdx(world_uv) * SLOT_SIZE, dFdy(world_uv) * SLOT_SIZE);
}

// ---------- một vật liệu ----------
struct Surface {
    vec3 albedo;
    float height;
    vec3 normal_ts;
    float roughness;
};

Surface sample_material(Corner c, vec2 uv, vec2 uv_detail, vec2 cell_uv, vec2 natural_warp) {
    Surface s;
    if (c.layer < 0) {
        s.albedo = has_atlas ? sample_wc3_solid(c.tile, c.variation, cell_uv).rgb : vec3(0.45, 0.42, 0.36);
        s.height = 0.5;
        s.normal_ts = vec3(0.0, 0.0, 1.0);
        s.roughness = 0.9;
        return s;
    }
    bool rotate = (c.flags & FLAG_ROTATE_90) != 0;
    vec2 uv_main = rotate ? uv.yx : uv;
    // Adjust natural material scale only. Keep steps, masonry, wood and trim aligned.
    if (c.layer >= 0 && c.layer <= 2) { uv_main *= 0.80; }
    // Bẻ nhẹ toạ độ đất cỏ để các đốm đậm nhạt không lặp thành lưới ô vuông.
    if ((c.flags & FLAG_MAN_MADE) == 0) { uv_main += natural_warp; }
    float layer = float(c.layer);
    vec4 a = texture(albedo_layers, vec3(uv_main, layer), -0.48);
    vec4 n = texture(normal_layers, vec3(uv_main, layer), -0.25);
    if ((c.flags & FLAG_MAN_MADE) == 0) {
        vec4 a2 = texture(albedo_layers, vec3(uv_detail, layer));
        a = mix(a, a2, detail_mix);
    }
    vec2 nxy = (n.rg * 2.0 - 1.0) * normal_strength;
    s.albedo = a.rgb;
    s.height = a.a;
    s.normal_ts = vec3(rotate ? nxy.yx : nxy, n.b * 2.0 - 1.0);
    s.roughness = n.a;
    return s;
}

// Dải viền trang trí ở mép vùng tile có cờ viền (Zsan), mô phỏng hình chuyển tiếp WC3:
// WC3 phủ tile có chỉ số cao lên tile chỉ số thấp, và nửa chuyển tiếp của Zsan là một dải đá hoa văn.
// Mỗi đỉnh lưới sở hữu một phần tư ô quanh nó, nên ranh giới vùng là các đoạn ngang/dọc qua giữa ô (x = 0.5, y = 0.5).
// Dải viền nằm phía trong vùng, rộng border_width_cells, đo theo khoảng cách thẳng góc tới ranh giới gần nhất:
// góc lồi thành chữ L vuông, góc lõm (chỉ ô chéo nằm ngoài) thành góc vuông lõm.
void apply_border(Corner k00, Corner k10, Corner k01, Corner k11, vec2 local, vec2 world_xz,
                  inout vec3 albedo, inout vec3 n_ts, inout float rough) {
    int border_tile = -1;
    if ((k00.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k00.tile);
    if ((k10.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k10.tile);
    if ((k01.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k01.tile);
    if ((k11.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k11.tile);
    if (border_tile < 0) return;
    // Viền chỉ xuất hiện khi vùng giáp tile có chỉ số thấp hơn (khi đó WC3 vẽ hình chuyển tiếp của tile có viền).
    vec4 in_region = vec4(k00.tile >= border_tile ? 1.0 : 0.0, k10.tile >= border_tile ? 1.0 : 0.0,
                          k01.tile >= border_tile ? 1.0 : 0.0, k11.tile >= border_tile ? 1.0 : 0.0);
    float inside_count = in_region.x + in_region.y + in_region.z + in_region.w;
    if (inside_count < 0.5 || inside_count > 3.5) return;

    // Góc phần tư chứa điểm và ba phần tư lân cận (thứ tự in_region: 00, 10, 01, 11).
    int qx = local.x >= 0.5 ? 1 : 0;
    int qy = local.y >= 0.5 ? 1 : 0;
    float self_in = in_region[qx + 2 * qy];
    if (self_in < 0.5) return;
    bool side_x_in = in_region[(1 - qx) + 2 * qy] > 0.5;   // phần tư bên cạnh theo trục X
    bool side_y_in = in_region[qx + 2 * (1 - qy)] > 0.5;   // phần tư bên cạnh theo trục Y
    bool diag_in = in_region[(1 - qx) + 2 * (1 - qy)] > 0.5;
    float dx = abs(local.x - 0.5);
    float dy = abs(local.y - 0.5);

    float dist = 1e3;
    bool along_x = true; // true: mép chạy theo X, hoa văn chạy theo X
    if (!side_x_in) {
        dist = dx;
        along_x = false;
    }
    if (!side_y_in && dy < dist) {
        dist = dy;
        along_x = true;
    }
    if (side_x_in && side_y_in && !diag_in) {
        dist = max(dx, dy);
        along_x = dy >= dx;
    }
    if (dist > border_width_cells) return;

    float along = (along_x ? world_xz.x : world_xz.y) / border_repeat_meters;
    vec2 buv = vec2(along, clamp(dist / border_width_cells, 0.0, 1.0));
    vec4 a = texture(border_albedo, buv, -0.35);
    vec4 n = texture(border_normal, buv);
    vec2 nxy = (n.rg * 2.0 - 1.0) * normal_strength;
    float mask = 1.0 - smoothstep(border_width_cells - 0.015, border_width_cells, dist);
    albedo = mix(albedo, a.rgb, mask);
    n_ts = mix(n_ts, vec3(along_x ? nxy : nxy.yx, n.b * 2.0 - 1.0), mask);
    rough = mix(rough, n.a, mask);
}

// Ô phải giữ ranh giới vuông vức: cả bốn góc là nền nhân tạo, hoặc nền có dải viền giáp tile chỉ số thấp hơn (nơi vẽ dải viền).
bool is_designed_edge(Corner k00, Corner k10, Corner k01, Corner k11) {
    if ((k00.flags & k10.flags & k01.flags & k11.flags & FLAG_MAN_MADE) != 0) return true;
    int border_tile = -1;
    if ((k00.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k00.tile);
    if ((k10.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k10.tile);
    if ((k01.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k01.tile);
    if ((k11.flags & FLAG_BORDER) != 0) border_tile = max(border_tile, k11.tile);
    return border_tile >= 0 && min(min(k00.tile, k10.tile), min(k01.tile, k11.tile)) < border_tile;
}

// Đất, cỏ, mép đường lát: trộn 3×3 đỉnh lưới quanh điểm bằng trọng số B-spline bậc hai nên đường ranh lượn tròn, không gãy theo ô.
// Toạ độ được làm lệch bằng nhiễu TRƯỚC khi chọn đỉnh; lệch sau khi chọn thì hai ô kề nhau lệch nhau ở mép chung, lộ ra khối vuông.
const int MAX_BLEND = 4;

void blend_ground(vec2 grid, vec2 world_xz, vec2 uv, vec2 uv_detail, vec2 cell_uv, vec2 natural_warp,
                  out vec3 albedo, out vec3 n_ts, out float rough) {
    vec2 bend = vec2(fbm(world_xz * 0.31), fbm(world_xz * 0.31 + 23.7)) - 0.5;
    vec2 fray = vec2(fbm(world_xz * 1.7 + 5.3), fbm(world_xz * 1.7 + 61.9)) - 0.5;
    vec2 g = grid + bend * blend_bend + fray * blend_jitter;
    vec2 node = floor(g + 0.5);
    vec2 d = g - node;
    vec3 wx = vec3(0.5 * (0.5 - d.x) * (0.5 - d.x), 0.75 - d.x * d.x, 0.5 * (0.5 + d.x) * (0.5 + d.x));
    vec3 wy = vec3(0.5 * (0.5 - d.y) * (0.5 - d.y), 0.75 - d.y * d.y, 0.5 * (0.5 + d.y) * (0.5 + d.y));

    Corner found[MAX_BLEND];
    float weight[MAX_BLEND];
    int count = 0;
    bool paved = false;
    bool grass = true;
    for (int j = 0; j < 3; j++) {
        for (int i = 0; i < 3; i++) {
            ivec2 at = clamp(ivec2(node) + ivec2(i - 1, j - 1), ivec2(0), ivec2(cells_x, cells_y));
            Corner c = read_corner(texelFetch(tile_map, at, 0));
            float w = wx[i] * wy[j];
            int slot = 0;
            while (slot < count && found[slot].key != c.key) slot++;
            if (slot == MAX_BLEND) continue;
            if (slot == count) {
                found[slot] = c;
                weight[slot] = 0.0;
                count++;
                paved = paved || (c.flags & FLAG_MAN_MADE) != 0;
                grass = grass && (c.flags & FLAG_GRASS) != 0;
            }
            weight[slot] += w;
        }
    }

    Surface s[MAX_BLEND];
    float score[MAX_BLEND];
    float top = 0.0;
    for (int k = 0; k < count; k++) {
        s[k] = sample_material(found[k], uv, uv_detail, cell_uv, natural_warp);
        // Vật liệu "cao" hơn thắng ở chỗ giáp nhau: cỏ mọc qua khe đá. Chỉ tác dụng khi vật liệu có mặt đáng kể.
        score[k] = weight[k] + (s[k].height - 0.5) * blend_height_contrast * smoothstep(0.02, 0.25, weight[k]);
        top = max(top, score[k]);
    }
    // Cỏ giáp cỏ chỉ khác màu nên chuyển dần hẳn; mép đường lát thì gọn hơn đất.
    float soft = paved ? blend_sharpness * 0.4 : (grass ? 0.9 : blend_sharpness);
    float total = 0.0;
    albedo = vec3(0.0);
    n_ts = vec3(0.0);
    rough = 0.0;
    for (int k = 0; k < count; k++) {
        float w = max(score[k] - top + soft, 0.0);
        albedo += s[k].albedo * w;
        n_ts += s[k].normal_ts * w;
        rough += s[k].roughness * w;
        total += w;
    }
    albedo /= total;
    n_ts /= total;
    rough /= total;
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
    float fx = (v_world_pos.x - offset_x) / cell_size;
    float fy = (-v_world_pos.z - offset_y) / cell_size;
    int cx = clamp(int(floor(fx)), 0, cells_x - 1);
    int cy = clamp(int(floor(fy)), 0, cells_y - 1);

    vec4 c00 = texelFetch(tile_map, ivec2(cx,     cy),     0); // Tây Nam
    vec4 c10 = texelFetch(tile_map, ivec2(cx + 1, cy),     0); // Đông Nam
    vec4 c01 = texelFetch(tile_map, ivec2(cx,     cy + 1), 0); // Tây Bắc
    vec4 c11 = texelFetch(tile_map, ivec2(cx + 1, cy + 1), 0); // Đông Bắc

    Corner k00 = read_corner(c00);
    Corner k10 = read_corner(c10);
    Corner k01 = read_corner(c01);
    Corner k11 = read_corner(c11);

    vec2 world_xz = v_world_pos.xz;
    vec2 uv = world_xz / texture_meters;
    const mat2 ROT = mat2(vec2(0.7986, 0.6018), vec2(-0.6018, 0.7986)); // xoay ~37 độ
    vec2 uv_detail = ROT * uv * 1.58 + vec2(0.31, 0.77);
    vec2 cell_uv = vec2(fx, -fy);

    vec3 albedo;
    vec3 n_ts;
    float rough;
    vec2 natural_warp = vec2(value_noise(world_xz * 0.071 + 3.1) + 0.35 * value_noise(world_xz * 0.19 + 9.7),
                             value_noise(world_xz * 0.071 + 47.3) + 0.35 * value_noise(world_xz * 0.19 + 71.9)) * 0.45;
    vec2 local_raw = vec2(fx - float(cx), fy - float(cy));
    if (is_designed_edge(k00, k10, k01, k11)) {
        // Sàn giáp sàn, hoặc nền có dải viền: mỗi đỉnh lưới sở hữu ô vuông 1×1 quanh nó, ranh giới thẳng qua giữa ô như WC3.
        Surface s00 = sample_material(k00, uv, uv_detail, cell_uv, natural_warp);
        Surface s10 = (k10.key == k00.key) ? s00 : sample_material(k10, uv, uv_detail, cell_uv, natural_warp);
        Surface s01 = (k01.key == k00.key) ? s00 : (k01.key == k10.key ? s10 : sample_material(k01, uv, uv_detail, cell_uv, natural_warp));
        Surface s11 = (k11.key == k00.key) ? s00
            : (k11.key == k10.key ? s10 : (k11.key == k01.key ? s01 : sample_material(k11, uv, uv_detail, cell_uv, natural_warp)));
        vec2 q = smoothstep(vec2(0.49), vec2(0.51), local_raw);
        vec4 bw = vec4((1.0 - q.x) * (1.0 - q.y), q.x * (1.0 - q.y), (1.0 - q.x) * q.y, q.x * q.y);
        albedo = s00.albedo * bw.x + s10.albedo * bw.y + s01.albedo * bw.z + s11.albedo * bw.w;
        n_ts = s00.normal_ts * bw.x + s10.normal_ts * bw.y + s01.normal_ts * bw.z + s11.normal_ts * bw.w;
        rough = s00.roughness * bw.x + s10.roughness * bw.y + s01.roughness * bw.z + s11.roughness * bw.w;
        if (has_border) {
            apply_border(k00, k10, k01, k11, local_raw, world_xz, albedo, n_ts, rough);
        }
    } else {
        blend_ground(vec2(fx, fy), world_xz, uv, uv_detail, cell_uv, natural_warp, albedo, n_ts, rough);
    }

    // Biến thiên sáng tối tầm rộng (vài chục mét) để mắt không bắt được chu kỳ lặp.
    float macro = fbm(world_xz * 0.035) - 0.5;
    albedo *= 1.0 + macro * 2.0 * macro_variation;

    // Vách đá: chiếu 3 hướng (triplanar) bằng layer đá vách, giữ cách nhận diện ô vách như shader WC3.
    int f00 = int(round(c00.a * 255.0));
    int f10 = int(round(c10.a * 255.0));
    int f01 = int(round(c01.a * 255.0));
    int f11 = int(round(c11.a * 255.0));
    int l00 = int(round(c00.b * 255.0));
    int l10 = int(round(c10.b * 255.0));
    int l01 = int(round(c01.b * 255.0));
    int l11 = int(round(c11.b * 255.0));
    bool is_ramp = ((f00 | f10 | f01 | f11) & 1) != 0;
    bool is_cliff_cell = !is_ramp && (l00 != l10 || l00 != l01 || l00 != l11);
    float slope = clamp(v_world_normal.y, 0.0, 1.0);
    float cliff_mask = is_cliff_cell
        ? (1.0 - smoothstep(cliff_slope_threshold - 0.10, cliff_slope_threshold + 0.14, slope))
        : 0.0;
    if (cliff_mask > 0.01) {
        vec3 an = abs(v_world_normal);
        vec3 tw = pow(an, vec3(4.0));
        tw /= (tw.x + tw.y + tw.z);
        float cl = float(cliff_layer);
        vec3 px = texture(albedo_layers, vec3(v_world_pos.zy / cliff_texture_meters, cl)).rgb;
        vec3 py = texture(albedo_layers, vec3(v_world_pos.xz / cliff_texture_meters, cl)).rgb;
        vec3 pz = texture(albedo_layers, vec3(v_world_pos.xy / cliff_texture_meters, cl)).rgb;
        vec3 cliff_col = px * tw.x + py * tw.y + pz * tw.z;
        albedo = mix(albedo, cliff_col, cliff_mask);
        n_ts = mix(n_ts, vec3(0.0, 0.0, 1.0), cliff_mask);
        rough = mix(rough, 0.82, cliff_mask);
    }

    // Bóng nướng sẵn của WC3 (nhà, cây, tường).
    if (has_shadow_map) {
        vec2 shd_uv = clamp(vec2(fx / float(cells_x), fy / float(cells_y)), vec2(0.0), vec2(1.0));
        albedo *= mix(1.0, 0.67, texture(shadow_map, shd_uv).r);
    }

    // Biên bản đồ WC3 (cờ bit 3 và 4 ở cả 4 góc).
    if (((f00 & f10 & f01 & f11) & 24) != 0) {
        albedo *= 0.12;
    }

    // Normal theo trục thế giới: u = +X, v = +Z.
    vec3 N = normalize(v_world_normal);
    vec3 T = normalize(vec3(1.0, 0.0, 0.0) - N * N.x);
    vec3 B = cross(T, N);
    vec3 n_world = normalize(T * n_ts.x + B * n_ts.y + N * max(n_ts.z, 0.05));

    // Cooler patches under the canopy, warm variation over open grass.
    float blade = smoothstep(0.005, 0.065, albedo.g - max(albedo.r, albedo.b));
    vec3 grass_tint = mix(vec3(0.78, 0.92, 1.08), vec3(1.17, 1.02, 0.9), smoothstep(-0.24, 0.24, macro));
    albedo *= mix(vec3(1.0), grass_tint, blade);
    // Giang Nam layer 22: normal array = contact, canopy, penumbra; albedo = scattered leaves.
    // The original array has 22 layers. A missing extra map leaves that path untouched.
    if (textureSize(normal_layers, 0).z == 23 && textureSize(albedo_layers, 0).z == 23) {
        vec2 world_uv = clamp(vec2(fx / float(cells_x), fy / float(cells_y)), vec2(0.001), vec2(0.999));
        vec3 canopy = has_canopy_map ? textureLod(canopy_map, world_uv, 0.0).rgb : textureLod(normal_layers, vec3(world_uv, 22.0), 0.0).rgb;
        float under_tree = canopy.g;
        float mottling = value_noise(world_xz * 1.75 + vec2(sin(TIME*0.56),cos(TIME*0.79))*0.14);
        vec4 leaves = texture(albedo_layers, vec3(world_xz * 0.101 + 0.24, 22.0));
        float litter = leaves.a * (under_tree * 0.92 + smoothstep(0.08,0.29,macro)*0.06);
        albedo = mix(albedo, leaves.rgb, litter * smoothstep(0.58,0.9,slope));
        float dapple = (mottling - 0.5) * 0.31 * under_tree;
        albedo *= max(vec3(0.28), vec3(1.0 + dapple) - canopy.r * vec3(0.66,0.58,0.49));
        albedo *= mix(vec3(1.0), vec3(0.95,0.95,0.96), canopy.b);
    }

    // Bóng mây và lớp nước mỏng trên nền cứng. Hai thang nhiễu phá cạnh vũng nước.
    if (cloud_cover > 0.001) {
        vec2 sky_uv = world_xz*.047 - vec2(.049,.023)*TIME;
        float cloud = value_noise(sky_uv)*.74 + value_noise(sky_uv*2.4)*.26;
        albedo *= 1.-cloud_cover*smoothstep(.31,.77,cloud);
    }
    if (wetness > .001 || rain_rate > .001) {
        float slab = smoothstep(.83,.985,slope)*(1.-.85*blade);
        float basin = value_noise(world_xz*.65)*.62 + value_noise(world_xz*2.55)*.38;
        float puddle = slab*smoothstep(.46,.7,basin)*wetness;
        albedo *= 1.-wetness*(.11+.19*slab)-.15*puddle;
        rough = mix(rough, .43, slab*wetness);
        rough = mix(rough, .23, puddle);
        n_world = normalize(mix(n_world,N,puddle*.81));
        float sheen = pow(1.-clamp(dot(n_world,normalize(CAMERA_POSITION_WORLD-v_world_pos)),0.,1.),2.);
        albedo += vec3(.14,.22,.32)*puddle*(.27+sheen);
        if (rain_rate > .001) {
            vec2 grid = world_xz*1.85;
            float rnd = hash12(floor(grid));
            vec2 xy = fract(grid)-.5 + .27*vec2(sin(rnd*53.),cos(rnd*89.));
            float age = fract(TIME*(1.33+rnd*.65)+rnd*71.);
            float ring = (1.-smoothstep(.001,.033,abs(length(xy)-age*.30))) * (1.-age);
            ring *= smoothstep(.03,.22,age)*rain_rate*slab*(.44+.56*puddle);
            n_world.xz += ring*xy*.7;
            n_world = normalize(n_world);
            albedo += vec3(.18,.26,.33)*ring;
        }
    }
    ALBEDO = albedo;
    NORMAL = normalize((VIEW_MATRIX * vec4(n_world, 0.0)).xyz);
    ROUGHNESS = rough;
    METALLIC = 0.0;
    SPECULAR = 0.25;
}
