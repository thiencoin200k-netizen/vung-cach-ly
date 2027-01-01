using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VungCachLy.Core;

namespace VungCachLy
{
    /// <summary>
    /// Atomic full-state checkpoint save/load manager backed by VungCachLy.Core.VCLSaveState.
    /// Automatically disables itself during --verify-* runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLSaveManager : MonoBehaviour
    {
        const string SaveFileName = "vcl_checkpoint_v1.json";
        const string PrefFallbackKey = "VCL.FullSave.v1";

        public static VCLSaveManager Instance { get; private set; }
        bool verificationMode;

        string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        public bool HasSave()
        {
            if (verificationMode) return false;
            return File.Exists(SavePath) || PlayerPrefs.HasKey(PrefFallbackKey);
        }

        public bool SaveCurrent(string checkpointId = "manual")
        {
            if (verificationMode) return false;
            var session = VCLSession.Instance;
            var director = FindAnyObjectByType<VCLStoryDirector>();
            var slice = FindAnyObjectByType<VCLChapter1VerticalSlice>();
            var atmo = FindAnyObjectByType<VCLAtmosphereController>();
            if (!session || !director) return false;

            var state = new VCLSaveState
            {
                version = VCLSaveState.CurrentVersion,
                savedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                checkpointId = string.IsNullOrEmpty(checkpointId) ? "checkpoint" : checkpointId,
                story = director.Story.SaveCheckpoint(),
                elapsedSeconds = slice != null ? slice.ElapsedSeconds : 0f,
                zombiesDefeated = slice != null ? slice.ZombiesDefeatedCount : 0,
                endingReached = slice != null && slice.SliceCompleted,
                blackoutActive = atmo != null && atmo.blackout
            };

            if (session.Players.TryGetValue(session.localId, out var p) && p)
            {
                state.player = new VCLPlayerSaveData
                {
                    playerId = p.playerId,
                    posX = p.transform.position.x,
                    posY = p.transform.position.y,
                    posZ = p.transform.position.z,
                    yaw = p.yaw,
                    pitch = p.pitch,
                    hp = p.hp,
                    stamina = p.stamina,
                    battery = Mathf.Clamp01(p.flashlightBattery / 100f),
                    flashlightOn = atmo != null && atmo.flashlightOn,
                    crouching = p.crouching,
                    isDowned = p.IsDowned,
                    isBleeding = p.IsBleeding
                };
                state.player.CaptureFromInventory(p.Inventory);
                state.damageTaken = p.TotalDamageTaken;
            }

            if (session.Players.TryGetValue(2, out var p2) && p2)
            {
                var comp = FindAnyObjectByType<VCLCompanionAI>();
                state.companion = new VCLCompanionSaveData
                {
                    active = true,
                    isFollowing = true,
                    posX = p2.transform.position.x,
                    posY = p2.transform.position.y,
                    posZ = p2.transform.position.z,
                    yaw = p2.yaw,
                    hp = p2.hp,
                    stamina = p2.stamina,
                    battery = Mathf.Clamp01(p2.flashlightBattery / 100f),
                    crouching = p2.crouching,
                    companionOrder = comp != null ? (int)comp.CurrentOrder : 0,
                    equippedWeapon = p2.Inventory.EquippedWeapon.ToString()
                };
            }

            foreach (var kv in session.Interactions)
            {
                if (!kv.Value) continue;
                if (kv.Value.isDoor) state.doorStates[kv.Key] = kv.Value.state;
                else state.interactableStates[kv.Key] = kv.Value.state;
            }

            if (slice != null) state.pickupCollected = slice.ExportCollectedPickups();

            var allZ = VCLZombieController.AllActive;
            for (int i = 0; i < allZ.Count; i++)
                if (allZ[i]) state.zombies.Add(allZ[i].ToSaveData());

            state.ValidateAndClamp();
            string json = state.ToJson();
            try
            {
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
            }
            catch
            {
                // Fall back to PlayerPrefs if disk write fails
            }
            PlayerPrefs.SetString(PrefFallbackKey, json);
            PlayerPrefs.Save();
            return true;
        }

        public bool LoadLatest()
        {
            if (verificationMode) return false;
            string json = null;
            try
            {
                if (File.Exists(SavePath)) json = File.ReadAllText(SavePath);
            }
            catch { json = null; }
            if (string.IsNullOrEmpty(json) && PlayerPrefs.HasKey(PrefFallbackKey))
                json = PlayerPrefs.GetString(PrefFallbackKey);
            if (string.IsNullOrEmpty(json)) return false;
            if (!VCLSaveState.TryFromJson(json, out var state, out _)) return false;

            var session = VCLSession.Instance;
            var director = FindAnyObjectByType<VCLStoryDirector>();
            var slice = FindAnyObjectByType<VCLChapter1VerticalSlice>();
            var atmo = FindAnyObjectByType<VCLAtmosphereController>();
            if (!session || !director) return false;

            director.Story.LoadCheckpoint(state.story);
            if (atmo != null)
            {
                atmo.ApplyMood(state.blackoutActive || director.Story.RequiresBlackout);
                atmo.SetFlashlight(state.player.flashlightOn);
            }

            if (session.Players.TryGetValue(session.localId, out var p) && p)
            {
                p.Teleport(new Vector3(state.player.posX, state.player.posY, state.player.posZ));
                p.yaw = state.player.yaw;
                p.pitch = state.player.pitch;
                p.crouching = state.player.crouching;
                p.flashlightBattery = Mathf.Clamp(state.player.battery * 100f, 0f, 100f);
                p.ClearDownedAndRestore(Mathf.Max(20f, state.player.hp), state.player.stamina);
                p.ClearBleedForRestore(state.player.isBleeding);
                state.player.ApplyToInventory(p.Inventory);
            }

            if (state.companion.active && session.Players.TryGetValue(2, out var p2) && p2)
            {
                p2.Teleport(new Vector3(state.companion.posX, state.companion.posY, state.companion.posZ));
                p2.yaw = state.companion.yaw;
                p2.crouching = state.companion.crouching;
                p2.ClearDownedAndRestore(Mathf.Max(20f, state.companion.hp), state.companion.stamina);
                var comp = FindAnyObjectByType<VCLCompanionAI>();
                if (comp != null) comp.SetOrder((VCLCompanionOrder)state.companion.companionOrder);
            }

            foreach (var kv in state.doorStates)
                if (session.Interactions.TryGetValue(kv.Key, out var it) && it) it.SetState(kv.Value, false);
            foreach (var kv in state.interactableStates)
                if (session.Interactions.TryGetValue(kv.Key, out var it) && it) it.SetState(kv.Value, false);

            if (slice != null) slice.RestoreCollectedPickups(state.pickupCollected);

            var allZ = VCLZombieController.AllActive;
            var byId = new Dictionary<string, VCLZombieSaveData>(StringComparer.Ordinal);
            foreach (var zd in state.zombies)
                if (zd != null && !string.IsNullOrEmpty(zd.id)) byId[zd.id] = zd;
            for (int i = 0; i < allZ.Count; i++)
            {
                var z = allZ[i];
                if (!z) continue;
                string key = string.IsNullOrEmpty(z.zombieId) ? z.gameObject.name : z.zombieId;
                if (byId.TryGetValue(key, out var zData)) z.RestoreFromSaveData(zData);
            }

            return true;
        }
    }
}
