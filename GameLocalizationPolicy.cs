using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace SSLWeaponNameTranslator
{
    public static class GameLocalizationPolicy
    {
        public const string TypeName = "MonoBehaviour1PublicObBoGaTeGaMaSpGaInSpUnique";
        public const string LookupMethodName = "Method_Public_Static_String_String_String_0";
        public const string TaskDataTypeName = "ObjectPublicObInStInBoInUnique";

        public static bool IsTaskDescriptionMethod(
            string declaringTypeName,
            string methodName,
            string returnTypeName,
            bool isStatic)
        {
            return string.Equals(declaringTypeName, TaskDataTypeName, StringComparison.Ordinal)
                && methodName != null
                && methodName.Contains("String", StringComparison.Ordinal)
                && string.Equals(returnTypeName, "System.String", StringComparison.Ordinal)
                && !isStatic;
        }

        public static bool IsLookupMethod(
            string declaringTypeName,
            string methodName,
            string returnTypeName,
            IReadOnlyList<string> parameterTypeNames,
            bool isStatic)
        {
            return string.Equals(declaringTypeName, TypeName, StringComparison.Ordinal)
                && string.Equals(methodName, LookupMethodName, StringComparison.Ordinal)
                && string.Equals(returnTypeName, "System.String", StringComparison.Ordinal)
                && parameterTypeNames != null
                && parameterTypeNames.Count == 2
                && string.Equals(parameterTypeNames[0], "System.String", StringComparison.Ordinal)
                && string.Equals(parameterTypeNames[1], "System.String", StringComparison.Ordinal)
                && isStatic;
        }

        public static HashSet<string> LoadWeaponKeys(string path)
        {
            using (FileStream stream = File.OpenRead(path))
                return LoadWeaponKeys(stream);
        }

        public static HashSet<string> LoadWeaponKeys(Stream stream)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            using (StreamReader reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string key = line.Trim();
                    if (key.Length > 0 && !key.StartsWith("#", StringComparison.Ordinal))
                        keys.Add(key);
                }
            }
            return keys;
        }

        public static IReadOnlyDictionary<string, string> LoadWeaponLocalizationKeys(string path)
        {
            using (FileStream stream = File.OpenRead(path))
                return LoadWeaponLocalizationKeys(stream);
        }

        public static IReadOnlyDictionary<string, string> LoadWeaponLocalizationKeys(Stream stream)
        {
            Dictionary<string, string> mappings =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (StreamReader reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                        continue;

                    string[] fields = line.Split('\t');
                    if (fields.Length < 2)
                        continue;

                    string displayName = fields[0].Trim();
                    string localizationKey = fields[1].Trim();
                    if (displayName.Length == 0 || localizationKey.Length == 0)
                        continue;
                    if (!mappings.ContainsKey(displayName))
                        mappings.Add(displayName, localizationKey);
                }
            }
            return mappings;
        }

        public static IReadOnlyDictionary<string, string> LoadRuntimeWeaponTranslations(Stream stream)
        {
            Dictionary<string, string> translations =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (stream == null)
                return translations;

            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = ParseCsvRecord(line);
                    if (fields.Length < 2)
                        continue;

                    string chineseName = fields[0].Trim();
                    string englishName = fields[1].Trim();
                    if (string.Equals(chineseName, "ChineseName", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(englishName, "EnglishName", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (chineseName.Length == 0 || englishName.Length == 0)
                        continue;

                    translations[englishName] = chineseName;
                }
            }
            return translations;
        }

        private static string[] ParseCsvRecord(string line)
        {
            List<string> fields = new List<string>();
            StringBuilder field = new StringBuilder();
            bool quoted = false;
            for (int index = 0; index < line.Length; index++)
            {
                char character = line[index];
                if (quoted)
                {
                    if (character == '"')
                    {
                        if (index + 1 < line.Length && line[index + 1] == '"')
                            field.Append(line[++index]);
                        else
                            quoted = false;
                    }
                    else
                    {
                        field.Append(character);
                    }
                    continue;
                }

                if (character == '"')
                    quoted = true;
                else if (character == ',')
                {
                    fields.Add(field.ToString());
                    field.Length = 0;
                }
                else
                    field.Append(character);
            }

            fields.Add(field.ToString());
            return fields.ToArray();
        }

        public static IReadOnlyDictionary<string, string> BuildWeaponLocalizationKeyMap(
            IEnumerable<string> weaponKeys,
            IReadOnlyDictionary<string, string> localizationKeys)
        {
            Dictionary<string, string> result =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (weaponKeys == null)
                return result;

            foreach (string weaponKey in weaponKeys)
            {
                if (string.IsNullOrEmpty(weaponKey))
                    continue;

                if (localizationKeys != null
                    && localizationKeys.TryGetValue(weaponKey, out string localizationKey)
                    && !string.IsNullOrEmpty(localizationKey))
                    result[weaponKey] = localizationKey;
            }
            return result;
        }

        public static bool ShouldCacheResult(string source, string translated)
        {
            return !string.IsNullOrEmpty(translated)
                && !string.Equals(source, translated, StringComparison.Ordinal);
        }

        public static IReadOnlyDictionary<string, string> BuildCanonicalKeyMap(IEnumerable<string> keys)
        {
            Dictionary<string, string> canonicalKeys =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (keys == null)
                return canonicalKeys;

            foreach (string key in keys)
            {
                if (!string.IsNullOrEmpty(key) && !canonicalKeys.ContainsKey(key))
                    canonicalKeys.Add(key, key);
            }
            return canonicalKeys;
        }

        public static IReadOnlyList<string> BuildWeaponTextKeys(IEnumerable<string> keys)
        {
            List<string> orderedKeys = new List<string>();
            if (keys != null)
            {
                foreach (string key in keys)
                {
                    if (!string.IsNullOrEmpty(key))
                        orderedKeys.Add(key);
                }
            }

            orderedKeys.Sort((left, right) =>
            {
                int lengthComparison = right.Length.CompareTo(left.Length);
                return lengthComparison != 0
                    ? lengthComparison
                    : string.Compare(left, right, StringComparison.Ordinal);
            });
            return orderedKeys;
        }

        public static string ReplaceWeaponNamesInsideText(
            string text,
            IReadOnlyList<string> orderedWeaponKeys,
            Func<string, string> translator)
        {
            if (string.IsNullOrEmpty(text) || orderedWeaponKeys == null || translator == null)
                return text;

            StringBuilder result = null;
            int unchangedStart = 0;
            int index = 0;
            while (index < text.Length)
            {
                string matchedKey = null;
                for (int keyIndex = 0; keyIndex < orderedWeaponKeys.Count; keyIndex++)
                {
                    string key = orderedWeaponKeys[keyIndex];
                    if (key.Length > text.Length - index ||
                        !IsWeaponTokenBoundaryBefore(text, index) ||
                        string.Compare(text, index, key, 0, key.Length, StringComparison.OrdinalIgnoreCase) != 0 ||
                        !IsWeaponTokenBoundaryAfter(text, index + key.Length))
                        continue;

                    matchedKey = key;
                    break;
                }

                if (matchedKey == null)
                {
                    index++;
                    continue;
                }

                string translated = translator(matchedKey);
                if (translated != null && !string.Equals(matchedKey, translated, StringComparison.Ordinal))
                {
                    if (result == null)
                        result = new StringBuilder(text.Length + translated.Length - matchedKey.Length);
                    result.Append(text, unchangedStart, index - unchangedStart);
                    result.Append(translated);
                    unchangedStart = index + matchedKey.Length;
                }
                index += matchedKey.Length;
            }

            if (result == null)
                return text;
            result.Append(text, unchangedStart, text.Length - unchangedStart);
            return result.ToString();
        }

        public static string TranslateTaskDescription(
            string text,
            Func<string, string> weaponTranslator,
            Func<string, string> modeTranslator,
            Func<string, string> skillTypeTranslator)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text;

            Match match = TaskGetKillsWithWeapon.Match(text);
            if (match.Success)
                return "使用" + TranslateToken(match.Groups["weapon"].Value, weaponTranslator) + "击杀 "
                    + match.Groups["count"].Value + " 名玩家";

            match = TaskUseWeaponToKill.Match(text);
            if (match.Success)
                return "使用" + TranslateToken(match.Groups["weapon"].Value, weaponTranslator) + "击杀 "
                    + match.Groups["count"].Value + " 名玩家";

            match = TaskDoDamageWithWeapon.Match(text);
            if (match.Success)
                return "使用" + TranslateToken(match.Groups["weapon"].Value, weaponTranslator) + "造成 "
                    + match.Groups["count"].Value + " 点伤害";

            match = TaskUseWeaponToDealDamage.Match(text);
            if (match.Success)
                return "使用" + TranslateToken(match.Groups["weapon"].Value, weaponTranslator) + "造成 "
                    + match.Groups["count"].Value + " 点伤害";

            match = TaskGetKillsInMode.Match(text);
            if (match.Success)
                return "在" + TranslateToken(match.Groups["mode"].Value, modeTranslator) + "中击杀 "
                    + match.Groups["count"].Value + " 名玩家";

            match = TaskDoDamageInMode.Match(text);
            if (match.Success)
                return "在" + TranslateToken(match.Groups["mode"].Value, modeTranslator) + "中造成 "
                    + match.Groups["count"].Value + " 点伤害";

            match = TaskPlayRoundsInMode.Match(text);
            if (match.Success)
                return "玩 " + match.Groups["count"].Value + " 次"
                    + TranslateToken(match.Groups["mode"].Value, modeTranslator);

            match = TaskWinRoundsInMode.Match(text);
            if (match.Success)
                return "在" + TranslateToken(match.Groups["mode"].Value, modeTranslator) + "中获胜 "
                    + match.Groups["count"].Value + " 次";

            match = TaskLandSkillshotsOfType.Match(text);
            if (match.Success)
                return "命中 " + match.Groups["count"].Value + " 次"
                    + TranslateToken(match.Groups["skillType"].Value, skillTypeTranslator) + "技术射击";

            match = TaskLandTypedSkillshot.Match(text);
            if (match.Success)
                return "命中 " + match.Groups["count"].Value + " 次"
                    + TranslateToken(match.Groups["skillType"].Value, skillTypeTranslator) + "技术射击";

            match = TaskGetKills.Match(text);
            if (match.Success)
                return "击杀 " + match.Groups["count"].Value + " 名玩家";

            match = TaskDoDamage.Match(text);
            if (match.Success)
                return "造成 " + match.Groups["count"].Value + " 点伤害";

            match = TaskPlayRounds.Match(text);
            if (match.Success)
                return "玩 " + match.Groups["count"].Value + " 次";

            match = TaskWinRounds.Match(text);
            if (match.Success)
                return "获胜 " + match.Groups["count"].Value + " 次";

            match = TaskEarnXp.Match(text);
            if (match.Success)
                return "获得 " + match.Groups["count"].Value + " 经验";

            match = TaskGetCrates.Match(text);
            if (match.Success)
                return "获得 " + match.Groups["count"].Value + " 个箱子";

            match = TaskLandSkillshots.Match(text);
            if (match.Success)
                return "命中 " + match.Groups["count"].Value + " 次技术射击";

            return text;
        }

        private static string TranslateToken(string token, Func<string, string> translator)
        {
            if (translator == null || string.IsNullOrEmpty(token))
                return token;
            string translated = translator(token.Trim());
            return string.IsNullOrEmpty(translated) ? token.Trim() : translated;
        }

        private static readonly Regex TaskGetKillsWithWeapon = CreateTaskRegex(
            @"Get (?<count>[0-9][0-9,]*) kills? (?:with|using) (?<weapon>.+)");
        private static readonly Regex TaskUseWeaponToKill = CreateTaskRegex(
            @"Use (?<weapon>.+?) to kill (?<count>[0-9][0-9,]*) players?");
        private static readonly Regex TaskDoDamageWithWeapon = CreateTaskRegex(
            @"(?:Do|Deal) (?<count>[0-9][0-9,]*) damage (?:with|using) (?<weapon>.+)");
        private static readonly Regex TaskUseWeaponToDealDamage = CreateTaskRegex(
            @"Use (?<weapon>.+?) to (?:deal|do) (?<count>[0-9][0-9,]*) damage");
        private static readonly Regex TaskGetKillsInMode = CreateTaskRegex(
            @"Get (?<count>[0-9][0-9,]*) kills? (?:in|of) (?<mode>.+)");
        private static readonly Regex TaskDoDamageInMode = CreateTaskRegex(
            @"(?:Do|Deal) (?<count>[0-9][0-9,]*) damage (?:in|of) (?<mode>.+)");
        private static readonly Regex TaskPlayRoundsInMode = CreateTaskRegex(
            @"Play (?<count>[0-9][0-9,]*) rounds? (?:in|of) (?<mode>.+)");
        private static readonly Regex TaskWinRoundsInMode = CreateTaskRegex(
            @"Win (?<count>[0-9][0-9,]*) rounds? (?:in|of) (?<mode>.+)");
        private static readonly Regex TaskLandSkillshotsOfType = CreateTaskRegex(
            @"Land (?<count>[0-9][0-9,]*) skill ?shots? of type (?<skillType>.+)");
        private static readonly Regex TaskLandTypedSkillshot = CreateTaskRegex(
            @"Land (?<count>[0-9][0-9,]*) (?<skillType>.+?) skill ?shots?");
        private static readonly Regex TaskGetKills = CreateTaskRegex(
            @"Get (?<count>[0-9][0-9,]*) kills?");
        private static readonly Regex TaskDoDamage = CreateTaskRegex(
            @"(?:Do|Deal) (?<count>[0-9][0-9,]*) damage");
        private static readonly Regex TaskPlayRounds = CreateTaskRegex(
            @"Play (?<count>[0-9][0-9,]*) rounds?");
        private static readonly Regex TaskWinRounds = CreateTaskRegex(
            @"Win (?<count>[0-9][0-9,]*) rounds?");
        private static readonly Regex TaskEarnXp = CreateTaskRegex(
            @"Earn (?<count>[0-9][0-9,]*) XP");
        private static readonly Regex TaskGetCrates = CreateTaskRegex(
            @"Get (?<count>[0-9][0-9,]*) crates?");
        private static readonly Regex TaskLandSkillshots = CreateTaskRegex(
            @"Land (?<count>[0-9][0-9,]*) skill ?shots?");

        private static Regex CreateTaskRegex(string pattern)
        {
            return new Regex("^" + pattern + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static bool IsWeaponTokenBoundaryBefore(string text, int index)
        {
            if (index == 0)
                return true;

            char character = text[index - 1];
            return !char.IsLetterOrDigit(character) && character != '_';
        }

        private static bool IsWeaponTokenBoundaryAfter(string text, int index)
        {
            if (index == text.Length)
                return true;

            char character = text[index];
            return !char.IsLetterOrDigit(character) && character != '_';
        }

        public static string ResolveCanonicalWeaponKey(
            string source,
            IReadOnlyDictionary<string, string> canonicalKeys)
        {
            if (string.IsNullOrEmpty(source) || canonicalKeys == null)
                return null;
            return canonicalKeys.TryGetValue(source, out string canonical) ? canonical : null;
        }

        public static string ResolveWeaponDisplayTranslation(
            string source,
            IReadOnlyDictionary<string, string> variantTranslations,
            IReadOnlyDictionary<string, string> canonicalKeys,
            IDictionary<string, string> cache,
            Func<string, string, string> lookup)
        {
            if (string.IsNullOrEmpty(source))
                return source;

            if (variantTranslations != null
                && variantTranslations.TryGetValue(source, out string translated)
                && !string.IsNullOrEmpty(translated))
                return translated;

            return source;
        }

        public static string TranslateWeaponKey(
            string source,
            IReadOnlyDictionary<string, string> canonicalKeys,
            IDictionary<string, string> cache,
            Func<string, string, string> lookup)
        {
            string canonical = ResolveCanonicalWeaponKey(source, canonicalKeys);
            if (canonical == null || cache == null || lookup == null)
                return source;

            if (cache.TryGetValue(canonical, out string cached))
                return cached;

            string translated;
            try
            {
                translated = lookup(canonical, source);
            }
            catch
            {
                return source;
            }

            if (!ShouldCacheResult(canonical, translated))
                return source;

            cache[canonical] = translated;
            return translated;
        }

        public static string TranslateWeaponKey(
            string source,
            ISet<string> weaponKeys,
            IDictionary<string, string> cache,
            Func<string, string, string> lookup)
        {
            if (string.IsNullOrEmpty(source)
                || weaponKeys == null
                || cache == null
                || lookup == null
                || !weaponKeys.Contains(source))
                return source;

            if (cache.TryGetValue(source, out string cached))
                return cached;

            string translated;
            try
            {
                translated = lookup(source, source);
            }
            catch
            {
                return source;
            }

            if (!ShouldCacheResult(source, translated))
                return source;

            cache[source] = translated;
            return translated;
        }
    }
}
