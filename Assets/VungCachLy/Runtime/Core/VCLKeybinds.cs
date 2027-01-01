using System;
using System.Collections.Generic;
using System.Globalization;

namespace VungCachLy.Core
{
    public enum VCLAction
    {
        MoveFwd,
        MoveBack,
        MoveLeft,
        MoveRight,
        Sprint,
        Crouch,
        Interact,
        Melee,
        ThrowCan,
        Flashlight,
        Heal,
        Drink,
        Battery,
        ToggleView,
        Inventory,
        Journal,
        Map,
        Ping,
        Pause,
        Choice1,
        Choice2,
        Slot1,
        Slot2,
        Slot3,
        Slot4,
        Respawn
    }

    public enum VCLActionContext
    {
        Gameplay,
        DialogueChoice,
        Global
    }

    public sealed class VCLKeyBinding
    {
        public string Primary { get; set; }
        public string Secondary { get; set; }

        public VCLKeyBinding(string primary, string secondary = "")
        {
            Primary = primary ?? string.Empty;
            Secondary = secondary ?? string.Empty;
        }
    }

    public sealed class VCLKeybindConflict
    {
        public VCLAction First { get; }
        public VCLAction Second { get; }
        public string Key { get; }

        public VCLKeybindConflict(VCLAction first, VCLAction second, string key)
        {
            First = first;
            Second = second;
            Key = key ?? string.Empty;
        }
    }

    /// <summary>
    /// Pure-C# keybind map with context isolation (DialogueChoice 1/2 vs Gameplay Slot1/2),
    /// legacy control preservation, conflict detection/swapping, and JSON persistence.
    /// </summary>
    public sealed class VCLKeybinds
    {
        public const int CurrentVersion = 1;

        static readonly Dictionary<string, string> KeyAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["lmb"] = "MouseLeft",
            ["mouse0"] = "MouseLeft",
            ["mouseleft"] = "MouseLeft",
            ["leftmouse"] = "MouseLeft",
            ["rmb"] = "MouseRight",
            ["mouse1"] = "MouseRight",
            ["mouseright"] = "MouseRight",
            ["rightmouse"] = "MouseRight",
            ["mmb"] = "MouseMiddle",
            ["mouse2"] = "MouseMiddle",
            ["mousemiddle"] = "MouseMiddle",
            ["middlemouse"] = "MouseMiddle",
            ["ctrl"] = "LeftCtrl",
            ["lctrl"] = "LeftCtrl",
            ["leftctrl"] = "LeftCtrl",
            ["leftcontrol"] = "LeftCtrl",
            ["rctrl"] = "RightCtrl",
            ["rightctrl"] = "RightCtrl",
            ["rightcontrol"] = "RightCtrl",
            ["shift"] = "LeftShift",
            ["lshift"] = "LeftShift",
            ["leftshift"] = "LeftShift",
            ["rshift"] = "RightShift",
            ["rightshift"] = "RightShift",
            ["alt"] = "LeftAlt",
            ["lalt"] = "LeftAlt",
            ["leftalt"] = "LeftAlt",
            ["ralt"] = "RightAlt",
            ["rightalt"] = "RightAlt",
            ["esc"] = "Escape",
            ["escape"] = "Escape",
            ["enter"] = "Enter",
            ["return"] = "Enter",
            ["space"] = "Space",
            ["spacebar"] = "Space",
            ["tab"] = "Tab",
            ["backspace"] = "Backspace",
            ["up"] = "UpArrow",
            ["uparrow"] = "UpArrow",
            ["down"] = "DownArrow",
            ["downarrow"] = "DownArrow",
            ["left"] = "LeftArrow",
            ["leftarrow"] = "LeftArrow",
            ["right"] = "RightArrow",
            ["rightarrow"] = "RightArrow",
            ["digit0"] = "0",
            ["digit1"] = "1",
            ["digit2"] = "2",
            ["digit3"] = "3",
            ["digit4"] = "4",
            ["digit5"] = "5",
            ["digit6"] = "6",
            ["digit7"] = "7",
            ["digit8"] = "8",
            ["digit9"] = "9",
            ["alpha0"] = "0",
            ["alpha1"] = "1",
            ["alpha2"] = "2",
            ["alpha3"] = "3",
            ["alpha4"] = "4",
            ["alpha5"] = "5",
            ["alpha6"] = "6",
            ["alpha7"] = "7",
            ["alpha8"] = "8",
            ["alpha9"] = "9",
        };

