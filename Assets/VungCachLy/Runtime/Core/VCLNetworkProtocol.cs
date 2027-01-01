using System;
using System.Collections.Generic;

namespace VungCachLy.Core
{
    public static class VCLPacketKinds
    {
        public const string Hello = "hello";
        public const string Spawn = "spawn";
        public const string Pose = "pose";
        public const string Input = "input";
        public const string Interact = "interact";
        public const string Initial = "initial";
        public const string State = "state";
        public const string Message = "message";
        public const string Combat = "combat";
        public const string Vitals = "vitals";
        public const string Slice = "slice";
        public const string Zombie = "zombie";
        public const string Story = "story";
        public const string Ping = "ping";

        static readonly HashSet<string> AllKinds = new HashSet<string>(StringComparer.Ordinal)
        {
            Hello, Spawn, Pose, Input, Interact, Initial, State, Message,
            Combat, Vitals, Slice, Zombie, Story, Ping
        };

        public static bool IsKnown(string kind) => !string.IsNullOrEmpty(kind) && AllKinds.Contains(kind);
    }

    public readonly struct VCLPingData
    {
        public int PlayerId { get; }
        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public string Label { get; }
        public float ExpiresAt { get; }

        public VCLPingData(int playerId, float x, float y, float z, string label, float expiresAt)
        {
            PlayerId = playerId;
            X = x;
            Y = y;
            Z = z;
            Label = label ?? string.Empty;
            ExpiresAt = expiresAt;
        }
    }

    /// <summary>
    /// Flat co-op packet DTO using sparse JSON encoding so frequent pose packets remain compact (&lt; 256 bytes).
    /// </summary>
    public sealed class VCLNetworkMessage
    {
        public int v = VCLNetworkProtocol.ProtocolVersion;
        public string kind = "";
        public string id = "";
        public int seq;

        public float x;
        public float y;
        public float z;
        public float yaw;
        public float pitch;
        public bool crouch;
        public string anim = "";

        public float axisX;
        public float axisY;
        public bool sprint;

        public string target = "";
        public bool enabled;
        public float pointX;
        public float pointY;
        public float pointZ;

        public string message = "";

        public bool swing;
        public bool hit;
        public string weapon = "";
        public bool throwItem;
        public string itemId = "";
        public float damage;
        public float dirX;
        public float dirY;
        public float dirZ;

        public float hp;
        public float stamina;
        public bool downed;
        public float reviveProgress;
        public bool flashlightOn;
        public float battery;

        public string sliceId = "";
        public string sliceState = "";
        public string owner = "";

        public string zombieId = "";
        public string zombieState = "";

        public int beat;
        public string flag = "";
        public int choice = -1;

        public string label = "";
        public int playerId;

