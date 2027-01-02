// Exact data mirrored from VungCachLy.Core (Unity 6) for the WebGL port.
// Unity left-handed (x, y, z) -> glTF / Three.js right-handed (-x, y, z).

export const ASSET_BASE =
  window.location.pathname.includes('/web/') || window.location.pathname.endsWith('/web')
    ? '../Assets/VungCachLy/'
    : './Assets/VungCachLy/';

export function u2g(ux, uy, uz) {
  return { x: -ux, y: uy, z: uz };
}

export const FLOOR_HEIGHTS = {
  F6: 16.404,
  F5: 13.35,
  F4: 10.30,
  F3: 7.25,
  F1: 0.0,
  B1: -3.396,
};

export const CHARACTER_SPECS = {
  thien: { name: 'Thiên', height: 1.77, eyeOffset: 1.65, crouchEyeOffset: 1.05, maxHp: 100, maxStamina: 100, walkSpeed: 2.8, sprintSpeed: 5.0, crouchSpeed: 1.65 },
  my: { name: 'Mỹ', height: 1.53, eyeOffset: 1.42, maxHp: 90, hearingBonus: 1.45 },
};

export const WEAPONS = {
  TayKhong: { id: 'TayKhong', name: 'Tay không', damage: 12, range: 1.6, noise: 2.5, maxDur: 999, stagger: 0.4, glb: null },
  DaoBep: { id: 'DaoBep', name: 'Dao bếp', damage: 34, range: 1.85, noise: 4.0, maxDur: 25, stagger: 0.65, glb: 'Art/Weapons/DaoBep.glb' },
  ChaoGang: { id: 'ChaoGang', name: 'Chảo gang', damage: 38, range: 1.95, noise: 9.0, maxDur: 40, stagger: 1.35, glb: 'Art/Weapons/ChaoGang.glb' },
  CayLauNha: { id: 'CayLauNha', name: 'Cây lau nhà inox', damage: 26, range: 2.35, noise: 6.0, maxDur: 30, stagger: 1.15, glb: 'Art/Weapons/CayLauNha.glb' },
  XaBeng: { id: 'XaBeng', name: 'Xà beng', damage: 44, range: 2.1, noise: 10.0, maxDur: 48, stagger: 1.45, glb: 'Art/Weapons/XaBeng.glb' },
  BinhPCCC: { id: 'BinhPCCC', name: 'Bình chữa cháy PCCC', damage: 48, range: 2.2, noise: 12.0, maxDur: 28, stagger: 1.8, glb: 'Art/Weapons/BinhPCCC.glb' },
};

export const ITEMS = {
  LonBia: { name: 'Lon bia rỗng', category: 'Mồi nhử', maxStack: 6, noise: 14 },
  HopSoCuu: { name: 'Hộp sơ cứu', category: 'Tiêu hao', maxStack: 3, heal: 45 },
  NuocUong: { name: 'Chai nước uống', category: 'Tiêu hao', maxStack: 4, stamina: 50 },
  DenPinDuPhong: { name: 'Đèn pin dự phòng', category: 'Chìa khóa', maxStack: 2 },
  ChiaKhoaXe0603: { name: 'Chìa khóa xe căn 0603', category: 'Chìa khóa', maxStack: 1 },
  ChiaKhoaKhoB1: { name: 'Chìa kho máy phát B1', category: 'Chìa khóa', maxStack: 1 },
  OngHutXang: { name: 'Ống hút xăng & Can 5L', category: 'Chìa khóa', maxStack: 1 },
  PinDuPhong: { name: 'Pin AA dự phòng (+55%)', category: 'Tiêu hao', maxStack: 3, battery: 55 },
  VaiSach: { name: 'Vải sạch', category: 'Nguyên liệu', maxStack: 8 },
  ConYTe: { name: 'Cồn y tế', category: 'Nguyên liệu', maxStack: 6 },
  BangKeo: { name: 'Băng keo điện', category: 'Nguyên liệu', maxStack: 6 },
  SatVun: { name: 'Sắt vụn / Kẹp thép', category: 'Nguyên liệu', maxStack: 8 },
  ChaiRong: { name: 'Chai thủy tinh rỗng', category: 'Nguyên liệu', maxStack: 6 },
  BangGac: { name: 'Băng gạc cầm máu', category: 'Tiêu hao', maxStack: 4, heal: 28 },
  ChaiThuyTinh: { name: 'Chai thủy tinh nhử (18 m)', category: 'Mồi nhử', maxStack: 4, noise: 18 },
  SuaVuKhi: { name: 'Bộ sửa vũ khí (+60%)', category: 'Tiêu hao', maxStack: 3 },
  PinGhep: { name: 'Pin ghép khẩn cấp (+40%)', category: 'Tiêu hao', maxStack: 3, battery: 40 },
};