        readonly Dictionary<VCLAction, VCLKeyBinding> bindings = new Dictionary<VCLAction, VCLKeyBinding>();

        public VCLKeybinds()
        {
            ResetAll();
        }

        public static VCLKeybinds CreateDefaults() => new VCLKeybinds();

        public static VCLActionContext GetContext(VCLAction action)
        {
            switch (action)
            {
                case VCLAction.Pause:
                    return VCLActionContext.Global;
                case VCLAction.Choice1:
                case VCLAction.Choice2:
                    return VCLActionContext.DialogueChoice;
                default:
                    return VCLActionContext.Gameplay;
            }
        }

        static bool ContextsOverlap(VCLActionContext a, VCLActionContext b)
        {
            return a == b || a == VCLActionContext.Global || b == VCLActionContext.Global;
        }

        public static string GetDisplayLabel(VCLAction action)
        {
            switch (action)
            {
                case VCLAction.MoveFwd: return "Tiến lên";
                case VCLAction.MoveBack: return "Lùi lại";
                case VCLAction.MoveLeft: return "Sang trái";
                case VCLAction.MoveRight: return "Sang phải";
                case VCLAction.Sprint: return "Chạy nhanh";
                case VCLAction.Crouch: return "Đi khom";
                case VCLAction.Interact: return "Tương tác";
                case VCLAction.Melee: return "Cận chiến / Đẩy";
                case VCLAction.ThrowCan: return "Ném lon bia";
                case VCLAction.Flashlight: return "Đèn pin";
                case VCLAction.Heal: return "Hộp sơ cứu";
                case VCLAction.Drink: return "Uống nước";
                case VCLAction.Battery: return "Thay pin";
                case VCLAction.ToggleView: return "Đổi góc nhìn";
                case VCLAction.Inventory: return "Túi đồ";
                case VCLAction.Journal: return "Nhật ký";
                case VCLAction.Map: return "Bản đồ";
                case VCLAction.Ping: return "Đánh dấu (Ping)";
                case VCLAction.Pause: return "Tạm dừng";
                case VCLAction.Choice1: return "Lựa chọn [1]";
                case VCLAction.Choice2: return "Lựa chọn [2]";
                case VCLAction.Slot1: return "Ô nhanh 1";
                case VCLAction.Slot2: return "Ô nhanh 2";
                case VCLAction.Slot3: return "Ô nhanh 3";
                case VCLAction.Slot4: return "Ô nhanh 4";
                case VCLAction.Respawn: return "Hồi sinh / Đặt lại";
                default: return action.ToString();
            }
        }

        public static string NormalizeKey(string rawKey)
        {
            if (string.IsNullOrWhiteSpace(rawKey)) return string.Empty;
            string trimmed = rawKey.Trim();
            if (KeyAliases.TryGetValue(trimmed, out string mapped)) return mapped;
            if (trimmed.Length == 1)
            {
                char c = trimmed[0];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
                    return char.ToUpperInvariant(c).ToString();
                if (c >= '0' && c <= '9')
                    return c.ToString();
            }
            return trimmed;
        }

