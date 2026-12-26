using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FeshX.MotionBridge.Editor.Json
{
    public enum JsonKind
    {
        Object,
        Array,
        String,
        Number,
        Bool,
        Null
    }

    public sealed class JsonParseException : Exception
    {
        public JsonParseException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// 不依赖任何第三方库的 JSON 值。每个节点带 JSONPath，便于把校验错误指回具体位置。
    /// </summary>
    public sealed class JsonValue
    {
        public JsonKind Kind;
        public string Path = "$";
        public string StringValue;
        public double NumberValue;
        public bool BoolValue;
        public List<JsonValue> Elements;
        public Dictionary<string, JsonValue> Members;

        public bool IsObject
        {
            get { return Kind == JsonKind.Object; }
        }

        public bool IsArray
        {
            get { return Kind == JsonKind.Array; }
        }

        public bool IsString
        {
            get { return Kind == JsonKind.String; }
        }

        public bool IsNumber
        {
            get { return Kind == JsonKind.Number; }
        }

        public bool IsNull
        {
            get { return Kind == JsonKind.Null; }
        }

        public int Count
        {
            get
            {
                if (Elements != null)
                {
                    return Elements.Count;
                }

                return Members != null ? Members.Count : 0;
            }
        }

        public JsonValue this[string key]
        {
            get
            {
                JsonValue value;
                if (Members != null && Members.TryGetValue(key, out value))
                {
                    return value;
                }

                return null;
            }
        }

        public bool TryGet(string key, out JsonValue value)
        {
            value = null;
            return Members != null && Members.TryGetValue(key, out value);
        }
    }

    /// <summary>
    /// 严格的 JSON 解析器：拒绝重复键、尾随逗号、注释、前导零与控制字符，
    /// 并限制嵌套深度。bundle 来自外部工具，宽容解析会掩盖真正的错误。
    /// </summary>
    public static class JsonParser
    {
        private const int MaxDepth = 64;

        public static JsonValue Parse(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException("text");
            }

            Parser parser = new Parser(text);
            parser.SkipWhitespace();

            JsonValue root = parser.ParseValue("$");
            parser.SkipWhitespace();

            if (!parser.End)
            {
                throw parser.Error(MBText.T("文档结束后仍有多余内容"));
            }

            return root;
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _index;
            private int _line = 1;
            private int _column = 1;
            private int _depth;

            public Parser(string text)
            {
                _text = text;
            }

            public bool End
            {
                get { return _index >= _text.Length; }
            }

            private char Current
            {
                get { return _index < _text.Length ? _text[_index] : '\0'; }
            }

            public JsonParseException Error(string message)
            {
                return new JsonParseException(
                    string.Format(CultureInfo.InvariantCulture,
                        MBText.T("JSON 第 {0} 行第 {1} 列：{2}"), _line, _column, message));
            }

            private void Advance()
            {
                if (_index >= _text.Length)
                {
                    return;
                }

                if (_text[_index] == '\n')
                {
                    _line++;
                    _column = 1;
                }
                else
                {
                    _column++;
                }

                _index++;
            }

            public void SkipWhitespace()
            {
                while (!End)
                {
                    char c = Current;
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        Advance();
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public JsonValue ParseValue(string path)
            {
                if (_depth >= MaxDepth)
                {
                    throw Error(MBText.T("嵌套层级超过 ") + MaxDepth);
                }

                if (End)
                {
                    throw Error(MBText.T("值未完成，文档意外结束"));
                }

                _depth++;
                try
                {
                    char c = Current;
                    if (c == '{')
                    {
                        return ParseObject(path);
                    }

                    if (c == '[')
                    {
                        return ParseArray(path);
                    }

                    if (c == '"')
                    {
                        return new JsonValue { Kind = JsonKind.String, StringValue = ParseString(), Path = path };
                    }

                    if (c == '-' || (c >= '0' && c <= '9'))
                    {
                        return ParseNumber(path);
                    }

                    if (Match("true"))
                    {
                        return new JsonValue { Kind = JsonKind.Bool, BoolValue = true, Path = path };
                    }

                    if (Match("false"))
                    {
                        return new JsonValue { Kind = JsonKind.Bool, BoolValue = false, Path = path };
                    }

                    if (Match("null"))
                    {
                        return new JsonValue { Kind = JsonKind.Null, Path = path };
                    }

                    throw Error(MBText.T("无法识别的值"));
                }
                finally
                {
                    _depth--;
                }
            }

            private bool Match(string literal)
            {
                if (_index + literal.Length > _text.Length)
                {
                    return false;
                }

                for (int i = 0; i < literal.Length; i++)
                {
                    if (_text[_index + i] != literal[i])
                    {
                        return false;
                    }
                }

                for (int i = 0; i < literal.Length; i++)
                {
                    Advance();
                }

                return true;
            }

            private JsonValue ParseObject(string path)
            {
                JsonValue value = new JsonValue
                {
                    Kind = JsonKind.Object,
                    Path = path,
                    Members = new Dictionary<string, JsonValue>(StringComparer.Ordinal)
                };

                Advance();
                SkipWhitespace();

                if (Current == '}')
                {
                    Advance();
                    return value;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (Current != '"')
                    {
                        throw Error(MBText.T("对象的键必须是字符串"));
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    if (Current != ':')
                    {
                        throw Error(MBText.T("键 \"") + key + MBText.T("\" 后缺少冒号"));
                    }

                    Advance();
                    SkipWhitespace();

                    if (value.Members.ContainsKey(key))
                    {
                        throw Error(MBText.T("对象中存在重复的键 \"") + key + "\"");
                    }

                    value.Members[key] = ParseValue(path + "." + key);

                    SkipWhitespace();
                    if (Current == ',')
                    {
                        Advance();
                        continue;
                    }

                    if (Current == '}')
                    {
                        Advance();
                        return value;
                    }

                    throw Error(MBText.T("对象缺少逗号或右花括号"));
                }
            }

            private JsonValue ParseArray(string path)
            {
                JsonValue value = new JsonValue
                {
                    Kind = JsonKind.Array,
                    Path = path,
                    Elements = new List<JsonValue>()
                };

                Advance();
                SkipWhitespace();

                if (Current == ']')
                {
                    Advance();
                    return value;
                }

                while (true)
                {
                    SkipWhitespace();
                    value.Elements.Add(ParseValue(path + "[" + value.Elements.Count + "]"));

                    SkipWhitespace();
                    if (Current == ',')
                    {
                        Advance();
                        continue;
                    }

                    if (Current == ']')
                    {
                        Advance();
                        return value;
                    }

                    throw Error(MBText.T("数组缺少逗号或右方括号"));
                }
            }

            private string ParseString()
            {
                Advance();

                StringBuilder builder = new StringBuilder();
                while (true)
                {
                    if (End)
                    {
                        throw Error(MBText.T("字符串未闭合"));
                    }

                    char c = Current;
                    if (c == '"')
                    {
                        Advance();
                        return builder.ToString();
                    }

                    if (c == '\\')
                    {
                        Advance();
                        if (End)
                        {
                            throw Error(MBText.T("转义序列不完整"));
                        }

                        char escape = Current;
                        switch (escape)
                        {
                            case '"':
                                builder.Append('"');
                                break;
                            case '\\':
                                builder.Append('\\');
                                break;
                            case '/':
                                builder.Append('/');
                                break;
                            case 'b':
                                builder.Append('\b');
                                break;
                            case 'f':
                                builder.Append('\f');
                                break;
                            case 'n':
                                builder.Append('\n');
                                break;
                            case 'r':
                                builder.Append('\r');
                                break;
                            case 't':
                                builder.Append('\t');
                                break;
                            case 'u':
                                Advance();
                                if (_index + 4 > _text.Length)
                                {
                                    throw Error(MBText.T("\\u 转义不足 4 位"));
                                }

                                int code = 0;
                                for (int i = 0; i < 4; i++)
                                {
                                    int digit = HexValue(Current);
                                    if (digit < 0)
                                    {
                                        throw Error(MBText.T("\\u 转义包含非十六进制字符"));
                                    }

                                    code = code * 16 + digit;
                                    Advance();
                                }

                                builder.Append((char)code);
                                continue;
                            default:
                                throw Error(MBText.T("未知的转义字符 \\") + escape);
                        }

                        Advance();
                        continue;
                    }

                    if (c < 0x20)
                    {
                        throw Error(MBText.T("字符串中包含未转义的控制字符"));
                    }

                    builder.Append(c);
                    Advance();
                }
            }

            private JsonValue ParseNumber(string path)
            {
                int start = _index;

                if (Current == '-')
                {
                    Advance();
                }

                if (End || !IsDigit(Current))
                {
                    throw Error(MBText.T("数字格式错误"));
                }

                if (Current == '0')
                {
                    Advance();
                    if (!End && IsDigit(Current))
                    {
                        throw Error(MBText.T("数字不能有前导零"));
                    }
                }
                else
                {
                    while (!End && IsDigit(Current))
                    {
                        Advance();
                    }
                }

                if (!End && Current == '.')
                {
                    Advance();
                    if (End || !IsDigit(Current))
                    {
                        throw Error(MBText.T("小数点后缺少数字"));
                    }

                    while (!End && IsDigit(Current))
                    {
                        Advance();
                    }
                }

                if (!End && (Current == 'e' || Current == 'E'))
                {
                    Advance();
                    if (!End && (Current == '+' || Current == '-'))
                    {
                        Advance();
                    }

                    if (End || !IsDigit(Current))
                    {
                        throw Error(MBText.T("指数部分缺少数字"));
                    }

                    while (!End && IsDigit(Current))
                    {
                        Advance();
                    }
                }

                string token = _text.Substring(start, _index - start);
                double parsed;
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    throw Error(MBText.T("数字无法解析：") + token);
                }

                if (double.IsNaN(parsed) || double.IsInfinity(parsed))
                {
                    throw Error(MBText.T("数字超出可表示范围：") + token);
                }

                return new JsonValue { Kind = JsonKind.Number, NumberValue = parsed, Path = path };
            }

            private static bool IsDigit(char c)
            {
                return c >= '0' && c <= '9';
            }

            private static int HexValue(char c)
            {
                if (c >= '0' && c <= '9')
                {
                    return c - '0';
                }

                if (c >= 'a' && c <= 'f')
                {
                    return c - 'a' + 10;
                }

                if (c >= 'A' && c <= 'F')
                {
                    return c - 'A' + 10;
                }

                return -1;
            }
        }
    }
}
