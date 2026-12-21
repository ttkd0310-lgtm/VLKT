#!/usr/bin/env python3
"""Extract map NPC/menu/shop tables.

With --dump-raw, item links are resolved only against the map item catalog and
unmatched shop outputs receive explicitly inferred slot IDs. Without that flag,
the legacy content-building path updates game/Content files.
"""
from __future__ import annotations

import json
import os
import re
import unicodedata
from pathlib import Path
from typing import Any

ROOT = Path(r"e:\VoLamKyTruyen")
RAW_DUMP = "--dump-raw" in __import__("sys").argv
JASS_PATH = ROOT / "data/raw/war3map.readable.j"
ABIL_PATH = ROOT / "data/raw/abilities.json"
ITEMS_PATH = ROOT / "game/Content/items.json"
OUT_CATALOG_PATH = (ROOT / "data/raw/sandbox-dump/npc-catalog-decoded.json") if RAW_DUMP else (ROOT / "game/Content/npc-catalog.json")


def split_wc3_slk(s: str) -> list[str]:
    out: list[str] = []
    cur: list[str] = []
    in_q = False
    i = 0
    n = len(s)
    while i < n:
        ch = s[i]
        if ch == '"':
            if in_q and i + 1 < n and s[i + 1] == '"':
                cur.append('"')
                i += 2
                continue
            in_q = not in_q
        elif ch == ',' and not in_q:
            out.append(''.join(cur))
            cur = []
        else:
            cur.append(ch)
        i += 1
    out.append(''.join(cur))
    return out


def parse_jass_int(tok: str) -> int:
    tok = tok.strip()
    if not tok:
        return 0
    if tok.startswith('$'):
        return int(tok[1:], 16)
    if tok.startswith('0x') or tok.startswith('0X'):
        return int(tok, 16)
    if re.fullmatch(r'-?\d+', tok):
        return int(tok)
    return 0


def slugify(text: str) -> str:
    text = text.replace('Đ', 'D').replace('đ', 'd')
    norm = unicodedata.normalize('NFKD', text)
    ascii_s = ''.join(ch for ch in norm if not unicodedata.combining(ch))
    ascii_s = re.sub(r'[^a-zA-Z0-9]+', '_', ascii_s.lower()).strip('_')
    return ascii_s


def strip_wc3_colors(s: str) -> str:
    s = re.sub(r'\|c[0-9a-fA-F]{8}', '', s)
    s = s.replace('|r', '').replace('|n', '\n')
    return s.strip()


def wc3_to_bbcode(s: str) -> str:
    """Convert WC3 |cAARRGGBB...|r and |n to Godot RichTextLabel BBCode."""
    s = s.replace('|n', '\n')
    out: list[str] = []
    open_colors = 0
    i = 0
    n = len(s)
    while i < n:
        if s[i] == '|' and i + 1 < n:
            nxt = s[i + 1]
            if nxt in ('c', 'C') and i + 10 <= n and re.fullmatch(r'[0-9a-fA-F]{8}', s[i + 2:i + 10]):
                rgb = s[i + 4:i + 10].lower()
                out.append(f'[color=#{rgb}]')
                open_colors += 1
                i += 10
                continue
            if nxt in ('r', 'R'):
                if open_colors > 0:
                    out.append('[/color]')
                    open_colors -= 1
                i += 2
                continue
        out.append(s[i])
        i += 1
    while open_colors > 0:
        out.append('[/color]')
        open_colors -= 1
    return ''.join(out).strip()


def detect_rarity_from_raw(raw_tip: str, raw_ubertip: str, clean_tip: str) -> str:
    low = clean_tip.lower()
    if 'bạch kim' in low or 'huyết sát' in low or 'vô song chiến thần' in low:
        return 'Platinum'
    m = re.search(r'\|c[0-9a-fA-F]{2}([0-9a-fA-F]{6})', raw_tip)
    if m:
        rgb = m.group(1).lower()
        r, g, b = int(rgb[0:2], 16), int(rgb[2:4], 16), int(rgb[4:6], 16)
        if r >= 220 and g >= 180 and b <= 100:
            return 'Gold'
        if r >= 150 and b >= 180 and g <= 140:
            return 'Purple'
        if b >= 180 and r <= 120:
            return 'Blue'
        if g >= 180 and r <= 130:
            return 'Green'
    if any(k in low for k in ['thiên chi', 'viêm đế', 'kim xà', 'hoàng kim', 'trấn phái', 'tuyệt thế', 'diệu dương', 'cửu châu', 'thông thiên']):
        return 'Gold'
    if any(k in low for k in ['tàng kiếm', 'đô thống', 'tướng quân', 'nguyên soái', 'tử quang', 'phụng vũ', 'thanh long', 'long đằng', 'lôi hổ']):
        return 'Purple'
    if any(k in low for k in ['tiên phong', 'hiệu úy', 'bạch vân', 'đại hoàn', 'tinh thạch']):
        return 'Blue'
    return 'Common'


