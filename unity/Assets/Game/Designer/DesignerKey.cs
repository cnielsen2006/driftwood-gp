// Track Designer: the player's own Anthropic API key. Deliberately NOT part of the save file (the save is plain JSON that players share).
//   DesignerKey.Get()      the ANTHROPIC_API_KEY environment variable when it is set (desktop), else the contents of <persistentDataPath>/designer-key.txt, else null
//   DesignerKey.Set(key)   trim + shape check + write the file (false when the key does not look like a key); Clear() deletes the file (the env var stays)
//   DesignerKey.Source     "env" | "file" | "none"       DesignerKey.Last4(key) -> the only part of a key the UI ever shows
//   Tests: PathOverride = a temp file, EnvReader = () => null.
// The key never goes into a log line or an exception message.
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace DriftwoodGP.Designer
{
    public static class DesignerKey
    {
        public const string EnvVar = "ANTHROPIC_API_KEY", Prefix = "sk-ant-";
        /// <summary>Tests set this to a scratch file; null = Application.persistentDataPath/designer-key.txt.</summary>
        public static string PathOverride;
        /// <summary>Tests replace this so the machine's own environment variable cannot leak in.</summary>
        public static Func<string> EnvReader = () => Environment.GetEnvironmentVariable(EnvVar);

        public static string FilePath { get { return PathOverride ?? Path.Combine(Application.persistentDataPath, "designer-key.txt"); } }

        /// <summary>Basic shape only: non-empty, starts with sk-ant-, no whitespace inside.</summary>
        public static bool LooksValid(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length < Prefix.Length + 8 || !key.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            foreach (char c in key) if (char.IsWhiteSpace(c) || char.IsControl(c)) return false;
            return true;
        }

        static string FromEnv() { string v = null; try { v = EnvReader != null ? EnvReader() : null; } catch (Exception) { /* ignore */ } v = v != null ? v.Trim() : null; return LooksValid(v) ? v : null; }

        static string FromFile()
        {
            try { string p = FilePath; if (!File.Exists(p)) return null; string v = File.ReadAllText(p, Encoding.UTF8).Trim(); return LooksValid(v) ? v : null; }
            catch (Exception) { return null; }
        }

        public static string Get() { return FromEnv() ?? FromFile(); }
        public static string Source { get { return FromEnv() != null ? "env" : FromFile() != null ? "file" : "none"; } }
        public static bool Has { get { return Get() != null; } }

        /// <summary>Store a pasted key (whitespace around it is trimmed). False when it does not look like an Anthropic key or the file cannot be written.</summary>
        public static bool Set(string key)
        {
            key = key != null ? key.Trim() : null;
            if (!LooksValid(key)) return false;
            try
            {
                string p = FilePath, dir = Path.GetDirectoryName(p); if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(p, key, new UTF8Encoding(false)); return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Forget the stored key (the environment variable, if any, is not ours to remove).</summary>
        public static void Clear() { try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch (Exception) { /* ignore */ } }

        /// <summary>The last four characters, for "key ending in ...abcd".</summary>
        public static string Last4(string key) { return string.IsNullOrEmpty(key) ? "" : key.Length <= 4 ? key : key.Substring(key.Length - 4); }
    }
}
