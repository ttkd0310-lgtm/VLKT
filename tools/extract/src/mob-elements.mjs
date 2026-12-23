/**
 * Ngũ hành của quái / boss theo map gốc.
 * z8E / zqE: hệ của một unit là ability hệ nó đang mang (GH[1..6]); không mang ability nào thì là Vô hệ.
 * Ability đó có sẵn trong object data của unit, hoặc được gắn ngẫu nhiên Kim..Thổ lúc sinh ra (UnitAddAbility(u, GH[GetRandomInt(1,5)])).
 */
const ABILITY_ELEMENTS = [
  ['GAP7', 'Kim'], ['ADAf', 'Moc'], ['CrOj', 'Thuy'], ['M94y', 'Hoa'], ['PctP', 'Tho'], ['ZNqk', 'AmHe'],
];

/** Unit không có hệ sẵn, map gốc gắn ngẫu nhiên một trong năm hành lúc sinh. Khoá = hàm JASS sinh ra nó. */
const RANDOM_ELEMENT_UNITS = {
  pelr: ['n0CO'],
  zXS: ['n0E1', 'n0E2', 'n0E3', 'n0E4', 'n0DY', 'n0DZ', 'n0E0'],
  // Lương Sơn Bạc: rfmo7, lu1l1, zXK và ll4o (qua zXX).
  luongSonBac: ['n07W', 'n07X', 'n0BV', 'n07Y', 'n07Z', 'n080', 'n0BW', 'n081', 'n08V', 'n0BX', 'n0BY', 'n0BZ'],
  // Sát Thủ Đường: quái zXa, boss mwvm9.
  satThuDuong: ['n06X', 'n06Y', 'n06Z', 'n06U', 'n06V', 'n06W'],
  // Tàng Kiếm: Ngũ Hành Thủ Vệ mang hệ của kiếm vừa rút (SLW, thứ tự ngẫu nhiên), Hạo Hãn Kiếm Tôn (rca0).
  tangKiem: ['n05Q', 'n0FF'],
  zKg: ['n0BG'],
  zKK: ['n06F'],
  zKr: ['n0F3'],
  zKZ: ['n075'],
};
const RANDOM_IDS = new Set(Object.values(RANDOM_ELEMENT_UNITS).flat());

/** @returns {{element: string, randomElement: boolean}} */
export function mobElement(unitId, abilities = []) {
  const element = ABILITY_ELEMENTS.find(([ability]) => abilities.includes(ability))?.[1] ?? 'VoHe';
  return { element, randomElement: element === 'VoHe' && RANDOM_IDS.has(unitId) };
}
