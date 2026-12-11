using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RogueDemonMacros.Performance
{
    /// <summary>
    /// Reads and writes a FLAT JSON object ({"Name": value, ...}), the format of
    /// ClientAppSettings.json. Every value is kept as its exact JSON token ("\"True\"",
    /// "true", "5", ...) so imported flags round-trip without any change, and key order is kept.
    /// </summary>
    public static class FlatJson
    {
        public sealed class Entry
        {
            public string Key;
            public string Raw;   // the value exactly as a JSON token
            public Entry(string k, string r) { Key = k; Raw = r; }
        }

        public static List<Entry> Parse(string text)
        {
            var list = new List<Entry>();
            int i = 0;
            text = text ?? "";
            if (text.Length > 0 && text[0] == '﻿') i = 1;
            Skip(text, ref i);
            if (i >= text.Length) throw new FormatException("The file is empty.");
            if (text[i] != '{') throw new FormatException("It is not a JSON object (it should start with { ).");
            i++;
            Skip(text, ref i);
            if (i < text.Length && text[i] == '}') { i++; End(text, i); return list; }
            while (true)
            {
                Skip(text, ref i);
                if (i >= text.Length || text[i] != '"') throw Err(text, i, "expected a flag name in quotes");
                string key = ReadString(text, ref i);
                Skip(text, ref i);
                if (i >= text.Length || text[i] != ':') throw Err(text, i, "expected ':'");
                i++;
                Skip(text, ref i);
                string raw = ReadValueToken(text, ref i);
                int dup = list.FindIndex(e => e.Key == key);
                if (dup >= 0) list[dup].Raw = raw;      // JSON rule: last one wins (same as Roblox)
                else list.Add(new Entry(key, raw));
                Skip(text, ref i);
                if (i < text.Length && text[i] == ',') { i++; continue; }
                if (i < text.Length && text[i] == '}') { i++; break; }
                throw Err(text, i, "expected ',' or '}'");
            }
            End(text, i);
            return list;
        }

        public static string Write(IEnumerable<Entry> entries)
        {
            var sb = new StringBuilder("{\r\n");
            bool first = true;
            foreach (var e in entries)
            {
                if (!first) sb.Append(",\r\n");
                first = false;
                sb.Append("  ").Append(Quote(e.Key)).Append(": ").Append(e.Raw);
            }
            sb.Append(first ? "}" : "\r\n}");
            return sb.ToString();
        }

        /// <summary>The value as text (strings unquoted/unescaped), for showing and validating.</summary>
        public static string Display(string raw)
        {
            if (raw != null && raw.StartsWith("\""))
            {
                int i = 0;
                try { return ReadString(raw, ref i); } catch (FormatException) { return raw; }
            }
            return raw;
        }

        /// <summary>Turns text typed by the user into a JSON token, keeping the style of the old token.</summary>
        public static string ToRaw(string text, string oldRaw)
        {
            bool wasString = oldRaw == null || oldRaw.StartsWith("\"");
            if (!wasString)
            {
                long n;
                if (text == "true" || text == "false" || text == "null" ||
                    long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                    return text;
            }
            return Quote(text);
        }

        public static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        // ---------------------------------------------------------------- internals

        private static void Skip(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        private static void End(string t, int i)
        {
            Skip(t, ref i);
            if (i < t.Length) throw Err(t, i, "extra text after the closing }");
        }

        private static string ReadString(string t, ref int i)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (i < t.Length)
            {
                char c = t[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= t.Length) break;
                char e = t[i++];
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
                    case 'u':
                        if (i + 4 > t.Length) throw Err(t, i, "bad \\u escape");
                        sb.Append((char)int.Parse(t.Substring(i, 4), NumberStyles.HexNumber));
                        i += 4;
                        break;
                    default: throw Err(t, i, "bad escape");
                }
            }
            throw Err(t, i, "a text value is not closed with a quote");
        }

        private static string ReadValueToken(string t, ref int i)
        {
            if (i >= t.Length) throw Err(t, i, "missing value");
            int start = i;
            char c = t[i];
            if (c == '"') { ReadString(t, ref i); return t.Substring(start, i - start); }
            if (c == '{' || c == '[') throw Err(t, i, "nested objects/lists are not flags");
            while (i < t.Length && t[i] != ',' && t[i] != '}' && !char.IsWhiteSpace(t[i])) i++;
            string tok = t.Substring(start, i - start);
            double d;
            if (tok == "true" || tok == "false" || tok == "null" ||
                double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                return tok;
            throw Err(t, start, "'" + tok + "' is not a valid value");
        }

        private static FormatException Err(string t, int i, string what)
        {
            int line = 1;
            for (int k = 0; k < Math.Min(i, t.Length); k++) if (t[k] == '\n') line++;
            return new FormatException("Line " + line + ": " + what + ".");
        }
    }
}
