using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VungCachLy.Core;

namespace VungCachLy
{
    public sealed class VCLSession : MonoBehaviour
    {
        public static VCLSession Instance { get; private set; }
        public GameObject avatarPrefab;
        public GameObject viewmodelPrefab;
        public VCLMotion motion = new VCLMotion();
        public Camera overview;
        public readonly Dictionary<int, VCLPlayer> Players = new Dictionary<int, VCLPlayer>();
        public readonly Dictionary<string, VCLInteractable> Interactions = new Dictionary<string, VCLInteractable>();
        public bool Playing { get; private set; }
        public bool Paused { get; private set; }
        public bool Online { get; private set; }
        public bool Authoritative => !Online || network == null || network.server;
        public bool IsJoining => joining;
        public bool IsNetworkConnected => network != null && network.connected;
        public string ConnectionNote => note;
        public string CurrentToast => Time.unscaledTime < messageUntil ? message : "";
        public bool ExternalUIActive { get; set; }
        public VCLInteractable AimedInteractable => aimed;
        public float AimedHoldProgress => (aimed && aimed.household && aimed.household.holdSeconds > 0f)
            ? Mathf.Clamp01(heldTime / aimed.household.holdSeconds) : 0f;

        public int localId = 1;
        VCLNetwork network;
        string address = "127.0.0.1";
        string note = "";
        string message = "";
        float messageUntil;
        float nextSnapshot;
        float nextVitalsSync;
        public event Action<int, string, bool> InteractionChanged;
        public event Action<int, bool> PlayerConnectionChanged;
        public event Action<bool> OnMenuStateChanged;
        public event Action<VCLPingData> OnRemotePing;
        public LayerMask interactionLayers = 1;
        [Min(.25f)] public float interactionReach = 2.35f;
        VCLInteractable aimed, holdingTarget;
        float heldTime;
        bool touchInteractHeld;
        bool touchInteractPressed;

        public void SetTouchInteract(bool held, bool pressed)
        {
            touchInteractHeld = held;
            if (pressed) touchInteractPressed = true;
        }

        void RequestUse(VCLInteractable item, Vector3 point)
        {
            if (Authoritative) Interact(localId, item.interactionId, point);
            else Send(new VCLPacket { kind = "interact", target = item.interactionId, point = point, enabled = !item.state });
        }

        public void RefreshHeld(int id)
        {
            foreach (var item in Interactions.Values)
                if (item.household && item.household.owner == id) item.household.UpdateCarry();
        }

        void ReleaseHeld(int id)
        {
            foreach (var item in Interactions.Values)
                if (item.household && item.household.owner == id)
                {
                    item.household.owner = 0;
                    item.SetState(false, false);
                    Send(new VCLPacket { kind = "state", target = item.interactionId });
                }
        }

        GUIStyle titleStyle, bodyStyle;
        bool joining;
        VCLSettings settings;
        VCLSettingsMenu settingsMenu;

        void Awake()
        {
            Instance = this;
            foreach (var item in GetComponentsInChildren<VCLInteractable>(true))
                Interactions[item.interactionId] = item;
            Application.runInBackground = true;
            settings = gameObject.AddComponent<VCLSettings>();
            settingsMenu = gameObject.AddComponent<VCLSettingsMenu>();
            foreach (var item in Interactions.Values) item.SetState(item.state, false);
        }

        public void StartSolo() => Solo();
        public void StartHost(int port = 28760)
        {
            if (joining || Playing) return;
            try
            {
                network = new VCLNetwork();
                network.Host(port);
                Online = true;
                localId = 1;
                StartGame();
                Spawn(1);
            }
            catch (Exception e) { ResetSession(e.Message); }
        }

        public void StartJoin(string host, int port = 28760)
        {
            if (!string.IsNullOrWhiteSpace(host)) address = host.Trim();
            if (joining || Playing) return;
            network = new VCLNetwork();
            Online = true;
            joining = true;
            localId = 2;
            note = "Đang kết nối… Esc để hủy.";
            network.Join(address.Trim(), port);
        }

        public void ContinueFromSave()
        {
            Solo();
            var saveMgr = FindAnyObjectByType<VCLSaveManager>();
            if (saveMgr != null && saveMgr.HasSave())
            {
                saveMgr.LoadLatest();
            }
            else
            {
                var director = FindAnyObjectByType<VCLStoryDirector>();
                director?.LoadCheckpoint();
            }
        }

        public void ReturnToMainMenu()
        {
            ResetSession("");
            OnMenuStateChanged?.Invoke(true);
        }

