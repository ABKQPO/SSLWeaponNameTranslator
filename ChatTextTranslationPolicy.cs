using System;

namespace SSLWeaponNameTranslator
{
    public static class ChatTextTranslationPolicy
    {
        private static readonly string[] ChatNodeNames =
        {
            "GameChatChunkMessage",
            "LobbyChatChunkMCMessage",
            "RoomChatChunkMessage",
            "TournamentChatChunkMessage",
            "ChatBubble",
            "ResultsChat",
            "GameChatBox",
            "LobbyChatBox",
            "ChatBox",
        };

        public static bool ShouldTranslate(string hierarchyPath)
        {
            if (string.IsNullOrWhiteSpace(hierarchyPath))
                return true;

            string[] segments = hierarchyPath.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = NormalizeSegment(segments[i]);
                for (int nodeIndex = 0; nodeIndex < ChatNodeNames.Length; nodeIndex++)
                {
                    if (string.Equals(segment, ChatNodeNames[nodeIndex], StringComparison.OrdinalIgnoreCase))
                        return false;
                }
            }

            return true;
        }

        private static string NormalizeSegment(string segment)
        {
            string trimmed = segment.Trim();
            int cloneSuffix = trimmed.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            return cloneSuffix < 0 ? trimmed : trimmed.Substring(0, cloneSuffix).TrimEnd();
        }
    }
}
