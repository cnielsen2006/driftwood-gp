using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.Designer;

namespace DriftwoodGP.Tests
{
    /// <summary>The Track Designer's conversation: request shape, the tool loop, verbatim assistant content, errors and retries, all against a scripted fake transport (no network).</summary>
    public class DesignerSessionTests
    {
        const string Key = "sk-ant-test-0123456789abcdefghij";

        // ------------------------------------------------------------------ fake transport
        sealed class Reply { public long status; public string body, error, retryAfter; }

        sealed class FakeTransport : IDesignerTransport
        {
            public readonly List<string> bodies = new List<string>(); public readonly List<Dictionary<string, string>> headers = new List<Dictionary<string, string>>(); public readonly List<string> urls = new List<string>();
            public readonly Queue<Reply> script = new Queue<Reply>(); public int aborted;
            Reply pending; Action<long, string, string> done;
            public string LastRetryAfter { get; private set; }
            public void Post(string url, Dictionary<string, string> h, string body, Action<long, string, string> cb)
            {
                urls.Add(url); headers.Add(h); bodies.Add(body); done = cb;
                pending = script.Count > 0 ? script.Dequeue() : new Reply { status = 0, error = "script exhausted" };
            }
            public void Tick() { if (pending == null) return; var r = pending; pending = null; LastRetryAfter = r.retryAfter; done(r.status, r.body, r.error); }
            public void Abort() { pending = null; done = null; aborted++; }
            public FakeTransport Ok(string stop, params object[] content) { script.Enqueue(new Reply { status = 200, body = Message(stop, content) }); return this; }
            public FakeTransport Err(long status, string body = null, string retryAfter = null, string error = null) { script.Enqueue(new Reply { status = status, body = body, retryAfter = retryAfter, error = error }); return this; }
        }

        static string Message(string stop, params object[] content)
        {
            return MiniJson.Serialize(new Dictionary<string, object>
            {
                { "id", "msg_test" }, { "type", "message" }, { "role", "assistant" }, { "model", "claude-opus-5-5" }, { "content", new List<object>(content) },
                { "stop_reason", stop }, { "usage", new Dictionary<string, object> { { "input_tokens", 10 }, { "output_tokens", 5 } } },
            });
        }
        static Dictionary<string, object> Text(string t) { return new Dictionary<string, object> { { "type", "text" }, { "text", t } }; }
        static Dictionary<string, object> Use(string id, string name, object input) { return new Dictionary<string, object> { { "type", "tool_use" }, { "id", id }, { "name", name }, { "input", input } }; }
        static Dictionary<string, object> Thinking(string sig) { return new Dictionary<string, object> { { "type", "thinking" }, { "thinking", "Let me plan a loop." }, { "signature", sig }, { "x_unknown_field", new Dictionary<string, object> { { "k", 1 } } } }; }
        static Dictionary<string, object> Submit(object track) { return new Dictionary<string, object> { { "track", track } }; }

        static object SampleTree(string id = null)
        {
            var ta = Resources.Load<TextAsset>("Tracks/sample_loop"); Assert.IsNotNull(ta, "Resources/Tracks/sample_loop.json");
            var d = (Dictionary<string, object>)MiniJson.Parse(ta.text); if (id != null) d["id"] = id; return d;
        }

        static DesignerSession Make(FakeTransport t) { return new DesignerSession(t) { keyProvider = () => Key, retryDelays = new[] { 0f, 0f } }; }

        static void Pump(DesignerSession s, int max = 400) { int n = 0; while (s.Busy && n++ < max) s.Update(0.5f); Assert.IsFalse(s.Busy, "the session settled (" + s.StatusText + ")"); }

        static Dictionary<string, object> Body(string json) { return (Dictionary<string, object>)MiniJson.Parse(json); }
        static List<object> Msgs(string json) { return (List<object>)Body(json)["messages"]; }
        static Dictionary<string, object> D(object o) { return (Dictionary<string, object>)o; }
        static List<object> L(object o) { return (List<object>)o; }

        static string SliceBetween(string s, string from, string to) { int a = s.IndexOf(from, StringComparison.Ordinal); int b = s.IndexOf(to, a, StringComparison.Ordinal); return s.Substring(a, b - a); }

        [SetUp] public void SetUp() { GameAudio.Suppress = 0; }

        // ================================================================== request shape
        [Test]
        public void RequestBodyAndHeadersHaveExactlyTheSpecifiedShape()
        {
            var t = new FakeTransport().Ok("end_turn", Text("Hello!")); var s = Make(t);
            Assert.IsTrue(s.Send("a beach loop")); Pump(s);
            Assert.AreEqual(1, t.bodies.Count); Assert.AreEqual("https://api.anthropic.com/v1/messages", t.urls[0]);
            var h = t.headers[0];
            Assert.AreEqual("application/json", h["content-type"]); Assert.AreEqual(Key, h["x-api-key"]); Assert.AreEqual("2026-10-21", h["anthropic-version"]); Assert.AreEqual("server-side-fallback-2026-07-01", h["anthropic-beta"]);
            var b = Body(t.bodies[0]);
            Assert.AreEqual("claude-opus-5-5", b["model"]); Assert.AreEqual(16000d, b["max_tokens"]);
            Assert.AreEqual("medium", D(b["output_config"])["effort"]); Assert.AreEqual("default", b["fallbacks"]); Assert.AreEqual("ephemeral", D(b["cache_control"])["type"]);
            foreach (var banned in new[] { "thinking", "temperature", "top_p", "top_k", "tool_choice", "stream" }) Assert.IsFalse(b.ContainsKey(banned), "no " + banned);
            Assert.AreEqual(8, b.Count, "exactly model, max_tokens, output_config, fallbacks, cache_control, system, tools, messages");
            var sys = (string)b["system"]; StringAssert.StartsWith("You are the Track Designer inside Driftwood GP", sys); StringAssert.Contains("Driftwood GP track design guide", sys);
            var names = new List<string>(); foreach (var tool in L(b["tools"])) { var td = D(tool); names.Add((string)td["name"]); Assert.IsFalse(td.ContainsKey("strict")); var sc = D(td["input_schema"]); Assert.AreEqual("object", sc["type"]); }
            CollectionAssert.AreEqual(new[] { "submit_track", "get_track", "list_tracks" }, names);
            var ms = L(b["messages"]); Assert.AreEqual(1, ms.Count); Assert.AreEqual("user", D(ms[0])["role"]); Assert.AreEqual("a beach loop", (string)D(L(D(ms[0])["content"])[0])["text"]);
            StringAssert.DoesNotContain(Key, t.bodies[0], "the key is only ever a header");
            foreach (var l in s.transcript) StringAssert.DoesNotContain(Key, l.text);
        }

        [Test]
        public void SystemPromptAndToolsAreByteIdenticalOnEveryRequestOfASession()
        {
            var t = new FakeTransport().Ok("tool_use", Use("t1", "list_tracks", new Dictionary<string, object>())).Ok("tool_use", Use("t2", "list_tracks", new Dictionary<string, object>())).Ok("end_turn", Text("ok"));
            var s = Make(t); s.Send("list them"); Pump(s); Assert.AreEqual(3, t.bodies.Count);
            string head0 = SliceBetween(t.bodies[0], "\"system\":", ",\"messages\":");
            for (int i = 1; i < 3; i++) Assert.AreEqual(head0, SliceBetween(t.bodies[i], "\"system\":", ",\"messages\":"), "system + tools identical on request " + (i + 1));
        }

        [Test]
        public void NoKeyMeansNoRequest()
        {
            var t = new FakeTransport(); var s = new DesignerSession(t) { keyProvider = () => null };
            Assert.IsFalse(s.Send("hello")); Assert.AreEqual(0, t.bodies.Count); Assert.IsFalse(s.Busy);
        }