        public void RestartCheckpoint()
        {
            if (!Playing) return;
            SetPause(false);
            var saveMgr = FindAnyObjectByType<VCLSaveManager>();
            if (saveMgr != null && saveMgr.HasSave())
            {
                saveMgr.LoadLatest();
                ShowMessage("Đã tải lại checkpoint gần nhất.");
                return;
            }
            var director = FindAnyObjectByType<VCLStoryDirector>();
            director?.LoadCheckpoint();
            if (Players.TryGetValue(localId, out var p) && p)
            {
                p.ClearDownedAndRestore(p.CharacterSpec.MaxHp, p.CharacterSpec.MaxStamina);
                p.Teleport(new Vector3(-4.95f, 16.5f, 20.52f));
            }
            ShowMessage("Đã khởi động lại từ đầu căn 0603.");
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void Solo()
        {
            if (joining || Playing) return;
            localId = 1;
            Online = false;
            StartGame();
            Spawn(1);
        }

        public void Host() => StartHost(VCLNetwork.Port);

        public void Join() => StartJoin(address, VCLNetwork.Port);

        void StartGame()
        {
            Playing = true;
            joining = false;
            SetPause(false);
            if (overview) overview.gameObject.SetActive(false);
            OnMenuStateChanged?.Invoke(false);
        }

        public VCLPlayer Spawn(int id)
        {
            if (Players.TryGetValue(id, out var existing)) return existing;
            var obj = new GameObject("Player_" + id);
            obj.layer = 8;
            obj.transform.position = new Vector3(id == 1 ? -4.95f : -4.15f, 16.5f, 20.52f);
            var actor = obj.AddComponent<VCLPlayer>();
            actor.yaw = 50;
            actor.Initialize(id, id == localId, avatarPrefab);
            actor.lastInputTime = Time.unscaledTime;
            Players[id] = actor;
            return actor;
        }

        public void SetPause(bool value)
        {
            if (!value && settings && settings.IsOpen) settings.Close();
            Paused = value;
            Time.timeScale = Paused && !Online ? 0 : 1;
            Cursor.lockState = Playing && !Paused ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !Playing || Paused;
            if (Players.TryGetValue(localId, out var actor))
            {
                actor.ResumeLook();
                actor.intent = Vector2.zero;
                actor.sprint = false;
            }
            aimed = holdingTarget = null;
            heldTime = 0;
            OnMenuStateChanged?.Invoke(!Playing || Paused);
        }

        void Update()
        {
            if (!ExternalUIActive && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (settings.IsOpen) settingsMenu.Back();
                else if (Playing) SetPause(!Paused);
                else if (joining) ResetSession("Đã hủy kết nối.");
            }
            PumpNetwork();
            if (!Playing) return;
            if (!Paused && Players.TryGetValue(localId, out var actor) && actor.view && actor.Captured)
            {
                aimed = null;
                var camera = actor.view.transform;
                if (actor.Seat)
                {
                    aimed = actor.Seat.GetComponent<VCLInteractable>();
                    if ((Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) || touchInteractPressed) RequestUse(aimed, aimed.transform.position);
                }
                else if (Physics.Raycast(camera.position, camera.forward, out RaycastHit hit, interactionReach + Vector3.Distance(camera.position, actor.transform.position + Vector3.up * actor.StandEyeOffset), interactionLayers, QueryTriggerInteraction.Collide))
                {
                    var target = hit.collider.GetComponentInParent<VCLInteractable>();
                    if (target && (!target.household || target.household.owner == 0 || target.household.owner == localId) && CanReach(actor, target, hit.point)) aimed = target;
                    if (aimed && aimed.household && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && !string.IsNullOrEmpty(aimed.household.detail))
                        ShowMessage(aimed.household.detail);
                    bool eHeld = (Keyboard.current != null && Keyboard.current.eKey.isPressed) || touchInteractHeld;
                    bool eDown = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) || touchInteractPressed;
                    if (holdingTarget != aimed || !eHeld)
                    { holdingTarget = aimed; heldTime = 0; }
                    bool trigger = eDown;
                    if (aimed && aimed.household && aimed.household.holdSeconds > 0)
                    {
                        float before = heldTime;
                        if (eHeld) heldTime += Time.unscaledDeltaTime;
                        trigger = before < aimed.household.holdSeconds && heldTime >= aimed.household.holdSeconds;
                    }
                    if (aimed && trigger)
                    {
                        if (!aimed.household && !string.IsNullOrEmpty(aimed.inspection))
                        {
                            ShowMessage(aimed.inspection);
                            InteractionChanged?.Invoke(localId, aimed.interactionId, true);
                        }
                        else RequestUse(aimed, hit.point);
                    }
                }
                touchInteractPressed = false;
                if (!aimed) { holdingTarget = null; heldTime = 0; }
            }
            if (Online && network != null && network.connected && Authoritative && Time.unscaledTime >= nextSnapshot)
            {
                nextSnapshot = Time.unscaledTime + .05f;
                foreach (var player in Players.Values)
                {
                    Send(new VCLPacket
                    {
                        kind = "pose",
                        id = player.playerId,
                        position = player.transform.position,
                        yaw = player.yaw,
                        pitch = player.pitch,
                        crouch = player.crouching
                    });
                }
            }
            if (Online && network != null && network.connected && Authoritative && Time.unscaledTime >= nextVitalsSync)
            {
                nextVitalsSync = Time.unscaledTime + .25f;
                foreach (var player in Players.Values)
                {
                    var vitals = VCLNetworkMessage.CreateVitals(
                        player.playerId.ToString(), player.hp, player.stamina, player.IsDowned,
                        player.ReviveProgress, false, Mathf.Clamp01(player.flashlightBattery / 100f));
                    SendProtocol(vitals);
                }
            }
        }

