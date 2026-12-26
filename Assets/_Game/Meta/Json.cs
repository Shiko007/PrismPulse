using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PrismPulse.Meta
{
    /// <summary>
    /// The small part of JSON that saves need: Dictionary, List, string, double, bool and null.
    /// Read throws FormatException for anything damaged or cut off.
    /// </summary>
    internal static class Json
    {
        private const int MaxDepth = 32;

        public static object Get(Dictionary<string, object> map, string key) => map.TryGetValue(key, out object v) ? v : null;
        public static double Number(Dictionary<string, object> map, string key, double fallback) => Get(map, key) is double d ? d : fallback;
        public static bool Bool(Dictionary<string, object> map, string key, bool fallback) => Get(map, key) is bool b ? b : fallback;
        public static int Int(Dictionary<string, object> map, string key, int fallback) => ToInt(Get(map, key), fallback);
        public static int Int(List<object> list, int index) => index < list.Count ? ToInt(list[index], 0) : 0;
        private static int ToInt(object v, int fallback) => v is double d && d >= -1e9 && d <= 1e9 ? (int)d : fallback;

        public static string Write(object value) { var sb = new StringBuilder(4096); Write(sb, value); return sb.ToString(); }

        private static void Write(StringBuilder sb, object value)
        {
            switch (value)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case double d: sb.Append(Math.Round(d, 6).ToString("R", CultureInfo.InvariantCulture)); break;
                case string s: WriteString(sb, s); break;
                case List<object> list:
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(','); Write(sb, list[i]); }
                    sb.Append(']');
                    break;
                case Dictionary<string, object> map:
                    sb.Append('{');
                    bool first = true;
                    foreach (var pair in map)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, pair.Key);
                        sb.Append(':');
                        Write(sb, pair.Value);
                    }
                    sb.Append('}');
                    break;
                default: throw new ArgumentException("Unsupported type " + value.GetType());
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            sb.Append('"');
        }

        public static object Read(string text)
        {
            int i = 0;
            object value = Value(text, ref i, 0);
            Skip(text, ref i);
            if (i != text.Length) throw Bad(i);
            return value;
        }

        private static FormatException Bad(int at) => new FormatException("Damaged data at " + at);
        private static void Skip(string t, ref int i) { while (i < t.Length && (t[i] == ' ' || t[i] == '\n' || t[i] == '\r' || t[i] == '\t')) i++; }

        private static bool Take(string t, ref int i, char c)
        {
            Skip(t, ref i);
            if (i >= t.Length || t[i] != c) return false;
            i++;
            return true;
        }

        private static bool Word(string t, ref int i, string word)
        {
            if (string.CompareOrdinal(t, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static object Value(string t, ref int i, int depth)
        {
            if (depth > MaxDepth) throw Bad(i);
            Skip(t, ref i);
            if (i >= t.Length) throw Bad(i);
            if (t[i] == '"') return String(t, ref i);
            if (Take(t, ref i, '{'))
            {
                var map = new Dictionary<string, object>();
                if (Take(t, ref i, '}')) return map;
                do
                {
                    Skip(t, ref i);
                    string key = String(t, ref i);
                    if (!Take(t, ref i, ':')) throw Bad(i);
                    map[key] = Value(t, ref i, depth + 1);
                } while (Take(t, ref i, ','));
                if (!Take(t, ref i, '}')) throw Bad(i);
                return map;
            }
            if (Take(t, ref i, '['))
            {
                var list = new List<object>();
                if (Take(t, ref i, ']')) return list;
                do list.Add(Value(t, ref i, depth + 1)); while (Take(t, ref i, ','));
                if (!Take(t, ref i, ']')) throw Bad(i);
                return list;
            }
            if (Word(t, ref i, "true")) return true;
            if (Word(t, ref i, "false")) return false;
            if (Word(t, ref i, "null")) return null;
            int start = i;
            while (i < t.Length && "+-.0123456789eE".IndexOf(t[i]) >= 0) i++;
            if (i > start && double.TryParse(t.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            throw Bad(start);
        }

        private static string String(string t, ref int i)
        {
            if (i >= t.Length || t[i] != '"') throw Bad(i);
            var sb = new StringBuilder();
            for (i++; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '"') { i++; return sb.ToString(); }
                if (c != '\\') { sb.Append(c); continue; }
                if (++i >= t.Length) break;
                switch (t[i])
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 >= t.Length || !ushort.TryParse(t.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort u)) throw Bad(i);
                        sb.Append((char)u);
                        i += 4;
                        break;
                    default: sb.Append(t[i]); break;
                }
            }
            throw Bad(i);
        }
    }
}
