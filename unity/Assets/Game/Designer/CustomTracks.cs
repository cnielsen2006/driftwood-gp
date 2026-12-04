// Track Designer: the store of custom tracks.
//   bundled : Resources/Tracks/*.json (shipped with the game, authored with the design skill)
//   user    : <persistentDataPath>/tracks/<id>.json (made by the player with the in-game designer); a user track replaces a bundled one with the same id
// Both are registered in TrackRegistry (cup = null, so they are selectable in Quick Race / Time Trial and never part of a cup) AFTER the 18 built-ins.
// Built-in ids can never be replaced or removed. A file that does not parse or has validator errors is skipped with a Debug.LogWarning (never an
// exception, never LogError). The validator runs without the AI simulation at load (fast); the designer simulates before it calls Save.
//
//   CustomTracks.LoadAll();                          once at start-up (Game constructor); idempotent, safe to call from tests
//   CustomTracks.Save(def, out error)                validate + atomic write + (re-)register under the same id; the old def is fully replaced
//   CustomTracks.Delete(id)                          user tracks only; a bundled track with the same id comes back
//   CustomTracks.IsCustom(id) / IsUser(id) / UserIds / UserDir
//   CustomTracks.DirOverride = tempDir;  Reload();   tests: never touch the real persistent path
//   CustomTracks.LoadSession(path)                   the -trackFile launch option: one JSON file registered for this run only (never written); ClearSession() forgets it
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Designer
{
    public static class CustomTracks
    {
        /// <summary>Tests (and tools) set this to a scratch directory; null = Application.persistentDataPath/tracks.</summary>
        public static string DirOverride;
        public static string UserDir { get { return DirOverride ?? Path.Combine(Application.persistentDataPath, "tracks"); } }

        static readonly Dictionary<string, TrackDef> bundled = new Dictionary<string, TrackDef>(), user = new Dictionary<string, TrackDef>();
        static readonly Dictionary<string, string> userPaths = new Dictionary<string, string>();
        static readonly Dictionary<string, TrackDef> session = new Dictionary<string, TrackDef>();      // -trackFile tracks: registered for this run, never written anywhere
        static bool loaded;

        public static IReadOnlyList<string> UserIds { get { var l = new List<string>(user.Keys); l.Sort(StringComparer.Ordinal); return l; } }
        public static IReadOnlyList<string> BundledIds { get { var l = new List<string>(bundled.Keys); l.Sort(StringComparer.Ordinal); return l; } }
        public static bool IsUser(string id) { return id != null && user.ContainsKey(id); }
        /// <summary>True for every track that is not one of the 18 built-ins (bundled JSON or player made).</summary>
        public static bool IsCustom(string id) { return id != null && (user.ContainsKey(id) || bundled.ContainsKey(id)); }
        public static string UserFile(string id) { return Path.Combine(UserDir, id + ".json"); }

        /// <summary>Load everything once (idempotent). Call before the menus are built.</summary>
        public static void LoadAll() { if (!loaded) Reload(); }

        /// <summary>Forget every custom track and load the bundled + user files again (after DirOverride changed, or to re-read the folder).</summary>
        public static void Reload()
        {
            Clear();
            LoadBundled(); LoadUser();
            foreach (var d in session.Values) TrackRegistry.RegisterCustom(d);
            loaded = true;
        }

        /// <summary>Unregister every custom track (the built-ins stay).</summary>
        public static void Clear()
        {
            foreach (var id in new List<string>(user.Keys)) TrackRegistry.Unregister(id);
            foreach (var id in new List<string>(bundled.Keys)) TrackRegistry.Unregister(id);
            user.Clear(); userPaths.Clear(); bundled.Clear(); loaded = false;
        }

        // ------------------------------------------------------------------ loading
        /// <summary>Parse + validate (no simulation). Null (with a warning logged) when the track cannot be used.</summary>
        static TrackDef TryLoad(string text, string source)
        {
            var issues = new List<TrackIssue>(); TrackDef def;
            try { def = TrackJson.Read(text, issues); }
            catch (Exception e) { Debug.LogWarning("[CustomTracks] skipped " + source + ": " + e.Message); return null; }
            if (def == null || HasError(issues)) { Debug.LogWarning("[CustomTracks] skipped " + source + ": " + Describe(issues)); return null; }
            TrackReport rep;
            try { rep = TrackValidator.Validate(def, false); }
            catch (Exception e) { Debug.LogWarning("[CustomTracks] skipped " + source + ": validator failed (" + e.Message + ")"); return null; }
            if (!rep.ok) { Debug.LogWarning("[CustomTracks] skipped " + source + ": " + Describe(rep.issues)); return null; }
            if (TrackRegistry.IsBuiltIn(def.id)) { Debug.LogWarning("[CustomTracks] skipped " + source + ": the id \"" + def.id + "\" belongs to a built-in track"); return null; }
            return def;
        }

        static bool HasError(List<TrackIssue> l) { foreach (var i in l) if (i.severity == "error") return true; return false; }
        static string Describe(List<TrackIssue> l)
        {
            var sb = new StringBuilder(); int n = 0;
            foreach (var i in l) if (i.severity == "error") { if (n++ > 0) sb.Append(" | "); if (n > 3) { sb.Append("..."); break; } sb.Append(i.code).Append(": ").Append(i.message); }
            return sb.Length == 0 ? "unusable" : sb.ToString();
        }

        static void LoadBundled()
        {
            TextAsset[] assets;
            try { assets = Resources.LoadAll<TextAsset>("Tracks"); } catch (Exception e) { Debug.LogWarning("[CustomTracks] could not read the bundled tracks: " + e.Message); return; }
            Array.Sort(assets, (a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var ta in assets)
            {
                var def = TryLoad(ta.text, "bundled track " + ta.name + ".json"); if (def == null) continue;
                if (bundled.ContainsKey(def.id)) { Debug.LogWarning("[CustomTracks] bundled track " + ta.name + ".json repeats the id \"" + def.id + "\"; the later file wins"); }
                bundled[def.id] = def; TrackRegistry.RegisterCustom(def);
            }
        }

        static void LoadUser()
        {
            string dir = UserDir; string[] files;
            try { if (!Directory.Exists(dir)) return; files = Directory.GetFiles(dir, "*.json"); }
            catch (Exception e) { Debug.LogWarning("[CustomTracks] could not list " + dir + ": " + e.Message); return; }
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var f in files)
            {
                string text;
                try
                {
                    if (new FileInfo(f).Length > TrackJson.MaxBytes) { Debug.LogWarning("[CustomTracks] skipped " + Path.GetFileName(f) + ": the file is larger than " + (TrackJson.MaxBytes / 1024) + " KB"); continue; }
                    text = File.ReadAllText(f, Encoding.UTF8);
                }
                catch (Exception e) { Debug.LogWarning("[CustomTracks] could not read " + Path.GetFileName(f) + ": " + e.Message); continue; }
                var def = TryLoad(text, "track file " + Path.GetFileName(f)); if (def == null) continue;
                if (user.ContainsKey(def.id)) Debug.LogWarning("[CustomTracks] " + Path.GetFileName(f) + " repeats the id \"" + def.id + "\" of " + Path.GetFileName(userPaths[def.id]) + "; the later file wins");
                user[def.id] = def; userPaths[def.id] = f; TrackRegistry.RegisterCustom(def);
            }
        }

        /// <summary>Load a track JSON file for this session only (the -trackFile launch option): parse, validate (no simulation), register. Returns its id, or null (logged) when unusable.</summary>
        public static string LoadSession(string path)
        {
            string text;
            try
            {
                if (!File.Exists(path)) { Debug.LogWarning("[CustomTracks] -trackFile: no such file " + path); return null; }
                if (new FileInfo(path).Length > TrackJson.MaxBytes) { Debug.LogWarning("[CustomTracks] -trackFile: " + path + " is larger than " + (TrackJson.MaxBytes / 1024) + " KB"); return null; }
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e) { Debug.LogWarning("[CustomTracks] -trackFile: could not read " + path + ": " + e.Message); return null; }
            var def = TryLoad(text, "-trackFile " + Path.GetFileName(path)); if (def == null) return null;
            session[def.id] = def; TrackRegistry.RegisterCustom(def);
            Debug.Log("[CustomTracks] -trackFile: racing on \"" + def.id + "\" from " + path);
            return def.id;
        }

        /// <summary>Forget the -trackFile tracks (tests).</summary>
        public static void ClearSession() { foreach (var id in new List<string>(session.Keys)) TrackRegistry.Unregister(id); session.Clear(); }

        // ------------------------------------------------------------------ saving / deleting
        /// <summary>Validate (without the AI simulation), write the track as &lt;id&gt;.json and register it, replacing any older track with the same id. Never throws.</summary>
        public static bool Save(TrackDef def, out string error)
        {
            error = null;
            if (def == null) { error = "no track"; return false; }
            if (TrackRegistry.IsBuiltIn(def.id)) { error = "\"" + def.id + "\" is the id of a built-in track; choose another id"; return false; }
            TrackReport rep;
            try { rep = TrackValidator.Validate(def, false); } catch (Exception e) { error = "validation failed: " + e.Message; return false; }
            if (!rep.ok) { error = "the track has errors: " + Describe(rep.issues); return false; }
            string text, path;
            try
            {
                text = TrackJson.ToJson(def, true);
                var copy = TrackJson.FromJson(text, null); if (copy == null) { error = "the track could not be written as JSON"; return false; }
                string dir = UserDir; if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                path = UserFile(def.id); string tmp = path + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                try { if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path); }
                catch (Exception) { File.Copy(tmp, path, true); try { File.Delete(tmp); } catch (Exception) { /* ignore */ } }
                user[copy.id] = copy; userPaths[copy.id] = path; TrackRegistry.RegisterCustom(copy);
            }
            catch (Exception e) { error = "could not write the track: " + e.Message; return false; }
            return true;
        }

        public static bool Save(TrackDef def) { string e; return Save(def, out e); }

        /// <summary>Parse + validate (no simulation) + save a track given as JSON text. `report` always describes the outcome.</summary>
        public static bool SaveJson(string json, out TrackReport report, out string error)
        {
            TrackDef def; report = TrackValidator.ValidateJson(json, false, out def); error = null;
            if (def == null || !report.ok) { error = "the track has errors: " + Describe(report.issues); return false; }
            return Save(def, out error);
        }

        /// <summary>Delete a player-made track (file + registration). A bundled track with the same id is restored. False for built-ins, bundled-only and unknown ids.</summary>
        public static bool Delete(string id)
        {
            if (id == null || !user.ContainsKey(id)) return false;
            string path; if (userPaths.TryGetValue(id, out path)) { try { if (File.Exists(path)) File.Delete(path); } catch (Exception e) { Debug.LogWarning("[CustomTracks] could not delete " + path + ": " + e.Message); return false; } }
            user.Remove(id); userPaths.Remove(id);
            TrackDef b; if (bundled.TryGetValue(id, out b)) TrackRegistry.RegisterCustom(b); else TrackRegistry.Unregister(id);
            return true;
        }
    }
}
