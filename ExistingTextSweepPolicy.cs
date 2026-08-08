using System;

namespace SSLWeaponNameTranslator
{
    public static class ExistingTextSweepPolicy
    {
        public const int MaxSweepsPerScene = 8;
        public const float InitialDelaySeconds = 0.5f;
        public const float SweepIntervalSeconds = 2.0f;

        public static bool IsSupportedTextTypeName(string typeName)
        {
            return string.Equals(typeName, "TMPro.TMP_Text", StringComparison.Ordinal)
                || string.Equals(typeName, "UnityEngine.UI.Text", StringComparison.Ordinal)
                || string.Equals(typeName, "UnityEngine.TextMesh", StringComparison.Ordinal);
        }

        public static bool ShouldAssignTranslation(string current, string translated)
        {
            return translated != null
                && !string.Equals(current, translated, StringComparison.Ordinal);
        }
    }
}