        public bool CanReach(VCLPlayer player, VCLInteractable target, Vector3 point)
        {
            if (!Finite(point)) return false;
            Vector3 eye = player.transform.position + Vector3.up * player.StandEyeOffset;
            Vector3 direction = point - eye;
            if (direction.magnitude > interactionReach || direction.sqrMagnitude < .0001f) return false;
            return Physics.Raycast(eye, direction.normalized, out RaycastHit hit, direction.magnitude + .04f, interactionLayers, QueryTriggerInteraction.Collide)
                && hit.collider.GetComponentInParent<VCLInteractable>() == target;
        }

        public bool Interact(int id, string targetId, Vector3 point)
        {
            if (!Players.TryGetValue(id, out var actor) || targetId == null ||
                !Interactions.TryGetValue(targetId, out var item) || (actor.Seat ? actor.Seat != item.household : !CanReach(actor, item, point))
                || (!item.household && !string.IsNullOrEmpty(item.inspection))) return false;
            var home = item.household;
            if (home && home.pulse && item.state) return false;
            if (home && home.seat && item.state && !actor.CanStand()) return false;
            if (home && (home.Portable || home.seat))
            {
                if (home.owner != 0 && home.owner != id) return false;
                if (home.Portable && home.owner == 0)
                    foreach (var other in Interactions.Values)
                        if (other.household && other.household.Portable && other.household.owner == id) return false;
            }
            if (item.Obstructed())
            {
                if (id == localId) ShowMessage("Lùi khỏi tầm mở cửa rồi thử lại.");
                else Send(new VCLPacket { kind = "message", message = "Lùi khỏi tầm mở cửa rồi thử lại." });
                return false;
            }
            if (home && (home.Portable || home.seat)) home.owner = item.state ? 0 : id;
            item.SetState(!item.state, true);
            string info = home ? (item.state ? home.onMessage : home.offMessage) : null;
            if (!string.IsNullOrEmpty(info))
            {
                if (id == localId) ShowMessage(info);
                else Send(new VCLPacket { kind = "message", message = info });
            }
            Send(new VCLPacket { kind = "state", target = targetId, enabled = item.state, id = item.household ? item.household.owner : 0 });
            InteractionChanged?.Invoke(id, targetId, item.state);
            return true;
        }

        internal void FinishPulse(VCLInteractable item)
        {
            if (!Authoritative || !item.state || !item.household || !item.household.pulse) return;
            item.SetState(false, false);
            Send(new VCLPacket { kind = "initial", target = item.interactionId, enabled = false });
        }

        public void SendControls(VCLPlayer actor)
        {
            if (!Online || Authoritative) return;
            Send(new VCLPacket
            {
                kind = "input",
                axis = actor.intent,
                yaw = actor.yaw,
                pitch = actor.pitch,
                crouch = actor.crouching,
                sprint = actor.sprint
            });
        }

        public void BroadcastCombat(int playerId, bool swing, bool hit, string weaponId, bool throwItem, string itemId, float damage, Vector3 dir)
        {
            if (!Online || network == null || !network.connected) return;
            var msg = VCLNetworkMessage.CreateCombat(playerId.ToString(), swing, hit, weaponId, throwItem, itemId, damage, dir.x, dir.y, dir.z);
            SendProtocol(msg);
        }