def detect_slot(clean_tip: str, clean_ut: str) -> str:
    low_ut = clean_ut.lower()
    low_t = clean_tip.lower()
    m = re.search(r'loại\s*:\s*([^\n]+)', low_ut)
    kind = m.group(1).strip() if m else ''
    if 'nón' in kind or 'mão' in low_t or 'khôi' in low_t:
        return 'Helm'
    if 'áo choàng' in kind or 'áo choàng' in low_t:
        return 'KimXaCloak'
    if 'giày' in kind or 'chiến ngoa' in low_t or 'giày kim xà' in low_t:
        return 'KimXaBoots'
    if 'huy chương' in kind or 'huy chương' in low_t:
        return 'KimXaBadge'
    if 'áo' in kind or 'chiến bào' in low_t or 'giáp' in low_t or 'kim lũ thường' in low_t:
        return 'Armor'
    if 'quần' in kind or 'ô tàm phục' in low_t or 'ô kim phục' in low_t or 'chiến phục' in low_t or 'viêm đế trang' in low_t:
        return 'Pants'
    if 'vũ khí' in kind or 'binh' in low_t or 'kiếm' in kind or 'đao' in kind:
        return 'Weapon'
    if 'trang sức' in kind or 'giới' in low_t or 'ngọc' in kind or 'bảo châu' in low_t or 'kỳ thạch' in low_t or 'kim ấn' in low_t or 'lệnh kỳ' in low_t or 'hiệu' in low_t:
        return 'Ring1'
    if 'thú cưỡi' in kind or 'thú cưỡi' in low_t:
        return 'Mount'
    if 'mật tịch' in kind or 'mật tịch' in low_t or 'yếu quyết' in low_t:
        return 'Book'
    return 'None'


def parse_modifiers(clean_ut: str) -> tuple[list[dict[str, Any]], list[str]]:
    """Parse stat lines and set bonus lines from clean ubertip."""
    mods: list[dict[str, Any]] = []
    set_lines: list[str] = []
    in_set = False
    for raw_line in clean_ut.splitlines():
        line = raw_line.strip()
        if not line:
            continue
        low = line.lower()
        if low.startswith('thuộc tính bộ'):
            in_set = True
            set_lines.append(line)
            continue
        if in_set:
            if line.startswith('-'):
                set_lines.append(line)
            continue
        # Only parse stat lines (ignore requirements)
        if not line.startswith('-'):
            continue
        m_num = re.search(r'([+-]?\d+(?:\.\d+)?)\s*(%?)', line)
        if not m_num:
            continue
        val = float(m_num.group(1))
        is_pct = m_num.group(2) == '%'
        if any(k in low for k in ['vàng', 'bạc', 'tích lũy', 'công trạng', 'quân công', 'thiên thạch', 'mảnh', 'nguyên liệu', 'vật phẩm', 'trang bị', 'lệnh', 'linh lung', 'x2', 'x3', 'x4', 'x5', 'x10']):
            continue
        if 'công kích' in low and 'tốc độ' not in low:
            mods.append({'source': 'equip', 'stat': 'NgoaiCong', 'value': val, 'isPercent': is_pct})
            mods.append({'source': 'equip', 'stat': 'NoiKich', 'value': val, 'isPercent': is_pct})
        elif 'sinh lực' in low or 'máu' in low:
            mods.append({'source': 'equip', 'stat': 'MaxHpPct' if is_pct else 'MaxHp', 'value': val / 100.0 if is_pct else val, 'isPercent': is_pct})
        elif 'nội lực' in low:
            mods.append({'source': 'equip', 'stat': 'MaxMpPct' if is_pct else 'MaxMp', 'value': val / 100.0 if is_pct else val, 'isPercent': is_pct})
        elif 'né tránh' in low:
            mods.append({'source': 'equip', 'stat': 'NeTranh', 'value': val, 'isPercent': is_pct})
        elif 'chính xác' in low:
            mods.append({'source': 'equip', 'stat': 'ChinhXac', 'value': val, 'isPercent': is_pct})
        elif 'bạo kích' in low or 'chí mạng' in low:
            mods.append({'source': 'equip', 'stat': 'BaoKich', 'value': val, 'isPercent': False})
        elif 'sát thương' in low:
            mods.append({'source': 'equip', 'stat': 'PhaDichPct', 'value': val / 100.0 if is_pct else val * 0.01, 'isPercent': True})
        elif 'tất cả thuộc tính' in low:
            mods.append({'source': 'equip', 'stat': 'SucManh', 'value': val, 'isPercent': False})
            mods.append({'source': 'equip', 'stat': 'GanCot', 'value': val, 'isPercent': False})
            mods.append({'source': 'equip', 'stat': 'NoiCong', 'value': val, 'isPercent': False})
            mods.append({'source': 'equip', 'stat': 'ThanPhap', 'value': val, 'isPercent': False})
        elif 'ngoại phòng' in low and 'nội' in low:
            mods.append({'source': 'equip', 'stat': 'NgoaiPhong', 'value': val, 'isPercent': is_pct})
            mods.append({'source': 'equip', 'stat': 'NoiPhong', 'value': val, 'isPercent': is_pct})
        elif 'ngoại phòng' in low:
            mods.append({'source': 'equip', 'stat': 'NgoaiPhong', 'value': val, 'isPercent': is_pct})
        elif 'nội phòng' in low:
            mods.append({'source': 'equip', 'stat': 'NoiPhong', 'value': val, 'isPercent': is_pct})
        elif 'tốc độ di chuyển' in low:
            mods.append({'source': 'equip', 'stat': 'TocChay', 'value': val / 100.0 if is_pct else val * 0.01, 'isPercent': True})
    return mods, set_lines


