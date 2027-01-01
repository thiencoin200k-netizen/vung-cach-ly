using System;
using System.Collections.Generic;

namespace VungCachLy.Core
{
    public enum VCLItemCategory
    {
        Weapon,
        Consumable,
        Distraction,
        KeyItem
    }

    public enum VCLWeaponId
    {
        TayKhong,
        DaoBep,
        ChaoGang,
        CayLauNha,
        XaBeng,
        BinhPCCC
    }

    public enum VCLItemId
    {
        LonBia,
        HopSoCuu,
        NuocUong,
        DenPinDuPhong,
        ChiaKhoaXe0603,
        BanDoDonBoTay,
        CanXangRong,
        CanXangDay,
        ChiaKhoaKhoB1,
        OngHutXang,
        PinDuPhong,
        VaiSach,
        ConYTe,
        BangKeo,
        SatVun,
        ChaiRong,
        BangGac,
        ChaiThuyTinh,
        SuaVuKhi,
        PinGhep
    }

    public enum VCLFirearmId
    {
        Pistol9mm,
        Shotgun12G
    }

    public sealed class VCLFirearmSpec
    {
        public const bool ChapterOneFirearmsEnabled = false;

        public VCLFirearmId Id { get; }
        public string DisplayName { get; }
        public float Damage { get; }
        public float Stagger { get; }
        public float Knockback { get; }
        public float Range { get; }
        public float NoiseRadius { get; }
        public int MagazineSize { get; }
        public float ReloadSeconds { get; }
        public float FireCooldownSeconds { get; }
        public string AmmoItemKey { get; }
        public bool IsEnabledInChapterOne { get; }

        public VCLFirearmSpec(
            VCLFirearmId id,
            string displayName,
            float damage,
            float stagger,
            float knockback,
            float range,
            float noiseRadius,
            int magazineSize,
            float reloadSeconds,
            float fireCooldownSeconds,
            string ammoItemKey,
            bool isEnabledInChapterOne = false)
        {
            Id = id;
            DisplayName = displayName;
            Damage = damage;
            Stagger = stagger;
            Knockback = knockback;
            Range = range;
            NoiseRadius = noiseRadius;
            MagazineSize = magazineSize;
            ReloadSeconds = reloadSeconds;
            FireCooldownSeconds = fireCooldownSeconds;
            AmmoItemKey = ammoItemKey;
            IsEnabledInChapterOne = isEnabledInChapterOne;
        }
    }

    public sealed class VCLWeaponSpec
    {
        public VCLWeaponId Id { get; }
        public string DisplayName { get; }
        public float Damage { get; }
        public float Stagger { get; }
        public float Knockback { get; }
        public float Range { get; }
        public float StaminaCost { get; }
        public float SwingSeconds { get; }
        public float NoiseRadius { get; }
        public int MaxDurability { get; }
        public bool IsUnbreakable => MaxDurability <= 0;

        public VCLWeaponSpec(
            VCLWeaponId id,
            string displayName,
            float damage,
            float stagger,
            float knockback,
            float range,
            float staminaCost,
            float swingSeconds,
            float noiseRadius,
            int maxDurability)
        {
            Id = id;
            DisplayName = displayName;
            Damage = damage;
            Stagger = stagger;
            Knockback = knockback;
            Range = range;
            StaminaCost = staminaCost;
            SwingSeconds = swingSeconds;
            NoiseRadius = noiseRadius;
            MaxDurability = maxDurability;
        }
    }

    public sealed class VCLItemSpec
    {
        public VCLItemId Id { get; }
        public string DisplayName { get; }
        public VCLItemCategory Category { get; }
        public float HealAmount { get; }
        public float StaminaRestore { get; }
        public float NoiseRadius { get; }
        public int MaxStack { get; }

        public VCLItemSpec(
            VCLItemId id,
            string displayName,
            VCLItemCategory category,
            float healAmount = 0f,
            float staminaRestore = 0f,
            float noiseRadius = 0f,
            int maxStack = 1)
        {
            Id = id;
            DisplayName = displayName;
            Category = category;
            HealAmount = healAmount;
            StaminaRestore = staminaRestore;
            NoiseRadius = noiseRadius;
            MaxStack = maxStack;
        }
    }