        public void BroadcastPing(VCLPingData ping)
        {
            if (!Online || network == null || !network.connected) return;
            SendProtocol(VCLNetworkMessage.CreatePing(ping.PlayerId, ping.X, ping.Y, ping.Z, ping.Label));
        }

        void Send(VCLPacket packet) { network?.Send(JsonUtility.ToJson(packet)); }

        void SendProtocol(VCLNetworkMessage msg)
        {
            if (network == null || !network.connected) return;
            if (VCLNetworkProtocol.TrySerialize(msg, out var json, out _)) network.Send(json);
        }

        void PumpNetwork()
        {
            if (network == null) return;
            int count = 0;
            while (count++ < 128 && network.incoming.TryDequeue(out string text))
            {
                if (text == "CONNECTED")
                {
                    if (network.server)
                    {
                        Spawn(2);
                        Send(new VCLPacket { kind = "spawn", id = 1 });
                        Send(new VCLPacket { kind = "spawn", id = 2 });
                        foreach (var item in Interactions.Values)
                            Send(new VCLPacket { kind = "initial", target = item.interactionId, enabled = item.state, id = item.household ? item.household.owner : 0 });
                        PlayerConnectionChanged?.Invoke(2, true);
                    }
                    else { StartGame(); }
                    continue;
                }
                if (text == "DISCONNECTED" || text.StartsWith("ERROR "))
                {
                    if (network.server && text == "DISCONNECTED")
                    {
                        ReleaseHeld(2);
                        PlayerConnectionChanged?.Invoke(2, false);
                        if (Players.TryGetValue(2, out var guest) && !guest.isCompanionAI) Destroy(guest.gameObject);
                        if (!Players.TryGetValue(2, out var keep) || !keep.isCompanionAI) Players.Remove(2);
                        ShowMessage("Đồng đội đã rời phòng — AI Mỹ tiếp quản.");
                    }
                    else ResetSession(text == "DISCONNECTED" ? "Máy chủ đã rời phòng." : text.Substring(6));
                    continue;
                }
                try
                {
                    // Check versioned VCLNetworkProtocol messages first (vitals / ping / combat / story)
                    if (text.Contains("\"v\":") && VCLNetworkProtocol.TryDeserialize(text, out var proto, out _))
                    {
                        HandleProtocolMessage(proto);
                        continue;
                    }

                    var packet = JsonUtility.FromJson<VCLPacket>(text);
                    if (packet == null || string.IsNullOrEmpty(packet.kind)) continue;
                    if (network.server)
                    {
                        if (packet.kind == "input" && Players.TryGetValue(2, out var player) &&
                            Finite(packet.yaw) && Finite(packet.axis.x) && Finite(packet.axis.y))
                        {
                            player.intent = Vector2.ClampMagnitude(packet.axis, 1);
                            player.yaw = packet.yaw;
                            player.pitch = packet.pitch;
                            player.crouching = packet.crouch;
                            player.sprint = packet.sprint;
                            player.lastInputTime = Time.unscaledTime;
                        }
                        else if (packet.kind == "interact" && packet.target != null && Interactions.TryGetValue(packet.target, out var requested) && requested.state != packet.enabled)
                            Interact(2, packet.target, packet.point);
                    }
                    else
                    {
                        switch (packet.kind)
                        {
                            case "spawn":
                                if (packet.id == 1 || packet.id == 2) Spawn(packet.id);
                                break;
                            case "pose":
                                if (Players.TryGetValue(packet.id, out var actor) && Finite(packet.position) && Finite(packet.yaw))
                                    actor.ReceivePose(packet.position, packet.yaw, packet.pitch, packet.crouch);
                                break;
                            case "initial":
                            case "state":
                                if (packet.target != null && Interactions.TryGetValue(packet.target, out var item))
                                {
                                    if (item.household) item.household.owner = packet.id;
                                    item.SetState(packet.enabled, packet.kind != "initial");
                                }
                                break;
                            case "message": ShowMessage(packet.message); break;
                        }
                    }
                }
                catch (ArgumentException) { ShowMessage("Bỏ qua gói tin không hợp lệ."); }
            }
        }

