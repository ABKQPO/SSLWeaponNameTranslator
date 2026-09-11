using System;

namespace SSLWeaponNameTranslator
{
    public static class ChatTextTranslationPolicy
    {
        public static bool ShouldTranslate(string hierarchyPath)
        {
            if (string.IsNullOrWhiteSpace(hierarchyPath))
                return true;

            string[] segments = hierarchyPath.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i].Trim();
                if (string.Equals(segment, "Chat", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ResultsChat", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "GameChatBox", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ChatBubble(Clone)", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ChatBox", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ChatPanel", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ChatWindow", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ChatHistory", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ChatMessages", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(segment, "ChatMessage", StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }
    }
}
