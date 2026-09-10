using System;

namespace SSLWeaponNameTranslator
{
    public static class ChatMessagePathPolicy
    {
        private static readonly string[] ChatMessageNodeNames =
        {
            "GameChatChunkMessage",
            "LobbyChatChunkMCMessage",
            "RoomChatChunkMessage",
            "TournamentChatChunkMessage",
            "ChatBubble",
        };

        public static bool ShouldPreserveText(string hierarchyPath)
        {
            if (string.IsNullOrEmpty(hierarchyPath))
                return false;

            for (int i = 0; i < ChatMessageNodeNames.Length; i++)
            {
                if (ContainsPathNode(hierarchyPath, ChatMessageNodeNames[i]))
                    return true;
            }

            return false;
        }

        private static bool ContainsPathNode(string hierarchyPath, string nodeName)
        {
            int searchStart = 0;
            while (searchStart < hierarchyPath.Length)
            {
                int nodeStart = hierarchyPath.IndexOf(nodeName, searchStart, StringComparison.OrdinalIgnoreCase);
                if (nodeStart < 0)
                    return false;

                int nodeEnd = nodeStart + nodeName.Length;
                bool startsAtNodeBoundary = nodeStart == 0 || hierarchyPath[nodeStart - 1] == '/';
                bool endsAtNodeBoundary = nodeEnd == hierarchyPath.Length
                    || hierarchyPath[nodeEnd] == '/'
                    || hierarchyPath[nodeEnd] == '(';
                if (startsAtNodeBoundary && endsAtNodeBoundary)
                    return true;

                searchStart = nodeStart + 1;
            }

            return false;
        }
    }
}
