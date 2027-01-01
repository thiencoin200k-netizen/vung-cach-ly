using System;
using System.Collections.Generic;

namespace VungCachLy.Core
{
    public enum VCLCraftRecipeId
    {
        BangGac,
        ChaiThuyTinh,
        SuaVuKhi,
        PinGhep
    }

    public readonly struct VCLCraftIngredient
    {
        public readonly VCLItemId ItemId;
        public readonly int Count;

        public VCLCraftIngredient(VCLItemId itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }
    }

    public sealed class VCLCraftRecipe
    {
        public VCLCraftRecipeId Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public VCLItemId OutputItem { get; }
        public int OutputCount { get; }
        public IReadOnlyList<VCLCraftIngredient> Ingredients { get; }

        public VCLCraftRecipe(
            VCLCraftRecipeId id,
            string displayName,
            string description,
            VCLItemId outputItem,
            int outputCount,
            params VCLCraftIngredient[] ingredients)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            OutputItem = outputItem;
            OutputCount = outputCount;
            Ingredients = ingredients;
        }
    }

    /// <summary>
    /// Pure C# 9 survival crafting recipes for Chapter 1 (Apartment 0603 -> Basement B1).
    /// All labels are Vietnamese and compatible with solo and co-op inventory state.
    /// </summary>
    public static class VCLCraftingSystem
    {
        public static readonly IReadOnlyList<VCLCraftRecipe> Recipes = new List<VCLCraftRecipe>
        {
            new VCLCraftRecipe(
                VCLCraftRecipeId.BangGac,
                "Băng gạc cầm máu",
                "1 Vải sạch + 1 Cồn y tế → Cầm chảy máu & hồi 28 HP",
                VCLItemId.BangGac, 1,
                new VCLCraftIngredient(VCLItemId.VaiSach, 1),
                new VCLCraftIngredient(VCLItemId.ConYTe, 1)),
            new VCLCraftRecipe(
                VCLCraftRecipeId.ChaiThuyTinh,
                "Chai mồi nhử thủy tinh",
                "1 Chai rỗng + 1 Vải sạch → Ném dụ tụi nhiễm bệnh (18 m)",
                VCLItemId.ChaiThuyTinh, 1,
                new VCLCraftIngredient(VCLItemId.ChaiRong, 1),
                new VCLCraftIngredient(VCLItemId.VaiSach, 1)),
            new VCLCraftRecipe(
                VCLCraftRecipeId.SuaVuKhi,
                "Bộ sửa vũ khí tạm",
                "1 Băng keo + 1 Sắt vụn → Hồi 60% độ bền vũ khí cầm tay",
                VCLItemId.SuaVuKhi, 1,
                new VCLCraftIngredient(VCLItemId.BangKeo, 1),
                new VCLCraftIngredient(VCLItemId.SatVun, 1)),
            new VCLCraftRecipe(
                VCLCraftRecipeId.PinGhep,
                "Pin ghép khẩn cấp",
                "1 Băng keo + 1 Cồn y tế → Sạc lại 40% pin đèn pin",
                VCLItemId.PinGhep, 1,
                new VCLCraftIngredient(VCLItemId.BangKeo, 1),
                new VCLCraftIngredient(VCLItemId.ConYTe, 1)),
        };

        public static VCLCraftRecipe GetRecipe(VCLCraftRecipeId id)
        {
            for (int i = 0; i < Recipes.Count; i++)
            {
                if (Recipes[i].Id == id) return Recipes[i];
            }
            return null;
        }

        public static bool CanCraft(VCLCraftRecipeId id, VCLInventoryState inv)
        {
            if (inv == null) return false;
            var r = GetRecipe(id);
            if (r == null) return false;
            var outSpec = VCLWeaponCatalog.GetItem(r.OutputItem);
            if (inv.GetItemCount(r.OutputItem) >= outSpec.MaxStack) return false;
            for (int i = 0; i < r.Ingredients.Count; i++)
            {
                var ing = r.Ingredients[i];
                if (inv.GetItemCount(ing.ItemId) < ing.Count) return false;
            }
            return true;
        }

        public static bool TryCraft(VCLCraftRecipeId id, VCLInventoryState inv, out string feedback)
        {
            if (inv == null)
            {
                feedback = "Túi đồ chưa sẵn sàng.";
                return false;
            }
            var r = GetRecipe(id);
            if (r == null)
            {
                feedback = "Không tìm thấy công thức.";
                return false;
            }
            var outSpec = VCLWeaponCatalog.GetItem(r.OutputItem);
            if (inv.GetItemCount(r.OutputItem) >= outSpec.MaxStack)
            {
                feedback = $"Đã đầy {r.DisplayName} ({outSpec.MaxStack}/{outSpec.MaxStack}).";
                return false;
            }
            for (int i = 0; i < r.Ingredients.Count; i++)
            {
                var ing = r.Ingredients[i];
                if (inv.GetItemCount(ing.ItemId) < ing.Count)
                {
                    feedback = $"Thiếu {VCLWeaponCatalog.GetItem(ing.ItemId).DisplayName}.";
                    return false;
                }
            }
            for (int i = 0; i < r.Ingredients.Count; i++)
            {
                var ing = r.Ingredients[i];
                inv.ConsumeItem(ing.ItemId, ing.Count);
            }
            inv.AddItem(r.OutputItem, r.OutputCount);
            feedback = $"Đã chế tạo: {r.DisplayName} (+{r.OutputCount}).";
            return true;
        }
    }
}
