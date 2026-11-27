// Minimal JSON reader / writer (no Newtonsoft in this project; JsonUtility cannot do dictionaries or loosely typed trees).
//
//   object v = MiniJson.Parse(text);     -> Dictionary<string,object> (insertion order kept), List<object>, double, string, bool, null
//   string s = MiniJson.Serialize(v, pretty: false);
//
// Parse is strict RFC 8259 (like JSON.parse): no comments, no trailing commas, no leading zeros, no raw control characters in strings.
// It throws FormatException on any bad input (including trailing garbage and nesting deeper than MaxDepth) and never recurses deeper than
// MaxDepth, so hostile files cannot overflow the stack. Linear time: a 100 KB string parses in well under a millisecond-scale budget.
// Duplicate object keys: the last one wins (as in JS). Numbers beyond double range become +-Infinity.
//
// Serialize accepts null, bool, string, all integer types, float, double, decimal, any IDictionary (keys written via ToString), and any
// non-string IEnumerable (arrays, List<T>). Doubles are written in invariant-culture round-trip form, integral values without ".0",
// NaN / Infinity as null. Floats are first converted with FromFloat so 93.38333f is written as 93.38333 (not 93.3833312988).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DriftwoodGP
{
    public static class MiniJson
    {
        public const int MaxDepth = 64;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly object True = true, False = false;

        // ------------------------------------------------------------------ parse
        public static object Parse(string json)
        {
            if (json == null) throw new FormatException("json is null");
            var p = new Parser(json);
            p.SkipWs();
            object v = p.Value(0);
            p.SkipWs();
            if (p.i != json.Length) throw p.Error("unexpected trailing characters");
            return v;
        }

        sealed class Parser
        {
            readonly string s; readonly int n; public int i;
            public Parser(string text) { s = text; n = text.Length; }

            public FormatException Error(string msg) { return new FormatException("JSON: " + msg + " at position " + i); }

            public void SkipWs()
            {
                while (i < n) { char c = s[i]; if (c == ' ' || c == '\n' || c == '\r' || c == '\t') i++; else break; }
            }

            public object Value(int depth)
            {
                if (i >= n) throw Error("unexpected end of input");
                char c = s[i];
                switch (c)
                {
                    case '{': return Obj(depth + 1);
                    case '[': return Arr(depth + 1);
                    case '"': return Str();
                    case 't': Lit("true"); return True;
                    case 'f': Lit("false"); return False;
                    case 'n': Lit("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return Num();
                        throw Error("unexpected character '" + c + "'");
                }
            }

            void Lit(string word)
            {
                if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw Error("invalid literal");
                i += word.Length;
            }

            Dictionary<string, object> Obj(int depth)
            {
                if (depth > MaxDepth) throw Error("nesting too deep");
                i++;   // {
                var d = new Dictionary<string, object>();
                SkipWs();
                if (i < n && s[i] == '}') { i++; return d; }
                while (true)
                {
                    SkipWs();
                    if (i >= n || s[i] != '"') throw Error("expected string key");
                    string key = Str();
                    SkipWs();
                    if (i >= n || s[i] != ':') throw Error("expected ':'");
                    i++;
                    SkipWs();
                    d[key] = Value(depth);
                    SkipWs();
                    if (i >= n) throw Error("unterminated object");
                    char c = s[i++];
                    if (c == ',') continue;
                    if (c == '}') return d;
                    i--; throw Error("expected ',' or '}'");
                }
            }

            List<object> Arr(int depth)
            {
                if (depth > MaxDepth) throw Error("nesting too deep");
                i++;   // [
                var l = new List<object>();
                SkipWs();
                if (i < n && s[i] == ']') { i++; return l; }
                while (true)
                {
                    SkipWs();
                    l.Add(Value(depth));
                    SkipWs();
                    if (i >= n) throw Error("unterminated array");
                    char c = s[i++];
                    if (c == ',') continue;
                    if (c == ']') return l;
                    i--; throw Error("expected ',' or ']'");
                }
            }

            string Str()
            {
                i++;   // opening quote
                StringBuilder sb = null; int run = i;
                while (true)
                {
                    if (i >= n) throw Error("unterminated string");
                    char c = s[i];
                    if (c == '"')
                    {
                        string r;
                        if (sb == null) r = s.Substring(run, i - run);
                        else { sb.Append(s, run, i - run); r = sb.ToString(); }
                        i++;
                        return r;
                    }
                    if (c < 0x20) throw Error("control character in string");
                    if (c == '\\')
                    {
                        if (sb == null) sb = new StringBuilder(Math.Min(n - run, 256));
                        sb.Append(s, run, i - run);
                        i++;
                        if (i >= n) throw Error("unterminated escape");
                        char e = s[i++];
                        switch (e)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u': sb.Append(Hex4()); break;
                            default: i--; throw Error("invalid escape");
                        }
                        run = i;
                        continue;
                    }
                    i++;
                }
            }

            char Hex4()
            {
                if (i + 4 > n) throw Error("truncated \\u escape");
                int v = 0;
                for (int k = 0; k < 4; k++)
                {
                    char h = s[i + k]; int d;
                    if (h >= '0' && h <= '9') d = h - '0';
                    else if (h >= 'a' && h <= 'f') d = h - 'a' + 10;
                    else if (h >= 'A' && h <= 'F') d = h - 'A' + 10;
                    else throw Error("invalid \\u escape");
                    v = v * 16 + d;
                }
                i += 4;
                return (char)v;
            }

            object Num()
            {
                int start = i; bool neg = false, simple = true;
                if (s[i] == '-') { neg = true; i++; }
                if (i >= n) throw Error("invalid number");
                if (s[i] == '0') i++;
                else if (s[i] >= '1' && s[i] <= '9') { while (i < n && s[i] >= '0' && s[i] <= '9') i++; }
                else throw Error("invalid number");
                if (i < n && s[i] == '.')
                {
                    simple = false; i++;
                    int f = i; while (i < n && s[i] >= '0' && s[i] <= '9') i++;
                    if (i == f) throw Error("invalid number");
                }
                if (i < n && (s[i] == 'e' || s[i] == 'E'))
                {
                    simple = false; i++;
                    if (i < n && (s[i] == '+' || s[i] == '-')) i++;
                    int f = i; while (i < n && s[i] >= '0' && s[i] <= '9') i++;
                    if (i == f) throw Error("invalid number");
                }
                int len = i - start;
                if (simple && len <= 15)   // fast path: plain integer that a double represents exactly
                {
                    long acc = 0;
                    for (int k = neg ? start + 1 : start; k < i; k++) acc = acc * 10 + (s[k] - '0');
                    return (double)(neg ? -acc : acc);
                }
                string text = s.Substring(start, len);
                try { return double.Parse(text, NumberStyles.Float, Inv); }
                catch (OverflowException) { return neg ? double.NegativeInfinity : double.PositiveInfinity; }
                catch (FormatException) { i = start; throw Error("invalid number"); }
            }
        }

        // ------------------------------------------------------------------ serialize
        /// <summary>float -> double through the shortest decimal text that round-trips the float (93.38333f -> 93.38333).</summary>
        public static double FromFloat(float f)
        {
            if (float.IsNaN(f) || float.IsInfinity(f)) return double.NaN;
            double d = double.Parse(f.ToString("R", Inv), NumberStyles.Float, Inv);
            if ((float)d != f) d = double.Parse(f.ToString("G9", Inv), NumberStyles.Float, Inv);
            return d;
        }

        public static string Serialize(object value, bool pretty = false)
        {
            var sb = new StringBuilder(pretty ? 1024 : 256);
            Write(sb, value, pretty, 0);
            return sb.ToString();
        }

        static void Indent(StringBuilder sb, int depth) { sb.Append('\n'); sb.Append(' ', depth * 2); }

        static void Write(StringBuilder sb, object v, bool pretty, int depth)
        {
            if (depth > 100) throw new InvalidOperationException("JSON: structure too deep (cyclic?)");
            if (v == null) { sb.Append("null"); return; }
            string str = v as string;
            if (str != null) { WriteString(sb, str); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is double) { WriteDouble(sb, (double)v); return; }
            if (v is float) { WriteDouble(sb, FromFloat((float)v)); return; }
            if (v is int) { sb.Append(((int)v).ToString(Inv)); return; }
            if (v is long) { sb.Append(((long)v).ToString(Inv)); return; }
            if (v is short || v is byte || v is sbyte || v is ushort || v is uint || v is ulong || v is decimal) { sb.Append(Convert.ToString(v, Inv)); return; }
            var dict = v as IDictionary;
            if (dict != null)
            {
                if (dict.Count == 0) { sb.Append("{}"); return; }
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry e in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    if (pretty) Indent(sb, depth + 1);
                    WriteString(sb, Convert.ToString(e.Key, Inv) ?? "");
                    sb.Append(pretty ? ": " : ":");
                    Write(sb, e.Value, pretty, depth + 1);
                }
                if (pretty) Indent(sb, depth);
                sb.Append('}');
                return;
            }
            var list = v as IEnumerable;
            if (list != null)
            {
                bool first = true;
                sb.Append('[');
                foreach (object item in list)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    if (pretty) Indent(sb, depth + 1);
                    Write(sb, item, pretty, depth + 1);
                }
                if (pretty && !first) Indent(sb, depth);
                sb.Append(']');
                return;
            }
            throw new ArgumentException("JSON: cannot serialize " + v.GetType().FullName);
        }

        static void WriteDouble(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15) { sb.Append(((long)d).ToString(Inv)); return; }
            string r = d.ToString("R", Inv);
            if (double.Parse(r, NumberStyles.Float, Inv) != d) r = d.ToString("G17", Inv);   // some runtimes' "R" is not always exact
            sb.Append(r);
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            int run = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; string esc = null;
                if (c == '"') esc = "\\\"";
                else if (c == '\\') esc = "\\\\";
                else if (c < 0x20)
                {
                    switch (c)
                    {
                        case '\b': esc = "\\b"; break;
                        case '\f': esc = "\\f"; break;
                        case '\n': esc = "\\n"; break;
                        case '\r': esc = "\\r"; break;
                        case '\t': esc = "\\t"; break;
                        default: esc = "\\u" + ((int)c).ToString("x4", Inv); break;
                    }
                }
                if (esc == null) continue;
                sb.Append(s, run, i - run); sb.Append(esc); run = i + 1;
            }
            sb.Append(s, run, s.Length - run);
            sb.Append('"');
        }
    }
}
