using Colossal;
using Colossal.Json;
using Game.SceneFlow;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

using BetterBuildingMenu.Domain;

namespace BetterBuildingMenu.Utilities
{
    public class LocaleHelper
    {
        private readonly Dictionary<string, Dictionary<string, string>> _locale;

        public LocaleHelper(Dictionary<string, string> dictionary)
        {
			_locale = new Dictionary<string, Dictionary<string, string>>
			{
				[string.Empty] = dictionary
			};
		}

        public LocaleHelper(string dictionaryResourceName)
        {
            var assembly = GetType().Assembly;

            _locale = new Dictionary<string, Dictionary<string, string>>
            {
                [string.Empty] = GetDictionary(dictionaryResourceName)
            };

            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (name == dictionaryResourceName || !name.Contains(Path.GetFileNameWithoutExtension(dictionaryResourceName) + "."))
                {
                    continue;
                }

                var key = Path.GetFileNameWithoutExtension(name);

                _locale[key.Substring(key.LastIndexOf('.') + 1)] = GetDictionary(name);
            }

            Dictionary<string, string> GetDictionary(string resourceName)
            {
                using var resourceStream = assembly.GetManifestResourceStream(resourceName);
                if (resourceStream == null)
                {
                    return new Dictionary<string, string>();
                }

                using var reader = new StreamReader(resourceStream, Encoding.UTF8);
                JSON.MakeInto<Dictionary<string, string>>(JSON.Load(reader.ReadToEnd()), out var dictionary);

                return dictionary;
            }
        }

        /// <summary>
        /// A language standing in for the game's, so a test can prove that code which
        /// reaches <see cref="TryTranslate"/> on its own still works in another language.
        /// </summary>
        /// <remarks>
        /// Per async flow rather than global, because xunit runs test classes in
        /// parallel and one test's German must not reach another's English.
        /// </remarks>
        private static readonly AsyncLocal<Func<string, string?>?> StandIn = new();

        /// <summary>The game's words under the key, trimmed, or null when it has none or no game is running.</summary>
        public static string? TryTranslate(string? key)
        {
            if (key is not null && StandIn.Value is { } standIn)
            {
                return standIn(key) is { } translated ? WordFormat.GameText(translated) : null;
            }

            var dictionary = GameManager.instance?.localizationManager?.activeDictionary;

            return key is not null && dictionary is not null && dictionary.TryGetValue(key, out var text)
                ? WordFormat.GameText(text)
                : null;
        }

        /// <summary>Has <see cref="TryTranslate"/> read <paramref name="lookup"/> until disposed. For tests.</summary>
        internal static IDisposable TranslatingWith(Func<string, string?> lookup)
        {
            var previous = StandIn.Value;
            StandIn.Value = lookup;

            return new Restore(() => StandIn.Value = previous);
        }

        private sealed class Restore : IDisposable
        {
            private readonly Action _restore;

            public Restore(Action restore) => _restore = restore;

            public void Dispose() => _restore();
        }

        /// <summary>The words under the first key the game has any for, else the fallback.</summary>
        public static string FirstTranslated(string? first, string? second, string fallback) =>
            TryTranslate(first) ?? TryTranslate(second) ?? fallback;

        /// <summary>
        /// One source per language, each translation with English under its Options keys,
        /// the ones the game's Options screen reads with no fallback. See <see cref="LocaleFallback"/>.
        /// </summary>
        public IEnumerable<DictionarySource> GetAvailableLanguages()
        {
            var english = _locale[string.Empty];

            foreach (var item in _locale)
            {
                yield return item.Key is ""
                    ? new DictionarySource("en-US", english)
                    : new DictionarySource(item.Key, LocaleFallback.Merge(english, item.Value));
            }
        }

        public class DictionarySource : IDictionarySource
        {
            private readonly Dictionary<string, string> _dictionary;

            public DictionarySource(string localeId, Dictionary<string, string> dictionary)
            {
                LocaleId = localeId;
                _dictionary = dictionary;
            }

            public string LocaleId { get; }

            public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
            {
                return _dictionary;
            }

            public void Unload() { }
        }
    }
}