        void HandleProtocolMessage(VCLNetworkMessage msg)
        {
            if (msg == null) return;
            switch (msg.kind)
            {
                case VCLPacketKinds.Vitals:
                    if (int.TryParse(msg.id, out int pid) && Players.TryGetValue(pid, out var p) && !Authoritative)
                    {
                        p.hp = msg.hp;
                        p.stamina = msg.stamina;
                        p.ReviveProgress = msg.reviveProgress;
                        p.flashlightBattery = Mathf.Clamp(msg.battery * 100f, 0f, 100f);
                    }
                    break;
                case VCLPacketKinds.Ping:
                    var ping = new VCLPingData(msg.playerId, msg.x, msg.y, msg.z, msg.label, Time.time + 6f);
                    OnRemotePing?.Invoke(ping);
                    ShowMessage("Đồng đội đánh dấu: " + msg.label);
                    break;
                case VCLPacketKinds.Message:
                    ShowMessage(msg.message);
                    break;
            }
        }

        public void ResetSession(string reason)
        {
            network?.Dispose();
            network = null;
            ReleaseHeld(1);
            ReleaseHeld(2);
            foreach (var actor in Players.Values) if (actor) Destroy(actor.gameObject);
            Players.Clear();
            Playing = false;
            Online = false;
            joining = false;
            SetPause(false);
            if (overview) overview.gameObject.SetActive(true);
            note = reason;
        }

        public void ShowMessage(string value) { message = value ?? ""; messageUntil = Time.unscaledTime + 7; }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

        void OnGUI()
        {
            if (ExternalUIActive || (settings && settings.IsOpen)) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1080f, Screen.height / 720f, 1));
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, wordWrap = true };
                bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            }
            if (!Playing)
            {
                GUILayout.BeginArea(new Rect(40, 55, 440, 390), GUI.skin.box);
                GUILayout.Label("VÙNG CÁCH LY", titleStyle);
                GUILayout.Label("HIÊN NAM / CĂN 0603 · TẦNG 6\nCần Thơ · 2030", bodyStyle);
                if (GUILayout.Button("Chơi thử một mình", GUILayout.Height(40))) Solo();
                if (GUILayout.Button("Tạo phòng · Thiên", GUILayout.Height(40))) Host();
                address = GUILayout.TextField(address, GUILayout.Height(30));
                if (GUILayout.Button("Vào phòng · Mỹ", GUILayout.Height(40))) Join();
                GUILayout.Label(note, bodyStyle);
                GUILayout.EndArea();
                return;
            }
            var config = settings.Current;
            bodyStyle.fontSize = Mathf.RoundToInt(16 * config.uiScale);
            string role = localId == 1 ? "Thiên" : "Mỹ";
            if (!Paused && !config.autoHide) GUI.Label(new Rect(22, 16, 1000, 90), role + " / " + (Online ? Players.Count + "/2 người" : "Một người")
                + "\nHIÊN NAM · Căn 0603, tầng 6" + (config.tutorial ? "\nWASD Đi bộ   Shift Chạy   V FPS/TPS   E Tương tác   Esc Tạm dừng" : ""), bodyStyle);
            if (!Paused)
            {
                if (config.crosshair)
                {
                    titleStyle.fontSize = Mathf.RoundToInt(32 * config.crosshairSize);
                    GUI.Label(new Rect(532, 347, 48, 48), "·", titleStyle);
                    titleStyle.fontSize = 32;
                }
                if (aimed && config.hints) GUI.Label(new Rect(340, 387, 440, 36), (aimed.household && aimed.household.holdSeconds > 0 ? "[Giữ E] " : "[E] ") + aimed.Prompt() + (aimed.household && !string.IsNullOrEmpty(aimed.household.detail) ? "   [R] Xem kỹ" : ""), bodyStyle);
                if (Time.unscaledTime < messageUntil) GUI.Label(new Rect(280, 520, 520, 72), message, bodyStyle);
                return;
            }
            GUI.Box(new Rect(0, 0, 1080, 720), "");
            GUILayout.BeginArea(new Rect(340, 225, 400, 280), GUI.skin.box);
            GUILayout.Label("TẠM DỪNG", titleStyle);
            GUILayout.Label(Online ? "Đồng đội vẫn đang chơi." : "HIÊN NAM · CĂN 0603", bodyStyle);
            if (GUILayout.Button("Tiếp tục", GUILayout.Height(42))) SetPause(false);
            if (GUILayout.Button("Cài đặt", GUILayout.Height(42))) settings.Open();
            GUILayout.EndArea();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && Playing && !Paused) SetPause(true);
        }

        void OnDestroy()
        {
            network?.Dispose();
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Instance == this) Instance = null;
        }
    }
}