        // ================================================================== the tool loop
        [Test]
        public void SubmitTrackSetsTheDraftAndTheAssistantContentComesBackVerbatimAndInOrder()
        {
            var think = Thinking("EsAB-signature-value/with+chars==");
            var use = Use("toolu_01", "submit_track", Submit(SampleTree()));
            var t = new FakeTransport().Ok("tool_use", think, Text("Building it."), use).Ok("end_turn", Text("Here is your track."));
            var s = Make(t); s.Send("make a beach loop"); Pump(s);
            Assert.IsNotNull(s.draft, "draft set"); Assert.AreEqual("sample_loop", s.draft.id); Assert.IsTrue(s.DraftOk); Assert.IsTrue(s.draftReport.simulated, "the AI check ran"); Assert.Greater(s.DraftVersion, 0);
            Assert.AreEqual(2, t.bodies.Count);
            var m2 = Msgs(t.bodies[1]); Assert.AreEqual(3, m2.Count, "user, assistant, ONE user message with the result");
            Assert.AreEqual("user", D(m2[0])["role"]); Assert.AreEqual("assistant", D(m2[1])["role"]); Assert.AreEqual("user", D(m2[2])["role"]);
            var content = L(D(m2[1])["content"]); Assert.AreEqual(3, content.Count);
            Assert.AreEqual("thinking", D(content[0])["type"]); Assert.AreEqual("EsAB-signature-value/with+chars==", D(content[0])["signature"]); Assert.AreEqual("Let me plan a loop.", D(content[0])["thinking"]);
            Assert.AreEqual(1d, D(D(content[0])["x_unknown_field"])["k"], "unknown fields survive");
            Assert.AreEqual("text", D(content[1])["type"]); Assert.AreEqual("tool_use", D(content[2])["type"]); Assert.AreEqual("toolu_01", D(content[2])["id"]);
            Assert.AreEqual(MiniJson.Serialize(new List<object> { think, Text("Building it."), use }), MiniJson.Serialize(content), "the content array is re-serialized unchanged");
            var res = L(D(m2[2])["content"]); Assert.AreEqual(1, res.Count);
            var r0 = D(res[0]); Assert.AreEqual("tool_result", r0["type"]); Assert.AreEqual("toolu_01", r0["tool_use_id"]); Assert.IsFalse(r0.ContainsKey("is_error"));
            StringAssert.StartsWith("ACCEPTED", (string)r0["content"]); StringAssert.Contains("TRACK sample_loop", (string)r0["content"]); StringAssert.Contains("corners", (string)r0["content"]);
            var texts = new List<string>(); foreach (var l in s.transcript) texts.Add(l.role + ":" + l.text);
            CollectionAssert.Contains(texts, "assistant:Here is your track."); Assert.IsTrue(texts.Exists(x => x.StartsWith("status:Track accepted: ")), string.Join(" | ", texts));
        }

        [Test]
        public void TwoToolUsesInOneResponseGiveTwoResultsInOneUserMessage()
        {
            var t = new FakeTransport().Ok("tool_use", Use("a1", "list_tracks", new Dictionary<string, object>()), Use("a2", "get_track", new Dictionary<string, object> { { "id", "coconut_cove" } })).Ok("end_turn", Text("done"));
            var s = Make(t); s.Send("show me"); Pump(s);
            var m = Msgs(t.bodies[1]); Assert.AreEqual(3, m.Count);
            var res = L(D(m[2])["content"]); Assert.AreEqual(2, res.Count); Assert.AreEqual("a1", D(res[0])["tool_use_id"]); Assert.AreEqual("a2", D(res[1])["tool_use_id"]);
        }

        [Test]
        public void ABrokenSubmissionLeavesThePreviousDraftInPlace()
        {
            var t = new FakeTransport().Ok("tool_use", Use("u1", "submit_track", Submit(SampleTree()))).Ok("end_turn", Text("ok"))
                .Ok("tool_use", Use("u2", "submit_track", Submit("not a track at all"))).Ok("end_turn", Text("hm"))
                .Ok("tool_use", Use("u3", "submit_track", Submit(BrokenLaps()))).Ok("end_turn", Text("hm"));
            var s = Make(t); s.Send("one"); Pump(s); var good = s.draft; Assert.IsNotNull(good);
            s.Send("two"); Pump(s); Assert.AreSame(good, s.draft, "unparseable: draft untouched");
            var r2 = L(D(Msgs(t.bodies[3])[Msgs(t.bodies[3]).Count - 1])["content"]); Assert.AreEqual(true, D(r2[0])["is_error"]);
            s.Send("three"); Pump(s); Assert.AreSame(good, s.draft, "errors in the report: draft untouched"); Assert.IsTrue(s.DraftOk);
            var r3 = L(D(Msgs(t.bodies[5])[Msgs(t.bodies[5]).Count - 1])["content"]); string c3 = (string)D(r3[0])["content"];
            StringAssert.StartsWith("NOT ACCEPTED", c3); StringAssert.Contains("laps", c3);
        }

        static object BrokenLaps() { var d = (Dictionary<string, object>)SampleTree(); d["laps"] = 9; return d; }

        [Test]
        public void ABuiltInIdIsRefusedWithAnExplanation()
        {
            var t = new FakeTransport().Ok("tool_use", Use("u1", "submit_track", Submit(SampleTree("coconut_cove")))).Ok("end_turn", Text("ok"));
            var s = Make(t); s.Send("overwrite"); Pump(s); Assert.IsNull(s.draft);
            string c = (string)D(L(D(Msgs(t.bodies[1])[2])["content"])[0])["content"]; StringAssert.StartsWith("NOT ACCEPTED", c); StringAssert.Contains("built-in", c);
        }

        [Test]
        public void GetTrackAndListTracks()
        {
            var t = new FakeTransport().Ok("tool_use", Use("g1", "get_track", new Dictionary<string, object> { { "id", "coconut_cove" } }), Use("g2", "get_track", new Dictionary<string, object> { { "id", "nope" } }), Use("g3", "list_tracks", new Dictionary<string, object>())).Ok("end_turn", Text("done"));
            var s = Make(t); s.Send("look"); Pump(s);
            var res = L(D(Msgs(t.bodies[1])[2])["content"]); Assert.AreEqual(3, res.Count);
            var g1 = D(res[0]); Assert.IsFalse(g1.ContainsKey("is_error")); var tr = D(MiniJson.Parse((string)g1["content"])); Assert.AreEqual("coconut_cove", tr["id"]); Assert.AreEqual(1d, tr["format"]); Assert.IsTrue(tr.ContainsKey("points"));
            var g2 = D(res[1]); Assert.AreEqual(true, g2["is_error"]); StringAssert.Contains("coconut_cove", (string)g2["content"]); StringAssert.Contains("nope", (string)g2["content"]);
            var list = L(MiniJson.Parse((string)D(res[2])["content"])); Assert.AreEqual(TrackRegistry.Ids.Count, list.Count);
            Dictionary<string, object> cc = null; foreach (var e in list) if ((string)D(e)["id"] == "coconut_cove") cc = D(e);
            Assert.IsNotNull(cc); Assert.AreEqual("beach", cc["theme"]); Assert.AreEqual("built-in", cc["kind"]); Assert.AreEqual("Coconut Cove", cc["name"]); Assert.Greater((double)cc["length_m"], 500d);
        }

        [Test]
        public void ValidationDoesNotMakeNoise()
        {
            var counter = new CountingAudio(); var prev = GameAudio.Current; GameAudio.Current = counter;
            try
            {
                var t = new FakeTransport().Ok("tool_use", Use("u1", "submit_track", Submit(SampleTree()))).Ok("end_turn", Text("ok"));
                var s = Make(t); s.Send("go"); Pump(s); Assert.IsTrue(s.DraftOk); Assert.IsTrue(s.draftReport.simulated);
                Assert.AreEqual(0, counter.sfx, "no sound effects during the validation race"); Assert.AreEqual(0, GameAudio.Suppress);
                GameAudio.Sfx("ui_move"); Assert.AreEqual(1, counter.sfx, "sound is back afterwards");
            }
            finally { GameAudio.Current = prev; }
        }

        sealed class CountingAudio : IGameAudio
        {
            public int sfx; readonly SilentAudio inner = new SilentAudio();
            public void Init() { } public void SetVolumes(float a, float b, float c) { } public void PlayMusic(string id) { } public void StopMusic(float f) { }
            public void Sfx(string name, float volume, float pan, float rate) { sfx++; }
            public IEngineVoice CreateEngine() { return inner.CreateEngine(); } public ILoopVoice CreateLoop(string n) { return inner.CreateLoop(n); }
            public void SetPaused(bool p) { } public void StopAll() { } public void SetMusicTempoScale(float s) { }
        }

        [Test]
        public void TheRequestCapIsEightPerPlayerMessage()
        {
            var t = new FakeTransport(); for (int i = 0; i < 12; i++) t.Ok("tool_use", Use("c" + i, "list_tracks", new Dictionary<string, object>()));
            var s = Make(t); s.Send("loop forever"); Pump(s);
            Assert.AreEqual(8, t.bodies.Count); Assert.IsFalse(s.Busy);
            Assert.IsTrue(s.transcript.Exists(l => l.role == "status" && l.text.Contains("8 steps")), "says so");
            var last = D(s.Messages[s.Messages.Count - 1]); Assert.AreEqual("user", last["role"], "history ends with the tool results, still valid");
            // a new player message starts a fresh budget
            t.script.Clear(); t.Ok("end_turn", Text("fine")); s.Send("continue"); Pump(s); Assert.AreEqual(9, t.bodies.Count);
        }

