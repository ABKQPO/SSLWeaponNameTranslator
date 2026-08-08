using System;

namespace SSLWeaponNameTranslator
{
    public static class TextComponentPatchPolicy
    {
        public static bool IsSupportedTextTypeName(string typeName)
        {
            switch (typeName)
            {
                case "TMPro.TMP_Text":
                case "TMPro.TextMeshPro":
                case "TMPro.TextMeshProUGUI":
                case "UnityEngine.UI.Text":
                case "UnityEngine.TextMesh":
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsDirectTextSetterPatchTarget(string typeName)
        {
            return string.Equals(typeName, "TMPro.TMP_Text", StringComparison.Ordinal)
                || string.Equals(typeName, "UnityEngine.UI.Text", StringComparison.Ordinal)
                || string.Equals(typeName, "UnityEngine.TextMesh", StringComparison.Ordinal);
        }

        public static bool IsTmpRenderBoundaryMethod(
            string declaringTypeName,
            string methodName,
            int parameterCount,
            bool isStatic)
        {
            return string.Equals(declaringTypeName, "TMPro.TMP_Text", StringComparison.Ordinal)
                && string.Equals(methodName, "ParseInputText", StringComparison.Ordinal)
                && parameterCount == 0
                && !isStatic;
        }
    }
}