    /// <summary>
    /// Authentic Vietnamese Chapter 1 melee weapons, distractions, consumables, and key items (no early firearms).
    /// </summary>
    public static class VCLWeaponCatalog
    {
        public static readonly Dictionary<VCLWeaponId, VCLWeaponSpec> Weapons = new Dictionary<VCLWeaponId, VCLWeaponSpec>
        {
            [VCLWeaponId.TayKhong] = new VCLWeaponSpec(VCLWeaponId.TayKhong, "Tay không (Đẩy ngã)", 8f, 38f, 3.2f, 1.35f, 10f, 0.55f, 3.5f, 0),
            [VCLWeaponId.DaoBep] = new VCLWeaponSpec(VCLWeaponId.DaoBep, "Dao bếp", 28f, 18f, 1.4f, 1.45f, 12f, 0.42f, 4.0f, 25),
            [VCLWeaponId.ChaoGang] = new VCLWeaponSpec(VCLWeaponId.ChaoGang, "Chảo gang", 36f, 65f, 3.8f, 1.50f, 18f, 0.72f, 9.0f, 40),
            [VCLWeaponId.CayLauNha] = new VCLWeaponSpec(VCLWeaponId.CayLauNha, "Cây lau nhà", 20f, 42f, 3.5f, 2.05f, 14f, 0.62f, 5.5f, 18),
            [VCLWeaponId.XaBeng] = new VCLWeaponSpec(VCLWeaponId.XaBeng, "Xà beng", 48f, 70f, 4.0f, 1.65f, 22f, 0.80f, 10.5f, 60),
            [VCLWeaponId.BinhPCCC] = new VCLWeaponSpec(VCLWeaponId.BinhPCCC, "Bình PCCC", 42f, 88f, 5.2f, 1.55f, 26f, 0.90f, 12.0f, 30),
        };