def parse_requirements(clean_ut: str) -> dict[str, Any]:
    req: dict[str, Any] = {
        'priceGold': 0,
        'priceSilver': 0,
        'pointType': '',
        'pointCost': 0,
        'reqLevel': 1,
        'reqChuyenSinh': 0,
        'reqMaterials': [],
        'reqEquipmentName': '',
    }
    low = clean_ut.lower()

    # Price lines
    m_gold = re.search(r'(\d+)\s*(?:lượng\s*)?vàng', low)
    if m_gold:
        req['priceGold'] = int(m_gold.group(1))
    m_silver = re.search(r'(\d+)\s*(?:lượng\s*)?bạc', low)
    if m_silver:
        req['priceSilver'] = int(m_silver.group(1))

    # Chuyen sinh / level requirement
    m_cs = re.search(r'chuyển sinh\s*(\d+)', low)
    if m_cs:
        req['reqChuyenSinh'] = int(m_cs.group(1))
    m_lv = re.search(r'cấp\s*(?:độ\s*sử\s*dụng\s*:\s*)?(\d+)', low)
    if m_lv and req['reqChuyenSinh'] == 0:
        lv = int(m_lv.group(1))
        if lv <= 120:
            req['reqLevel'] = lv

    # Special currency / points
    point_patterns = [
        (r'(\d+)\s*(?:điểm\s*)?tích lũy tàng kiếm', 'tang_kiem'),
        (r'công trạng[^:\n]*:\s*(\d+)', 'cong_trang'),
        (r'(\d+)\s*(?:điểm\s*)?công trạng', 'cong_trang'),
        (r'(\d+)\s*(?:điểm\s*)?quân công', 'quan_cong'),
        (r'(\d+)\s*(?:điểm\s*)?sư môn', 'su_mon'),
        (r'(\d+)\s*(?:điểm\s*)?hiệp nghĩa', 'hiep_nghia'),
        (r'(\d+)\s*(?:điểm\s*)?tích lũy mộc nhân', 'moc_nhan'),
        (r'(\d+)\s*(?:điểm\s*)?tích lũy', 'tang_kiem'),
        (r'(\d+)\s*(?:điểm\s*)?sự kiện', 'su_kien'),
        (r'(\d+)\s*ngân quỹ', 'ngan_quy'),
        (r'(\d+)\s*hoạt bát', 'hoat_bat'),
        (r'(\d+)\s*ngũ sắc chi tinh', 'ngu_sac'),
    ]
    for pat, ptype in point_patterns:
        mp = re.search(pat, low)
        if mp:
            req['pointType'] = ptype
            req['pointCost'] = int(mp.group(1))
            break

    # Material & prerequisite equipment lines inside "Yêu cầu" block
    in_req = False
    for raw_line in clean_ut.splitlines():
        line = raw_line.strip()
        l_low = line.lower()
        if l_low.startswith('yêu cầu'):
            in_req = True
            continue
        if in_req:
            if not line or l_low.startswith('loại:') or l_low.startswith('cấp độ') or l_low.startswith('thuộc tính'):
                in_req = False
                continue
            if not line.startswith('-'):
                continue
            body = line.lstrip('-').strip()
            b_low = body.lower()
            if any(k in b_low for k in ['vàng', 'bạc', 'tích lũy', 'công trạng', 'quân công', 'sư môn', 'hiệp nghĩa', 'sự kiện', 'ngân quỹ', 'hoạt bát']):
                continue
            if b_low.startswith('trang bị '):
                req['reqEquipmentName'] = body[len('Trang bị '):].strip()
                continue
            # Patterns: "20 Thiên Thạch Tinh Thạch" or "Lĩnh Chu Tơ x3 (nguyên liệu chế tạo)" or "Thất Thái Linh Lung"
            body_clean = re.sub(r'\([^)]*\)', '', body).strip()
            m_front = re.match(r'^(\d+)\s+(.+)$', body_clean)
            m_back = re.match(r'^(.+?)\s*[xX×]\s*(\d+)$', body_clean)
            if m_front:
                req['reqMaterials'].append({'name': m_front.group(2).strip(), 'qty': int(m_front.group(1))})
            elif m_back:
                req['reqMaterials'].append({'name': m_back.group(1).strip(), 'qty': int(m_back.group(2))})
            elif body_clean:
                req['reqMaterials'].append({'name': body_clean, 'qty': 1})
    return req


