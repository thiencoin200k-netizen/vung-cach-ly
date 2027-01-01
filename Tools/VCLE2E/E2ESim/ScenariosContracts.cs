using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using VungCachLy.Core;

namespace VungCachLy.E2E
{
    internal static class ScenariosContracts
    {
        static Assembly CoreAsm => typeof(VCLCharacterSpec).Assembly;

        static Type FindType(string simpleName)
        {
            return CoreAsm.GetTypes().FirstOrDefault(t => t.Name == simpleName);
        }

        public static void RunAll(SimCollector col)
        {
            TestUseBattery(col);
            TestFirearmSpec(col);
            TestSaveState(col);
            TestAudioCatalog(col);
            TestKeybinds(col);
            TestNetworkProtocol(col);
            TestHudViewModel(col);
        }

        static void TestUseBattery(SimCollector col)
        {
            // Look on VCLInventoryState (preferred instance method) or VCLWeaponCatalog (static helper)
            MethodInfo invMethod = typeof(VCLInventoryState).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == "UseBattery");
            MethodInfo catMethod = typeof(VCLWeaponCatalog).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "UseBattery");

            if (invMethod == null && catMethod == null)
            {
                col.Fail("contract.use_battery",
                    "Missing UseBattery on VCLInventoryState / VCLWeaponCatalog (planned M1)",
                    "Expected: bool UseBattery(ref float battery[, float restore = ...])");
                return;
            }

