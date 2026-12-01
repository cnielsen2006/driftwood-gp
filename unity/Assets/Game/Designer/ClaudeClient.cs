// Track Designer: the Claude API client. Raw HTTPS with UnityWebRequest on purpose: the official C# SDK is a NuGet package and this project ships IL2CPP
// Android builds with no NuGet pipeline. One request shape, built here (do NOT add parameters: this model rejects thinking / temperature / top_p / top_k /
// tool_choice / an assistant prefill with a 400; thinking is always on):
//   POST https://api.anthropic.com/v1/messages     content-type, x-api-key, anthropic-version, anthropic-beta
//   {"model","max_tokens","output_config":{"effort"},"fallbacks":"default","cache_control":{"type":"ephemeral"},"system","tools","messages"}
// Non-streaming. The system string and the tool list are serialized once per session and spliced in as the same text every time (prompt caching is a
// prefix match). Transport is an interface so tests never touch the network. The key is only ever an HTTP header: never logged, never in a message.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DriftwoodGP.Designer
{
    /// <summary>Posts a request and calls `done(httpStatus (0 = network failure), responseBody, transportError)` from Tick() on the main thread.</summary>
    public interface IDesignerTransport
    {
        void Post(string url, Dictionary<string, string> headers, string body, Action<long /*http status, 0 = network failure*/, string /*response body*/, string /*transport error*/> done);
        /// <summary>Pumped once per frame by the session (UnityWebRequest polling). Fakes may deliver from Post itself and leave this empty.</summary>
        void Tick();
        /// <summary>Abandon the request in flight (its callback is never called).</summary>
        void Abort();
        /// <summary>The `retry-after` response header of the last completed request (seconds), or null.</summary>
        string LastRetryAfter { get; }
    }

    public sealed class UnityWebRequestTransport : IDesignerTransport
    {
        UnityWebRequest req; UnityWebRequestAsyncOperation op; Action<long, string, string> done;
        public string LastRetryAfter { get; private set; }
        public bool Busy { get { return req != null; } }

        public void Post(string url, Dictionary<string, string> headers, string body, Action<long, string, string> doneCb)
        {
            Abort();
            LastRetryAfter = null; done = doneCb;
            req = new UnityWebRequest(url, "POST") { uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)), downloadHandler = new DownloadHandlerBuffer(), timeout = ClaudeClient.TimeoutSeconds };
            foreach (var kv in headers) req.SetRequestHeader(kv.Key, kv.Value);
            op = req.SendWebRequest();
        }

        public void Tick()
        {
            if (req == null || op == null || !op.isDone) return;
            var r = req; var cb = done; req = null; op = null; done = null;
            long status = r.responseCode; string text = null, err = null;
            try
            {
                if (r.result == UnityWebRequest.Result.ConnectionError || r.result == UnityWebRequest.Result.DataProcessingError) { status = 0; err = string.IsNullOrEmpty(r.error) ? "network error" : r.error; }
                else text = r.downloadHandler != null ? r.downloadHandler.text : null;
                LastRetryAfter = r.GetResponseHeader("retry-after");
            }
            catch (Exception e) { status = 0; err = e.GetType().Name; }
            finally { r.Dispose(); }
            if (cb != null) cb(status, text, err);
        }

        public void Abort()
        {
            done = null; op = null;
            if (req == null) return;
            var r = req; req = null;
            try { r.Abort(); } catch (Exception) { /* ignore */ }
            try { r.Dispose(); } catch (Exception) { /* ignore */ }
        }
    }

    /// <summary>A failed API call turned into something the player can read.</summary>
    public sealed class ApiError
    {
        public long status; public string message; public bool retry; public float retryAfter;
    }

    public static class ClaudeClient
    {
        // ---- the one place that names the model and its knobs
        public const string Model = "claude-opus-5-5", Effort = "medium", ApiVersion = "2026-10-21", Beta = "server-side-fallback-2026-07-01", Url = "https://api.anthropic.com/v1/messages";
        public const int MaxTokens = 16000, TimeoutSeconds = 300, MaxRetries = 2;

        public static Dictionary<string, string> BuildHeaders(string key)
        {
            return new Dictionary<string, string>
            {
                { "content-type", "application/json" }, { "x-api-key", key }, { "anthropic-version", ApiVersion }, { "anthropic-beta", Beta },
            };
        }

        /// <summary>The request body. `systemJson` / `toolsJson` are already serialized (built once per session, so they are byte-identical on every request).</summary>
        public static string BuildBody(string systemJson, string toolsJson, List<object> messages)
        {
            var sb = new StringBuilder(4096);
            sb.Append("{\"model\":").Append(MiniJson.Serialize(Model)).Append(",\"max_tokens\":").Append(MaxTokens.ToString(CultureInfo.InvariantCulture))
              .Append(",\"output_config\":{\"effort\":").Append(MiniJson.Serialize(Effort)).Append("},\"fallbacks\":\"default\",\"cache_control\":{\"type\":\"ephemeral\"}")
              .Append(",\"system\":").Append(systemJson).Append(",\"tools\":").Append(toolsJson).Append(",\"messages\":").Append(MiniJson.Serialize(messages)).Append('}');
            return sb.ToString();
        }

        /// <summary>The API's error text from {"type":"error","error":{"type","message"}}; null when the body is not that.</summary>
        public static string ErrorMessage(string body, out string type)
        {
            type = null; if (string.IsNullOrEmpty(body)) return null;
            try
            {
                var root = MiniJson.Parse(body) as Dictionary<string, object>; if (root == null) return null;
                object eo; if (!root.TryGetValue("error", out eo)) return null;
                var e = eo as Dictionary<string, object>; if (e == null) return null;
                object t, m; e.TryGetValue("type", out t); e.TryGetValue("message", out m);
                type = t as string; return m as string;
            }
            catch (Exception) { return null; }
        }

        static float ParseSeconds(string s) { float v; return !string.IsNullOrEmpty(s) && float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0f && v < 3600f ? v : -1f; }

        /// <summary>Map a non-200 answer (or a network failure) to a player-facing message and whether to try again.</summary>
        public static ApiError Classify(long status, string body, string transportError, string retryAfterHeader, string key)
        {
            string type; string api = ErrorMessage(body, out type);
            if (api != null && api.Length > 280) api = api.Substring(0, 280) + "...";
            var e = new ApiError { status = status };
            if (status == 0)
            {
                bool timeout = transportError != null && transportError.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0;
                e.retry = !timeout; e.message = timeout ? "The Claude API took too long to answer." : "Could not reach the Claude API. Check your internet connection.";
            }
            else if (status == 401 || status == 403) e.message = "The API key was rejected. Open \"API key\" and paste a valid key.";
            else if (status == 429)
            {
                float ra = ParseSeconds(retryAfterHeader); e.retryAfter = ra;
                e.retry = ra < 0f || ra <= 60f;
                e.message = "The Claude API is rate limiting this key" + (ra > 0f ? "; try again in about " + Mathf.CeilToInt(ra) + " s." : ". Wait a little and try again.");
            }
            else if (status == 500 || status == 502 || status == 503 || status == 504 || status == 529) { e.retry = true; e.message = "The Claude API is busy right now. Try again in a minute."; }
            else if (status == 400) e.message = "The Claude API rejected the request: " + (api ?? "bad request") + (api != null && !api.EndsWith(".") ? "." : "");
            else if (status == 413) e.message = "This conversation has become too large for the API. Start a new track (New) to continue.";
            else e.message = "The Claude API returned an error (HTTP " + status + ")" + (api != null ? ": " + api : ".");
            if (!string.IsNullOrEmpty(key) && e.message.Contains(key)) e.message = e.message.Replace(key, "[key]");
            return e;
        }
    }
}
