// Track Designer: which brain answers, the Claude API ("api", needs a key) or the Claude Code app on this PC ("claude_code", the player's Claude subscription).
//   DesignerBackend.Stored        the player's explicit choice: the contents of <persistentDataPath>/designer-backend.txt (next to designer-key.txt, NOT in the save file), else null
//   DesignerBackend.Set(b) / Clear()
//   DesignerBackend.Default(supported, cliSignedIn, hasKey)   what to use when nothing is stored: the subscription when Claude Code is signed in, else the API key if there is one, else null (show the panel)
//   Tests: PathOverride = a temp file (the file otherwise sits next to DesignerKey.FilePath, so a test that moved the key file moved this one too).
using System;
using System.IO;
using System.Text;

namespace DriftwoodGP.Designer
{
    public static class DesignerBackend
    {
        public const string Api = "api", ClaudeCode = "claude_code";
        public static string PathOverride;

        public static string FilePath { get { return PathOverride ?? Path.Combine(Path.GetDirectoryName(DesignerKey.FilePath) ?? "", "designer-backend.txt"); } }
        public static bool IsValid(string b) { return b == Api || b == ClaudeCode; }

        public static string Stored
        {
            get
            {
                try { string p = FilePath; if (!File.Exists(p)) return null; string v = File.ReadAllText(p, Encoding.UTF8).Trim(); return IsValid(v) ? v : null; }
                catch (Exception) { return null; }
            }
        }

        public static bool Set(string backend)
        {
            if (!IsValid(backend)) return false;
            try
            {
                string p = FilePath, dir = Path.GetDirectoryName(p); if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(p, backend, new UTF8Encoding(false)); return true;
            }
            catch (Exception) { return false; }
        }

        public static void Clear() { try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch (Exception) { /* ignore */ } }

        public static string Default(bool supported, bool cliSignedIn, bool hasKey)
        {
            if (supported && cliSignedIn) return ClaudeCode;
            return hasKey ? Api : null;
        }
    }
}