            try
            {
                var errs = new List<string>();
                if (invMethod != null)
                {
                    var ps = invMethod.GetParameters();
                    if (ps.Length < 1 || !ps[0].ParameterType.IsByRef || ps[0].ParameterType.GetElementType() != typeof(float))
                    {
                        col.Fail("contract.use_battery", "VCLInventoryState.UseBattery signature mismatch",
                            "Found: " + invMethod.ToString() + "; expected ref float first param");
                        return;
                    }
                    bool hasMax = ps.Length >= 2 && ps[1].ParameterType == typeof(float);
                    // Detect scale (0..1 vs 0..100) by calling with a battery=0f
                    var invScale = new VCLInventoryState();
                    invScale.AddItem(VCLItemId.PinDuPhong, 2);
                    object[] probeArgs = BuildBatteryArgs(ps, 0f);
                    invMethod.Invoke(invScale, probeArgs);
                    float after0 = (float)probeArgs[0];
                    float maxVal = after0 > 1.5f ? 100f : 1.0f;

                    // Empty inventory should fail
                    var emptyInv = new VCLInventoryState();
                    object[] emptyArgs = BuildBatteryArgs(ps, maxVal * 0.2f);
                    object emptyRet = invMethod.Invoke(emptyInv, emptyArgs);
                    if (emptyRet is bool eb && eb) errs.Add("UseBattery returned true with 0 PinDuPhong");

                    // Full battery should NOT consume
                    var fullInv = new VCLInventoryState();
                    fullInv.AddItem(VCLItemId.PinDuPhong, 1);
                    object[] fullArgs = BuildBatteryArgs(ps, maxVal);
                    object fullRet = invMethod.Invoke(fullInv, fullArgs);
                    if (fullRet is bool fb && fb) errs.Add("UseBattery consumed battery when already full (" + maxVal + ")");
                    if (fullInv.GetItemCount(VCLItemId.PinDuPhong) != 1) errs.Add("PinDuPhong count dropped when battery already full");

                    // Partial battery clamps to maxVal
                    var partInv = new VCLInventoryState();
                    partInv.AddItem(VCLItemId.PinDuPhong, 1);
                    object[] partArgs = BuildBatteryArgs(ps, maxVal * 0.85f);
                    object partRet = invMethod.Invoke(partInv, partArgs);
                    float afterPart = (float)partArgs[0];
                    if (partRet is bool pb && !pb) errs.Add("UseBattery returned false on partial battery");
                    if (afterPart > maxVal + 0.001f || afterPart <= maxVal * 0.85f)
                        errs.Add("UseBattery partial restore/clamp bad: " + afterPart + " (max=" + maxVal + ")");
                    if (after0 <= 0f || after0 > maxVal + 0.001f)
                        errs.Add("UseBattery from 0 gave invalid value: " + after0 + " (max=" + maxVal + ")");
                    _ = hasMax;
                }
                else
                {
                    var ps = catMethod.GetParameters();
                    if (ps.Length < 1 || !ps[0].ParameterType.IsByRef || ps[0].ParameterType.GetElementType() != typeof(float))
                    {
                        col.Fail("contract.use_battery", "VCLWeaponCatalog.UseBattery signature mismatch",
                            "Found: " + catMethod.ToString() + "; expected ref float first param");
                        return;
                    }
                    object[] probe = BuildBatteryArgs(ps, 0f);
                    catMethod.Invoke(null, probe);
                    float after0 = (float)probe[0];
                    float maxVal = after0 > 1.5f ? 100f : 1.0f;
                    object[] fullArgs = BuildBatteryArgs(ps, maxVal);
                    object fullRet = catMethod.Invoke(null, fullArgs);
                    if (fullRet is bool fb && fb) errs.Add("UseBattery returned true at full battery");
                    object[] nearArgs = BuildBatteryArgs(ps, maxVal * 0.9f);
                    catMethod.Invoke(null, nearArgs);
                    float afterNear = (float)nearArgs[0];
                    if (afterNear > maxVal + 0.001f || afterNear <= maxVal * 0.9f)
                        errs.Add("UseBattery restore/clamp out of bounds: " + afterNear);
                }

                col.Check(errs.Count == 0, "contract.use_battery",
                    "UseBattery contract passed restore/clamp/full/empty behavior tests",
                    "UseBattery behavior defect(s)",
                    string.Join("; ", errs));
            }
            catch (Exception ex)
            {
                col.Fail("contract.use_battery", "Exception invoking UseBattery", ex.InnerException != null ? ex.InnerException.Message : ex.Message);
            }
        }

        static object[] BuildBatteryArgs(ParameterInfo[] ps, float currentBattery)
        {
            var args = new object[ps.Length];
            args[0] = currentBattery;
            for (int i = 1; i < ps.Length; i++)
            {
                if (ps[i].HasDefaultValue) args[i] = ps[i].DefaultValue;
                else if (ps[i].ParameterType == typeof(float)) args[i] = 0.55f;
                else if (ps[i].ParameterType == typeof(int)) args[i] = 1;
                else args[i] = null;
            }
            return args;
        }

        static void TestFirearmSpec(SimCollector col)
        {
            var t = FindType("VCLFirearmSpec");
            if (t == null)
            {
                col.Fail("contract.firearm_spec", "Missing VCLFirearmSpec in VungCachLy.Core (planned M1)",
                    "Expected type VCLFirearmSpec with IsEnabledInChapterOne == false");
                return;
            }
            var prop = t.GetProperty("IsEnabledInChapterOne", BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance);
            var field = t.GetField("IsEnabledInChapterOne", BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance);
            object val = null;
            if (prop != null)
            {
                object target = prop.GetMethod.IsStatic ? null : TryCreate(t);
                if (prop.GetMethod.IsStatic || target != null) val = prop.GetValue(target);
            }
            else if (field != null)
            {
                object target = field.IsStatic ? null : TryCreate(t);
                if (field.IsStatic || target != null) val = field.GetValue(target);
            }
            else
            {
                col.Fail("contract.firearm_spec", "VCLFirearmSpec missing IsEnabledInChapterOne member");
                return;
            }

            if (val == null)
            {
                // VCLFirearmSpec has a parameterized ctor; inspect VCLWeaponCatalog.Firearms dictionary entries
                var fField = typeof(VCLWeaponCatalog).GetField("Firearms", BindingFlags.Public | BindingFlags.Static);
                var fProp = typeof(VCLWeaponCatalog).GetProperty("Firearms", BindingFlags.Public | BindingFlags.Static);
                object dictObj = fField != null ? fField.GetValue(null) : (fProp != null ? fProp.GetValue(null) : null);
                if (dictObj is IDictionary dict && dict.Count > 0)
                {
                    var enabled = new List<string>();
                    foreach (DictionaryEntry de in dict)
                    {
                        object entry = de.Value;
                        if (entry == null) continue;
                        object ev = prop != null ? prop.GetValue(entry) : field.GetValue(entry);
                        if (!(ev is bool eb) || eb) enabled.Add(Convert.ToString(de.Key));
                    }
                    col.Check(enabled.Count == 0,
                        "contract.firearm_spec",
                        "VCLFirearmSpec present and all " + dict.Count + " firearm(s) gated OFF in Chapter 1",
                        "Firearm(s) NOT gated OFF in Chapter 1: " + string.Join(", ", enabled));
                    return;
                }
                col.Fail("contract.firearm_spec", "VCLFirearmSpec.IsEnabledInChapterOne could not be evaluated (no static/default/catalog entries)");
                return;
            }

            if (val is bool b && !b)
                col.Pass("contract.firearm_spec", "VCLFirearmSpec present and gated OFF in Chapter 1 (IsEnabledInChapterOne == false)");
            else
                col.Fail("contract.firearm_spec", "VCLFirearmSpec.IsEnabledInChapterOne is NOT false", "Got: " + (val ?? "null"));
        }

        static void TestSaveState(SimCollector col)
        {
            var t = FindType("VCLSaveState");
            if (t == null)
            {
                col.Fail("contract.save_state", "Missing VCLSaveState in VungCachLy.Core (planned M1)",
                    "Expected serializable DTO with Story, player pose/vitals, inventory, doors, zombies, companion, stats");
                return;
            }
            try
            {
                object inst = Activator.CreateInstance(t);
                var members = GetPublicMemberNames(t);
                // Include nested DTO field names (e.g. player -> VCLPlayerSaveData)
                var deepNames = new List<string>(members);
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.FieldType.Namespace == "VungCachLy.Core" && !f.FieldType.IsEnum)
                        deepNames.AddRange(GetPublicMemberNames(f.FieldType));
                }
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (p.PropertyType.Namespace == "VungCachLy.Core" && !p.PropertyType.IsEnum)
                        deepNames.AddRange(GetPublicMemberNames(p.PropertyType));
                }
                var lower = deepNames.Select(m => m.ToLowerInvariant()).ToList();
                var needed = new[] { "story", "hp", "stamina", "battery", "inventory", "door", "zombie", "elapsed" };
                var missing = needed.Where(k => !lower.Any(m => m.Contains(k))).ToList();

                // Populate scalar & nested player fields to verify real JSON roundtrip
                SetMemberIfFound(inst, "elapsedseconds", 123.5f);
                SetMemberIfFound(inst, "zombiesdefeated", 4);
                SetMemberIfFound(inst, "zombiesbypassed", 2);
                SetMemberIfFound(inst, "damagetaken", 35.0f);
                SetMemberIfFound(inst, "endingreached", true);
                var playerField = t.GetField("player", BindingFlags.Public | BindingFlags.Instance);
                object playerObj = playerField != null ? playerField.GetValue(inst) : null;
                if (playerObj != null)
                {
                    SetMemberIfFound(playerObj, "hp", 65.0f);
                    SetMemberIfFound(playerObj, "stamina", 77.0f);
                    SetMemberIfFound(playerObj, "battery", 0.55f);
                }
                SetMemberIfFound(inst, "playerhp", 65.0f);
                SetMemberIfFound(inst, "hp", 65.0f);
                SetMemberIfFound(inst, "playerstamina", 77.0f);
                SetMemberIfFound(inst, "stamina", 77.0f);
                SetMemberIfFound(inst, "flashlightbattery", 55.0f);
                SetMemberIfFound(inst, "battery", 55.0f);

                object back = null;
                var toJsonM = t.GetMethod("ToJson", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                var fromJsonM = t.GetMethod("FromJson", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (toJsonM != null && fromJsonM != null)
                {
                    string json = (string)toJsonM.Invoke(inst, null);
                    back = fromJsonM.Invoke(null, new object[] { json });
                }
                else
                {
                    var opts = new JsonSerializerOptions { IncludeFields = true };
                    string json = JsonSerializer.Serialize(inst, t, opts);
                    back = JsonSerializer.Deserialize(json, t, opts);
                }
                if (back == null)
                {
                    col.Fail("contract.save_state", "VCLSaveState JSON deserialized to null");
                    return;
                }
                var errs = new List<string>();
                if (missing.Count > 0) errs.Add("missing field categories: " + string.Join(", ", missing));
                VerifyMemberEquals(inst, back, "elapsedseconds", errs);
                VerifyMemberEquals(inst, back, "zombiesdefeated", errs);
                VerifyMemberEquals(inst, back, "endingreached", errs);
                if (playerObj != null && playerField != null)
                {
                    object backPlayer = playerField.GetValue(back);
                    if (backPlayer == null) errs.Add("player DTO lost in roundtrip");
                    else
                    {
                        VerifyMemberEquals(playerObj, backPlayer, "hp", errs);
                        VerifyMemberEquals(playerObj, backPlayer, "stamina", errs);
                        VerifyMemberEquals(playerObj, backPlayer, "battery", errs);
                    }
                }

                col.Check(errs.Count == 0, "contract.save_state",
                    "VCLSaveState present, covers required fields, and JSON roundtrips cleanly (" + members.Count + " top-level, " + deepNames.Count + " deep members)",
                    "VCLSaveState contract gap(s)",
                    string.Join("; ", errs));
            }
            catch (Exception ex)
            {
                col.Fail("contract.save_state", "Exception testing VCLSaveState roundtrip", ex.Message);
            }
        }

        static void TestAudioCatalog(SimCollector col)
        {
            var busType = FindType("VCLAudioBus");
            var catType = FindType("VCLAudioCatalog");
            if (busType == null || catType == null)
            {
                col.Fail("contract.audio_catalog", "Missing VCLAudioBus / VCLAudioCatalog in VungCachLy.Core (planned M1)",
                    "Found VCLAudioBus=" + (busType != null) + ", VCLAudioCatalog=" + (catType != null));
                return;
            }
            var errs = new List<string>();
            if (!busType.IsEnum)
            {
                errs.Add("VCLAudioBus is not an enum");
            }
            else
            {
                var buses = Enum.GetNames(busType);
                foreach (var req in new[] { "Master", "SFX", "Music", "Ambience", "Voice" })
                {
                    if (!buses.Contains(req)) errs.Add("VCLAudioBus missing " + req);
                }
            }

            // Inspect any static dictionary/collection of audio events
            var reqEvents = new[]
            {
                "rain_glass", "rain_storm", "thunder", "hum_fluorescent", "blackout_drone", "b1_drip",
                "footstep_wood", "melee_hit", "can_bounce", "zombie_alert", "alarm_siren",
                "siphon_glug", "h08_start", "breaker_pop", "peephole_latch", "basau_knock",
                "heartbeat", "ui_click",
            };
            var eventKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var negCooldowns = new List<string>();

            foreach (var f in catType.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (typeof(IDictionary).IsAssignableFrom(f.FieldType))
                {
                    var dict = (IDictionary)f.GetValue(null);
                    if (dict != null)
                    {
                        foreach (DictionaryEntry de in dict)
                        {
                            string key = Convert.ToString(de.Key);
                            if (!string.IsNullOrEmpty(key)) eventKeys.Add(key);
                            CheckCooldown(de.Value, key, negCooldowns);
                        }
                    }
                }
            }
            foreach (var p in catType.GetProperties(BindingFlags.Public | BindingFlags.Static))
            {
                if (typeof(IDictionary).IsAssignableFrom(p.PropertyType))
                {
                    var dict = (IDictionary)p.GetValue(null);
                    if (dict != null)
                    {
                        foreach (DictionaryEntry de in dict)
                        {
                            string key = Convert.ToString(de.Key);
                            if (!string.IsNullOrEmpty(key)) eventKeys.Add(key);
                            CheckCooldown(de.Value, key, negCooldowns);
                        }
                    }
                }
            }

            var missingEv = reqEvents.Where(e => !eventKeys.Contains(e)).ToList();
            if (eventKeys.Count == 0) errs.Add("No static dictionary of audio events found on VCLAudioCatalog");
            else if (missingEv.Count > 0) errs.Add("Missing audio event IDs: " + string.Join(", ", missingEv));
            if (negCooldowns.Count > 0) errs.Add("Negative cooldowns: " + string.Join(", ", negCooldowns));

            col.Check(errs.Count == 0, "contract.audio_catalog",
                "VCLAudioCatalog verified (5 buses, " + eventKeys.Count + " events, all cooldowns >= 0)",
                "VCLAudioCatalog contract gap(s)",
                string.Join("; ", errs));
        }

        static void CheckCooldown(object entry, string key, List<string> negs)
        {
            if (entry == null) return;
            var et = entry.GetType();
            var cp = et.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(p => p.Name.IndexOf("cooldown", StringComparison.OrdinalIgnoreCase) >= 0);
            if (cp != null && cp.PropertyType == typeof(float))
            {
                float v = (float)cp.GetValue(entry);
                if (v < 0f) negs.Add(key + "=" + v);
            }
            var cf = et.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(f => f.Name.IndexOf("cooldown", StringComparison.OrdinalIgnoreCase) >= 0);
            if (cf != null && cf.FieldType == typeof(float))
            {
                float v = (float)cf.GetValue(entry);
                if (v < 0f) negs.Add(key + "=" + v);
            }
        }

        static void TestKeybinds(SimCollector col)
        {
            var actionType = FindType("VCLAction");
            var kbType = FindType("VCLKeybinds");
            if (actionType == null || kbType == null)
            {
                col.Fail("contract.keybinds", "Missing VCLAction / VCLKeybinds in VungCachLy.Core (planned M1)",
                    "Found VCLAction=" + (actionType != null) + ", VCLKeybinds=" + (kbType != null));
                return;
            }
            try
            {
                var errs = new List<string>();
                var actions = Enum.GetNames(actionType);
                foreach (var req in new[] { "Interact", "Melee", "ThrowCan", "Flashlight", "Heal", "Drink", "Battery", "Crouch", "Inventory", "Journal", "Map", "Pause" })
                {
                    if (!actions.Contains(req)) errs.Add("VCLAction missing " + req);
                }

                // Create default instance via static CreateDefaults()/CreateDefault()/Default or ctor
                object kb = null;
                var defMethod = kbType.GetMethod("CreateDefaults", BindingFlags.Public | BindingFlags.Static)
                    ?? kbType.GetMethod("CreateDefault", BindingFlags.Public | BindingFlags.Static)
                    ?? kbType.GetMethod("Default", BindingFlags.Public | BindingFlags.Static);
                if (defMethod != null && defMethod.GetParameters().Length == 0) kb = defMethod.Invoke(null, null);
                if (kb == null)
                {
                    var defProp = kbType.GetProperty("Default", BindingFlags.Public | BindingFlags.Static);
                    if (defProp != null) kb = defProp.GetValue(null);
                }
                if (kb == null) kb = TryCreate(kbType);
                if (kb == null)
                {
                    col.Fail("contract.keybinds", "Could not instantiate VCLKeybinds");
                    return;
                }

                // Test conflict detection via TryRebind or SetBinding + FindConflicts
                var tryRebind = kbType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "TryRebind" && m.GetParameters().Length == 5);
                var bindMethod = kbType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => (m.Name.Contains("Set") || m.Name.Contains("Bind") || m.Name.Contains("Rebind"))
                        && m.GetParameters().Length == 2
                        && m.GetParameters()[0].ParameterType == actionType
                        && m.GetParameters()[1].ParameterType == typeof(string));
                var conflictMethod = kbType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name.IndexOf("Conflict", StringComparison.OrdinalIgnoreCase) >= 0 && m.GetParameters().Length == 0);

                if (tryRebind != null && conflictMethod != null)
                {
                    object aJournal = Enum.Parse(actionType, "Journal");
                    object[] rejectArgs = new object[] { aJournal, "E", false, null, false };
                    bool acceptedReject = (bool)tryRebind.Invoke(kb, rejectArgs);
                    var rejectConf = rejectArgs[3] as ICollection;
                    if (acceptedReject || rejectConf == null || rejectConf.Count == 0)
                        errs.Add("TryRebind(Journal, 'E', allowConflict=false) failed to reject duplicate of Interact");

                    object[] allowArgs = new object[] { aJournal, "E", false, null, true };
                    bool acceptedAllow = (bool)tryRebind.Invoke(kb, allowArgs);
                    object conf = conflictMethod.Invoke(kb, null);
                    bool detected = (conf is bool b && b) || (conf is ICollection ic && ic.Count > 0);
                    if (!acceptedAllow || !detected)
                        errs.Add("FindConflicts did not detect duplicate Journal='E' after allowConflict=true");
                }
                else if (bindMethod != null && conflictMethod != null)
                {
                    object a2 = Enum.Parse(actionType, "Journal");
                    bindMethod.Invoke(kb, new object[] { a2, "E" });
                    object conf = conflictMethod.Invoke(kb, null);
                    bool detected = (conf is bool b && b) || (conf is ICollection ic && ic.Count > 0);
                    if (!detected) errs.Add("Conflict detection did not trigger after binding Journal to E (duplicate of Interact)");
                }
                else
                {
                    errs.Add("Missing SetBinding(VCLAction,string)/TryRebind or FindConflicts()/HasConflicts() method");
                }

                // JSON roundtrip (prefer ToJson/FromJson)
                object back = null;
                var toJsonM = kbType.GetMethod("ToJson", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                var fromJsonM = kbType.GetMethod("FromJson", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (toJsonM != null && fromJsonM != null)
                {
                    string json = (string)toJsonM.Invoke(kb, null);
                    back = fromJsonM.Invoke(null, new object[] { json });
                }
                else
                {
                    var opts = new JsonSerializerOptions { IncludeFields = true };
                    string json = JsonSerializer.Serialize(kb, kbType, opts);
                    back = JsonSerializer.Deserialize(json, kbType, opts);
                }
                if (back == null) errs.Add("VCLKeybinds JSON roundtrip returned null");

                col.Check(errs.Count == 0, "contract.keybinds",
                    "VCLKeybinds verified (VCLAction defaults, duplicate conflict detection, JSON roundtrip)",
                    "VCLKeybinds contract gap(s)",
                    string.Join("; ", errs));
            }
            catch (Exception ex)
            {
                col.Fail("contract.keybinds", "Exception testing VCLKeybinds", ex.InnerException != null ? ex.InnerException.Message : ex.Message);
            }
        }

        static void TestNetworkProtocol(SimCollector col)
        {
            var t = FindType("VCLNetworkProtocol") ?? FindType("VCLNetworkPacket") ?? FindType("VCLNetPacket");
            if (t == null)
            {
                col.Fail("contract.network_protocol", "Missing VCLNetworkProtocol in VungCachLy.Core (planned M1)",
                    "Expected versioned JSON protocol DTO covering pose/pitch/crouch/anim/combat/vitals/revive/flashlight/slice/zombie/story/ping");
                return;
            }
            var allNames = new List<string>(GetPublicMemberNames(t));
            foreach (var nested in t.GetNestedTypes(BindingFlags.Public))
                allNames.AddRange(GetPublicMemberNames(nested));
            var siblingTypes = CoreAsm.GetTypes().Where(x => x.Name.StartsWith("VCLNet", StringComparison.OrdinalIgnoreCase) || x.Name.StartsWith("VCLPacket", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var st in siblingTypes) allNames.AddRange(GetPublicMemberNames(st));

            var lower = allNames.Select(n => n.ToLowerInvariant()).ToList();
            var required = new[] { "version", "pitch", "crouch", "anim", "hp", "revive", "flashlight", "slice", "zombie", "story", "ping" };
            var missing = required.Where(k => !lower.Any(n => n.Contains(k))).ToList();
            bool hasSer = t.GetMethods(BindingFlags.Public | BindingFlags.Static).Any(m => m.Name.IndexOf("Serialize", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("Encode", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("ToJson", StringComparison.OrdinalIgnoreCase) >= 0);

            var errs = new List<string>();
            if (missing.Count > 0) errs.Add("missing fields: " + string.Join(", ", missing));
            if (!hasSer && TryCreate(t) != null)
            {
                string j = JsonSerializer.Serialize(TryCreate(t), t, new JsonSerializerOptions { IncludeFields = true });
                if (string.IsNullOrEmpty(j)) errs.Add("JSON serialization empty");
            }
            col.Check(errs.Count == 0, "contract.network_protocol",
                "VCLNetworkProtocol covers versioned co-op pose/combat/vitals/revive/flashlight/slice/zombie/story/ping fields",
                "VCLNetworkProtocol contract gap(s)",
                string.Join("; ", errs));
        }

        static void TestHudViewModel(SimCollector col)
        {
            var promptT = FindType("VCLPromptState");
            var screenT = FindType("VCLScreenState");
            var partnerT = FindType("VCLPartnerHudState");
            var endingT = FindType("VCLEndingStats");
            var vmT = FindType("VCLHudViewModel");

            if (promptT == null && screenT == null && vmT == null)
            {
                col.Fail("contract.hud_viewmodel", "Missing VCLHudViewModel / VCLPromptState / VCLScreenState in VungCachLy.Core (planned M1)",
                    "Expected VCLPromptState, VCLScreenState (12 screens), VCLPartnerHudState, VCLEndingStats, responsive rect validator");
                return;
            }

            var errs = new List<string>();
            if (promptT == null) errs.Add("missing VCLPromptState");
            else
            {
                var pnames = GetPublicMemberNames(promptT);
                foreach (var req in new[] { "Active", "KeyLabel", "VerbLabel", "HoldProgress", "Distance", "IsBlocked", "BlockedReason" })
                    if (!pnames.Contains(req)) errs.Add("VCLPromptState missing " + req);
            }

            if (screenT == null || !screenT.IsEnum) errs.Add("missing VCLScreenState enum");
            else
            {
                var svals = Enum.GetNames(screenT);
                var reqScreens = new[] { "MainMenu", "Lobby", "Playing", "Paused", "Settings", "Inventory", "Journal", "Map", "Peephole", "GameOver", "Ending", "Loading" };
                var missS = reqScreens.Where(s => !svals.Contains(s)).ToList();
                if (missS.Count > 0) errs.Add("VCLScreenState missing: " + string.Join(", ", missS));
            }

            if (partnerT == null) errs.Add("missing VCLPartnerHudState");
            if (endingT == null) errs.Add("missing VCLEndingStats");

            // Test responsive non-overlapping rect validator across 1920x1080, 1366x768, 1024x768
            var validatorT = FindType("VCLHudLayoutValidator");
            if (validatorT != null)
            {
                var buildM = validatorT.GetMethod("BuildDefaultPlayingHudLayout", BindingFlags.Public | BindingFlags.Static);
                var valM = validatorT.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "Validate" && m.GetParameters().Length == 4);
                if (buildM == null || valM == null)
                {
                    errs.Add("VCLHudLayoutValidator missing BuildDefaultPlayingHudLayout or Validate(slots,w,h,out errors)");
                }
                else
                {
                    int[][] resList = new int[][] { new[] { 1920, 1080 }, new[] { 1366, 768 }, new[] { 1024, 768 } };
                    foreach (var dim in resList)
                    {
                        object slots = buildM.Invoke(null, new object[] { (float)dim[0], (float)dim[1], 1.0f });
                        object[] vArgs = new object[] { slots, (float)dim[0], (float)dim[1], null };
                        bool ok = (bool)valM.Invoke(null, vArgs);
                        if (!ok)
                        {
                            var vErrs = vArgs[3] as IEnumerable<string>;
                            errs.Add("Layout invalid at " + dim[0] + "x" + dim[1] + ": " + (vErrs != null ? string.Join(", ", vErrs) : "overlap/OOB"));
                        }
                    }
                }
            }
            else if (vmT != null)
            {
                var valMethod = vmT.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => (m.Name.IndexOf("Overlap", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("Validate", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("Layout", StringComparison.OrdinalIgnoreCase) >= 0)
                        && m.GetParameters().Length == 2
                        && (m.GetParameters()[0].ParameterType == typeof(float) || m.GetParameters()[0].ParameterType == typeof(int)));
                if (valMethod == null)
                {
                    errs.Add("VCLHudViewModel missing responsive (width,height) layout validator method");
                }
                else
                {
                    int[][] resList = new int[][] { new[] { 1920, 1080 }, new[] { 1366, 768 }, new[] { 1024, 768 } };
                    foreach (var dim in resList)
                    {
                        var p0t = valMethod.GetParameters()[0].ParameterType;
                        object a0 = p0t == typeof(float) ? (object)(float)dim[0] : dim[0];
                        object a1 = p0t == typeof(float) ? (object)(float)dim[1] : dim[1];
                        object ret = valMethod.Invoke(null, new object[] { a0, a1 });
                        bool ok = ret is bool b ? b : (ret is ICollection ic ? ic.Count == 0 : ret != null);
                        if (!ok) errs.Add("Layout overlap detected at " + dim[0] + "x" + dim[1]);
                    }
                }
            }
            else
            {
                errs.Add("missing VCLHudViewModel / VCLHudLayoutValidator");
            }

            col.Check(errs.Count == 0, "contract.hud_viewmodel",
                "VCLHudViewModel verified (VCLPromptState, 12 VCLScreenState screens, partner/ending DTOs, 1920×1080/1366×768/1024×768 layout)",
                "VCLHudViewModel contract gap(s)",
                string.Join("; ", errs));
        }

        static object TryCreate(Type t)
        {
            try { return Activator.CreateInstance(t); }
            catch { return null; }
        }

        static List<string> GetPublicMemberNames(Type t)
        {
            var names = new List<string>();
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                names.Add(p.Name);
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                names.Add(f.Name);
            return names;
        }

        static void SetMemberIfFound(object target, string lowerName, object value)
        {
            var t = target.GetType();
            var p = t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(x => x.CanWrite && x.Name.ToLowerInvariant() == lowerName);
            if (p != null)
            {
                try { p.SetValue(target, Convert.ChangeType(value, p.PropertyType)); } catch { }
                return;
            }
            var f = t.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(x => !x.IsInitOnly && x.Name.ToLowerInvariant() == lowerName);
            if (f != null)
            {
                try { f.SetValue(target, Convert.ChangeType(value, f.FieldType)); } catch { }
            }
        }

        static void VerifyMemberEquals(object a, object b, string lowerName, List<string> errs)
        {
            var t = a.GetType();
            var p = t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(x => x.CanRead && x.Name.ToLowerInvariant() == lowerName);
            if (p != null)
            {
                if (!Equals(p.GetValue(a), p.GetValue(b))) errs.Add(p.Name + " roundtrip mismatch");
                return;
            }
            var f = t.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(x => x.Name.ToLowerInvariant() == lowerName);
            if (f != null)
            {
                if (!Equals(f.GetValue(a), f.GetValue(b))) errs.Add(f.Name + " roundtrip mismatch");
            }
        }
    }
}