        static VCLKeyBinding DefaultFor(VCLAction action)
        {
            switch (action)
            {
                case VCLAction.MoveFwd: return new VCLKeyBinding("W");
                case VCLAction.MoveBack: return new VCLKeyBinding("S");
                case VCLAction.MoveLeft: return new VCLKeyBinding("A");
                case VCLAction.MoveRight: return new VCLKeyBinding("D");
                case VCLAction.Sprint: return new VCLKeyBinding("LeftShift", "RightShift");
                case VCLAction.Crouch: return new VCLKeyBinding("C", "LeftCtrl");
                case VCLAction.Interact: return new VCLKeyBinding("E");
                case VCLAction.Melee: return new VCLKeyBinding("MouseLeft", "F");
                case VCLAction.ThrowCan: return new VCLKeyBinding("G");
                case VCLAction.Flashlight: return new VCLKeyBinding("L", "T");
                case VCLAction.Heal: return new VCLKeyBinding("H");
                case VCLAction.Drink: return new VCLKeyBinding("Q");
                case VCLAction.Battery: return new VCLKeyBinding("B");
                case VCLAction.ToggleView: return new VCLKeyBinding("V");
                case VCLAction.Inventory: return new VCLKeyBinding("Tab");
                case VCLAction.Journal: return new VCLKeyBinding("J");
                case VCLAction.Map: return new VCLKeyBinding("M");
                case VCLAction.Ping: return new VCLKeyBinding("Z", "MouseMiddle");
                case VCLAction.Pause: return new VCLKeyBinding("Escape");
                case VCLAction.Choice1: return new VCLKeyBinding("1");
                case VCLAction.Choice2: return new VCLKeyBinding("2");
                case VCLAction.Slot1: return new VCLKeyBinding("1");
                case VCLAction.Slot2: return new VCLKeyBinding("2");
                case VCLAction.Slot3: return new VCLKeyBinding("3");
                case VCLAction.Slot4: return new VCLKeyBinding("4");
                case VCLAction.Respawn: return new VCLKeyBinding("R");
                default: return new VCLKeyBinding(string.Empty);
            }
        }

        public void ResetAction(VCLAction action)
        {
            bindings[action] = DefaultFor(action);
        }

        public void ResetAll()
        {
            bindings.Clear();
            foreach (VCLAction action in Enum.GetValues(typeof(VCLAction)))
                bindings[action] = DefaultFor(action);
        }

        public VCLKeyBinding GetBinding(VCLAction action)
        {
            if (bindings.TryGetValue(action, out var b))
                return new VCLKeyBinding(b.Primary, b.Secondary);
            return DefaultFor(action);
        }

        public string GetPrimaryKey(VCLAction action)
        {
            return bindings.TryGetValue(action, out var b) ? b.Primary : string.Empty;
        }

        public bool Matches(VCLAction action, string pressedKey)
        {
            string norm = NormalizeKey(pressedKey);
            if (string.IsNullOrEmpty(norm)) return false;
            if (!bindings.TryGetValue(action, out var b)) return false;
            return string.Equals(b.Primary, norm, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(b.Secondary) && string.Equals(b.Secondary, norm, StringComparison.OrdinalIgnoreCase));
        }