        // ================================================================== stop reasons
        [Test]
        public void MaxTokensShowsWhatArrivedPlusANote()
        {
            var t = new FakeTransport().Ok("max_tokens", Text("This track starts with")); var s = Make(t); s.Send("x"); Pump(s);
            Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text == "This track starts with"));
            Assert.IsTrue(s.transcript.Exists(l => l.role == "status" && l.text.Contains("cut off")));
        }

        [Test]
        public void MaxTokensInTheMiddleOfAToolCallKeepsTheHistoryValid()
        {
            var t = new FakeTransport().Ok("max_tokens", Use("cut1", "submit_track", new Dictionary<string, object>())).Ok("end_turn", Text("ok"));
            var s = Make(t); s.Send("x"); Pump(s); s.Send("again"); Pump(s);
            var m = Msgs(t.bodies[1]); Assert.AreEqual(4, m.Count); Assert.AreEqual("assistant", D(m[1])["role"]);
            var res = L(D(m[2])["content"]); Assert.AreEqual("cut1", D(res[0])["tool_use_id"]); Assert.AreEqual(true, D(res[0])["is_error"]);
        }

        [Test]
        public void RefusalIsNotReadAsAnAnswerAndLeavesNoDanglingTurn()
        {
            var t = new FakeTransport().Ok("refusal", Text("SECRET REFUSAL TEXT")); var s = Make(t); s.Send("something"); Pump(s);
            foreach (var l in s.transcript) StringAssert.DoesNotContain("SECRET REFUSAL TEXT", l.text);
            Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text.StartsWith("Sorry")));
            Assert.AreEqual(0, s.Messages.Count, "the refused turn is dropped from the history");
        }

        [Test]
        public void EndTurnWithNoTextSaysSoAndOtherStopReasonsShowText()
        {
            var t = new FakeTransport().Ok("stop_sequence", Text("odd but fine")); var s = Make(t); s.Send("x"); Pump(s);
            Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text == "odd but fine"));
        }

        // ================================================================== HTTP errors
        const string ErrBody = "{\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"max_tokens: too large for this model\"}}";

        [Test]
        public void Http401MeansTheKeyWasRejectedAndIsNotRetried()
        {
            var t = new FakeTransport().Err(401, "{\"type\":\"error\",\"error\":{\"type\":\"authentication_error\",\"message\":\"invalid x-api-key\"}}"); var s = Make(t); s.Send("x"); Pump(s);
            Assert.AreEqual(1, t.bodies.Count); StringAssert.Contains("API key was rejected", s.LastError); Assert.IsTrue(s.CanRetry);
            StringAssert.DoesNotContain(Key, s.LastError);
            Assert.AreEqual("error", s.transcript[s.transcript.Count - 1].role);
        }

        [Test]
        public void Http429HonoursRetryAfterThenSucceeds()
        {
            var t = new FakeTransport().Err(429, null, "2").Ok("end_turn", Text("back")); var s = Make(t); s.Send("x");
            s.Update(0.1f); Assert.IsTrue(s.Busy); StringAssert.Contains("again in 2 s", s.StatusText); Assert.AreEqual(1, t.bodies.Count, "waiting, not hammering");
            s.Update(1.0f); Assert.AreEqual(1, t.bodies.Count); s.Update(1.1f); Assert.AreEqual(2, t.bodies.Count, "retried after the retry-after");
            Pump(s); Assert.IsTrue(s.transcript.Exists(l => l.text == "back")); Assert.IsNull(s.LastError);
        }

        [Test]
        public void Http429WithALongRetryAfterIsReportedAtOnce()
        {
            var t = new FakeTransport().Err(429, null, "300"); var s = Make(t); s.Send("x"); Pump(s);
            Assert.AreEqual(1, t.bodies.Count); StringAssert.Contains("rate limiting", s.LastError); StringAssert.Contains("300 s", s.LastError);
        }

        [Test]
        public void Http529IsRetriedTwiceThenReportedAndASingleBlipRecovers()
        {
            var t = new FakeTransport().Err(529).Ok("end_turn", Text("recovered")); var s = Make(t); s.Send("x"); Pump(s);
            Assert.AreEqual(2, t.bodies.Count); Assert.IsTrue(s.transcript.Exists(l => l.text == "recovered")); Assert.IsNull(s.LastError);
            var t2 = new FakeTransport().Err(529).Err(500).Err(529).Ok("end_turn", Text("never")); var s2 = Make(t2); s2.Send("x"); Pump(s2);
            Assert.AreEqual(3, t2.bodies.Count, "the request and two retries"); StringAssert.Contains("busy", s2.LastError); Assert.IsFalse(s2.transcript.Exists(l => l.text == "never"));
        }

        [Test]
        public void NetworkFailureIsRetriedThenReported()
        {
            var t = new FakeTransport().Err(0, null, null, "Cannot resolve destination host").Err(0, null, null, "x").Err(0, null, null, "x"); var s = Make(t); s.Send("x"); Pump(s);
            Assert.AreEqual(3, t.bodies.Count); StringAssert.Contains("Could not reach", s.LastError);
            // and Retry() asks again with the same history
            t.Ok("end_turn", Text("ok now")); Assert.IsTrue(s.CanRetry); Assert.IsTrue(s.Retry()); Pump(s); Assert.AreEqual(4, t.bodies.Count); Assert.AreEqual(1, Msgs(t.bodies[3]).Count);
        }

        [Test]
        public void Http400ShowsTheApisOwnMessageAnd413IsExplained()
        {
            var t = new FakeTransport().Err(400, ErrBody).Err(413, "{\"type\":\"error\",\"error\":{\"type\":\"request_too_large\",\"message\":\"Request exceeds the maximum allowed number of bytes.\"}}");
            var s = Make(t); s.Send("x"); Pump(s); StringAssert.Contains("max_tokens: too large for this model", s.LastError); Assert.AreEqual(1, t.bodies.Count, "no retry on a 400");
            s.Send("y"); Pump(s); StringAssert.Contains("too large", s.LastError);
        }

        [Test]
        public void AfterAFailureANewMessageSimplyFollowsTheUnansweredOne()
        {
            var t = new FakeTransport().Err(401).Ok("end_turn", Text("fine")); var s = Make(t); s.Send("first"); Pump(s); s.Send("second"); Pump(s);
            var m = Msgs(t.bodies[1]); Assert.AreEqual(2, m.Count); Assert.AreEqual("user", D(m[0])["role"]); Assert.AreEqual("user", D(m[1])["role"]);
        }

        [Test]
        public void CancelAbortsTheRequestAndALateAnswerIsIgnored()
        {
            var t = new FakeTransport().Ok("end_turn", Text("too late")); var s = Make(t); s.Send("x"); Assert.IsTrue(s.Busy);
            s.Cancel(); Assert.IsFalse(s.Busy); Assert.AreEqual(1, t.aborted); s.Update(0.1f); Assert.IsFalse(s.transcript.Exists(l => l.text == "too late"));
        }

        [Test]
        public void CancelBetweenTheToolCallAndItsResultStillAnswersEveryToolUse()
        {
            var t = new FakeTransport().Ok("tool_use", Use("k1", "list_tracks", new Dictionary<string, object>())); var s = Make(t); s.Send("x");
            s.Update(0.1f); s.Update(0.1f); // response in; the tools are waiting one frame so the status line shows first
            Assert.IsTrue(s.Busy); StringAssert.Contains("track", s.transcript[s.transcript.Count - 1].text); s.Cancel();
            var last = D(s.Messages[s.Messages.Count - 1]); Assert.AreEqual("user", last["role"]); Assert.AreEqual("k1", D(L(last["content"])[0])["tool_use_id"]);
        }

        // ================================================================== editing an existing track
        [Test]
        public void StartFromPutsTheTrackJsonInADelimitedContextBlockOfTheFirstMessage()
        {
            var t = new FakeTransport().Ok("end_turn", Text("on it")).Ok("end_turn", Text("again")); var s = Make(t);
            var def = TrackRegistry.Get("coconut_cove"); s.StartFrom(def);
            Assert.AreSame(def, s.draft); Assert.IsNotNull(s.draftReport); Assert.IsTrue(s.HasConversation);
            s.Send("make it longer"); Pump(s);
            string first = (string)D(L(D(Msgs(t.bodies[0])[0])["content"])[0])["text"];
            StringAssert.StartsWith("<track_context>", first); StringAssert.Contains("The player opened this track for editing", first); StringAssert.Contains("\"id\":\"coconut_cove\"", first);
            StringAssert.Contains("built-in", first); StringAssert.EndsWith("</track_context>\n\nmake it longer", first);
            s.Send("and wider"); Pump(s);
            Assert.AreEqual("and wider", (string)D(L(D(Msgs(t.bodies[1])[2])["content"])[0])["text"], "the context block is only in the first message");
            Assert.AreEqual("make it longer", s.transcript.Find(l => l.role == "user").text, "the chat shows what the player typed, not the context");
        }

        [Test]
        public void ResetStartsOver()
        {
            var t = new FakeTransport().Ok("end_turn", Text("hi")); var s = Make(t); s.Send("x"); Pump(s); s.Reset();
            Assert.AreEqual(0, s.Messages.Count); Assert.AreEqual(0, s.transcript.Count); Assert.IsNull(s.draft); Assert.IsFalse(s.HasConversation);
        }

        [Test]
        public void TheToolDescriptionsTellTheModelHowToUseThem()
        {
            var tools = DesignerSession.BuildTools(); string json = MiniJson.Serialize(tools);
            StringAssert.Contains("ONLY way to change the track", json); StringAssert.Contains("complete track document", json); StringAssert.Contains("resubmit until there are no errors", json); StringAssert.Contains("`s` values", json);
            StringAssert.Contains("new id and a new name", json);
        }

        // ================================================================== the key store
        [Test]
        public void DesignerKeyReadsWritesAndForgets()
        {
            string dir = Path.Combine(Application.temporaryCachePath, "dkey-" + Guid.NewGuid().ToString("N")); string path = Path.Combine(dir, "designer-key.txt");
            var oldPath = DesignerKey.PathOverride; var oldEnv = DesignerKey.EnvReader;
            try
            {
                DesignerKey.PathOverride = path; DesignerKey.EnvReader = () => null;
                Assert.IsNull(DesignerKey.Get()); Assert.AreEqual("none", DesignerKey.Source); Assert.IsFalse(DesignerKey.Has);
                Assert.IsFalse(DesignerKey.Set("")); Assert.IsFalse(DesignerKey.Set("hello world")); Assert.IsFalse(DesignerKey.Set("sk-ant-has space inside-1234")); Assert.IsFalse(DesignerKey.Set("sk-openai-1234567890")); Assert.IsFalse(File.Exists(path));
                Assert.IsTrue(DesignerKey.Set("  " + Key + "\r\n")); Assert.AreEqual(Key, DesignerKey.Get(), "pasted whitespace is trimmed"); Assert.AreEqual("file", DesignerKey.Source); Assert.AreEqual(Key, File.ReadAllText(path));
                Assert.AreEqual(Key.Substring(Key.Length - 4), DesignerKey.Last4(Key));
                DesignerKey.EnvReader = () => "sk-ant-from-env-abcdefghijk"; Assert.AreEqual("env", DesignerKey.Source); Assert.AreEqual("sk-ant-from-env-abcdefghijk", DesignerKey.Get(), "the environment variable wins");
                DesignerKey.Clear(); Assert.AreEqual("env", DesignerKey.Source, "Clear removes only the file"); DesignerKey.EnvReader = () => null; Assert.AreEqual("none", DesignerKey.Source); Assert.IsFalse(File.Exists(path));
            }
            finally { DesignerKey.PathOverride = oldPath; DesignerKey.EnvReader = oldEnv; try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { /* ignore */ } }
        }

        [Test]
        public void TheKeyNeverAppearsInErrorMessages()
        {
            var e = ClaudeClient.Classify(400, "{\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"bad header " + Key + " here\"}}", null, null, Key);
            StringAssert.DoesNotContain(Key, e.message); StringAssert.Contains("[key]", e.message);
        }

        // ================================================================== the Claude Code brain (fake process runner: no process is ever started)
        sealed class FakeHandle : IProcessHandle
        {
            public bool Done { get; set; } public ProcessResult Result { get; set; } public string StdoutSoFar { get; set; } public int kills;
            public void Kill() { kills++; if (!Done) { Done = true; Result = new ProcessResult { exitCode = -1, killed = true }; } }
        }

        /// <summary>Hands out scripted results in order; a null entry (or an empty script) is a process that never finishes until it is killed.</summary>
        sealed class FakeRunner : IProcessRunner
        {
            public readonly List<ProcessSpec> specs = new List<ProcessSpec>(); public readonly List<string> systemFiles = new List<string>();
            public readonly Queue<ProcessResult> script = new Queue<ProcessResult>(); public readonly List<FakeHandle> handles = new List<FakeHandle>();
            public IProcessHandle Start(ProcessSpec s)
            {
                specs.Add(s); int i = s.args.IndexOf("--system-prompt-file"); string file = i >= 0 ? s.args[i + 1] : null;
                systemFiles.Add(file != null && File.Exists(file) ? File.ReadAllText(file) : null);
                var r = script.Count > 0 ? script.Dequeue() : null; var h = new FakeHandle { Done = r != null, Result = r, StdoutSoFar = r != null ? r.stdout : "" }; handles.Add(h); return h;
            }
            public FakeRunner Step(string say, string action = "none", object track = null, string id = null) { script.Enqueue(Envelope(CliReply(say, action, track, id))); return this; }
            public FakeRunner Raw(ProcessResult r) { script.Enqueue(r); return this; }
            public FakeRunner Hang() { script.Enqueue(null); return this; }
        }

        static Dictionary<string, object> CliReply(string say, string action, object track = null, string id = null)
        {
            var d = new Dictionary<string, object> { { "say", say }, { "action", action } }; if (track != null) d["track"] = track; if (id != null) d["id"] = id; return d;
        }
        static ProcessResult Envelope(Dictionary<string, object> structured, bool isError = false, string result = "")
        {
            var env = new Dictionary<string, object> { { "type", "result" }, { "subtype", "success" }, { "is_error", isError }, { "result", result }, { "num_turns", 2 } };
            if (structured != null) env["structured_output"] = structured;
            return new ProcessResult { stdout = MiniJson.Serialize(env) };
        }

        static readonly Func<ClaudeLauncher> FakeLauncher = () => new ClaudeLauncher { file = "C:\\fake\\claude.exe" };

        static DesignerSession MakeCli(FakeRunner r, Func<ClaudeLauncher> locate = null)
        {
            var s = new DesignerSession { Backend = DesignerBackend.ClaudeCode, keyProvider = () => null };
            s.cli = new ClaudeCodeBrain(s) { runner = r, locate = locate ?? FakeLauncher }; return s;
        }

        static string Stdin(FakeRunner r, int i) { return r.specs[i].stdin; }

        [Test]
        public void ClaudeCodeCallHasTheSpecifiedArgumentsEnvironmentAndSystemPromptFile()
        {
            var r = new FakeRunner().Step("Hello there!"); var s = MakeCli(r);
            Assert.IsTrue(s.Send("a secret-ish beach loop please")); Pump(s);
            Assert.AreEqual(1, r.specs.Count); var sp = r.specs[0]; var a = sp.args;
            Assert.AreEqual("C:\\fake\\claude.exe", sp.file);
            Action<string, string> pair = (flag, val) => { int i = a.IndexOf(flag); Assert.GreaterOrEqual(i, 0, flag); Assert.AreEqual(val, a[i + 1], flag); };
            Assert.AreEqual("-p", a[0]); pair("--output-format", "json"); pair("--model", "opus"); pair("--effort", "medium"); pair("--tools", "");
            foreach (var f in new[] { "--disable-slash-commands", "--strict-mcp-config", "--no-session-persistence", "--json-schema", "--system-prompt-file" }) CollectionAssert.Contains(a, f);
            Assert.AreEqual(ClaudeCodeCli.Model, "opus"); Assert.AreEqual(ClaudeCodeCli.Effort, "medium"); Assert.AreEqual(600, ClaudeCodeCli.TimeoutSeconds); Assert.AreEqual(600f, sp.timeoutSeconds);
            Assert.AreEqual(-1, a.IndexOf("--system-prompt"), "the system prompt is not on the command line");
            foreach (var x in a) { StringAssert.DoesNotContain("secret-ish", x, "no prompt text in the arguments"); Assert.Less(x.Length, 1000, "no argument carries the 24 KB guide"); }
            var schema = (Dictionary<string, object>)MiniJson.Parse(a[a.IndexOf("--json-schema") + 1]);
            var props = D(schema["properties"]); CollectionAssert.AreEqual(new[] { "say", "action" }, L(schema["required"]));
            CollectionAssert.AreEqual(new[] { "none", "submit_track", "get_track", "list_tracks" }, L(D(props["action"])["enum"])); Assert.IsTrue(props.ContainsKey("track")); Assert.IsTrue(props.ContainsKey("id"));
            string sys = r.systemFiles[0]; Assert.IsNotNull(sys, "the system prompt file existed while the process ran");
            StringAssert.StartsWith("You are the Track Designer inside Driftwood GP", sys); StringAssert.Contains("Driftwood GP track design guide", sys); StringAssert.Contains("reply protocol", sys);
            StringAssert.Contains("\"action\": \"none\" | \"submit_track\" | \"get_track\" | \"list_tracks\"", sys);
            Assert.IsFalse(File.Exists(a[a.IndexOf("--system-prompt-file") + 1]), "the temp file is deleted afterwards");
            StringAssert.Contains("a secret-ish beach loop please", sp.stdin, "the prompt goes on stdin");
            Assert.AreEqual(Path.GetTempPath().TrimEnd('\\', '/'), sp.cwd);
            foreach (var n in new[] { "NODE_OPTIONS", "VSCODE_INSPECTOR_OPTIONS", "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "CLAUDE_CODE_ENTRYPOINT" }) CollectionAssert.Contains(sp.stripEnv, n);
            CollectionAssert.Contains(sp.stripEnvPrefix, "CLAUDECODE");
            Assert.AreEqual("1", sp.setEnv["CLAUDE_CODE_DISABLE_CLAUDE_MDS"], "the player's own CLAUDE.md files stay out of the designer");
            Assert.IsFalse(sp.keepStdinOpen);
            // the line CreateProcess / cmd.exe would see stays small because the guide is in a file
            string file, args; ClaudeCodeCli.BuildCommandLine(sp, out file, out args); Assert.Less(file.Length + args.Length, 8191, "fits cmd.exe's limit too");
            StringAssert.Contains("\\\"say\\\"", args, "the quotes of the schema are escaped");
        }

        [Test]
        public void EnvironmentScrubRemovesTheRightVariablesAndNothingElse()
        {
            var spec = new ProcessSpec(); ClaudeCodeCli.ApplyEnv(spec);
            var keys = new[] { "node_options", "VSCODE_INSPECTOR_OPTIONS", "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "CLAUDECODE", "CLAUDECODE_SESSION", "CLAUDE_CODE_ENTRYPOINT", "PATH", "ANTHROPIC_BASE_URL", "CLAUDE_CODE_OAUTH_TOKEN", "HOME" };
            var gone = ClaudeCodeCli.KeysToRemove(keys, spec);
            CollectionAssert.AreEquivalent(new[] { "node_options", "VSCODE_INSPECTOR_OPTIONS", "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "CLAUDECODE", "CLAUDECODE_SESSION", "CLAUDE_CODE_ENTRYPOINT" }, gone);
        }

        [Test]
        public void QuotingFollowsTheWindowsRulesAndCmdShimsAreCaretEscaped()
        {
            Assert.AreEqual("plain", ClaudeCodeCli.QuoteArg("plain")); Assert.AreEqual("\"\"", ClaudeCodeCli.QuoteArg("")); Assert.AreEqual("\"a b\"", ClaudeCodeCli.QuoteArg("a b"));
            Assert.AreEqual("\"a\\\"b\"", ClaudeCodeCli.QuoteArg("a\"b")); Assert.AreEqual("\"C:\\x y\\\\\"", ClaudeCodeCli.QuoteArg("C:\\x y\\")); Assert.AreEqual("C:\\x\\y", ClaudeCodeCli.QuoteArg("C:\\x\\y"));
            Assert.AreEqual("\"{\\\"a\\\":\\\"b c\\\"}\"", ClaudeCodeCli.QuoteArg("{\"a\":\"b c\"}"), "a schema with quotes");
            var spec = new ProcessSpec { file = "C:\\npm\\claude.exe" }; spec.args.Add("--json-schema"); spec.args.Add("{\"type\":\"object\"}"); spec.args.Add("");
            string f, a; ClaudeCodeCli.BuildCommandLine(spec, out f, out a); Assert.AreEqual("C:\\npm\\claude.exe", f); Assert.AreEqual("--json-schema \"{\\\"type\\\":\\\"object\\\"}\" \"\"", a);
            if (Path.DirectorySeparatorChar != '\\') return;
            var shim = new ProcessSpec { file = "C:\\npm\\claude.cmd" }; shim.args.Add("-p"); shim.args.Add("a&b");
            ClaudeCodeCli.BuildCommandLine(shim, out f, out a);
            StringAssert.EndsWith("cmd.exe", f.ToLowerInvariant()); StringAssert.StartsWith("/d /s /c \"", a); StringAssert.EndsWith("\"", a); StringAssert.Contains("a^^^&b", a, "metacharacters escaped twice");
        }

        [Test]
        public void ATurnThatSubmitsATrackThenFinishesSetsTheDraftAndShowsWhatTheDesignerSaid()
        {
            var r = new FakeRunner().Step("", "submit_track", SampleTree()).Step("Here is your Sample Loop. Want it longer?");
            var s = MakeCli(r); s.Send("make a beach loop"); Pump(s);
            Assert.AreEqual(2, r.specs.Count); Assert.IsNotNull(s.draft); Assert.AreEqual("sample_loop", s.draft.id); Assert.IsTrue(s.DraftOk); Assert.IsTrue(s.draftReport.simulated); Assert.IsNull(s.LastError);
            string p1 = Stdin(r, 0), p2 = Stdin(r, 1);
            StringAssert.Contains("<conversation>\nPlayer: make a beach loop\n</conversation>", p1); StringAssert.Contains("There is no track yet.", p1); StringAssert.DoesNotContain("<action_results>", p1); StringAssert.Contains("call 1 of at most 8", p1);
            StringAssert.Contains("<action_results>", p2); StringAssert.Contains("you asked for submit_track", p2); StringAssert.Contains("ACCEPTED as the player's current draft", p2); StringAssert.Contains("TRACK sample_loop", p2);
            StringAssert.Contains("\"id\":\"sample_loop\"", p2, "the draft's JSON is in the prompt"); StringAssert.Contains("call 2 of at most 8", p2);
            var texts = new List<string>(); foreach (var l in s.transcript) texts.Add(l.role + ":" + l.text);
            CollectionAssert.Contains(texts, "assistant:Here is your Sample Loop. Want it longer?"); Assert.IsTrue(texts.Exists(x => x.StartsWith("status:Track accepted: ")), string.Join(" | ", texts));
            Assert.IsFalse(texts.Exists(x => x.StartsWith("assistant:") && x.Length == "assistant:".Length), "an empty say is not shown");
            Assert.AreEqual(0, GameAudio.Suppress); Assert.AreEqual(0, s.Messages.Count, "the API history is untouched");
        }

        [Test]
        public void GetTrackAndListTracksActionsReturnTheirResultsInOrder()
        {
            var r = new FakeRunner().Step("", "get_track", null, "coconut_cove").Step("", "list_tracks").Step("done");
            var s = MakeCli(r); s.Send("look around"); Pump(s);
            Assert.AreEqual(3, r.specs.Count); string p3 = Stdin(r, 2);
            int iGet = p3.IndexOf("you asked for get_track", StringComparison.Ordinal), iList = p3.IndexOf("you asked for list_tracks", StringComparison.Ordinal);
            Assert.Greater(iGet, 0); Assert.Greater(iList, iGet, "in order");
            StringAssert.Contains("\"id\":\"coconut_cove\"", p3, "the fetched track JSON, in full"); StringAssert.Contains("\"kind\":\"built-in\"", p3, "the track list");
            Assert.IsTrue(s.transcript.Exists(l => l.role == "status" && l.text.StartsWith("Looked at ")));
        }

        [Test]
        public void MalformedActionsAreFedBackAsActionErrorsAndTheLoopContinues()
        {
            var r = new FakeRunner().Step("", "explode").Step("", "submit_track").Step("", "get_track").Step("Sorry about that.");
            var s = MakeCli(r); s.Send("do things"); Pump(s);
            Assert.AreEqual(4, r.specs.Count, "every bad action still counts as a step"); Assert.IsNull(s.draft); Assert.IsNull(s.LastError);
            StringAssert.Contains("Unknown action \"explode\"", Stdin(r, 1)); StringAssert.Contains("needs the complete track document", Stdin(r, 2)); StringAssert.Contains("No track with the id (missing)", Stdin(r, 3));
            StringAssert.Contains("(it failed)", Stdin(r, 3));
            Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text == "Sorry about that."));
        }

        [Test]
        public void SupersededAndEarlierTurnSubmissionsAreNotResent()
        {
            var r = new FakeRunner().Step("", "submit_track", BrokenLaps()).Step("", "submit_track", SampleTree()).Step("Done.").Step("Sure.");
            var s = MakeCli(r); s.Send("first"); Pump(s);
            StringAssert.Contains("The track you submitted (not accepted):", Stdin(r, 1)); StringAssert.Contains("NOT ACCEPTED", Stdin(r, 1)); StringAssert.Contains("\"laps\":9", Stdin(r, 1), "the latest rejected submission is resent so it can be fixed");
            StringAssert.Contains("(that submission was replaced by a later one)", Stdin(r, 2)); StringAssert.Contains("(the submitted track is now the current draft above)", Stdin(r, 2));
            StringAssert.DoesNotContain("\"laps\":9", Stdin(r, 2), "a superseded submission is not resent");
            s.Send("second, please change nothing"); Pump(s); string p = Stdin(r, 3);
            StringAssert.DoesNotContain("<action_results>", p); StringAssert.DoesNotContain("NOT ACCEPTED", p); StringAssert.DoesNotContain("ACCEPTED as the player's current draft", p); StringAssert.DoesNotContain("\"laps\":9", p);
            Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(p, "\"id\":\"sample_loop\"").Count, "the draft once, not its history");
            StringAssert.Contains("Its latest check report:", p); StringAssert.Contains("TRACK sample_loop", p);
            StringAssert.Contains("Player: first\nDesigner: Done.\nPlayer: second, please change nothing\n", p, "the conversation has player and designer lines only");
            StringAssert.DoesNotContain("Checking the track", p); StringAssert.DoesNotContain("Track accepted", p);
        }

        [Test]
        public void TheEightStepCapStopsTheLoopAndANewMessageStartsAFreshBudget()
        {
            var r = new FakeRunner(); for (int i = 0; i < 12; i++) r.Step("", "list_tracks");
            var s = MakeCli(r); s.Send("loop forever"); Pump(s);
            Assert.AreEqual(8, r.specs.Count); Assert.IsFalse(s.Busy); Assert.IsTrue(s.transcript.Exists(l => l.role == "status" && l.text.Contains("8 steps")));
            r.script.Clear(); r.Step("fine"); s.Send("continue"); Pump(s); Assert.AreEqual(9, r.specs.Count); StringAssert.DoesNotContain("<action_results>", Stdin(r, 8)); StringAssert.Contains("call 1 of at most 8", Stdin(r, 8));
        }

        [Test]
        public void EnvelopeParsingStructuredOutputFencedJsonAndErrors()
        {
            var ok = ClaudeCodeCli.ParseRun(Envelope(CliReply("hi", "list_tracks")));
            Assert.IsNull(ok.error); Assert.AreEqual("hi", ok.step.say); Assert.AreEqual("list_tracks", ok.step.action);
            var tr = ClaudeCodeCli.ParseRun(Envelope(CliReply("x", "submit_track", SampleTree()))); Assert.IsInstanceOf<Dictionary<string, object>>(tr.step.track);
            var gi = ClaudeCodeCli.ParseRun(Envelope(CliReply("x", "get_track", null, "coconut_cove"))); Assert.AreEqual("coconut_cove", gi.step.id);
            var fenced = ClaudeCodeCli.ParseRun(Envelope(null, false, "Here you go:\n```json\n{\"say\":\"from the text\",\"action\":\"none\"}\n```\n")); Assert.IsNull(fenced.error); Assert.AreEqual("from the text", fenced.step.say);
            var plain = ClaudeCodeCli.ParseRun(Envelope(null, false, "{\"say\":\"plain\"}")); Assert.AreEqual("plain", plain.step.say); Assert.AreEqual("none", plain.step.action, "a missing action means none");
            var bad = ClaudeCodeCli.ParseRun(Envelope(CliReply("x", "fly"))); Assert.AreEqual("fly", bad.step.badAction);
            var wrongType = ClaudeCodeCli.ParseRun(Envelope(new Dictionary<string, object> { { "say", 5 }, { "action", 7 } })); Assert.AreEqual("", wrongType.step.say); Assert.IsNotNull(wrongType.step.badAction);
            Assert.AreEqual(ClaudeCodeCli.Unreadable, ClaudeCodeCli.ParseRun(Envelope(null, false, "I could not make JSON, sorry")).error);
            Assert.AreEqual(ClaudeCodeCli.Unreadable, ClaudeCodeCli.ParseRun(new ProcessResult { stdout = "not json at all" }).error);
            // is_error and exit codes
            StringAssert.Contains("reported an error", ClaudeCodeCli.ParseRun(Envelope(null, true, "Something odd happened")).error); StringAssert.Contains("Something odd happened", ClaudeCodeCli.ParseRun(Envelope(null, true, "Something odd happened")).error);
            Assert.AreEqual(ClaudeCodeCli.NotSignedIn, ClaudeCodeCli.ParseRun(Envelope(null, true, "Invalid API key - Please run /login")).error);
            Assert.AreEqual(ClaudeCodeCli.UsageLimit, ClaudeCodeCli.ParseRun(Envelope(null, true, "Claude usage limit reached. Your limit will reset at 5pm.")).error);
            Assert.IsNull(ClaudeCodeCli.ParseRun(Envelope(CliReply("x", "none"), false, "5-hour limit reached")).error, "a normal answer is not an error even when its text mentions limits");
            var nonZero = Envelope(CliReply("x", "none")); nonZero.exitCode = 1; Assert.IsNotNull(ClaudeCodeCli.ParseRun(nonZero).error, "exit code 1 is an error even with an envelope");
            var empty = ClaudeCodeCli.ParseRun(new ProcessResult { exitCode = 1 }); StringAssert.Contains("exited with code 1 and printed nothing", empty.error);
            StringAssert.Contains("failed (exit 2)", ClaudeCodeCli.ParseRun(new ProcessResult { exitCode = 2, stderr = "boom: something broke" }).error); StringAssert.Contains("something broke", ClaudeCodeCli.ParseRun(new ProcessResult { exitCode = 2, stderr = "boom: something broke" }).error);
            Assert.AreEqual(ClaudeCodeCli.NotSignedIn, ClaudeCodeCli.ParseRun(new ProcessResult { exitCode = 1, stdout = "Not logged in - run claude to sign in" }).error);
            Assert.AreEqual(ClaudeCodeCli.NotSignedIn, ClaudeCodeCli.ParseRun(new ProcessResult { exitCode = 1, stderr = "Error: Please run claude and /login" }).error);
            Assert.AreEqual(ClaudeCodeCli.UsageLimit, ClaudeCodeCli.ParseRun(new ProcessResult { exitCode = 1, stderr = "rate_limit_error: slow down" }).error);
            Assert.AreEqual(ClaudeCodeCli.TimedOut, ClaudeCodeCli.ParseRun(new ProcessResult { timedOut = true, exitCode = -1 }).error);
            StringAssert.Contains("Cannot run Claude Code", ClaudeCodeCli.ParseRun(new ProcessResult { startError = "The system cannot find the file specified", exitCode = -1 }).error);
        }

        [Test]
        public void ErrorsShowInTheChatAndRetryAsksAgainWithTheSameConversation()
        {
            var r = new FakeRunner().Raw(new ProcessResult { timedOut = true, exitCode = -1 }).Raw(new ProcessResult { exitCode = 1, stderr = "Not logged in" }).Step("Back again.");
            var s = MakeCli(r); s.Send("hello"); Pump(s);
            Assert.AreEqual(ClaudeCodeCli.TimedOut, s.LastError); Assert.AreEqual("error", s.transcript[s.transcript.Count - 1].role); Assert.IsTrue(s.CanRetry);
            Assert.IsTrue(s.Retry()); Pump(s); Assert.AreEqual(ClaudeCodeCli.NotSignedIn, s.LastError); Assert.IsTrue(s.CanRetry);
            Assert.IsTrue(s.Retry()); Pump(s); Assert.IsNull(s.LastError); Assert.IsFalse(s.CanRetry);
            Assert.AreEqual(3, r.specs.Count); StringAssert.Contains("Player: hello\n", Stdin(r, 2)); Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text == "Back again."));
            // a new message after a failure simply continues
            var r2 = new FakeRunner().Raw(new ProcessResult { exitCode = 1 }).Step("ok"); var s2 = MakeCli(r2); s2.Send("one"); Pump(s2); s2.Send("two"); Pump(s2);
            StringAssert.Contains("Player: one\nPlayer: two\n", Stdin(r2, 1));
        }

        [Test]
        public void ClaudeCodeMissingIsReportedWithoutStartingAnything()
        {
            var r = new FakeRunner(); var s = MakeCli(r, () => null); Assert.IsTrue(s.Send("hi")); Assert.IsFalse(s.Busy);
            Assert.AreEqual(0, r.specs.Count); Assert.AreEqual(ClaudeCodeCli.NotInstalled, s.LastError); StringAssert.Contains("claude.com/claude-code", s.LastError);
        }

        [Test]
        public void CancelKillsTheProcessAndALateResultIsIgnoredAndResetKillsToo()
        {
            var r = new FakeRunner().Hang(); var s = MakeCli(r); s.Send("x"); Assert.IsTrue(s.Busy); Assert.AreEqual("Thinking...", s.StatusText);
            string promptFile = r.specs[0].args[r.specs[0].args.IndexOf("--system-prompt-file") + 1]; Assert.IsTrue(File.Exists(promptFile));
            s.Cancel(); Assert.IsFalse(s.Busy); Assert.AreEqual(1, r.handles[0].kills); Assert.IsTrue(s.transcript.Exists(l => l.role == "status" && l.text == "Cancelled.")); Assert.IsFalse(File.Exists(promptFile), "the temp file is gone");
            s.Update(0.1f); Assert.IsFalse(s.transcript.Exists(l => l.role == "error" || l.role == "assistant"));
            r.Hang(); s.Send("again"); Assert.IsTrue(s.Busy); s.Reset(); Assert.IsFalse(s.Busy); Assert.AreEqual(1, r.handles[1].kills);
        }

        [Test]
        public void CancelBetweenTheActionAndItsResultStopsTheLoop()
        {
            var r = new FakeRunner().Step("", "list_tracks").Hang(); var s = MakeCli(r); s.Send("x");
            s.Update(0.1f); Assert.IsTrue(s.Busy); StringAssert.Contains("track", s.transcript[s.transcript.Count - 1].text); Assert.AreEqual("Working on the track...", s.StatusText);
            s.Cancel(); Assert.IsFalse(s.Busy); s.Update(0.1f); s.Update(0.1f); Assert.AreEqual(1, r.specs.Count, "no further call after the cancel");
        }

        [Test]
        public void ARunningProcessReportsItsElapsedTime()
        {
            var r = new FakeRunner().Hang(); var s = MakeCli(r); s.Send("x"); s.Update(30f); StringAssert.Contains("30 s", s.StatusText); s.Cancel();
        }

        [Test]
        public void SwitchingBackToTheApiTellsItAboutTheDraft()
        {
            var r = new FakeRunner().Step("", "submit_track", SampleTree()).Step("Done."); var s = MakeCli(r); s.Send("loop"); Pump(s); Assert.IsNotNull(s.draft);
            var t = new FakeTransport().Ok("end_turn", Text("ok")); s.transport = t; s.keyProvider = () => Key; s.SetBackend(DesignerBackend.Api); Assert.AreEqual(DesignerBackend.Api, s.Backend);
            s.Send("longer"); Pump(s); string first = (string)D(L(D(Msgs(t.bodies[0])[0])["content"])[0])["text"];
            StringAssert.StartsWith("<track_context>", first); StringAssert.Contains("\"id\":\"sample_loop\"", first); StringAssert.EndsWith("longer", first); Assert.AreEqual(2, r.specs.Count, "the CLI was not used for the API message");
        }

        [Test]
        public void TheApiBackendStaysTheDefaultAndNeedsNoProcess()
        {
            var s = new DesignerSession(); Assert.AreEqual(DesignerBackend.Api, s.Backend); Assert.IsNull(s.cli);
            var t = new FakeTransport().Ok("end_turn", Text("hi")); var a = Make(t); a.Send("x"); Pump(a); Assert.AreEqual(1, t.bodies.Count); Assert.IsNull(a.cli);
        }

        // ------------------------------------------------------------------ finding the CLI
        static string TempDirFor(string what) { string d = Path.GetFullPath(Path.Combine(Application.temporaryCachePath, what + "-" + Guid.NewGuid().ToString("N"))); Directory.CreateDirectory(d); return d; }

        [Test]
        public void ACmdShimIsResolvedToTheRealExeAndAnExeStaysAsItIs()
        {
            string dir = TempDirFor("shim");
            try
            {
                string exeDir = Path.Combine(dir, "node_modules\\@anthropic-ai\\claude-code\\bin"); Directory.CreateDirectory(exeDir); string exe = Path.Combine(exeDir, "claude.exe"); File.WriteAllText(exe, "MZ");
                string shim = Path.Combine(dir, "claude.cmd");
                File.WriteAllText(shim, "@ECHO off\r\nGOTO start\r\n:find_dp0\r\nSET dp0=%~dp0\r\nEXIT /b\r\n:start\r\nSETLOCAL\r\nCALL :find_dp0\r\n\"%dp0%\\node_modules\\@anthropic-ai\\claude-code\\bin\\claude.exe\"   %*\r\n");
                var l = ClaudeCodeCli.Resolve(shim); Assert.AreEqual(exe, l.file); Assert.AreEqual(0, l.prefix.Count);
                var direct = ClaudeCodeCli.Resolve(exe); Assert.AreEqual(exe, direct.file);
                string local = Path.Combine(dir, "claude.exe"); File.WriteAllText(local, "MZ"); Assert.AreEqual(local, ClaudeCodeCli.Resolve(local).file);
                // an older npm shim that runs a script with node
                string nodeDir = TempDirFor("nodeshim"); File.WriteAllText(Path.Combine(nodeDir, "node.exe"), "MZ"); string cli = Path.Combine(nodeDir, "node_modules\\@anthropic-ai\\claude-code\\cli.js"); Directory.CreateDirectory(Path.GetDirectoryName(cli)); File.WriteAllText(cli, "//");
                string nshim = Path.Combine(nodeDir, "claude.cmd"); File.WriteAllText(nshim, "@ECHO off\r\n\"%_prog%\"  \"%dp0%\\node_modules\\@anthropic-ai\\claude-code\\cli.js\" %*\r\n");
                var nl = ClaudeCodeCli.Resolve(nshim); Assert.AreEqual(Path.Combine(nodeDir, "node.exe"), nl.file); CollectionAssert.AreEqual(new[] { cli }, nl.prefix);
                Directory.Delete(nodeDir, true);
                // a shim nobody can understand is started through cmd.exe
                string odd = TempDirFor("odd"); string oshim = Path.Combine(odd, "claude.cmd"); File.WriteAllText(oshim, "@echo hi\r\n");
                var ol = ClaudeCodeCli.Resolve(oshim); Assert.AreEqual(oshim, ol.file); var spec = new ProcessSpec { file = ol.file }; spec.args.Add("-p"); string f, a; ClaudeCodeCli.BuildCommandLine(spec, out f, out a);
                if (Path.DirectorySeparatorChar == '\\') { StringAssert.EndsWith("cmd.exe", f.ToLowerInvariant()); StringAssert.Contains("claude.cmd", a); }
                Directory.Delete(odd, true); Assert.IsNull(ClaudeCodeCli.Resolve(null));
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { /* ignore */ } }
        }

        [Test]
        public void FindCliSearchesPathWithPathextThenTheNpmAndLocalBinFolders()
        {
            if (Path.DirectorySeparatorChar != '\\') Assert.Ignore("Windows search rules");
            string root = TempDirFor("find"); var oldEnv = ClaudeCodeCli.EnvGet; var oldOv = ClaudeCodeCli.CliPathOverride;
            try
            {
                string onPath = Path.Combine(root, "path"), appdata = Path.Combine(root, "appdata"), profile = Path.Combine(root, "profile"); Directory.CreateDirectory(onPath); Directory.CreateDirectory(Path.Combine(appdata, "npm")); Directory.CreateDirectory(Path.Combine(profile, ".local\\bin"));
                var env = new Dictionary<string, string> { { "PATH", onPath + ";C:\\nope" }, { "PATHEXT", ".COM;.EXE;.BAT;.CMD" }, { "APPDATA", appdata }, { "USERPROFILE", profile } };
                ClaudeCodeCli.EnvGet = k => env.ContainsKey(k) ? env[k] : null; ClaudeCodeCli.CliPathOverride = null;
                Assert.IsNull(ClaudeCodeCli.FindCli());
                string local = Path.Combine(profile, ".local\\bin\\claude.exe"); File.WriteAllText(local, "MZ"); Assert.AreEqual(local, ClaudeCodeCli.FindCli(), "~/.local/bin");
                string npm = Path.Combine(appdata, "npm\\claude.cmd"); File.WriteAllText(npm, "x"); File.WriteAllText(Path.Combine(appdata, "npm\\claude"), "#!/bin/sh"); Assert.AreEqual(npm, ClaudeCodeCli.FindCli(), "%APPDATA%\\npm before ~/.local/bin; the extensionless sh shim is skipped");
                string onp = Path.Combine(onPath, "claude.cmd"); File.WriteAllText(onp, "x"); Assert.AreEqual(onp, ClaudeCodeCli.FindCli(), "PATH first");
                string exe = Path.Combine(onPath, "claude.exe"); File.WriteAllText(exe, "MZ"); Assert.AreEqual(exe, ClaudeCodeCli.FindCli(), ".exe before .cmd in the same folder");
                env["PATHEXT"] = ".CMD"; Assert.AreEqual(onp, ClaudeCodeCli.FindCli(), "PATHEXT decides");
                ClaudeCodeCli.CliPathOverride = Path.Combine(root, "missing.exe"); Assert.IsNull(ClaudeCodeCli.FindCli()); ClaudeCodeCli.CliPathOverride = local; Assert.AreEqual(local, ClaudeCodeCli.FindCli(), "the override wins");
            }
            finally { ClaudeCodeCli.EnvGet = oldEnv; ClaudeCodeCli.CliPathOverride = oldOv; try { Directory.Delete(root, true); } catch (Exception) { /* ignore */ } }
        }

        // ------------------------------------------------------------------ the choice of brain
        [Test]
        public void TheBackendChoiceIsStoredNextToTheKeyFileAndTheDefaultRuleHolds()
        {
            string dir = TempDirFor("backend"); var oldKey = DesignerKey.PathOverride; var oldB = DesignerBackend.PathOverride;
            try
            {
                DesignerKey.PathOverride = Path.Combine(dir, "designer-key.txt"); DesignerBackend.PathOverride = null;
                Assert.AreEqual(Path.Combine(dir, "designer-backend.txt"), DesignerBackend.FilePath, "next to designer-key.txt");
                Assert.IsNull(DesignerBackend.Stored); Assert.IsFalse(DesignerBackend.Set("bogus")); Assert.IsFalse(File.Exists(DesignerBackend.FilePath));
                Assert.IsTrue(DesignerBackend.Set(DesignerBackend.ClaudeCode)); Assert.AreEqual("claude_code", DesignerBackend.Stored); Assert.AreEqual("claude_code", File.ReadAllText(DesignerBackend.FilePath));
                Assert.IsTrue(DesignerBackend.Set(DesignerBackend.Api)); Assert.AreEqual("api", DesignerBackend.Stored);
                File.WriteAllText(DesignerBackend.FilePath, "garbage"); Assert.IsNull(DesignerBackend.Stored, "an unknown value is ignored");
                DesignerBackend.Set(DesignerBackend.Api); DesignerBackend.Clear(); Assert.IsNull(DesignerBackend.Stored); Assert.IsFalse(File.Exists(DesignerBackend.FilePath));
                Assert.AreEqual("claude_code", DesignerBackend.Default(true, true, true), "signed-in Claude Code beats a key");
                Assert.AreEqual("claude_code", DesignerBackend.Default(true, true, false));
                Assert.AreEqual("api", DesignerBackend.Default(true, false, true)); Assert.AreEqual("api", DesignerBackend.Default(false, true, true), "no processes: the key");
                Assert.IsNull(DesignerBackend.Default(true, false, false), "nothing usable: show the panel"); Assert.IsNull(DesignerBackend.Default(false, true, false));
                Assert.IsFalse(File.Exists(Path.Combine(dir, "save.json")), "never in the save file");
            }
            finally { DesignerKey.PathOverride = oldKey; DesignerBackend.PathOverride = oldB; try { Directory.Delete(dir, true); } catch (Exception) { /* ignore */ } }
        }

        // ------------------------------------------------------------------ signing in through the CLI
        [Test]
        public void AuthStatusIsReadFromTheCliJson()
        {
            Func<string, int, string, AuthInfo> p = (o, code, err) => ClaudeCodeAuth.ParseStatus(new ProcessResult { stdout = o, exitCode = code, stderr = err });
            var si = p("{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"subscriptionType\":\"max\",\"email\":\"someone@example.com\"}", 0, ""); Assert.AreEqual(CliState.SignedIn, si.state); Assert.AreEqual("Claude Max", si.plan);
            Assert.IsNull(si.detail, "the account's email is never shown");
            Assert.AreEqual(CliState.SignedIn, p("{\"loggedIn\":true,\"authMethod\":\"oauth_token\"}", 0, "").state); Assert.IsNull(p("{\"loggedIn\":true}", 0, "").plan);
            Assert.AreEqual(CliState.SignedOut, p("{\"loggedIn\":false}", 1, "").state);
            var api = p("{\"loggedIn\":true,\"authMethod\":\"console\"}", 0, ""); Assert.AreEqual(CliState.SignedOut, api.state); StringAssert.Contains("API account", api.detail);
            Assert.AreEqual(CliState.SignedOut, p("Not logged in. Run claude auth login", 1, "").state); Assert.AreEqual(CliState.Error, p("", 1, "").state); Assert.AreEqual(CliState.Error, p("<html>", 0, "").state);
            Assert.AreEqual(CliState.Error, ClaudeCodeAuth.ParseStatus(new ProcessResult { timedOut = true }).state); Assert.AreEqual(CliState.Error, ClaudeCodeAuth.ParseStatus(new ProcessResult { startError = "no file" }).state);
            Assert.AreEqual("Claude Pro", ClaudeCodeAuth.PlanName("pro")); Assert.IsNull(ClaudeCodeAuth.PlanName(""));
        }

        sealed class AuthRunner : IProcessRunner
        {
            public readonly List<ProcessSpec> specs = new List<ProcessSpec>(); public readonly List<FakeHandle> logins = new List<FakeHandle>(); public string statusJson = "{\"loggedIn\":false}"; public int statusCalls;
            public IProcessHandle Start(ProcessSpec s)
            {
                specs.Add(s);
                if (s.args.Contains("login")) { var h = new FakeHandle { StdoutSoFar = "Opening browser to sign in...\nIf it does not open, visit https://claude.ai/oauth/authorize?code=true&client_id=x\n" }; logins.Add(h); return h; }
                statusCalls++; return new FakeHandle { Done = true, Result = new ProcessResult { stdout = statusJson }, StdoutSoFar = statusJson };
            }
        }

        [Test]
        public void SigningInOpensTheBrowserThroughTheCliPollsStatusAndStopsWhenSignedIn()
        {
            var r = new AuthRunner(); var a = new ClaudeCodeAuth { runner = r, locate = FakeLauncher };
            a.Refresh(); a.Update(0.1f); Assert.AreEqual(CliState.SignedOut, a.State); Assert.IsTrue(a.Checked);
            a.StartLogin(); Assert.IsTrue(a.LoggingIn); var login = r.specs[r.specs.Count - 1];
            CollectionAssert.AreEqual(new[] { "auth", "login", "--claudeai" }, login.args); Assert.IsTrue(login.keepStdinOpen, "stdin stays open while the browser flow runs"); CollectionAssert.Contains(login.stripEnv, "ANTHROPIC_API_KEY");
            a.Update(0.1f); StringAssert.StartsWith("https://claude.ai/oauth/authorize", a.LoginUrl);
            int before = r.statusCalls; a.Update(1.0f); Assert.AreEqual(before, r.statusCalls, "not polling yet"); a.Update(1.5f); Assert.AreEqual(before + 1, r.statusCalls, "polls every 2 s"); a.Update(0.1f); Assert.IsTrue(a.LoggingIn, "still signed out");
            r.statusJson = "{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"subscriptionType\":\"max\"}";
            a.Update(2.1f); a.Update(0.1f); Assert.AreEqual(CliState.SignedIn, a.State); Assert.AreEqual("Claude Max", a.Plan); Assert.IsFalse(a.LoggingIn); Assert.AreEqual(1, r.logins[0].kills, "the login process is stopped once signed in");
            foreach (var s in r.specs) { CollectionAssert.DoesNotContain(s.args, "logout"); Assert.IsFalse(s.args.Contains("setup-token")); }
            CollectionAssert.AreEqual(new[] { "auth", "status", "--json" }, r.specs[0].args);
        }

        [Test]
        public void CancellingTheSignInKillsTheLoginAndALoginThatEndsWithoutSigningInSaysSo()
        {
            var r = new AuthRunner(); var a = new ClaudeCodeAuth { runner = r, locate = FakeLauncher }; a.StartLogin(); a.CancelLogin();
            Assert.IsFalse(a.LoggingIn); Assert.AreEqual(1, r.logins[0].kills);
            var r2 = new AuthRunner(); var b = new ClaudeCodeAuth { runner = r2, locate = FakeLauncher }; b.StartLogin(); r2.logins[0].Done = true; r2.logins[0].Result = new ProcessResult { exitCode = 1 };
            b.Update(0.1f); b.Update(0.1f); b.Update(0.1f); Assert.IsFalse(b.LoggingIn); Assert.AreEqual(CliState.SignedOut, b.State); StringAssert.Contains("did not finish", b.Detail);
            var none = new ClaudeCodeAuth { runner = r2, locate = () => null }; none.Refresh(); Assert.AreEqual(CliState.NotInstalled, none.State); none.StartLogin(); Assert.IsFalse(none.LoggingIn);
        }
    }
}