def choose_icon_for_slot(slot_id: int, title: str, slot_type: str, action_kind: str) -> str:
    low = title.lower()
    # Exact potion mapping (17..26)
    pot_map = {
        17: 'icons/items/pot_hp_1.png',
        18: 'icons/items/pot_hp_2.png',
        19: 'icons/items/pot_hp_3.png',
        20: 'icons/items/pot_hp_4.png',
        21: 'icons/items/pot_hp_5.png',
        22: 'icons/items/pot_mp_1.png',
        23: 'icons/items/pot_mp_2.png',
        24: 'icons/items/pot_mp_3.png',
        25: 'icons/items/pot_mp_4.png',
        26: 'icons/items/pot_mp_4.png',
    }
    if slot_id in pot_map:
        return pot_map[slot_id]
    if action_kind == 'teleport' or 'hồi thành phù' in low:
        return 'icons/BTNTownPortal.png'
    if action_kind.startswith('dungeon_'):
        if 'giảm cấp' in low:
            return 'icons/BTNSlow.png'
        if 'báo danh' in low or 'vào ' in low:
            return 'icons/BTNPortal.png'
        return 'icons/BTNAttack.png'
    if slot_type == 'Helm':
        return 'icons/items/arm_tang_kiem.png'
    if slot_type == 'Armor':
        return 'icons/items/arm_bach_kim_cs10.png' if 'bạch kim' in low else 'icons/items/arm_kim_ngoc.png'
    if slot_type == 'Pants':
        return 'icons/items/arm_hao_hiep.png'
    if slot_type == 'Weapon':
        return 'icons/items/wpn_tuyet_the_cs5.png' if ('tuyệt thế' in low or 'thiên nghĩa' in low or 'sát thần' in low) else 'icons/items/wpn_tang_kiem.png'
    if slot_type == 'Mount':
        return 'icons/items/mount_xich_tho.png' if ('xích thố' in low or 'long mã' in low or 'kỳ lân' in low) else 'icons/items/mount_hoang_phieu.png'
    if slot_type == 'KimXaCloak':
        return 'icons/items/kimxa_cloak_5.png'
    if slot_type == 'KimXaBoots':
        return 'icons/items/kimxa_boots_5.png'
    if slot_type == 'KimXaBadge':
        return 'icons/items/kimxa_badge_5.png'
    if slot_type == 'Ring1':
        return 'icons/items/gem_hoang_1.png'
    if slot_type == 'Book':
        return 'icons/items/mat_linh_phach.png'
    if 'tiên lộ' in low or 'đan' in low or 'đơn' in low:
        return 'icons/items/hoi_sinh_dan.png'
    if 'đá' in low or 'thạch' in low:
        return 'icons/items/gem_hong_1.png'
    return 'icons/items/mat_tay_tam_1.png'


def xa_phu_free_tooltip(t: str) -> str:
    """Xa Phu miễn phí: bỏ dòng giá / phụ phí chuyển sinh / 'không tốn phí', ghi 'Miễn phí'."""
    t = re.sub(r'^\[color=#7fff00\]Giá:\[/color\][^\n]*\n', '', t)
    t = re.sub(r'^\[color=#add8e6\]\[ Mỗi cấp chuyển sinh[^\n]*\n', '', t)
    t = re.sub(r'\n*\[color=#ff0000\][^\n]*không tốn phí[^\n]*\[/color\]', '', t)
    return '[color=#7fff00]Miễn phí[/color]\n\n' + t.lstrip('\n')


# Xa Phu: đích thật lấy theo slot id trong game/Core/XaPhuTeleport.cs (JASS zbb + rect bb/bx/b0/LW);
# targetId chỉ là zone hiển thị, giống Hồi Thành Phù: Biện Kinh = bien_kinh, nơi khác = toan_map.
TELEPORT_ZONE_BY_TITLE = [
    ('biện kinh', 'bien_kinh'),
]

DUNGEON_BY_TITLE = [
    ('tàng kiếm', 'tang_kiem'),
    ('thiên môn trận', 'thien_mon_tran'),
    ('thái hư', 'thai_hu'),
    ('tử quang các', 'tu_quang_cac'),
    ('sát thủ đường', 'sat_thu_duong'),
    ('lương sơn bạc', 'luong_son_bac'),
    ('thư viện thạch cổ', 'thu_vien_thach_co'),
    ('thạch cổ', 'thu_vien_thach_co'),
    ('nhất phẩm đường', 'nhat_pham_duong'),
    ('yến tiệc long môn', 'yen_tiec_long_mon'),
    ('yêu tháp', 'cuu_tang_yeu_thap'),
    ('quang minh đỉnh', 'quang_minh_dinh'),
    ('mật thất sư môn', 'mat_that_su_mon'),
    ('tần lăng', 'tan_lang'),
    ('quỷ môn hồi lang', 'quy_mon_hoi_lang'),
]

EXISTING_POTION_ITEM_MAP = {
    17: 'pot_hp_1',
    18: 'pot_hp_2',
    19: 'pot_hp_3',
    20: 'pot_hp_4',
    21: 'pot_hp_5',
    22: 'pot_mp_1',
    23: 'pot_mp_2',
    24: 'pot_mp_3',
    25: 'pot_mp_nhat_nguyen',
    26: 'pot_mp_4',
}


