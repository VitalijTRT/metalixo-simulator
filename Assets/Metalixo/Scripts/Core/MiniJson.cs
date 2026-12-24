using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Metalixo
{
    /// <summary>Small JSON reader: Dictionary, List, string, double, bool, null.</summary>
    public static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Value(s, ref i); }
        public static Dictionary<string, object> Obj(string s) => Parse(s) as Dictionary<string, object>;
        public static float F(object o, float def = 0) => o is double d ? (float)d : o is bool b ? (b ? 1 : 0) : def;
        /// <summary>Whole numbers go through here: a float keeps only 24 bits, and offsets in the workshop file are bigger than that.</summary>
        public static int I(object o, int def = 0) => o is double d ? (int)d : def;
        public static int I(this Dictionary<string, object> d, string k, int def = 0) => d.TryGetValue(k, out var v) ? I(v, def) : def;
        public static string S(object o) => o as string ?? "";
        public static float F(this Dictionary<string, object> d, string k, float def = 0) => d.TryGetValue(k, out var v) ? F(v, def) : def;
        public static string S(this Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? S(v) : "";
        public static List<object> L(this Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v as List<object> : null;
        public static bool B(this Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && (v is bool b ? b : v is double n ? n != 0 : v != null);

        static void Ws(string s, ref int i) { while (i < s.Length && s[i] <= ' ') i++; }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i); var k = Str(s, ref i); Ws(s, ref i); i++;
                    d[k] = Value(s, ref i); Ws(s, ref i);
                    if (s[i++] == '}') return d;
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true) { l.Add(Value(s, ref i)); Ws(s, ref i); if (s[i++] == ']') return l; }
            }
            if (c == '"') return Str(s, ref i);
            if (c == 't') { i += 4; return true; }
            if (c == 'f') { i += 5; return false; }
            if (c == 'n') { i += 4; return null; }
            int a = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(a, i - a), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            i++; int a = i; int q = s.IndexOf('"', i);
            int b = s.IndexOf('\\', i, q - i);
            if (b < 0) { i = q + 1; return s.Substring(a, q - a); }
            var sb = new StringBuilder();
            while (true)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                c = s[i++];
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; break;
                    default: sb.Append(c); break;
                }
            }
        }

        public static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
