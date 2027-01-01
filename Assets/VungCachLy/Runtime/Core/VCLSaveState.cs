using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VungCachLy.Core
{
    /// <summary>
    /// Zero-dependency RFC 8259 JSON codec compatible with Unity 6 (netstandard2.1) and net8.0.
    /// Rejects non-finite floats, bare NaN/Infinity tokens, trailing garbage, control characters,
    /// excessive nesting, and oversized payloads.
    /// </summary>
    public static class VCLMiniJson
    {
        public const int MaxDepth = 32;
        public const int MaxPayloadLength = 65536;

        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        public static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        public static string Serialize(object value)
        {
            var sb = new StringBuilder(256);
            WriteValue(sb, value, 0);
            return sb.ToString();
        }

        static void WriteValue(StringBuilder sb, object value, int depth)
        {
            if (depth > MaxDepth)
                throw new ArgumentException("JSON serialization exceeded maximum depth.");

            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value is bool b)
            {
                sb.Append(b ? "true" : "false");
                return;
            }

            if (value is string s)
            {
                WriteString(sb, s);
                return;
            }

            if (value is char ch)
            {
                WriteString(sb, ch.ToString());
                return;
            }

            if (value is int i)
            {
                sb.Append(i.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is long l)
            {
                sb.Append(l.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is short sh)
            {
                sb.Append(sh.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is byte by)
            {
                sb.Append(by.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is float f)
            {
                if (!IsFinite(f))
                    throw new ArgumentException("Cannot serialize non-finite float value to JSON.");
                sb.Append(f.ToString("G9", CultureInfo.InvariantCulture));
                return;
            }

            if (value is double d)
            {
                if (!IsFinite(d))
                    throw new ArgumentException("Cannot serialize non-finite double value to JSON.");
                sb.Append(d.ToString("G17", CultureInfo.InvariantCulture));
                return;
            }

            if (value is decimal dec)
            {
                sb.Append(dec.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is Enum e)
            {
                sb.Append(Convert.ToInt32(e, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is IDictionary dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry entry in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    string key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty;
                    WriteString(sb, key);
                    sb.Append(':');
                    WriteValue(sb, entry.Value, depth + 1);
                }
                sb.Append('}');
                return;
            }

            if (value is IEnumerable seq)
            {
                sb.Append('[');
                bool first = true;
                foreach (object item in seq)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteValue(sb, item, depth + 1);
                }
                sb.Append(']');
                return;
            }

            throw new ArgumentException("Unsupported type for JSON serialization: " + value.GetType().FullName);
        }

        static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        public static object Parse(string json)
        {
            if (json == null)
                throw new FormatException("JSON input is null.");
            if (json.Length > MaxPayloadLength)
                throw new FormatException("JSON payload exceeds maximum allowed length.");

            var parser = new Parser(json);
            object result = parser.ParseValue(0);
            parser.SkipWhitespace();
            if (!parser.AtEnd)
                throw new FormatException("Unexpected trailing content in JSON at index " + parser.Position + ".");
            return result;
        }

        public static bool TryParseObject(string json, out Dictionary<string, object> obj, out string error)
        {
            obj = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "JSON input is empty.";
                return false;
            }

            try
            {
                object parsed = Parse(json);
                if (parsed is Dictionary<string, object> dict)
                {
                    obj = dict;
                    return true;
                }
                error = "JSON root must be an object.";
                return false;
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        sealed class Parser
        {
            readonly string src;
            public int Position { get; private set; }
            public bool AtEnd => Position >= src.Length;

            public Parser(string source)
            {
                src = source;
                Position = 0;
            }

            public void SkipWhitespace()
            {
                while (Position < src.Length)
                {
                    char c = src[Position];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n') Position++;
                    else break;
                }
            }

            public object ParseValue(int depth)
            {
                if (depth > MaxDepth)
                    throw new FormatException("JSON nesting exceeds maximum depth.");

                SkipWhitespace();
                if (AtEnd)
                    throw new FormatException("Unexpected end of JSON input.");

                char c = src[Position];
                if (c == '{') return ParseObject(depth + 1);
                if (c == '[') return ParseArray(depth + 1);
                if (c == '"') return ParseString();
                if (c == 't') return ParseLiteral("true", true);
                if (c == 'f') return ParseLiteral("false", false);
                if (c == 'n') return ParseLiteral("null", null);
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();

                throw new FormatException("Unexpected character '" + c + "' at index " + Position + ".");
            }

            Dictionary<string, object> ParseObject(int depth)
            {
                if (depth > MaxDepth)
                    throw new FormatException("JSON nesting exceeds maximum depth.");

                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                Position++; // '{'
                SkipWhitespace();
                if (!AtEnd && src[Position] == '}')
                {
                    Position++;
                    return dict;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || src[Position] != '"')
                        throw new FormatException("Expected object key string at index " + Position + ".");

                    string key = ParseString();
                    SkipWhitespace();
                    if (AtEnd || src[Position] != ':')
                        throw new FormatException("Expected ':' after object key at index " + Position + ".");
                    Position++;

                    object value = ParseValue(depth);
                    dict[key] = value;

                    SkipWhitespace();
                    if (AtEnd)
                        throw new FormatException("Unterminated JSON object.");

                    char sep = src[Position++];
                    if (sep == '}') return dict;
                    if (sep != ',')
                        throw new FormatException("Expected ',' or '}' in object at index " + (Position - 1) + ".");
                }
            }

            List<object> ParseArray(int depth)
            {
                if (depth > MaxDepth)
                    throw new FormatException("JSON nesting exceeds maximum depth.");

                var list = new List<object>();
                Position++; // '['
                SkipWhitespace();
                if (!AtEnd && src[Position] == ']')
                {
                    Position++;
                    return list;
                }

                while (true)
                {
                    object value = ParseValue(depth);
                    list.Add(value);

                    SkipWhitespace();
                    if (AtEnd)
                        throw new FormatException("Unterminated JSON array.");

                    char sep = src[Position++];
                    if (sep == ']') return list;
                    if (sep != ',')
                        throw new FormatException("Expected ',' or ']' in array at index " + (Position - 1) + ".");
                }
            }

            string ParseString()
            {
                if (AtEnd || src[Position] != '"')
                    throw new FormatException("Expected '\"' at index " + Position + ".");
                Position++;

                var sb = new StringBuilder();
                while (Position < src.Length)
                {
                    char c = src[Position++];
                    if (c == '"') return sb.ToString();
                    if (c < 0x20)
                        throw new FormatException("Unescaped control character in string at index " + (Position - 1) + ".");

                    if (c == '\\')
                    {
                        if (AtEnd)
                            throw new FormatException("Unterminated escape sequence in string.");
                        char esc = src[Position++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                int codeUnit = ParseHex4();
                                if (codeUnit >= 0xD800 && codeUnit <= 0xDBFF)
                                {
                                    if (Position + 6 <= src.Length && src[Position] == '\\' && src[Position + 1] == 'u')
                                    {
                                        Position += 2;
                                        int low = ParseHex4();
                                        if (low < 0xDC00 || low > 0xDFFF)
                                            throw new FormatException("Invalid low surrogate escape sequence.");
                                        sb.Append((char)codeUnit);
                                        sb.Append((char)low);
                                    }
                                    else
                                    {
                                        throw new FormatException("Unpaired high surrogate escape sequence.");
                                    }
                                }
                                else if (codeUnit >= 0xDC00 && codeUnit <= 0xDFFF)
                                {
                                    throw new FormatException("Unpaired low surrogate escape sequence.");
                                }
                                else
                                {
                                    sb.Append((char)codeUnit);
                                }
                                break;
                            default:
                                throw new FormatException("Invalid escape character '\\" + esc + "'.");
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                throw new FormatException("Unterminated JSON string.");
            }

            int ParseHex4()
            {
                if (Position + 4 > src.Length)
                    throw new FormatException("Truncated \\uXXXX escape sequence.");
                int value = 0;
                for (int i = 0; i < 4; i++)
                {
                    char c = src[Position++];
                    int digit;
                    if (c >= '0' && c <= '9') digit = c - '0';
                    else if (c >= 'a' && c <= 'f') digit = 10 + (c - 'a');
                    else if (c >= 'A' && c <= 'F') digit = 10 + (c - 'A');
                    else throw new FormatException("Invalid hex digit '" + c + "' in \\uXXXX escape.");
                    value = (value << 4) | digit;
                }
                return value;
            }

            object ParseLiteral(string token, object value)
            {
                if (Position + token.Length > src.Length)
                    throw new FormatException("Invalid literal at index " + Position + ".");
                for (int i = 0; i < token.Length; i++)
                {
                    if (src[Position + i] != token[i])
                        throw new FormatException("Invalid literal at index " + Position + ".");
                }
                Position += token.Length;
                return value;
            }

            object ParseNumber()
            {
                int start = Position;
                bool isFloat = false;

                if (src[Position] == '-')
                {
                    Position++;
                    if (AtEnd) throw new FormatException("Invalid number '-' at index " + start + ".");
                }

                if (src[Position] == '0')
                {
                    Position++;
                    if (!AtEnd && src[Position] >= '0' && src[Position] <= '9')
                        throw new FormatException("Leading zeros are not allowed in JSON numbers.");
                }
                else if (src[Position] >= '1' && src[Position] <= '9')
                {
                    while (!AtEnd && src[Position] >= '0' && src[Position] <= '9') Position++;
                }
                else
                {
                    throw new FormatException("Invalid number at index " + start + ".");
                }

                if (!AtEnd && src[Position] == '.')
                {
                    isFloat = true;
                    Position++;
                    if (AtEnd || src[Position] < '0' || src[Position] > '9')
                        throw new FormatException("Expected fractional digits in number at index " + start + ".");
                    while (!AtEnd && src[Position] >= '0' && src[Position] <= '9') Position++;
                }

                if (!AtEnd && (src[Position] == 'e' || src[Position] == 'E'))
                {
                    isFloat = true;
                    Position++;
                    if (!AtEnd && (src[Position] == '+' || src[Position] == '-')) Position++;
                    if (AtEnd || src[Position] < '0' || src[Position] > '9')
                        throw new FormatException("Expected exponent digits in number at index " + start + ".");
                    while (!AtEnd && src[Position] >= '0' && src[Position] <= '9') Position++;
                }

                string numStr = src.Substring(start, Position - start);
                if (!isFloat && long.TryParse(numStr, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long lVal))
                    return lVal;

                if (double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double dVal) && IsFinite(dVal))
                    return dVal;

                throw new FormatException("Number out of range or invalid: '" + numStr + "'.");
            }
        }

        public static string GetString(Dictionary<string, object> obj, string key, string fallback = "")
        {
            if (obj == null || !obj.TryGetValue(key, out object v) || v == null) return fallback;
            return v is string s ? s : fallback;
        }

        public static int GetInt(Dictionary<string, object> obj, string key, int fallback = 0)
        {
            if (obj == null || !obj.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is long l && l >= int.MinValue && l <= int.MaxValue) return (int)l;
            if (v is double d && IsFinite(d) && d >= int.MinValue && d <= int.MaxValue) return (int)Math.Round(d);
            return fallback;
        }

        public static long GetLong(Dictionary<string, object> obj, string key, long fallback = 0L)
        {
            if (obj == null || !obj.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is long l) return l;
            if (v is double d && IsFinite(d) && d >= long.MinValue && d <= long.MaxValue) return (long)Math.Round(d);
            return fallback;
        }

        public static float GetFloat(Dictionary<string, object> obj, string key, float fallback = 0f)
        {
            if (obj == null || !obj.TryGetValue(key, out object v) || v == null) return fallback;
            double d;
            if (v is long l) d = l;
            else if (v is double dv) d = dv;
            else return fallback;
            if (!IsFinite(d)) return fallback;
            float f = (float)d;
            return IsFinite(f) ? f : fallback;
        }

        public static bool GetBool(Dictionary<string, object> obj, string key, bool fallback = false)
        {
            if (obj == null || !obj.TryGetValue(key, out object v) || v == null) return fallback;
            return v is bool b ? b : fallback;
        }

        public static Dictionary<string, object> GetObject(Dictionary<string, object> obj, string key)
        {
            if (obj == null || !obj.TryGetValue(key, out object v)) return null;
            return v as Dictionary<string, object>;
        }

        public static List<object> GetArray(Dictionary<string, object> obj, string key)
        {
            if (obj == null || !obj.TryGetValue(key, out object v)) return null;
            return v as List<object>;
        }

        public static Dictionary<string, bool> GetBoolMap(Dictionary<string, object> obj, string key)
        {
            var map = new Dictionary<string, bool>(StringComparer.Ordinal);
            var sub = GetObject(obj, key);
            if (sub == null) return map;
            foreach (var kv in sub)
            {
                if (kv.Value is bool b) map[kv.Key] = b;
            }
            return map;
        }

        public static Dictionary<string, int> GetIntMap(Dictionary<string, object> obj, string key)
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            var sub = GetObject(obj, key);
            if (sub == null) return map;
            foreach (var kv in sub)
            {
                if (kv.Value is long l && l >= int.MinValue && l <= int.MaxValue) map[kv.Key] = (int)l;
                else if (kv.Value is double d && IsFinite(d) && d >= int.MinValue && d <= int.MaxValue) map[kv.Key] = (int)Math.Round(d);
            }
            return map;
        }

        public static Dictionary<string, string> GetStringMap(Dictionary<string, object> obj, string key)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            var sub = GetObject(obj, key);
            if (sub == null) return map;
            foreach (var kv in sub)
            {
                if (kv.Value is string s) map[kv.Key] = s;
            }
            return map;
        }

        public static List<string> GetStringList(Dictionary<string, object> obj, string key)
        {
            var list = new List<string>();
            var arr = GetArray(obj, key);
            if (arr == null) return list;
            for (int i = 0; i < arr.Count; i++)
            {
                if (arr[i] is string s) list.Add(s);
            }
            return list;
        }
    }

    [Serializable]
    public sealed class VCLPlayerSaveData
    {
        public int playerId = 1;
        public float posX = -4.95f;
        public float posY = 16.5f;
        public float posZ = 20.52f;
        public float yaw = 50f;
        public float pitch = -3f;
        public float hp = 100f;
        public float stamina = 100f;
        public float battery = 1f;
        public bool flashlightOn;
        public bool crouching;
        public bool isDowned;
        public bool isBleeding;
        public string equippedWeapon = "TayKhong";
        public Dictionary<string, int> weaponDurabilities = new Dictionary<string, int>();
        public Dictionary<string, int> inventoryCounts = new Dictionary<string, int>();

        public void CaptureFromInventory(VCLInventoryState inv)
        {
            if (inv == null) return;
            equippedWeapon = inv.EquippedWeapon.ToString();
            weaponDurabilities = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in inv.SnapshotWeaponDurabilities())
                weaponDurabilities[kv.Key.ToString()] = kv.Value;
            inventoryCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in inv.SnapshotItemCounts())
                inventoryCounts[kv.Key.ToString()] = kv.Value;
        }

        public void ApplyToInventory(VCLInventoryState inv)
        {
            if (inv == null) return;
            VCLWeaponId eq = VCLWeaponId.TayKhong;
            if (!string.IsNullOrEmpty(equippedWeapon) && Enum.TryParse(equippedWeapon, false, out VCLWeaponId parsedEq)
                && VCLWeaponCatalog.Weapons.ContainsKey(parsedEq))
            {
                eq = parsedEq;
            }

            var durabilities = new Dictionary<VCLWeaponId, int>();
            if (weaponDurabilities != null)
            {
                foreach (var kv in weaponDurabilities)
                {
                    if (Enum.TryParse(kv.Key, false, out VCLWeaponId wid) && VCLWeaponCatalog.Weapons.ContainsKey(wid))
                        durabilities[wid] = kv.Value;
                }
            }

            var items = new Dictionary<VCLItemId, int>();
            if (inventoryCounts != null)
            {
                foreach (var kv in inventoryCounts)
                {
                    if (Enum.TryParse(kv.Key, false, out VCLItemId iid) && VCLWeaponCatalog.Items.ContainsKey(iid))
                        items[iid] = kv.Value;
                }
            }

            inv.RestoreSnapshot(eq, durabilities, items);
        }
    }

    [Serializable]
    public sealed class VCLZombieSaveData
    {
        public string id = "";
        public string storyTag = "";
        public string state = "Idle";
        public float posX;
        public float posY;
        public float posZ;
        public float yaw;
        public float hp = 85f;
        public float alertLevel;
        public float stateTimer;
        public float staggerTimer;
        public float staggerAccum;
        public bool hasNoiseTarget;
        public float lastHeardX;
        public float lastHeardZ;
        public bool isHighPriorityTarget;
    }

    [Serializable]
    public sealed class VCLCompanionSaveData
    {
        public bool active;
        public bool isFollowing = true;
        public int companionOrder;
        public float posX = -4.15f;
        public float posY = 16.5f;
        public float posZ = 20.52f;
        public float yaw = 50f;
        public float hp = 95f;
        public float stamina = 110f;
        public float battery = 1f;
        public bool crouching;
        public bool flashlightOn;
        public string equippedWeapon = "TayKhong";
        public Dictionary<string, int> inventoryCounts = new Dictionary<string, int>();
    }

    /// <summary>
    /// Full atomic vertical-slice save state DTO serializing story, player, companion,
    /// doors, lights, interactables, pickups, zombie brains, and ending stats via VCLMiniJson.
    /// </summary>
    [Serializable]
    public sealed class VCLSaveState
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public long savedAtUnixSeconds;
        public string checkpointId = "home_0603_start";
        public string activeZone = "home_0603";
        public VCLCheckpointData story = new VCLCheckpointData();
        public VCLPlayerSaveData player = new VCLPlayerSaveData();
        public VCLCompanionSaveData companion = new VCLCompanionSaveData();
        public Dictionary<string, bool> doorStates = new Dictionary<string, bool>();
        public Dictionary<string, bool> lightStates = new Dictionary<string, bool>();
        public Dictionary<string, bool> interactableStates = new Dictionary<string, bool>();
        public Dictionary<string, bool> pickupCollected = new Dictionary<string, bool>();
        public List<VCLZombieSaveData> zombies = new List<VCLZombieSaveData>();
        public float elapsedSeconds;
        public int zombiesDefeated;
        public int zombiesBypassed;
        public float damageTaken;
        public bool endingReached;
        public bool blackoutActive;

        static float ClampFinite(float v, float min, float max, float fallback)
        {
            if (!VCLMiniJson.IsFinite(v)) return fallback;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public void ValidateAndClamp()
        {
            if (version <= 0 || version > CurrentVersion) version = CurrentVersion;
            if (savedAtUnixSeconds < 0L) savedAtUnixSeconds = 0L;
            if (string.IsNullOrEmpty(checkpointId)) checkpointId = "home_0603_start";
            if (string.IsNullOrEmpty(activeZone)) activeZone = "home_0603";

            if (story == null) story = new VCLCheckpointData();
            story.beat = Math.Max(0, Math.Min((int)VCLChapter1Beat.Completed, story.beat));
            story.siphonedCount = (story.siphonedBike1 ? 1 : 0) + (story.siphonedBike2 ? 1 : 0);
            story.startingBatteryPercent = ClampFinite(story.startingBatteryPercent, 1f, 100f, 100f);
            if (story.collectedLore == null) story.collectedLore = new List<string>();
            if (story.journalNotes == null) story.journalNotes = new List<string>();

            if (player == null) player = new VCLPlayerSaveData();
            player.playerId = player.playerId == 2 ? 2 : 1;
            float defX = player.playerId == 2 ? -4.15f : -4.95f;
            player.posX = VCLMiniJson.IsFinite(player.posX) ? player.posX : defX;
            player.posY = VCLMiniJson.IsFinite(player.posY) ? player.posY : 16.5f;
            player.posZ = VCLMiniJson.IsFinite(player.posZ) ? player.posZ : 20.52f;
            player.yaw = VCLMiniJson.IsFinite(player.yaw) ? player.yaw : 50f;
            player.pitch = ClampFinite(player.pitch, -89f, 89f, -3f);
            player.hp = ClampFinite(player.hp, 0f, 100f, 100f);
            player.stamina = VCLMiniJson.IsFinite(player.stamina) ? Math.Max(0f, player.stamina) : 100f;
            player.battery = ClampFinite(player.battery, 0f, 1f, 1f);
            if (string.IsNullOrEmpty(player.equippedWeapon)
                || !Enum.TryParse(player.equippedWeapon, false, out VCLWeaponId pw)
                || !VCLWeaponCatalog.Weapons.ContainsKey(pw))
            {
                player.equippedWeapon = VCLWeaponId.TayKhong.ToString();
            }
            if (player.weaponDurabilities == null) player.weaponDurabilities = new Dictionary<string, int>();
            if (player.inventoryCounts == null) player.inventoryCounts = new Dictionary<string, int>();

            if (companion == null) companion = new VCLCompanionSaveData();
            if (companion.companionOrder < 0 || companion.companionOrder > 2) companion.companionOrder = 0;
            companion.posX = VCLMiniJson.IsFinite(companion.posX) ? companion.posX : -4.15f;
            companion.posY = VCLMiniJson.IsFinite(companion.posY) ? companion.posY : 16.5f;
            companion.posZ = VCLMiniJson.IsFinite(companion.posZ) ? companion.posZ : 20.52f;
            companion.yaw = VCLMiniJson.IsFinite(companion.yaw) ? companion.yaw : 50f;
            companion.hp = ClampFinite(companion.hp, 0f, 95f, 95f);
            companion.stamina = VCLMiniJson.IsFinite(companion.stamina) ? Math.Max(0f, companion.stamina) : 110f;
            companion.battery = ClampFinite(companion.battery, 0f, 1f, 1f);
            if (string.IsNullOrEmpty(companion.equippedWeapon)
                || !Enum.TryParse(companion.equippedWeapon, false, out VCLWeaponId cw)
                || !VCLWeaponCatalog.Weapons.ContainsKey(cw))
            {
                companion.equippedWeapon = VCLWeaponId.TayKhong.ToString();
            }
            if (companion.inventoryCounts == null) companion.inventoryCounts = new Dictionary<string, int>();

            if (doorStates == null) doorStates = new Dictionary<string, bool>();
            if (lightStates == null) lightStates = new Dictionary<string, bool>();
            if (interactableStates == null) interactableStates = new Dictionary<string, bool>();
            if (pickupCollected == null) pickupCollected = new Dictionary<string, bool>();
            if (zombies == null) zombies = new List<VCLZombieSaveData>();

            for (int i = zombies.Count - 1; i >= 0; i--)
            {
                var z = zombies[i];
                if (z == null)
                {
                    zombies.RemoveAt(i);
                    continue;
                }
                z.id = z.id ?? string.Empty;
                z.storyTag = z.storyTag ?? string.Empty;
                if (string.IsNullOrEmpty(z.state) || !Enum.TryParse(z.state, false, out VCLZombieState _))
                    z.state = VCLZombieState.Idle.ToString();
                z.posX = VCLMiniJson.IsFinite(z.posX) ? z.posX : 0f;
                z.posY = VCLMiniJson.IsFinite(z.posY) ? z.posY : 0f;
                z.posZ = VCLMiniJson.IsFinite(z.posZ) ? z.posZ : 0f;
                z.yaw = VCLMiniJson.IsFinite(z.yaw) ? z.yaw : 0f;
                z.hp = ClampFinite(z.hp, 0f, 500f, 85f);
                z.alertLevel = ClampFinite(z.alertLevel, 0f, 1f, 0f);
                z.stateTimer = VCLMiniJson.IsFinite(z.stateTimer) ? Math.Max(0f, z.stateTimer) : 0f;
                z.staggerTimer = VCLMiniJson.IsFinite(z.staggerTimer) ? Math.Max(0f, z.staggerTimer) : 0f;
                z.staggerAccum = VCLMiniJson.IsFinite(z.staggerAccum) ? Math.Max(0f, z.staggerAccum) : 0f;
                z.lastHeardX = VCLMiniJson.IsFinite(z.lastHeardX) ? z.lastHeardX : 0f;
                z.lastHeardZ = VCLMiniJson.IsFinite(z.lastHeardZ) ? z.lastHeardZ : 0f;
            }

            elapsedSeconds = VCLMiniJson.IsFinite(elapsedSeconds) ? Math.Max(0f, elapsedSeconds) : 0f;
            zombiesDefeated = Math.Max(0, zombiesDefeated);
            zombiesBypassed = Math.Max(0, zombiesBypassed);
            damageTaken = VCLMiniJson.IsFinite(damageTaken) ? Math.Max(0f, damageTaken) : 0f;
        }

        public string ToJson()
        {
            var s = story ?? new VCLCheckpointData();
            var p = player ?? new VCLPlayerSaveData();
            var c = companion ?? new VCLCompanionSaveData();

            var storyDict = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["beat"] = s.beat,
                ["watchedNews"] = s.watchedNews,
                ["storedWater"] = s.storedWater,
                ["checkedFridge"] = s.checkedFridge,
                ["checkedPeephole"] = s.checkedPeephole,
                ["pickedKey"] = s.pickedKey,
                ["pickedPrimaryWeapon"] = s.pickedPrimaryWeapon,
                ["gaveFlashlightToBaSau"] = s.gaveFlashlightToBaSau,
                ["hasB1Key"] = s.hasB1Key,
                ["startingBatteryPercent"] = s.startingBatteryPercent,
                ["baSauResolved"] = s.baSauResolved,
                ["choseNoisyIronDoor"] = s.choseNoisyIronDoor,
                ["room0405ZombieDown"] = s.room0405ZombieDown,
                ["metVictim0405"] = s.metVictim0405,
                ["skippedRoom0405Warning"] = s.skippedRoom0405Warning,
                ["floor3StairABlocked"] = s.floor3StairABlocked,
                ["floor3StairBUnlocked"] = s.floor3StairBUnlocked,
                ["floor1LobbyChecked"] = s.floor1LobbyChecked,
                ["checkedHeroBikeH08"] = s.checkedHeroBikeH08,
                ["openedGeneratorRoom"] = s.openedGeneratorRoom,
                ["hasSiphonKit"] = s.hasSiphonKit,
                ["siphonedBike1"] = s.siphonedBike1,
                ["siphonedBike2"] = s.siphonedBike2,
                ["siphonedCount"] = s.siphonedCount,
                ["refueledHeroBike"] = s.refueledHeroBike,
                ["escapedBasement"] = s.escapedBasement,
                ["hornTriggered"] = s.hornTriggered,
                ["gasFilled"] = s.gasFilled,
                ["bridgeCleared"] = s.bridgeCleared,
                ["hasFloor5Fuse"] = s.hasFloor5Fuse,
                ["floor5PowerRestored"] = s.floor5PowerRestored,
                ["collectedLore"] = s.collectedLore ?? new List<string>(),
                ["journalNotes"] = s.journalNotes ?? new List<string>(),
            };

            var playerDict = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = p.playerId,
                ["posX"] = p.posX,
                ["posY"] = p.posY,
                ["posZ"] = p.posZ,
                ["yaw"] = p.yaw,
                ["pitch"] = p.pitch,
                ["hp"] = p.hp,
                ["stamina"] = p.stamina,
                ["battery"] = p.battery,
                ["flashlightOn"] = p.flashlightOn,
                ["crouching"] = p.crouching,
                ["isDowned"] = p.isDowned,
                ["isBleeding"] = p.isBleeding,
                ["equippedWeapon"] = p.equippedWeapon ?? "TayKhong",
                ["weaponDurabilities"] = p.weaponDurabilities ?? new Dictionary<string, int>(),
                ["inventoryCounts"] = p.inventoryCounts ?? new Dictionary<string, int>(),
            };

            var companionDict = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["active"] = c.active,
                ["isFollowing"] = c.isFollowing,
                ["companionOrder"] = c.companionOrder,
                ["posX"] = c.posX,
                ["posY"] = c.posY,
                ["posZ"] = c.posZ,
                ["yaw"] = c.yaw,
                ["hp"] = c.hp,
                ["stamina"] = c.stamina,
                ["battery"] = c.battery,
                ["crouching"] = c.crouching,
                ["flashlightOn"] = c.flashlightOn,
                ["equippedWeapon"] = c.equippedWeapon ?? "TayKhong",
                ["inventoryCounts"] = c.inventoryCounts ?? new Dictionary<string, int>(),
            };

            var zombieList = new List<object>();
            if (zombies != null)
            {
                for (int i = 0; i < zombies.Count; i++)
                {
                    var z = zombies[i];
                    if (z == null) continue;
                    zombieList.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = z.id ?? string.Empty,
                        ["storyTag"] = z.storyTag ?? string.Empty,
                        ["state"] = z.state ?? "Idle",
                        ["posX"] = z.posX,
                        ["posY"] = z.posY,
                        ["posZ"] = z.posZ,
                        ["yaw"] = z.yaw,
                        ["hp"] = z.hp,
                        ["alertLevel"] = z.alertLevel,
                        ["stateTimer"] = z.stateTimer,
                        ["staggerTimer"] = z.staggerTimer,
                        ["staggerAccum"] = z.staggerAccum,
                        ["hasNoiseTarget"] = z.hasNoiseTarget,
                        ["lastHeardX"] = z.lastHeardX,
                        ["lastHeardZ"] = z.lastHeardZ,
                        ["isHighPriorityTarget"] = z.isHighPriorityTarget,
                    });
                }
            }

            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["version"] = version,
                ["savedAtUnixSeconds"] = savedAtUnixSeconds,
                ["checkpointId"] = checkpointId ?? "home_0603_start",
                ["activeZone"] = activeZone ?? "home_0603",
                ["story"] = storyDict,
                ["player"] = playerDict,
                ["companion"] = companionDict,
                ["doorStates"] = doorStates ?? new Dictionary<string, bool>(),
                ["lightStates"] = lightStates ?? new Dictionary<string, bool>(),
                ["interactableStates"] = interactableStates ?? new Dictionary<string, bool>(),
                ["pickupCollected"] = pickupCollected ?? new Dictionary<string, bool>(),
                ["zombies"] = zombieList,
                ["elapsedSeconds"] = elapsedSeconds,
                ["zombiesDefeated"] = zombiesDefeated,
                ["zombiesBypassed"] = zombiesBypassed,
                ["damageTaken"] = damageTaken,
                ["endingReached"] = endingReached,
                ["blackoutActive"] = blackoutActive,
            };

            return VCLMiniJson.Serialize(root);
        }

        public static bool TryFromJson(string json, out VCLSaveState state, out string error)
        {
            state = null;
            if (!VCLMiniJson.TryParseObject(json, out var root, out error))
                return false;

            int ver = VCLMiniJson.GetInt(root, "version", -1);
            if (ver <= 0 || ver > CurrentVersion)
            {
                error = "Unsupported save state version: " + ver.ToString(CultureInfo.InvariantCulture);
                return false;
            }

            var result = new VCLSaveState
            {
                version = ver,
                savedAtUnixSeconds = VCLMiniJson.GetLong(root, "savedAtUnixSeconds", 0L),
                checkpointId = VCLMiniJson.GetString(root, "checkpointId", "home_0603_start"),
                activeZone = VCLMiniJson.GetString(root, "activeZone", "home_0603"),
                doorStates = VCLMiniJson.GetBoolMap(root, "doorStates"),
                lightStates = VCLMiniJson.GetBoolMap(root, "lightStates"),
                interactableStates = VCLMiniJson.GetBoolMap(root, "interactableStates"),
                pickupCollected = VCLMiniJson.GetBoolMap(root, "pickupCollected"),
                elapsedSeconds = VCLMiniJson.GetFloat(root, "elapsedSeconds", 0f),
                zombiesDefeated = VCLMiniJson.GetInt(root, "zombiesDefeated", 0),
                zombiesBypassed = VCLMiniJson.GetInt(root, "zombiesBypassed", 0),
                damageTaken = VCLMiniJson.GetFloat(root, "damageTaken", 0f),
                endingReached = VCLMiniJson.GetBool(root, "endingReached", false),
                blackoutActive = VCLMiniJson.GetBool(root, "blackoutActive", false),
            };

            var sObj = VCLMiniJson.GetObject(root, "story");
            if (sObj != null)
            {
                result.story = new VCLCheckpointData
                {
                    beat = VCLMiniJson.GetInt(sObj, "beat", 0),
                    watchedNews = VCLMiniJson.GetBool(sObj, "watchedNews", false),
                    storedWater = VCLMiniJson.GetBool(sObj, "storedWater", false),
                    checkedFridge = VCLMiniJson.GetBool(sObj, "checkedFridge", false),
                    checkedPeephole = VCLMiniJson.GetBool(sObj, "checkedPeephole", false),
                    pickedKey = VCLMiniJson.GetBool(sObj, "pickedKey", false),
                    pickedPrimaryWeapon = VCLMiniJson.GetBool(sObj, "pickedPrimaryWeapon", false),
                    gaveFlashlightToBaSau = VCLMiniJson.GetBool(sObj, "gaveFlashlightToBaSau", false),
                    hasB1Key = VCLMiniJson.GetBool(sObj, "hasB1Key", false),
                    startingBatteryPercent = VCLMiniJson.GetFloat(sObj, "startingBatteryPercent", 100f),
                    baSauResolved = VCLMiniJson.GetBool(sObj, "baSauResolved", false),
                    choseNoisyIronDoor = VCLMiniJson.GetBool(sObj, "choseNoisyIronDoor", false),
                    room0405ZombieDown = VCLMiniJson.GetBool(sObj, "room0405ZombieDown", false),
                    metVictim0405 = VCLMiniJson.GetBool(sObj, "metVictim0405", false),
                    skippedRoom0405Warning = VCLMiniJson.GetBool(sObj, "skippedRoom0405Warning", false),
                    floor3StairABlocked = VCLMiniJson.GetBool(sObj, "floor3StairABlocked", false),
                    floor3StairBUnlocked = VCLMiniJson.GetBool(sObj, "floor3StairBUnlocked", false),
                    floor1LobbyChecked = VCLMiniJson.GetBool(sObj, "floor1LobbyChecked", false),
                    checkedHeroBikeH08 = VCLMiniJson.GetBool(sObj, "checkedHeroBikeH08", false),
                    openedGeneratorRoom = VCLMiniJson.GetBool(sObj, "openedGeneratorRoom", false),
                    hasSiphonKit = VCLMiniJson.GetBool(sObj, "hasSiphonKit", false),
                    siphonedBike1 = VCLMiniJson.GetBool(sObj, "siphonedBike1", false),
                    siphonedBike2 = VCLMiniJson.GetBool(sObj, "siphonedBike2", false),
                    siphonedCount = VCLMiniJson.GetInt(sObj, "siphonedCount", 0),
                    refueledHeroBike = VCLMiniJson.GetBool(sObj, "refueledHeroBike", false),
                    escapedBasement = VCLMiniJson.GetBool(sObj, "escapedBasement", false),
                    hornTriggered = VCLMiniJson.GetBool(sObj, "hornTriggered", false),
                    gasFilled = VCLMiniJson.GetBool(sObj, "gasFilled", false),
                    bridgeCleared = VCLMiniJson.GetBool(sObj, "bridgeCleared", false),
                    hasFloor5Fuse = VCLMiniJson.GetBool(sObj, "hasFloor5Fuse", false),
                    floor5PowerRestored = VCLMiniJson.GetBool(sObj, "floor5PowerRestored", false),
                    collectedLore = VCLMiniJson.GetStringList(sObj, "collectedLore"),
                    journalNotes = VCLMiniJson.GetStringList(sObj, "journalNotes"),
                };
            }

            var pObj = VCLMiniJson.GetObject(root, "player");
            if (pObj != null)
            {
                result.player = new VCLPlayerSaveData
                {
                    playerId = VCLMiniJson.GetInt(pObj, "playerId", 1),
                    posX = VCLMiniJson.GetFloat(pObj, "posX", -4.95f),
                    posY = VCLMiniJson.GetFloat(pObj, "posY", 16.5f),
                    posZ = VCLMiniJson.GetFloat(pObj, "posZ", 20.52f),
                    yaw = VCLMiniJson.GetFloat(pObj, "yaw", 50f),
                    pitch = VCLMiniJson.GetFloat(pObj, "pitch", -3f),
                    hp = VCLMiniJson.GetFloat(pObj, "hp", 100f),
                    stamina = VCLMiniJson.GetFloat(pObj, "stamina", 100f),
                    battery = VCLMiniJson.GetFloat(pObj, "battery", 1f),
                    flashlightOn = VCLMiniJson.GetBool(pObj, "flashlightOn", false),
                    crouching = VCLMiniJson.GetBool(pObj, "crouching", false),
                    isDowned = VCLMiniJson.GetBool(pObj, "isDowned", false),
                    isBleeding = VCLMiniJson.GetBool(pObj, "isBleeding", false),
                    equippedWeapon = VCLMiniJson.GetString(pObj, "equippedWeapon", "TayKhong"),
                    weaponDurabilities = VCLMiniJson.GetIntMap(pObj, "weaponDurabilities"),
                    inventoryCounts = VCLMiniJson.GetIntMap(pObj, "inventoryCounts"),
                };
            }

            var cObj = VCLMiniJson.GetObject(root, "companion");
            if (cObj != null)
            {
                result.companion = new VCLCompanionSaveData
                {
                    active = VCLMiniJson.GetBool(cObj, "active", false),
                    isFollowing = VCLMiniJson.GetBool(cObj, "isFollowing", true),
                    companionOrder = VCLMiniJson.GetInt(cObj, "companionOrder", 0),
                    posX = VCLMiniJson.GetFloat(cObj, "posX", -4.15f),
                    posY = VCLMiniJson.GetFloat(cObj, "posY", 16.5f),
                    posZ = VCLMiniJson.GetFloat(cObj, "posZ", 20.52f),
                    yaw = VCLMiniJson.GetFloat(cObj, "yaw", 50f),
                    hp = VCLMiniJson.GetFloat(cObj, "hp", 95f),
                    stamina = VCLMiniJson.GetFloat(cObj, "stamina", 110f),
                    battery = VCLMiniJson.GetFloat(cObj, "battery", 1f),
                    crouching = VCLMiniJson.GetBool(cObj, "crouching", false),
                    flashlightOn = VCLMiniJson.GetBool(cObj, "flashlightOn", false),
                    equippedWeapon = VCLMiniJson.GetString(cObj, "equippedWeapon", "TayKhong"),
                    inventoryCounts = VCLMiniJson.GetIntMap(cObj, "inventoryCounts"),
                };
            }

            var zArr = VCLMiniJson.GetArray(root, "zombies");
            if (zArr != null)
            {
                for (int i = 0; i < zArr.Count; i++)
                {
                    if (zArr[i] is Dictionary<string, object> zObj)
                    {
                        result.zombies.Add(new VCLZombieSaveData
                        {
                            id = VCLMiniJson.GetString(zObj, "id", ""),
                            storyTag = VCLMiniJson.GetString(zObj, "storyTag", ""),
                            state = VCLMiniJson.GetString(zObj, "state", "Idle"),
                            posX = VCLMiniJson.GetFloat(zObj, "posX", 0f),
                            posY = VCLMiniJson.GetFloat(zObj, "posY", 0f),
                            posZ = VCLMiniJson.GetFloat(zObj, "posZ", 0f),
                            yaw = VCLMiniJson.GetFloat(zObj, "yaw", 0f),
                            hp = VCLMiniJson.GetFloat(zObj, "hp", 85f),
                            alertLevel = VCLMiniJson.GetFloat(zObj, "alertLevel", 0f),
                            stateTimer = VCLMiniJson.GetFloat(zObj, "stateTimer", 0f),
                            staggerTimer = VCLMiniJson.GetFloat(zObj, "staggerTimer", 0f),
                            staggerAccum = VCLMiniJson.GetFloat(zObj, "staggerAccum", 0f),
                            hasNoiseTarget = VCLMiniJson.GetBool(zObj, "hasNoiseTarget", false),
                            lastHeardX = VCLMiniJson.GetFloat(zObj, "lastHeardX", 0f),
                            lastHeardZ = VCLMiniJson.GetFloat(zObj, "lastHeardZ", 0f),
                            isHighPriorityTarget = VCLMiniJson.GetBool(zObj, "isHighPriorityTarget", false),
                        });
                    }
                }
            }

            result.ValidateAndClamp();
            state = result;
            error = null;
            return true;
        }

        public static VCLSaveState FromJson(string json)
        {
            if (!TryFromJson(json, out var state, out var error))
                throw new FormatException(error ?? "Invalid VCLSaveState JSON.");
            return state;
        }
    }
}