def classify_slot_action(slot_id: int, title: str, clean_ut: str, req: dict[str, Any]) -> tuple[str, str]:
    low = title.lower()
    if low.startswith('di chuyển tới '):
        for kw, zid in TELEPORT_ZONE_BY_TITLE:
            if kw in low:
                return 'teleport', zid
        return 'teleport', 'toan_map'
    if 'khiêu chiến ' in low or 'báo danh ' in low or low.startswith('vào ') or 'giảm cấp độ ' in low:
        for kw, did in DUNGEON_BY_TITLE:
            if kw in low:
                if 'giảm cấp' in low:
                    return 'dungeon_reduce', did
                if 'báo danh' in low or low.startswith('vào '):
                    return 'dungeon_enter', did
                return 'dungeon_challenge', did
    if 'chọn hướng chuyển sinh' in low or low in ('thiên long', 'phượng hoàng', 'bạch hổ', 'huyền vũ'):
        return 'choose_cs_path', slugify(title)
    if 'cải lão hoàn đồng' in low or 'chuyển sinh ' in low and 'nhận thưởng' not in low:
        return 'cs_advance', slugify(title)
    if req['reqMaterials'] or req['reqEquipmentName'] or req['pointCost'] > 0 or 'yêu cầu' in clean_ut.lower():
        return 'craft_upgrade', ''
    return 'buy_item', ''


def extract_jass_mappings(jass_text: str) -> tuple[dict[str, dict[str, Any]], dict[str, dict[str, Any]], dict[str, dict[str, Any]]]:
    npcs_by_unit: dict[str, dict[str, Any]] = {}
    # 1. VeJ('n05L'/*Sứ Giả Tàng Kiếm*/,3,30,31,$71,0,0,0,$70)
    vej_re = re.compile(
        r"call VeJ\('([A-Za-z0-9]{4})'/\*([^*]+)\*/,([^,]+),([^,]+),([^,]+),([^,]+),([^,]+),([^,]+),([^,]+),([^)]+)\)"
    )
    for m in vej_re.finditer(jass_text):
        uid = m.group(1)
        name = m.group(2).strip()
        cnt = parse_jass_int(m.group(3))
        opts = [parse_jass_int(m.group(i)) for i in range(4, 10)]
        opts = [o for o in opts[:cnt] if o > 0]
        npcs_by_unit[uid] = {
            'unitId': uid,
            'name': name,
            'shopType': 1 if len(opts) > 0 else 2,
            'menuOptionIds': opts,
            'directShopSlots': [],
            'pointLabel': '',
            'pointKey': '',
        }

    # 2. zbB('n00H'/*Chủ Dược Điếm*/,17,18,...)
    zbb_re = re.compile(r"call zbB\('([A-Za-z0-9]{4})'/\*([^*]+)\*/,([^)]+)\)")
    for m in zbb_re.finditer(jass_text):
        uid = m.group(1)
        name = m.group(2).strip()
        slots = [parse_jass_int(x) for x in m.group(3).split(',')]
        while len(slots) < 20:
            slots.append(0)
        entry = npcs_by_unit.get(uid)
        if entry is None:
            entry = {
                'unitId': uid,
                'name': name,
                'shopType': 2,
                'menuOptionIds': [],
                'directShopSlots': slots[:20],
                'pointLabel': '',
                'pointKey': '',
            }
            npcs_by_unit[uid] = entry
        else:
            entry['directShopSlots'] = slots[:20]
            if not entry['menuOptionIds']:
                entry['shopType'] = 2

    # 3. Dispatcher in bJoo: elseif Ny[(lw+1)*6+XC]==<optId> then ... call zbl(lw+1, ...)
    option_grids: dict[str, dict[str, Any]] = {}
    sect_option_grids: dict[str, dict[str, Any]] = {}

    start_idx = jass_text.find('function bJoo takes nothing')
    end_idx = jass_text.find('endfunction', start_idx)
    bjoo = jass_text[start_idx:end_idx]

    # Split blocks by Ny[(lw+1)*6+XC]==
    blocks = re.split(r'(?:else)?if Ny\[\(lw\+1\)\*6\+XC\]==', bjoo)[1:]
    for blk in blocks:
        m_id = re.match(r'(\$[0-9A-Fa-f]+|\d+)\s+then(.*)', blk, re.S)
        if not m_id:
            continue
        opt_id = parse_jass_int(m_id.group(1))
        body = m_id.group(2)

        # Check if sect-dependent (options 2, 3, 4 check Fg=='n02L')
        sect_matches = list(re.finditer(r"Fg=='([A-Za-z0-9]{4})'/\*([^*]+)\*/\s+then\s+call zbl\(lw\+1,([^)]+)\)", body))
        if sect_matches:
            for sm in sect_matches:
                suid = sm.group(1)
                slots = [parse_jass_int(x) for x in sm.group(3).split(',')][:20]
                while len(slots) < 20:
                    slots.append(0)
                sect_option_grids[f'{opt_id}:{suid}'] = {
                    'optionId': opt_id,
                    'unitId': suid,
                    'slots': slots,
                    'pointLabel': 'Điểm Sư Môn',
                    'pointKey': 'su_mon',
                }
            continue

        m_zbl = re.search(r"call zbl\(lw\+1,([^)]+)\)", body)
        if m_zbl:
            slots = [parse_jass_int(x) for x in m_zbl.group(1).split(',')][:20]
            while len(slots) < 20:
                slots.append(0)
            m_lbl = re.search(r'di\[24\],"([^"]+)"', body)
            lbl = m_lbl.group(1).strip().rstrip(':') if m_lbl else ''
            pkey = ''
            l_low = lbl.lower()
            if 'quân công' in l_low:
                pkey = 'quan_cong'
            elif 'ngân quỹ' in l_low:
                pkey = 'ngan_quy'
            elif 'hoạt bát' in l_low:
                pkey = 'hoat_bat'
            elif 'hiệp nghĩa' in l_low:
                pkey = 'hiep_nghia'
            elif 'sự kiện' in l_low:
                pkey = 'su_kien'
            elif 'mộc nhân' in l_low:
                pkey = 'moc_nhan'
            elif 'ngũ sắc' in l_low:
                pkey = 'ngu_sac'
            elif 'tích lũy' in l_low:
                pkey = 'tang_kiem'
            option_grids[str(opt_id)] = {
                'optionId': opt_id,
                'slots': slots,
                'pointLabel': lbl,
                'pointKey': pkey,
            }

    return npcs_by_unit, option_grids, sect_option_grids