        public static readonly Dictionary<VCLItemId, VCLItemSpec> Items = new Dictionary<VCLItemId, VCLItemSpec>
        {
            [VCLItemId.LonBia] = new VCLItemSpec(VCLItemId.LonBia, "Lon bia rỗng (Đánh lạc hướng)", VCLItemCategory.Distraction, noiseRadius: 14f, maxStack: 6),
            [VCLItemId.HopSoCuu] = new VCLItemSpec(VCLItemId.HopSoCuu, "Hộp sơ cứu", VCLItemCategory.Consumable, healAmount: 45f, maxStack: 3),
            [VCLItemId.NuocUong] = new VCLItemSpec(VCLItemId.NuocUong, "Chai nước uống", VCLItemCategory.Consumable, staminaRestore: 50f, maxStack: 4),
            [VCLItemId.DenPinDuPhong] = new VCLItemSpec(VCLItemId.DenPinDuPhong, "Đèn pin dự phòng", VCLItemCategory.KeyItem, maxStack: 2),
            [VCLItemId.ChiaKhoaXe0603] = new VCLItemSpec(VCLItemId.ChiaKhoaXe0603, "Chìa khóa xe căn 0603", VCLItemCategory.KeyItem, maxStack: 1),
            [VCLItemId.BanDoDonBoTay] = new VCLItemSpec(VCLItemId.BanDoDonBoTay, "Bản đồ tới Đồn Bờ Tây", VCLItemCategory.KeyItem, maxStack: 1),
            [VCLItemId.CanXangRong] = new VCLItemSpec(VCLItemId.CanXangRong, "Can nhựa rỗng 5L", VCLItemCategory.KeyItem, maxStack: 1),
            [VCLItemId.CanXangDay] = new VCLItemSpec(VCLItemId.CanXangDay, "Can xăng đầy 5L", VCLItemCategory.KeyItem, maxStack: 1),
            [VCLItemId.ChiaKhoaKhoB1] = new VCLItemSpec(VCLItemId.ChiaKhoaKhoB1, "Chìa kho máy phát B1 (Cô Sáu)", VCLItemCategory.KeyItem, maxStack: 1),
            [VCLItemId.OngHutXang] = new VCLItemSpec(VCLItemId.OngHutXang, "Ống hút xăng", VCLItemCategory.KeyItem, maxStack: 1),
            [VCLItemId.PinDuPhong] = new VCLItemSpec(VCLItemId.PinDuPhong, "Pin AA dự phòng (+55%)", VCLItemCategory.Consumable, maxStack: 3),
            [VCLItemId.VaiSach] = new VCLItemSpec(VCLItemId.VaiSach, "Vải sạch (Nguyên liệu)", VCLItemCategory.KeyItem, maxStack: 8),
            [VCLItemId.ConYTe] = new VCLItemSpec(VCLItemId.ConYTe, "Cồn y tế (Nguyên liệu)", VCLItemCategory.KeyItem, maxStack: 6),
            [VCLItemId.BangKeo] = new VCLItemSpec(VCLItemId.BangKeo, "Băng keo điện (Nguyên liệu)", VCLItemCategory.KeyItem, maxStack: 6),
            [VCLItemId.SatVun] = new VCLItemSpec(VCLItemId.SatVun, "Sắt vụn / Kẹp thép (Nguyên liệu)", VCLItemCategory.KeyItem, maxStack: 8),
            [VCLItemId.ChaiRong] = new VCLItemSpec(VCLItemId.ChaiRong, "Chai thủy tinh rỗng (Nguyên liệu)", VCLItemCategory.KeyItem, maxStack: 6),
            [VCLItemId.BangGac] = new VCLItemSpec(VCLItemId.BangGac, "Băng gạc cầm máu (+28 HP)", VCLItemCategory.Consumable, healAmount: 28f, maxStack: 4),
            [VCLItemId.ChaiThuyTinh] = new VCLItemSpec(VCLItemId.ChaiThuyTinh, "Chai thủy tinh (Ném đánh lạc hướng 18 m)", VCLItemCategory.Distraction, noiseRadius: 18f, maxStack: 4),
            [VCLItemId.SuaVuKhi] = new VCLItemSpec(VCLItemId.SuaVuKhi, "Bộ sửa vũ khí (+60% độ bền)", VCLItemCategory.Consumable, maxStack: 3),
            [VCLItemId.PinGhep] = new VCLItemSpec(VCLItemId.PinGhep, "Pin ghép khẩn cấp (+40%)", VCLItemCategory.Consumable, maxStack: 3),
        };

        public static readonly Dictionary<VCLFirearmId, VCLFirearmSpec> Firearms = new Dictionary<VCLFirearmId, VCLFirearmSpec>
        {
            [VCLFirearmId.Pistol9mm] = new VCLFirearmSpec(
                VCLFirearmId.Pistol9mm, "Súng ngắn 9mm (Chương sau)",
                damage: 58f, stagger: 55f, knockback: 2.8f, range: 28f, noiseRadius: 34f,
                magazineSize: 12, reloadSeconds: 1.9f, fireCooldownSeconds: 0.28f,
                ammoItemKey: "Ammo9mm", isEnabledInChapterOne: false),
            [VCLFirearmId.Shotgun12G] = new VCLFirearmSpec(
                VCLFirearmId.Shotgun12G, "Súng săn 12G (Chương sau)",
                damage: 110f, stagger: 95f, knockback: 6.0f, range: 14f, noiseRadius: 48f,
                magazineSize: 5, reloadSeconds: 2.8f, fireCooldownSeconds: 0.95f,
                ammoItemKey: "Ammo12G", isEnabledInChapterOne: false),
        };

        public static VCLWeaponSpec GetWeapon(VCLWeaponId id) => Weapons[id];
        public static VCLItemSpec GetItem(VCLItemId id) => Items[id];

        public static bool TryGetFirearm(VCLFirearmId id, bool allowChapterOneDisabled, out VCLFirearmSpec spec)
        {
            spec = null;
            if (!Firearms.TryGetValue(id, out var found)) return false;
            if (!allowChapterOneDisabled && !found.IsEnabledInChapterOne) return false;
            spec = found;
            return true;
        }
    }

