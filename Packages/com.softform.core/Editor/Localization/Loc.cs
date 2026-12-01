using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace Softform
{
    /// <summary>
    /// UI text lookup, English and Spanish (Mexico). The language is an editor preference (Auto follows the system language).
    /// Fields, labels and tooltips are keyed by the serialized field name ("f.pull" / "t.pull"); a missing English tooltip falls back
    /// to the field's own [Tooltip] attribute. Build log messages are not localized.
    /// </summary>
    public static class Loc
    {
        public enum Language { Auto = 0, English = 1, Spanish = 2 }

        const string PrefKey = "Softform.Language";

        // Read once: every label asks for the language, and EditorPrefs is a registry read on Windows. Only this setter changes it.
        static int _setting = -1;

        public static Language Setting
        {
            get
            {
                if (_setting < 0) _setting = EditorPrefs.GetInt(PrefKey, (int)Language.Auto);
                return (Language)_setting;
            }
            set
            {
                _setting = (int)value;
                EditorPrefs.SetInt(PrefKey, _setting);
            }
        }

        public static bool IsSpanish => Setting == Language.Spanish || (Setting == Language.Auto && Application.systemLanguage == SystemLanguage.Spanish);

        /// <summary>The text for <paramref name="key"/> in the current language, or <paramref name="fallback"/> (default: the key itself) when it has none.</summary>
        public static string T(string key, string fallback = null)
        {
            if (!Strings.Table.TryGetValue(key, out var entry)) return fallback ?? key;
            return Pick(entry, IsSpanish) ?? fallback ?? key;
        }

        /// <summary>The text for <paramref name="key"/> with its {0}, {1}... filled in (invariant culture, so numbers read the same everywhere).</summary>
        public static string F(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, T(key), args ?? new object[0]);

        /// <summary>The English text with its arguments filled in: what build logs and tests use.</summary>
        public static string English(string key, params object[] args) =>
            string.Format(CultureInfo.InvariantCulture, Strings.Table.TryGetValue(key, out var e) && e.en != null ? e.en : key, args ?? new object[0]);

        /// <summary>Label and tooltip of a serialized field. Missing entries fall back to the field's display name and its [Tooltip].</summary>
        public static GUIContent Label(SerializedProperty p)
        {
            string label = T("f." + p.name, p.displayName);
            string tip = IsSpanish && Strings.Table.TryGetValue("t." + p.name, out var es) && !string.IsNullOrEmpty(es.es) ? es.es
                : Strings.Table.TryGetValue("t." + p.name, out var en) && !string.IsNullOrEmpty(en.en) ? en.en : p.tooltip;
            return new GUIContent(label, tip);
        }

        static string Pick((string en, string es) entry, bool spanish) => spanish && !string.IsNullOrEmpty(entry.es) ? entry.es : entry.en;
    }
}