export const RECIPES = [
  {
    id: 'BangGac',
    name: 'Băng gạc cầm máu',
    desc: 'Cầm chảy máu & hồi 28 HP',
    output: 'BangGac',
    ingredients: [
      { id: 'VaiSach', count: 1 },
      { id: 'ConYTe', count: 1 },
    ],
  },
  {
    id: 'ChaiThuyTinh',
    name: 'Chai mồi nhử thủy tinh',
    desc: 'Ném dụ tụi nhiễm bệnh (18 m)',
    output: 'ChaiThuyTinh',
    ingredients: [
      { id: 'ChaiRong', count: 1 },
      { id: 'VaiSach', count: 1 },
    ],
  },
  {
    id: 'SuaVuKhi',
    name: 'Bộ sửa vũ khí tạm',
    desc: 'Hồi 60% độ bền vũ khí cầm tay',
    output: 'SuaVuKhi',
    ingredients: [
      { id: 'BangKeo', count: 1 },
      { id: 'SatVun', count: 1 },
    ],
  },
  {
    id: 'PinGhep',
    name: 'Pin ghép khẩn cấp',
    desc: 'Sạc lại 40% pin đèn pin',
    output: 'PinGhep',
    ingredients: [
      { id: 'BangKeo', count: 1 },
      { id: 'ConYTe', count: 1 },
    ],
  },
];

export const INFECTED_PROFILES = {
  Walker: { name: 'Kẻ lang thang', maxHp: 80, speed: 1.0, chaseSpeed: 2.35, biteDmg: 18, vision: 9.5, bleed: 0.2, grab: 0.22 },
  Runner: { name: 'Kẻ chạy nhanh', maxHp: 60, speed: 1.35, chaseSpeed: 3.45, biteDmg: 14, vision: 11.0, bleed: 0.28, grab: 0.30 },
  WorkerBrute: { name: 'Công nhân khỏe', maxHp: 130, speed: 0.85, chaseSpeed: 2.05, biteDmg: 26, vision: 9.0, bleed: 0.32, grab: 0.35 },
  Stalker: { name: 'Kẻ rình bóng tối', maxHp: 75, speed: 1.15, chaseSpeed: 2.75, biteDmg: 20, vision: 12.8, bleed: 0.35, grab: 0.38 },
};

export const INFECTED_SPAWNS = [
  { id: 'z_f6', archetype: 'Walker', glb: 'Art/Characters/Zombie-Resident.glb', pos: u2g(-7.6, 16.404, 6.2), patrol: [u2g(-7.6, 16.404, 3.5), u2g(-7.6, 16.404, 10.5)], floor: 'F6' },
  { id: 'z_0405', archetype: 'Stalker', glb: 'Art/Characters/Zombie-Resident.glb', pos: u2g(-2.6, 10.30, 2.2), patrol: [u2g(-3.4, 10.30, 2.0), u2g(-1.8, 10.30, 2.8)], floor: 'F4' },
  { id: 'z_f3_horde', archetype: 'Runner', glb: 'Art/Characters/Zombie-Office.glb', pos: u2g(-6.4, 7.25, -3.4), patrol: [u2g(-7.2, 7.25, -3.2), u2g(-5.5, 7.25, -3.6)], floor: 'F3' },
  { id: 'z_f3_hall', archetype: 'WorkerBrute', glb: 'Art/Characters/Zombie-Worker.glb', pos: u2g(-7.6, 7.25, 5.2), patrol: [u2g(-7.6, 7.25, 2.0), u2g(-7.6, 7.25, 11.5)], floor: 'F3' },
  { id: 'z_b1_1', archetype: 'Walker', glb: 'Art/Characters/Zombie-Office.glb', pos: u2g(-2.0, -3.396, -1.8), patrol: [u2g(-4.5, -3.396, -1.8), u2g(3.0, -3.396, -1.8)], floor: 'B1' },
  { id: 'z_b1_2', archetype: 'WorkerBrute', glb: 'Art/Characters/Zombie-Worker.glb', pos: u2g(6.8, -3.396, -1.5), patrol: [u2g(6.8, -3.396, -4.5), u2g(10.0, -3.396, -1.5)], floor: 'B1' },
  { id: 'z_b1_3', archetype: 'Stalker', glb: 'Art/Characters/Zombie-Resident.glb', pos: u2g(-2.5, -3.396, 8.2), patrol: [u2g(-6.0, -3.396, 8.2), u2g(1.2, -3.396, 9.6)], floor: 'B1' },
  { id: 'z_b1_4', archetype: 'Runner', glb: 'Art/Characters/Zombie-Worker.glb', pos: u2g(9.4, -3.396, 4.0), patrol: [u2g(9.4, -3.396, 0.0), u2g(4.0, -3.396, 6.2)], floor: 'B1' },
];

