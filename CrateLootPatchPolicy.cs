using System;

namespace SSLWeaponNameTranslator
{
    public static class CrateLootPatchPolicy
    {
        public const string FlyerTypeName = "MonoBehaviour1PublicInSiObVeObBoVeVeUnique";

        // CrateLootFlyer assigns its inherited TextMesh instances from private UI callbacks.
        // Patch that callback family, but never its FixedUpdate loop or parameterized setup calls.
        public static bool IsTextUpdateMethod(
            string declaringTypeName,
            string methodName,
            int parameterCount,
            bool isStatic)
        {
            return string.Equals(declaringTypeName, FlyerTypeName, StringComparison.Ordinal)
                && methodName != null
                && methodName.StartsWith("Method_Private_Void", StringComparison.Ordinal)
                && parameterCount == 0
                && !isStatic;
        }
    }
}