        public bool TryRebind(VCLAction action, string newKey, bool isSecondary, out List<VCLKeybindConflict> conflicts, bool allowConflict = false)
        {
            conflicts = new List<VCLKeybindConflict>();
            string norm = NormalizeKey(newKey);
            if (string.IsNullOrEmpty(norm))
                return false;

            if (!bindings.TryGetValue(action, out var current))
            {
                current = DefaultFor(action);
                bindings[action] = current;
            }

            string prevPrimary = current.Primary;
            string prevSecondary = current.Secondary;

            if (isSecondary) current.Secondary = norm;
            else current.Primary = norm;

            var all = FindConflicts();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].First == action || all[i].Second == action)
                    conflicts.Add(all[i]);
            }

            if (conflicts.Count > 0 && !allowConflict)
            {
                current.Primary = prevPrimary;
                current.Secondary = prevSecondary;
                return false;
            }

            return true;
        }

        public bool SwapIfConflicting(VCLAction action, string newKey, bool isSecondary = false)
        {
            string norm = NormalizeKey(newKey);
            if (string.IsNullOrEmpty(norm)) return false;

            if (!bindings.TryGetValue(action, out var target))
            {
                target = DefaultFor(action);
                bindings[action] = target;
            }

            string oldKey = isSecondary ? target.Secondary : target.Primary;
            VCLActionContext targetCtx = GetContext(action);

            foreach (var kv in bindings)
            {
                if (kv.Key == action) continue;
                if (!ContextsOverlap(targetCtx, GetContext(kv.Key))) continue;

                if (string.Equals(kv.Value.Primary, norm, StringComparison.OrdinalIgnoreCase))
                    kv.Value.Primary = oldKey ?? string.Empty;
                else if (!string.IsNullOrEmpty(kv.Value.Secondary) && string.Equals(kv.Value.Secondary, norm, StringComparison.OrdinalIgnoreCase))
                    kv.Value.Secondary = oldKey ?? string.Empty;
            }

            if (isSecondary) target.Secondary = norm;
            else target.Primary = norm;
            return true;
        }

        public List<VCLKeybindConflict> FindConflicts()
        {
            var result = new List<VCLKeybindConflict>();
            var actions = (VCLAction[])Enum.GetValues(typeof(VCLAction));

            for (int i = 0; i < actions.Length; i++)
            {
                var a1 = actions[i];
                if (!bindings.TryGetValue(a1, out var b1)) continue;
                var ctx1 = GetContext(a1);

                for (int j = i + 1; j < actions.Length; j++)
                {
                    var a2 = actions[j];
                    if (!bindings.TryGetValue(a2, out var b2)) continue;
                    if (!ContextsOverlap(ctx1, GetContext(a2))) continue;

                    CheckPair(result, a1, b1.Primary, a2, b2.Primary);
                    CheckPair(result, a1, b1.Primary, a2, b2.Secondary);
                    CheckPair(result, a1, b1.Secondary, a2, b2.Primary);
                    CheckPair(result, a1, b1.Secondary, a2, b2.Secondary);
                }
            }

            return result;
        }

        static void CheckPair(List<VCLKeybindConflict> list, VCLAction a1, string k1, VCLAction a2, string k2)
        {
            if (string.IsNullOrEmpty(k1) || string.IsNullOrEmpty(k2)) return;
            if (string.Equals(k1, k2, StringComparison.OrdinalIgnoreCase))
                list.Add(new VCLKeybindConflict(a1, a2, k1));
        }

        public string ToJson()
        {
            var map = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (VCLAction action in Enum.GetValues(typeof(VCLAction)))
            {
                var b = bindings.TryGetValue(action, out var existing) ? existing : DefaultFor(action);
                map[action.ToString()] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["primary"] = b.Primary ?? string.Empty,
                    ["secondary"] = b.Secondary ?? string.Empty,
                };
            }

            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["version"] = CurrentVersion,
                ["bindings"] = map,
            };
            return VCLMiniJson.Serialize(root);
        }

        public static bool TryFromJson(string json, out VCLKeybinds result, out string error)
        {
            result = null;
            if (!VCLMiniJson.TryParseObject(json, out var root, out error))
                return false;

            int ver = VCLMiniJson.GetInt(root, "version", -1);
            if (ver <= 0 || ver > CurrentVersion)
            {
                error = "Unsupported keybinds version: " + ver.ToString(CultureInfo.InvariantCulture);
                return false;
            }

            var kb = CreateDefaults();
            var mapObj = VCLMiniJson.GetObject(root, "bindings");
            if (mapObj != null)
            {
                foreach (var kv in mapObj)
                {
                    if (!Enum.TryParse(kv.Key, false, out VCLAction action)) continue;
                    if (kv.Value is Dictionary<string, object> entry)
                    {
                        string p = NormalizeKey(VCLMiniJson.GetString(entry, "primary", string.Empty));
                        string s = NormalizeKey(VCLMiniJson.GetString(entry, "secondary", string.Empty));
                        if (!string.IsNullOrEmpty(p))
                            kb.bindings[action] = new VCLKeyBinding(p, s);
                    }
                    else if (kv.Value is string single)
                    {
                        string p = NormalizeKey(single);
                        if (!string.IsNullOrEmpty(p))
                            kb.bindings[action] = new VCLKeyBinding(p, string.Empty);
                    }
                }
            }

            result = kb;
            error = null;
            return true;
        }

        public static VCLKeybinds FromJson(string json)
        {
            if (!TryFromJson(json, out var kb, out var error))
                throw new FormatException(error ?? "Invalid VCLKeybinds JSON.");
            return kb;
        }
    }
}
