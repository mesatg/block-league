using System;

namespace BlockLeague.Platform.Analytics
{
    /// <summary>
    /// Engine-free conversion of game event parameters into the three types Firebase accepts: integers become
    /// <c>long</c>, floating point becomes <c>double</c>, everything else becomes a string.
    /// </summary>
    public static class AnalyticsParamMapper
    {
        public static (string key, object value)[] Map((string key, object value)[] parameters)
        {
            if (parameters == null || parameters.Length == 0) return Array.Empty<(string, object)>();
            var result = new (string key, object value)[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
                result[i] = (parameters[i].key, Convert(parameters[i].value));
            return result;
        }

        private static object Convert(object v)
        {
            switch (v)
            {
                case int i: return (long)i;
                case long l: return l;
                case short s: return (long)s;
                case byte b: return (long)b;
                case float f: return (double)f;
                case double d: return d;
                case string str: return str;
                case null: return "";
                default: return v.ToString();
            }
        }
    }
}