    public sealed class VCLInventoryState
    {
        public const int MaxLoadoutConsumables = 3;
        public VCLWeaponId EquippedWeapon { get; private set; } = VCLWeaponId.TayKhong;
        readonly Dictionary<VCLWeaponId, int> weaponDurability = new Dictionary<VCLWeaponId, int>();
        readonly Dictionary<VCLItemId, int> itemCounts = new Dictionary<VCLItemId, int>();

        public VCLInventoryState()
        {
            weaponDurability[VCLWeaponId.TayKhong] = 0;
        }

        public bool HasWeapon(VCLWeaponId id) => id == VCLWeaponId.TayKhong || weaponDurability.ContainsKey(id);
        public bool HasPrimaryWeapon => EquippedWeapon != VCLWeaponId.TayKhong || weaponDurability.Count > 1;
        public int GetDurability(VCLWeaponId id) => weaponDurability.TryGetValue(id, out var d) ? d : 0;
        public int GetItemCount(VCLItemId id) => itemCounts.TryGetValue(id, out var c) ? c : 0;
        public bool HasItem(VCLItemId id) => GetItemCount(id) > 0;

        public int ConsumableCount()
        {
            int total = 0;
            foreach (var kv in itemCounts)
            {
                if (VCLWeaponCatalog.GetItem(kv.Key).Category == VCLItemCategory.Consumable)
                    total += kv.Value;
            }
            return total;
        }

        public bool TryAddLoadoutConsumable(VCLItemId id)
        {
            var spec = VCLWeaponCatalog.GetItem(id);
            if (spec.Category != VCLItemCategory.Consumable) return AddItem(id, 1);
            if (ConsumableCount() >= MaxLoadoutConsumables) return false;
            return AddItem(id, 1);
        }

        public void SwapPrimaryWeapon(VCLWeaponId id)
        {
            if (id == VCLWeaponId.TayKhong) return;
            var toRemove = new List<VCLWeaponId>();
            foreach (var k in weaponDurability.Keys)
            {
                if (k != VCLWeaponId.TayKhong && k != id) toRemove.Add(k);
            }
            foreach (var k in toRemove) weaponDurability.Remove(k);
            AddWeapon(id, true);
        }

        public void AddWeapon(VCLWeaponId id, bool equipNow = true)
        {
            if (id == VCLWeaponId.TayKhong) return;
            var spec = VCLWeaponCatalog.GetWeapon(id);
            weaponDurability[id] = spec.MaxDurability;
            if (equipNow) EquippedWeapon = id;
        }

        public bool Equip(VCLWeaponId id)
        {
            if (!HasWeapon(id)) return false;
            EquippedWeapon = id;
            return true;
        }

        public bool AddItem(VCLItemId id, int amount = 1)
        {
            if (amount <= 0) return false;
            var spec = VCLWeaponCatalog.GetItem(id);
            int cur = GetItemCount(id);
            itemCounts[id] = Math.Min(spec.MaxStack, cur + amount);
            return itemCounts[id] > cur;
        }

        public bool ConsumeItem(VCLItemId id, int amount = 1)
        {
            int cur = GetItemCount(id);
            if (amount <= 0 || cur < amount) return false;
            int next = cur - amount;
            if (next <= 0) itemCounts.Remove(id);
            else itemCounts[id] = next;
            return true;
        }

        /// <summary>
        /// Decrements durability of equipped weapon after a successful hit.
        /// Returns true if the weapon broke and automatically fell back to TayKhong.
        /// </summary>
        public bool ConsumeWeaponDurability(int cost = 1)
        {
            var id = EquippedWeapon;
            var spec = VCLWeaponCatalog.GetWeapon(id);
            if (spec.IsUnbreakable || cost <= 0) return false;
            int next = GetDurability(id) - cost;
            if (next <= 0)
            {
                weaponDurability.Remove(id);
                EquippedWeapon = VCLWeaponId.TayKhong;
                return true;
            }
            weaponDurability[id] = next;
            return false;
        }

        public bool UseHealing(ref float hp, float maxHp)
        {
            if (hp >= maxHp || !ConsumeItem(VCLItemId.HopSoCuu, 1)) return false;
            hp = Math.Min(maxHp, hp + VCLWeaponCatalog.GetItem(VCLItemId.HopSoCuu).HealAmount);
            return true;
        }

