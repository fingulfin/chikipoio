using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public interface IInventoryTextResolver
    {
        string Resolve(string key, string fallback);
    }

    public static class InventoryLocalization
    {
        private static IInventoryTextResolver resolver;
        public static event Action Changed;

        private static bool pseudo;

        /// <summary>
        /// Pseudo-localisation for layout checks: every string comes back about 40% longer, accented, and bracketed, so
        /// clipped or hard-coded text stands out. Placeholders such as {0} and rich-text tags are left intact.
        /// </summary>
        public static bool Pseudo
        {
            get => pseudo;
            set
            {
                if (pseudo == value) return;
                pseudo = value;
                Changed?.Invoke();
            }
        }

        public static string Get(string key, string fallback)
        {
            string text;
            if (resolver == null) text = fallback ?? string.Empty;
            else
            {
                string resolved = resolver.Resolve(key, fallback);
                text = string.IsNullOrEmpty(resolved) ? fallback ?? string.Empty : resolved;
            }
            return pseudo ? PseudoLocalize(text) : text;
        }

        /// <summary>Accents letters and pads to about 140% length, leaving {placeholders} and &lt;tags&gt; unchanged.</summary>
        public static string PseudoLocalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            const string plain = "aeiouAEIOUcnyCNY";
            const string accented = "áéíóúÁÉÍÓÚçñýÇÑÝ";
            var builder = new System.Text.StringBuilder(text.Length * 2 + 2);
            builder.Append('[');
            int letters = 0;
            int depth = 0;
            foreach (char c in text)
            {
                if (c == '{' || c == '<') depth++;
                if (depth == 0)
                {
                    int index = plain.IndexOf(c);
                    builder.Append(index >= 0 ? accented[index] : c);
                    if (char.IsLetter(c)) letters++;
                }
                else builder.Append(c);
                if ((c == '}' || c == '>') && depth > 0) depth--;
            }
            for (int i = 0; i < Mathf.CeilToInt(letters * 0.4f); i++) builder.Append(i % 2 == 0 ? '~' : '·');
            builder.Append(']');
            return builder.ToString();
        }

        public static string Format(string key, string fallback, params object[] arguments) =>
            string.Format(Get(key, fallback), arguments ?? Array.Empty<object>());

        public static void SetResolver(IInventoryTextResolver textResolver)
        {
            resolver = textResolver;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            resolver = null;
            pseudo = false;
            Changed = null;
        }
    }
}