        public static VCLNetworkMessage CreateHello(string id, int playerId, string message = "")
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Hello, id = id ?? "", playerId = playerId, message = message ?? "" };
        }

        public static VCLNetworkMessage CreateSpawn(string id, int playerId, float x, float y, float z, float yaw)
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Spawn, id = id ?? "", playerId = playerId, x = x, y = y, z = z, yaw = yaw };
        }

        public static VCLNetworkMessage CreatePose(string id, float x, float y, float z, float yaw, float pitch, bool crouch, string anim = "")
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Pose, id = id ?? "", x = x, y = y, z = z, yaw = yaw, pitch = pitch, crouch = crouch, anim = anim ?? "" };
        }

        public static VCLNetworkMessage CreateInput(string id, float axisX, float axisY, float yaw, float pitch, bool sprint, bool crouch)
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Input, id = id ?? "", axisX = axisX, axisY = axisY, yaw = yaw, pitch = pitch, sprint = sprint, crouch = crouch };
        }

        public static VCLNetworkMessage CreateInteract(string id, string target, bool enabled, float pointX, float pointY, float pointZ)
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Interact, id = id ?? "", target = target ?? "", enabled = enabled, pointX = pointX, pointY = pointY, pointZ = pointZ };
        }

        public static VCLNetworkMessage CreateInitial(string id, string message = "", int beat = 0)
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Initial, id = id ?? "", message = message ?? "", beat = beat };
        }

        public static VCLNetworkMessage CreateState(string id, string target, bool enabled, string message = "")
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.State, id = id ?? "", target = target ?? "", enabled = enabled, message = message ?? "" };
        }

        public static VCLNetworkMessage CreateMessage(string id, string message)
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Message, id = id ?? "", message = message ?? "" };
        }

        public static VCLNetworkMessage CreateCombat(string id, bool swing, bool hit, string weapon, bool throwItem = false, string itemId = "", float damage = 0f, float dirX = 0f, float dirY = 0f, float dirZ = 0f)
        {
            return new VCLNetworkMessage
            {
                kind = VCLPacketKinds.Combat, id = id ?? "", swing = swing, hit = hit,
                weapon = weapon ?? "", throwItem = throwItem, itemId = itemId ?? "",
                damage = damage, dirX = dirX, dirY = dirY, dirZ = dirZ
            };
        }

        public static VCLNetworkMessage CreateVitals(string id, float hp, float stamina, bool downed, float reviveProgress, bool flashlightOn, float battery)
        {
            return new VCLNetworkMessage
            {
                kind = VCLPacketKinds.Vitals, id = id ?? "", hp = hp, stamina = stamina,
                downed = downed, reviveProgress = reviveProgress, flashlightOn = flashlightOn, battery = battery
            };
        }

        public static VCLNetworkMessage CreateSlice(string id, string sliceId, string sliceState, string owner = "")
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Slice, id = id ?? "", sliceId = sliceId ?? "", sliceState = sliceState ?? "", owner = owner ?? "" };
        }

        public static VCLNetworkMessage CreateZombie(string zombieId, string zombieState, float x, float y, float z, float yaw, float hp)
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Zombie, id = zombieId ?? "", zombieId = zombieId ?? "", zombieState = zombieState ?? "", x = x, y = y, z = z, yaw = yaw, hp = hp };
        }

        public static VCLNetworkMessage CreateStory(int beat, string flag = "", int choice = -1, string message = "")
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Story, beat = beat, flag = flag ?? "", choice = choice, message = message ?? "" };
        }

        public static VCLNetworkMessage CreatePing(int playerId, float x, float y, float z, string label = "")
        {
            return new VCLNetworkMessage { kind = VCLPacketKinds.Ping, playerId = playerId, x = x, y = y, z = z, label = label ?? "" };
        }
    }

    /// <summary>
    /// Versioned TCP 28760 JSON packet codec with strict bounds/finite validation,
    /// clamping, and backward-compatible decoding of legacy nested VCLPacket objects.
    /// </summary>
    public static class VCLNetworkProtocol
    {
        public const int ProtocolVersion = 1;
        public const int DefaultPort = 28760;
        public const int MaxPacketChars = 32768;
        public const float MaxCoordAbs = 10000f;
        public const int MaxMessageLength = 512;
        public const int MaxLabelLength = 128;

        static bool CheckCoord(float value, string name, out string error)
        {
            if (!VCLMiniJson.IsFinite(value))
            {
                error = "Non-finite value for '" + name + "'.";
                return false;
            }
            if (Math.Abs(value) > MaxCoordAbs)
            {
                error = "Coordinate '" + name + "' exceeds MaxCoordAbs.";
                return false;
            }
            error = null;
            return true;
        }

        static bool CheckFinite(float value, string name, out string error)
        {
            if (!VCLMiniJson.IsFinite(value))
            {
                error = "Non-finite value for '" + name + "'.";
                return false;
            }
            error = null;
            return true;
        }

        public static bool TrySerialize(VCLNetworkMessage msg, out string json, out string error)
        {
            json = null;
            error = null;
            if (msg == null)
            {
                error = "Packet message is null.";
                return false;
            }
            if (msg.v <= 0 || msg.v > ProtocolVersion)
            {
                error = "Unsupported protocol version.";
                return false;
            }
            if (!VCLPacketKinds.IsKnown(msg.kind))
            {
                error = "Unknown packet kind: '" + (msg.kind ?? "") + "'.";
                return false;
            }
            if (msg.message != null && msg.message.Length > MaxMessageLength)
            {
                error = "Message exceeds MaxMessageLength.";
                return false;
            }
            if (msg.label != null && msg.label.Length > MaxLabelLength)
            {
                error = "Label exceeds MaxLabelLength.";
                return false;
            }

            if (!CheckCoord(msg.x, "x", out error) || !CheckCoord(msg.y, "y", out error) || !CheckCoord(msg.z, "z", out error)
                || !CheckCoord(msg.pointX, "pointX", out error) || !CheckCoord(msg.pointY, "pointY", out error) || !CheckCoord(msg.pointZ, "pointZ", out error)
                || !CheckFinite(msg.yaw, "yaw", out error) || !CheckFinite(msg.pitch, "pitch", out error)
                || !CheckFinite(msg.axisX, "axisX", out error) || !CheckFinite(msg.axisY, "axisY", out error)
                || !CheckFinite(msg.damage, "damage", out error)
                || !CheckFinite(msg.dirX, "dirX", out error) || !CheckFinite(msg.dirY, "dirY", out error) || !CheckFinite(msg.dirZ, "dirZ", out error)
                || !CheckFinite(msg.hp, "hp", out error) || !CheckFinite(msg.stamina, "stamina", out error)
                || !CheckFinite(msg.reviveProgress, "reviveProgress", out error) || !CheckFinite(msg.battery, "battery", out error))
            {
                return false;
            }

            var d = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = msg.v,
                ["kind"] = msg.kind,
            };
            if (!string.IsNullOrEmpty(msg.id)) d["id"] = msg.id;
            if (msg.seq != 0) d["seq"] = msg.seq;

            switch (msg.kind)
            {
                case VCLPacketKinds.Hello:
                    d["playerId"] = msg.playerId;
                    if (!string.IsNullOrEmpty(msg.message)) d["message"] = msg.message;
                    break;
                case VCLPacketKinds.Spawn:
                    d["playerId"] = msg.playerId;
                    d["x"] = msg.x;
                    d["y"] = msg.y;
                    d["z"] = msg.z;
                    d["yaw"] = msg.yaw;
                    break;
                case VCLPacketKinds.Pose:
                    d["x"] = msg.x;
                    d["y"] = msg.y;
                    d["z"] = msg.z;
                    d["yaw"] = msg.yaw;
                    d["pitch"] = msg.pitch;
                    if (msg.crouch) d["crouch"] = true;
                    if (!string.IsNullOrEmpty(msg.anim)) d["anim"] = msg.anim;
                    break;
                case VCLPacketKinds.Input:
                    d["axisX"] = msg.axisX;
                    d["axisY"] = msg.axisY;
                    d["yaw"] = msg.yaw;
                    d["pitch"] = msg.pitch;
                    if (msg.sprint) d["sprint"] = true;
                    if (msg.crouch) d["crouch"] = true;
                    break;
                case VCLPacketKinds.Interact:
                    d["target"] = msg.target ?? "";
                    d["enabled"] = msg.enabled;
                    d["pointX"] = msg.pointX;
                    d["pointY"] = msg.pointY;
                    d["pointZ"] = msg.pointZ;
                    break;
                case VCLPacketKinds.Initial:
                    if (!string.IsNullOrEmpty(msg.message)) d["message"] = msg.message;
                    if (msg.beat != 0) d["beat"] = msg.beat;
                    break;
                case VCLPacketKinds.State:
                    if (!string.IsNullOrEmpty(msg.target)) d["target"] = msg.target;
                    d["enabled"] = msg.enabled;
                    if (!string.IsNullOrEmpty(msg.message)) d["message"] = msg.message;
                    break;
                case VCLPacketKinds.Message:
                    d["message"] = msg.message ?? "";
                    break;
                case VCLPacketKinds.Combat:
                    if (msg.swing) d["swing"] = true;
                    if (msg.hit) d["hit"] = true;
                    if (!string.IsNullOrEmpty(msg.weapon)) d["weapon"] = msg.weapon;
                    if (msg.throwItem) d["throwItem"] = true;
                    if (!string.IsNullOrEmpty(msg.itemId)) d["itemId"] = msg.itemId;
                    if (msg.damage != 0f) d["damage"] = msg.damage;
                    if (msg.dirX != 0f) d["dirX"] = msg.dirX;
                    if (msg.dirY != 0f) d["dirY"] = msg.dirY;
                    if (msg.dirZ != 0f) d["dirZ"] = msg.dirZ;
                    break;
                case VCLPacketKinds.Vitals:
                    d["hp"] = msg.hp;
                    d["stamina"] = msg.stamina;
                    if (msg.downed) d["downed"] = true;
                    d["reviveProgress"] = msg.reviveProgress;
                    if (msg.flashlightOn) d["flashlightOn"] = true;
                    d["battery"] = msg.battery;
                    break;
                case VCLPacketKinds.Slice:
                    d["sliceId"] = msg.sliceId ?? "";
                    d["sliceState"] = msg.sliceState ?? "";
                    if (!string.IsNullOrEmpty(msg.owner)) d["owner"] = msg.owner;
                    break;
                case VCLPacketKinds.Zombie:
                    d["zombieId"] = msg.zombieId ?? "";
                    d["zombieState"] = msg.zombieState ?? "Idle";
                    d["x"] = msg.x;
                    d["y"] = msg.y;
                    d["z"] = msg.z;
                    d["yaw"] = msg.yaw;
                    d["hp"] = msg.hp;
                    break;
                case VCLPacketKinds.Story:
                    d["beat"] = msg.beat;
                    if (!string.IsNullOrEmpty(msg.flag)) d["flag"] = msg.flag;
                    if (msg.choice >= 0) d["choice"] = msg.choice;
                    if (!string.IsNullOrEmpty(msg.message)) d["message"] = msg.message;
                    break;
                case VCLPacketKinds.Ping:
                    d["playerId"] = msg.playerId;
                    d["x"] = msg.x;
                    d["y"] = msg.y;
                    d["z"] = msg.z;
                    if (!string.IsNullOrEmpty(msg.label)) d["label"] = msg.label;
                    break;
            }

            try
            {
                string serialized = VCLMiniJson.Serialize(d);
                if (serialized.Length > MaxPacketChars)
                {
                    error = "Serialized packet exceeds MaxPacketChars.";
                    return false;
                }
                json = serialized;
                return true;
            }
            catch (ArgumentException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string Serialize(VCLNetworkMessage msg)
        {
            if (!TrySerialize(msg, out string json, out string error))
                throw new ArgumentException(error ?? "Failed to serialize network message.");
            return json;
        }

        static bool TryReadFloatStrict(Dictionary<string, object> obj, string key, out float value, out string error)
        {
            value = 0f;
            error = null;
            if (obj == null || !obj.TryGetValue(key, out object raw) || raw == null) return true;
            double d;
            if (raw is long l) d = l;
            else if (raw is double dv) d = dv;
            else
            {
                error = "Expected number for field '" + key + "'.";
                return false;
            }
            if (!VCLMiniJson.IsFinite(d))
            {
                error = "Non-finite value for field '" + key + "'.";
                return false;
            }
            float f = (float)d;
            if (!VCLMiniJson.IsFinite(f))
            {
                error = "Float overflow for field '" + key + "'.";
                return false;
            }
            value = f;
            return true;
        }

        static bool TryReadCoordStrict(Dictionary<string, object> obj, string key, out float value, out string error)
        {
            if (!TryReadFloatStrict(obj, key, out value, out error)) return false;
            if (Math.Abs(value) > MaxCoordAbs)
            {
                error = "Coordinate '" + key + "' exceeds MaxCoordAbs.";
                return false;
            }
            return true;
        }

        public static bool TryDeserialize(string json, out VCLNetworkMessage msg, out string error)
        {
            msg = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Packet JSON is empty.";
                return false;
            }
            if (json.Length > MaxPacketChars)
            {
                error = "Packet JSON exceeds MaxPacketChars.";
                return false;
            }

            if (!VCLMiniJson.TryParseObject(json, out var obj, out error))
                return false;

            int ver = obj.ContainsKey("v") ? VCLMiniJson.GetInt(obj, "v", -1) : ProtocolVersion;
            if (ver <= 0 || ver > ProtocolVersion)
            {
                error = "Unsupported protocol version.";
                return false;
            }

            string kind = VCLMiniJson.GetString(obj, "kind", string.Empty);
            if (!VCLPacketKinds.IsKnown(kind))
            {
                error = "Missing or unknown packet kind.";
                return false;
            }

            string messageText = VCLMiniJson.GetString(obj, "message", string.Empty);
            string labelText = VCLMiniJson.GetString(obj, "label", string.Empty);
            if (messageText.Length > MaxMessageLength)
            {
                error = "Message exceeds MaxMessageLength.";
                return false;
            }
            if (labelText.Length > MaxLabelLength)
            {
                error = "Label exceeds MaxLabelLength.";
                return false;
            }

            if (!TryReadCoordStrict(obj, "x", out float x, out error)
                || !TryReadCoordStrict(obj, "y", out float y, out error)
                || !TryReadCoordStrict(obj, "z", out float z, out error)
                || !TryReadCoordStrict(obj, "pointX", out float pointX, out error)
                || !TryReadCoordStrict(obj, "pointY", out float pointY, out error)
                || !TryReadCoordStrict(obj, "pointZ", out float pointZ, out error)
                || !TryReadFloatStrict(obj, "yaw", out float yaw, out error)
                || !TryReadFloatStrict(obj, "pitch", out float pitch, out error)
                || !TryReadFloatStrict(obj, "axisX", out float axisX, out error)
                || !TryReadFloatStrict(obj, "axisY", out float axisY, out error)
                || !TryReadFloatStrict(obj, "damage", out float damage, out error)
                || !TryReadFloatStrict(obj, "dirX", out float dirX, out error)
                || !TryReadFloatStrict(obj, "dirY", out float dirY, out error)
                || !TryReadFloatStrict(obj, "dirZ", out float dirZ, out error)
                || !TryReadFloatStrict(obj, "hp", out float hp, out error)
                || !TryReadFloatStrict(obj, "stamina", out float stamina, out error)
                || !TryReadFloatStrict(obj, "reviveProgress", out float reviveProgress, out error)
                || !TryReadFloatStrict(obj, "battery", out float battery, out error))
            {
                return false;
            }

            // Legacy VCLPacket nested object interop (position/axis/point)
            bool hasFlatXYZ = obj.ContainsKey("x") || obj.ContainsKey("y") || obj.ContainsKey("z");
            var posObj = VCLMiniJson.GetObject(obj, "position");
            if (!hasFlatXYZ && posObj != null)
            {
                if (!TryReadCoordStrict(posObj, "x", out x, out error)
                    || !TryReadCoordStrict(posObj, "y", out y, out error)
                    || !TryReadCoordStrict(posObj, "z", out z, out error))
                    return false;
            }

            bool hasFlatAxis = obj.ContainsKey("axisX") || obj.ContainsKey("axisY");
            var axisObj = VCLMiniJson.GetObject(obj, "axis");
            if (!hasFlatAxis && axisObj != null)
            {
                if (!TryReadFloatStrict(axisObj, "x", out axisX, out error)
                    || !TryReadFloatStrict(axisObj, "y", out axisY, out error))
                    return false;
            }

            bool hasFlatPoint = obj.ContainsKey("pointX") || obj.ContainsKey("pointY") || obj.ContainsKey("pointZ");
            var pointObj = VCLMiniJson.GetObject(obj, "point");
            if (!hasFlatPoint && pointObj != null)
            {
                if (!TryReadCoordStrict(pointObj, "x", out pointX, out error)
                    || !TryReadCoordStrict(pointObj, "y", out pointY, out error)
                    || !TryReadCoordStrict(pointObj, "z", out pointZ, out error))
                    return false;
            }

            // Clamp bounded fields
            pitch = Math.Max(-89f, Math.Min(89f, pitch));
            battery = Math.Max(0f, Math.Min(1f, battery));
            reviveProgress = Math.Max(0f, Math.Min(1f, reviveProgress));
            hp = Math.Max(0f, hp);
            stamina = Math.Max(0f, stamina);
            damage = Math.Max(0f, damage);

            float axisMagSq = axisX * axisX + axisY * axisY;
            if (axisMagSq > 1f)
            {
                float invMag = 1f / (float)Math.Sqrt(axisMagSq);
                axisX *= invMag;
                axisY *= invMag;
            }

            int beat = Math.Max(0, Math.Min((int)VCLChapter1Beat.Completed, VCLMiniJson.GetInt(obj, "beat", 0)));

            msg = new VCLNetworkMessage
            {
                v = ver,
                kind = kind,
                id = VCLMiniJson.GetString(obj, "id", string.Empty),
                seq = VCLMiniJson.GetInt(obj, "seq", 0),
                x = x,
                y = y,
                z = z,
                yaw = yaw,
                pitch = pitch,
                crouch = VCLMiniJson.GetBool(obj, "crouch", false),
                anim = VCLMiniJson.GetString(obj, "anim", string.Empty),
                axisX = axisX,
                axisY = axisY,
                sprint = VCLMiniJson.GetBool(obj, "sprint", false),
                target = VCLMiniJson.GetString(obj, "target", string.Empty),
                enabled = VCLMiniJson.GetBool(obj, "enabled", false),
                pointX = pointX,
                pointY = pointY,
                pointZ = pointZ,
                message = messageText,
                swing = VCLMiniJson.GetBool(obj, "swing", false),
                hit = VCLMiniJson.GetBool(obj, "hit", false),
                weapon = VCLMiniJson.GetString(obj, "weapon", string.Empty),
                throwItem = VCLMiniJson.GetBool(obj, "throwItem", false),
                itemId = VCLMiniJson.GetString(obj, "itemId", string.Empty),
                damage = damage,
                dirX = dirX,
                dirY = dirY,
                dirZ = dirZ,
                hp = hp,
                stamina = stamina,
                downed = VCLMiniJson.GetBool(obj, "downed", false),
                reviveProgress = reviveProgress,
                flashlightOn = VCLMiniJson.GetBool(obj, "flashlightOn", false),
                battery = battery,
                sliceId = VCLMiniJson.GetString(obj, "sliceId", string.Empty),
                sliceState = VCLMiniJson.GetString(obj, "sliceState", string.Empty),
                owner = VCLMiniJson.GetString(obj, "owner", string.Empty),
                zombieId = VCLMiniJson.GetString(obj, "zombieId", string.Empty),
                zombieState = VCLMiniJson.GetString(obj, "zombieState", "Idle"),
                beat = beat,
                flag = VCLMiniJson.GetString(obj, "flag", string.Empty),
                choice = VCLMiniJson.GetInt(obj, "choice", -1),
                label = labelText,
                playerId = VCLMiniJson.GetInt(obj, "playerId", 0),
            };

            error = null;
            return true;
        }
    }
}