        public bool UseWater(ref float stamina, float maxStamina)
        {
            if (stamina >= maxStamina || !ConsumeItem(VCLItemId.NuocUong, 1)) return false;
            stamina = Math.Min(maxStamina, stamina + VCLWeaponCatalog.GetItem(VCLItemId.NuocUong).StaminaRestore);
            return true;
        }

        public const float DefaultBatteryRestore = 0.55f;

        public bool UseBattery(ref float battery, float restore = DefaultBatteryRestore)
        {
            if (float.IsNaN(battery) || float.IsInfinity(battery)) return false;
            if (float.IsNaN(restore) || float.IsInfinity(restore) || restore <= 0f) return false;
            if (battery >= 1f) return false;
            bool consumed = ConsumeItem(VCLItemId.PinDuPhong, 1) || ConsumeItem(VCLItemId.DenPinDuPhong, 1);
            float actualRestore = restore;
            if (!consumed)
            {
                if (ConsumeItem(VCLItemId.PinGhep, 1)) actualRestore = 0.40f;
                else return false;
            }
            float baseVal = Math.Max(0f, battery);
            battery = Math.Max(0f, Math.Min(1f, baseVal + actualRestore));
            return true;
        }

        public bool UseBandage(ref float hp, float maxHp, ref bool isBleeding)
        {
            if (!isBleeding && hp >= maxHp) return false;
            if (!ConsumeItem(VCLItemId.BangGac, 1)) return false;
            isBleeding = false;
            hp = Math.Min(maxHp, hp + VCLWeaponCatalog.GetItem(VCLItemId.BangGac).HealAmount);
            return true;
        }

        public bool RepairEquippedWeapon(float restoreRatio = 0.60f)
        {
            if (float.IsNaN(restoreRatio) || float.IsInfinity(restoreRatio) || restoreRatio <= 0f) return false;
            var id = EquippedWeapon;
            var spec = VCLWeaponCatalog.GetWeapon(id);
            if (spec.IsUnbreakable) return false;
            int cur = GetDurability(id);
            if (cur >= spec.MaxDurability) return false;
            if (!ConsumeItem(VCLItemId.SuaVuKhi, 1)) return false;
            int add = Math.Max(1, (int)Math.Ceiling(spec.MaxDurability * restoreRatio));
            weaponDurability[id] = Math.Min(spec.MaxDurability, cur + add);
            return true;
        }

        public Dictionary<VCLWeaponId, int> SnapshotWeaponDurabilities()
        {
            return new Dictionary<VCLWeaponId, int>(weaponDurability);
        }

        public Dictionary<VCLItemId, int> SnapshotItemCounts()
        {
            return new Dictionary<VCLItemId, int>(itemCounts);
        }

        public void RestoreSnapshot(
            VCLWeaponId equipped,
            Dictionary<VCLWeaponId, int> durabilities,
            Dictionary<VCLItemId, int> items)
        {
            weaponDurability.Clear();
            itemCounts.Clear();
            weaponDurability[VCLWeaponId.TayKhong] = 0;

            if (durabilities != null)
            {
                foreach (var kv in durabilities)
                {
                    if (kv.Key == VCLWeaponId.TayKhong) continue;
                    if (!VCLWeaponCatalog.Weapons.TryGetValue(kv.Key, out var spec)) continue;
                    if (spec.IsUnbreakable)
                    {
                        weaponDurability[kv.Key] = 0;
                    }
                    else if (kv.Value > 0)
                    {
                        weaponDurability[kv.Key] = Math.Max(1, Math.Min(spec.MaxDurability, kv.Value));
                    }
                }
            }

            if (items != null)
            {
                foreach (var kv in items)
                {
                    if (!VCLWeaponCatalog.Items.TryGetValue(kv.Key, out var spec)) continue;
                    if (kv.Value > 0)
                    {
                        itemCounts[kv.Key] = Math.Max(1, Math.Min(spec.MaxStack, kv.Value));
                    }
                }
            }

            EquippedWeapon = HasWeapon(equipped) ? equipped : VCLWeaponId.TayKhong;
        }

        public List<VCLWeaponId> OwnedWeapons() => new List<VCLWeaponId>(weaponDurability.Keys);
    }
}