export const INTERACTABLES = [
  // Apartment 0603 (Floor 6)
  { id: 'NewsPC', prompt: 'Xem tin tức trên PC / màn hình', pos: u2g(-4.70, 17.45, 16.46), radius: 2.0, floor: 'F6', label: 'PC' },
  { id: 'BalconyLook', prompt: 'Quan sát đường Nguyễn Việt Hồng', pos: u2g(0.7, 17.5, 20.0), radius: 2.0, floor: 'F6', label: 'Ban công' },
  { id: 'WaterTap', prompt: 'Hứng nước vòi bếp dự trữ', pos: u2g(-1.25, 17.35, 23.15), radius: 1.8, floor: 'F6', label: 'Vòi nước' },
  { id: 'Fridge', prompt: 'Kiểm tra tủ lạnh dự trữ', pos: u2g(-0.75, 17.4, 22.85), radius: 1.8, floor: 'F6', label: 'Tủ lạnh' },
  { id: 'PhotoFrame', prompt: 'Xem khung ảnh kỷ niệm Ninh Kiều', pos: u2g(-3.8, 17.5, 20.6), radius: 1.6, floor: 'F6' },
  { id: 'KeyPickup0603', prompt: 'Cầm Chìa khóa xe ô H08 (tủ đầu giường/bàn)', pos: u2g(-4.2, 17.35, 19.2), radius: 1.8, floor: 'F6' },
  { id: 'KnifePickup', prompt: 'Lấy Dao bếp (ít ồn 4 m)', pos: u2g(-2.0, 17.35, 22.9), radius: 1.8, floor: 'F6' },
  { id: 'CastIronPan', prompt: 'Lấy Chảo gang (choáng mạnh · ồn 9 m)', pos: u2g(-2.85, 17.35, 23.4), radius: 1.8, floor: 'F6' },
  { id: 'Lore_0603Notice', prompt: 'Đọc Thông báo BQL Hiên Nam', pos: u2g(-5.2, 17.4, 22.4), radius: 1.7, floor: 'F6' },
  { id: 'Apt0603Supplies', prompt: 'Gom vải sạch, cồn y tế & chai rỗng', pos: u2g(-1.8, 17.3, 23.5), radius: 1.8, floor: 'F6' },
  { id: 'Peephole0603', prompt: 'Soi mắt thần cửa chính', pos: u2g(-6.35, 17.75, 21.25), radius: 1.8, floor: 'F6' },
  { id: 'Door0603Exit', prompt: 'Mở cửa chính 0603 ra hành lang Tầng 6', pos: u2g(-6.5, 17.5, 21.25), radius: 1.9, floor: 'F6', isDoor: true },

  // Floor 6 Hallway & Stair Transition
  { id: 'Door0601Note', prompt: 'Đọc giấy dán cửa căn 0601', pos: u2g(-7.2, 17.5, 12.2), radius: 1.8, floor: 'F6' },
  { id: 'Lore_0601Msg', prompt: 'Nhặt giấy nhắn cửa 0601', pos: u2g(-7.6, 17.4, 11.4), radius: 1.7, floor: 'F6' },
  { id: 'HallwaySuitcase', prompt: 'Kiểm tra vali bỏ lại sảnh thang máy', pos: u2g(-6.8, 17.0, 7.6), radius: 1.9, floor: 'F6' },
  { id: 'GoToFloor5', prompt: 'Xuống Thang bộ A → Tầng 5', pos: u2g(-5.2, 17.3, -1.65), radius: 2.3, floor: 'F6', isTransition: true },

  // Floor 5 Stairwell (Blackout + Spare Fuse Puzzle)
  { id: 'Floor5SpareFuse', prompt: 'Tìm Cầu chì 30A & Sổ trực bảo vệ T5', pos: u2g(-7.8, 14.0, -4.4), radius: 2.2, floor: 'F5' },
  { id: 'Floor5Breaker', prompt: 'Tủ điện tầng 5 / Lắp cầu chì 30A', pos: u2g(-6.2, 14.0, -1.8), radius: 2.2, floor: 'F5' },
  { id: 'GoToFloor4', prompt: 'Xuống Thang bộ A → Tầng 4 (Căn 0405)', pos: u2g(-4.8, 14.0, -0.5), radius: 2.3, floor: 'F5', isTransition: true },
  { id: 'BackToFloor6', prompt: 'Lên Thang bộ A → Tầng 6', pos: u2g(-5.2, 14.0, -3.5), radius: 2.1, floor: 'F5', isTransition: true },

  // Floor 4 Room 0405
  { id: 'Mop0405', prompt: 'Nhặt Cây lau nhà inox (tầm xa 2.3 m)', pos: u2g(-0.8, 11.0, 1.4), radius: 2.0, floor: 'F4' },
  { id: 'Medkit0405', prompt: 'Nhặt Hộp sơ cứu & Nước suối trên bàn 0405', pos: u2g(0.5, 11.1, 2.2), radius: 2.0, floor: 'F4' },
  { id: 'Lore_0405Diary', prompt: 'Đọc ghi chú nạn nhân căn 0405', pos: u2g(-2.1, 11.0, 2.6), radius: 1.9, floor: 'F4' },
  { id: 'GoToFloor3', prompt: 'Xuống Thang bộ A → Tầng 3', pos: u2g(-4.9, 11.0, -1.6), radius: 2.3, floor: 'F4', isTransition: true },

  // Floor 3 Flooded Detour -> Stair B
  { id: 'Floor3Barricade', prompt: 'Kiểm tra rào chắn Thang A (ngập tụi nhiễm bệnh)', pos: u2g(-6.2, 7.9, -1.6), radius: 2.5, floor: 'F3' },
  { id: 'Lore_F3Order', prompt: 'Đọc biên bản chốt chặn Tầng 3', pos: u2g(-8.2, 7.8, 1.8), radius: 2.0, floor: 'F3' },
  { id: 'Floor3FireCabinet', prompt: 'Mở tủ PCCC tầng 3 lấy Bình chữa cháy', pos: u2g(-9.4, 8.0, 5.2), radius: 2.1, holdSeconds: 0.8, floor: 'F3' },
  { id: 'F3MaintenanceKit', prompt: 'Lục thùng đồ bảo trì T3 (băng keo & sắt vụn)', pos: u2g(-10.8, 7.7, 8.2), radius: 2.1, floor: 'F3' },
  { id: 'StairBDoor03', prompt: 'Mở chốt cửa Thang bộ B (vòng tránh Tầng 3)', pos: u2g(-12.6, 7.9, 12.0), radius: 2.4, holdSeconds: 1.4, floor: 'F3' },
  { id: 'GoToFloor1', prompt: 'Xuống Thang bộ B → Sảnh Tầng 1', pos: u2g(-12.8, 7.9, 14.2), radius: 2.3, floor: 'F3', isTransition: true },

  // Floor 1 Lobby -> Basement B1
  { id: 'Floor1LobbyOverrun', prompt: 'Quan sát đại sảnh tầng 1 qua cửa kính', pos: u2g(-7.5, 1.4, 3.5), radius: 2.4, floor: 'F1' },
  { id: 'B1_StairEntry', prompt: 'Mở cửa thép xuống Hầm đỗ xe B1', pos: u2g(-7.6, 1.4, -1.2), radius: 2.4, holdSeconds: 0.8, floor: 'F1', isTransition: true },

  // Basement B1
  { id: 'HeroBikeH08', prompt: 'Kiểm tra / đổ xăng xe máy ô H08', pos: u2g(3.2, -2.5, 2.5), radius: 2.5, holdSeconds: 1.5, floor: 'B1' },
  { id: 'GeneratorDoorB1', prompt: 'Mở / cạy cửa phòng máy phát B1', pos: u2g(-8.8, -2.3, 7.3), radius: 2.3, holdSeconds: 2.0, floor: 'B1' },
  { id: 'SiphonKit', prompt: 'Nhặt Ống hút xăng & Can nhựa 5L trên kệ', pos: u2g(-10.5, -2.5, 9.4), radius: 2.3, floor: 'B1' },
  { id: 'Lore_B1Card', prompt: 'Nhặt Thẻ bảo trì Hầm B1', pos: u2g(-9.8, -2.5, 8.6), radius: 2.1, floor: 'B1' },
  { id: 'B1ToolBench', prompt: 'Nhặt băng keo, sắt vụn & chai rỗng B1', pos: u2g(-11.2, -2.5, 6.4), radius: 2.2, floor: 'B1' },
  { id: 'SiphonBike1', prompt: 'Hút xăng xe máy đỏ (3.2s)', pos: u2g(8.5, -2.5, -3.2), radius: 2.4, holdSeconds: 3.2, floor: 'B1' },
  { id: 'SiphonBike2', prompt: 'Hút xăng xe máy trắng (3.2s)', pos: u2g(-1.2, -2.5, 10.0), radius: 2.4, holdSeconds: 3.2, floor: 'B1' },
  { id: 'MotorbikeAlarm', prompt: 'Kích hoạt còi chống trộm H07 (22 m)', pos: u2g(-4.5, -2.5, 6.2), radius: 2.3, floor: 'B1' },
  { id: 'BasementExitRamp', prompt: 'Chạy lên dốc thoát Hầm B1!', pos: u2g(15.2, -2.5, -5.8), radius: 3.2, floor: 'B1' },
];

