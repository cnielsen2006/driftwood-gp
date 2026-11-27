// ErrorWatch: counts Error / Exception / Assert log messages (any thread) so scripted runs can fail on them. Bootstrap starts it; the screenshot / smoke
// runner (ShotRunner) prints the count in "[SHOTS DONE] errors=N" and exits with code 1 when it is not zero (tools/smoke_player.sh and tools/shots.sh check that).
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace DriftwoodGP
{
    public static class ErrorWatch
    {
        static int count; static readonly List<string> first = new List<string>(); static bool started;
        public static int Count { get { return Volatile.Read(ref count); } }

        public static void Start()
        {
            if (started) return; started = true;
            Application.logMessageReceivedThreaded += OnLog;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (stack != null && stack.Contains("UnityEditor.Search.")) return;     // editor-internal: the Search indexer throws once on batch-mode start-up (not our code)
            Interlocked.Increment(ref count);
            lock (first) { if (first.Count < 5) first.Add(type + ": " + (msg != null && msg.Length > 300 ? msg.Substring(0, 300) : msg)); }
        }

        public static string Summary() { lock (first) return string.Join(" | ", first); }
    }
}