def main() -> None:
    jass_text = JASS_PATH.read_text(encoding='utf-8')
    abilities = json.loads(ABIL_PATH.read_text(encoding='utf-8'))

    # 1. Menu options Qvdz
    m_tips = split_wc3_slk(abilities['Qvdz']['tip'])
    m_utips = split_wc3_slk(abilities['Qvdz']['ubertip'])
    menu_options: dict[str, dict[str, Any]] = {}
    for idx, title in enumerate(m_tips, start=1):
        desc = m_utips[idx - 1].strip() if idx - 1 < len(m_utips) else ''
        menu_options[str(idx)] = {
            'id': idx,
            'title': strip_wc3_colors(title),
            'description': strip_wc3_colors(desc),
        }

    # 2. JASS mappings
    npcs_by_unit, option_grids, sect_option_grids = extract_jass_mappings(jass_text)

    # Collect referenced shop slot IDs
    used_slot_ids: set[int] = set()
    for npc in npcs_by_unit.values():
        used_slot_ids.update(s for s in npc['directShopSlots'] if s > 0)
    for g in option_grids.values():
        used_slot_ids.update(s for s in g['slots'] if s > 0)
    for g in sect_option_grids.values():
        used_slot_ids.update(s for s in g['slots'] if s > 0)

    # 3. Shop slots Q3cj (1..400) + QUHf (401..800)
    t1 = split_wc3_slk(abilities['Q3cj']['tip'])
    u1_raw = split_wc3_slk(abilities['Q3cj']['rawUbertip'])
    u1 = split_wc3_slk(abilities['Q3cj']['ubertip'])
    t2 = split_wc3_slk(abilities['QUHf']['tip'])
    u2_raw = split_wc3_slk(abilities['QUHf']['rawUbertip'])
    u2 = split_wc3_slk(abilities['QUHf']['ubertip'])

    if RAW_DUMP:
        map_item_rows = json.loads((ROOT / "data/raw/sandbox-dump/item-catalog-decoded.json").read_text(encoding='utf-8'))
        existing_items: list[dict[str, Any]] = [{
            'id': f"map_item_{it['itemId']}", 'name': it['name'], 'description': it.get('tooltip', ''),
            'sourceKind': 'map_item_catalog', 'mapItemId': it['itemId'], 'baseItemCode': it.get('baseItemCode', ''),
        } for it in map_item_rows]
    else:
        existing_items = [
            it for it in json.loads(ITEMS_PATH.read_text(encoding='utf-8'))
            if not str(it.get('id', '')).startswith('orig_')
        ]
    existing_by_id = {it['id']: it for it in existing_items}
    existing_by_name = {it['name'].strip().lower(): it['id'] for it in existing_items}

    # Ensure core crafting materials & authentic items exist in items.json
    core_extra_items = [
        {
            'id': 'pot_mp_nhat_nguyen',
            'name': 'Nhất Nguyên Phục Thủ Hoàn',
            'description': 'Hồi phục 3.200 Nội Lực ngay lập tức.',
            'iconPath': 'icons/items/pot_mp_4.png',
            'slot': 'None',
            'rarity': 'Purple',
            'reqLevel': 50,
            'buyPriceSilver': 450,
            'sellPriceSilver': 110,
            'isConsumable': True,
            'restoreMp': 3200,
        },
        {
            'id': 'scroll_bien_kinh',
            'name': 'Hồi Thành Phù Biện Kinh',
            'description': 'Dịch chuyển tức thì về Biện Kinh Phủ.',
            'iconPath': 'icons/BTNTownPortal.png',
            'slot': 'None',
            'rarity': 'Common',
            'reqLevel': 1,
            'buyPriceSilver': 200,
            'sellPriceSilver': 50,
            'isConsumable': True,
        },
        {
            'id': 'scroll_dai_ly',
            'name': 'Hồi Thành Phù Đại Lý',
            'description': 'Dịch chuyển tức thì về Đại Lý Phủ.',
            'iconPath': 'icons/BTNTownPortal.png',
            'slot': 'None',
            'rarity': 'Common',
            'reqLevel': 1,
            'buyPriceSilver': 200,
            'sellPriceSilver': 50,
            'isConsumable': True,
        },
        {
            'id': 'scroll_phuong_tuong',
            'name': 'Hồi Thành Phù Phượng Tường',
            'description': 'Dịch chuyển tức thì về Phượng Tường Phủ.',
            'iconPath': 'icons/BTNTownPortal.png',
            'slot': 'None',
            'rarity': 'Common',
            'reqLevel': 1,
            'buyPriceSilver': 200,
            'sellPriceSilver': 50,
            'isConsumable': True,
        },
        {
            'id': 'mat_tien_lo',
            'name': 'Tiên Lộ',
            'description': 'Nhân đôi kinh nghiệm nhận được khi tiêu diệt quái vật.',
            'iconPath': 'icons/items/hoi_sinh_dan.png',
            'slot': 'None',
            'rarity': 'Blue',
            'reqLevel': 1,
            'buyPriceSilver': 1000,
            'sellPriceSilver': 200,
            'isConsumable': True,
        },
        {
            'id': 'mat_manh_thien_thach',
            'name': 'Mảnh Thiên Thạch',
            'description': 'Nguyên liệu cường hóa trang bị (+1..+5). 5 Mảnh ghép thành 1 Thiên Thạch.',
            'iconPath': 'icons/items/mat_tay_tam_1.png',
            'slot': 'None',
            'rarity': 'Green',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 100,
        },
        {
            'id': 'mat_thien_thach',
            'name': 'Thiên Thạch',
            'description': 'Nguyên liệu cường hóa trang bị (+6..+10). 5 Thiên Thạch ghép thành 1 Thiên Thạch Tinh Thạch.',
            'iconPath': 'icons/items/mat_luyen_lo_1.png',
            'slot': 'None',
            'rarity': 'Blue',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 500,
        },
        {
            'id': 'mat_thien_thach_tinh_thach',
            'name': 'Thiên Thạch Tinh Thạch',
            'description': 'Nguyên liệu cường hóa trang bị (+11..+15) và nâng cấp trang bị Bạch Kim / Hoàng Kim.',
            'iconPath': 'icons/items/mat_linh_phach.png',
            'slot': 'None',
            'rarity': 'Gold',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 2500,
        },
        {
            'id': 'mat_that_thai_linh_lung',
            'name': 'Thất Thái Linh Lung',
            'description': 'Bảo vật Tàng Kiếm Sơn Trang, dùng nâng cấp trang bị Bạch Kim Viêm Đế.',
            'iconPath': 'icons/items/gem_hoang_1.png',
            'slot': 'None',
            'rarity': 'Gold',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 1000,
        },
        {
            'id': 'mat_tang_kiem_lenh',
            'name': 'Tàng Kiếm Lệnh',
            'description': 'Lệnh bài Tàng Kiếm Sơn Trang, dùng nâng cấp trang bị Thiên Chi Tàng Kiếm & Bạch Kim Viêm Đế.',
            'iconPath': 'icons/items/kimxa_badge_1.png',
            'slot': 'None',
            'rarity': 'Purple',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 500,
        },
        {
            'id': 'mat_da_su_tinh',
            'name': 'Da Sư Tinh',
            'description': 'Vật phẩm chiến trường, dùng chế tạo Trang Bị Chiến Trường Trung Cấp.',
            'iconPath': 'icons/items/mat_tay_tam_1.png',
            'slot': 'None',
            'rarity': 'Purple',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 300,
        },
        {
            'id': 'mat_linh_chu_to',
            'name': 'Lĩnh Chu Tơ',
            'description': 'Nguyên liệu chế tạo chiến bào, trang phục cao cấp.',
            'iconPath': 'icons/items/mat_tay_tam_1.png',
            'slot': 'None',
            'rarity': 'Blue',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 150,
        },
        {
            'id': 'mat_da_gau',
            'name': 'Da Gấu',
            'description': 'Nguyên liệu chế tạo chiến bào, hộ giáp.',
            'iconPath': 'icons/items/mat_tay_tam_1.png',
            'slot': 'None',
            'rarity': 'Green',
            'reqLevel': 1,
            'buyPriceSilver': 0,
            'sellPriceSilver': 120,
        },
    ]
    for extra in ([] if RAW_DUMP else core_extra_items):
        if extra['id'] not in existing_by_id:
            existing_items.append(extra)
            existing_by_id[extra['id']] = extra
            existing_by_name[extra['name'].strip().lower()] = extra['id']

    shop_slots: dict[str, dict[str, Any]] = {}
    added_item_count = 0

    for sid in sorted(used_slot_ids):
        if sid <= 400:
            raw_t = t1[sid - 1] if sid - 1 < len(t1) else ''
            raw_u = u1_raw[sid - 1] if sid - 1 < len(u1_raw) else ''
            cln_u = u1[sid - 1] if sid - 1 < len(u1) else ''
        else:
            idx2 = sid - 401
            raw_t = t2[idx2] if idx2 < len(t2) else ''
            raw_u = u2_raw[idx2] if idx2 < len(u2_raw) else ''
            cln_u = u2[idx2] if idx2 < len(u2) else ''

        title = strip_wc3_colors(raw_t)
        if not title:
            continue
        clean_ut = strip_wc3_colors(cln_u)
        bb_ut = wc3_to_bbcode(raw_u) if raw_u else clean_ut
        req = parse_requirements(clean_ut)
        rarity = detect_rarity_from_raw(raw_t, raw_u, title)
        slot_type = detect_slot(title, clean_ut)
        mods, set_lines = parse_modifiers(clean_ut)
        action_kind, target_id = classify_slot_action(sid, title, clean_ut, req)
        icon_path = choose_icon_for_slot(sid, title, slot_type, action_kind)

        # Link or synthesize an ItemDefinition in items.json for buy_item / craft_upgrade slots
        output_item_id = ''
        output_item_id_type = 'no_exact_map_item_definition'
        if not RAW_DUMP and sid in EXISTING_POTION_ITEM_MAP:
            output_item_id = EXISTING_POTION_ITEM_MAP[sid]
            output_item_id_type = 'existing_game_content_id'
        elif action_kind in ('buy_item', 'craft_upgrade'):
            item_name = re.sub(r'^Mua\s+', '', title).strip()
            existing_id = existing_by_name.get(item_name.lower())
            if existing_id:
                output_item_id = existing_id
                output_item_id_type = existing_by_id[existing_id].get('sourceKind', 'existing_game_content_id')
            else:
                gen_id = f'orig_{sid}_{slugify(item_name)[:36]}'
                output_item_id = gen_id
                output_item_id_type = 'inferred_shop_slot_id'
                if gen_id not in existing_by_id:
                    sell_silver = max(50, req['priceGold'] * 25 + req['priceSilver'] // 4)
                    new_item: dict[str, Any] = {
                        'id': gen_id,
                        'name': item_name,
                        'description': '\n'.join(set_lines) if set_lines else '',
                        'iconPath': icon_path,
                        'slot': slot_type,
                        'rarity': rarity,
                        'reqLevel': req['reqLevel'],
                        'reqChuyenSinh': req['reqChuyenSinh'],
                        'maxSockets': 3 if slot_type in ('Weapon', 'Helm', 'Armor', 'Pants') and rarity in ('Purple', 'Gold', 'Platinum') else (2 if slot_type in ('Weapon', 'Helm', 'Armor', 'Pants') else 0),
                        'buyPriceSilver': req['priceSilver'],
                        'sellPriceSilver': sell_silver,
                        'baseModifiers': mods,
                        'sourceKind': 'inferred_shop_slot_id',
                        'sourceShopSlotId': sid,
                    }
                    existing_items.append(new_item)
                    existing_by_id[gen_id] = new_item
                    existing_by_name[item_name.lower()] = gen_id
                    added_item_count += 1

        # Resolve material names to itemIds where available
        resolved_mats = []
        for mat in req['reqMaterials']:
            m_id = existing_by_name.get(mat['name'].lower(), '')
            if RAW_DUMP and not m_id.startswith('map_item_'):
                m_id = ''
            resolved_mats.append({
                'name': mat['name'],
                'itemId': m_id,
                'itemIdType': 'map_item_catalog' if m_id.startswith('map_item_') else 'unresolved_in_map_item_catalog',
                'qty': mat['qty'],
            })

        if action_kind == 'teleport':
            bb_ut = xa_phu_free_tooltip(bb_ut)
        shop_slots[str(sid)] = {
            'id': sid,
            'title': title,
            'rarity': rarity,
            'iconPath': icon_path,
            'tooltipBbcode': bb_ut,
            'actionKind': action_kind,
            'targetId': target_id,
            'outputItemId': output_item_id,
            'outputItemIdType': output_item_id_type,
            'priceGold': req['priceGold'],
            'priceSilver': 0 if action_kind == 'teleport' else req['priceSilver'],  # Xa Phu miễn phí
            'pointType': req['pointType'],
            'pointCost': req['pointCost'],
            'reqLevel': req['reqLevel'],
            'reqChuyenSinh': req['reqChuyenSinh'],
            'reqEquipmentName': req['reqEquipmentName'],
            'reqMaterials': resolved_mats,
            'setBonusLines': set_lines,
        }

    # Fix pot_hp_1 name to match authentic "Kim Sáng Tán" while keeping ID pot_hp_1
    if 'pot_hp_1' in existing_by_id:
        existing_by_id['pot_hp_1']['name'] = 'Kim Sáng Tán'

    if not RAW_DUMP:
        ITEMS_PATH.write_text(json.dumps(existing_items, ensure_ascii=False, indent=2), encoding='utf-8')
    else:
        raw_shop_items = [it for it in existing_items if str(it.get('id', '')).startswith('orig_')]
        (ROOT / "data/raw/sandbox-dump/npc-shop-items-decoded.json").write_text(
            json.dumps(raw_shop_items, ensure_ascii=False, indent=2), encoding='utf-8'
        )

    catalog = {
        'menuOptions': menu_options,
        'optionGrids': option_grids,
        'sectOptionGrids': sect_option_grids,
        'shopSlots': shop_slots,
        'npcsByUnitId': npcs_by_unit,
    }
    OUT_CATALOG_PATH.write_text(json.dumps(catalog, ensure_ascii=False, indent=2), encoding='utf-8')

    suffix = f' Wrote {added_item_count} inferred shop items to raw dump.' if RAW_DUMP else f' Added {added_item_count} items to items.json (total {len(existing_items)}).'
    print(f'Extracted {len(menu_options)} menu options, {len(npcs_by_unit)} NPC unit mappings, '
          f'{len(option_grids)} option grids, {len(sect_option_grids)} sect grids, '
          f'{len(shop_slots)} shop slots.{suffix}')


if __name__ == '__main__':
    main()