export const FLOOR_SPAWNS = {
  F6: { pos: u2g(-4.95, 16.404, 20.52), yaw: Math.PI * 0.72 },
  F6_HALL: { pos: u2g(-7.45, 16.404, 20.6), yaw: Math.PI },
  F5: { pos: u2g(-5.6, 13.35, -3.2), yaw: Math.PI * 0.15 },
  F4: { pos: u2g(-1.8, 10.30, -0.5), yaw: Math.PI * 0.05 },
  F3: { pos: u2g(-6.8, 7.25, 0.2), yaw: Math.PI * 0.9 },
  F1: { pos: u2g(-7.5, 0.0, 1.5), yaw: 0 },
  B1: { pos: u2g(-11.4, -3.396, -4.6), yaw: Math.PI * 0.35 },
};

export const LORE_ENTRIES = {
  lore_f5_log: 'Sổ trực bảo vệ T5: Cúp điện khẩn do quá tải lúc 21:40 — cầu chì 30A dự phòng cất ở hốc bảo trì.',
  lore_0603_notice: 'Thông báo BQL Hiên Nam: Tạm phong tỏa sảnh tầng 1 & thang máy từ 18:00 — cư dân tự di tản bằng thang bộ.',
  lore_0601_msg: 'Giấy nhắn cửa 0601: "Nhà đi thang B từ chiều, ai ở lại đừng đập cửa ồn kẻo kéo tụi nhiễm bệnh lên."',
  lore_0405_diary: 'Ghi chú nạn nhân 0405: "Đừng đụng vết cắn sâu. Sảnh chính tầng 1 đầy người mất kiểm soát — chạy xuống Hầm B1!"',
  lore_f3_order: 'Biên bản chốt chặn T3: Tổ bảo vệ kéo bàn ghế chặn Thang A tầng 3 vì dưới tầng 2 tụi nhiễm bệnh đông quá.',
  lore_b1_card: 'Thẻ bảo trì Hầm B1: Dốc thoát hướng Đông nối thẳng ra đường Nguyễn Việt Hồng; phòng máy phát có can 5L & ống hút.',
};

export const ORDER_LABELS = ['Đi sát', 'Nấp im lặng', 'Yểm trợ'];
