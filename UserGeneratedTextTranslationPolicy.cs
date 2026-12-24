using System;

namespace SSLWeaponNameTranslator
{
    public static class UserGeneratedTextTranslationPolicy
    {
        private static readonly string[] AlwaysUserTextNodes =
        {
            "Username",
            "User",
            "Input",
            "InputText",
            "CreateNameInput",
            "CreateTagInput",
            "JoinTagInput",
            "GameName",
        };

        private static readonly string[] PlayerNameRoots =
        {
            "AdditionalTankSlot",
            "AISlot",
            "BracketSlot",
            "ClanMemberSlot",
            "GameSlot",
            "LobbyChatUserSlot",
            "PlayerSlot",
            "ResultTank",
            "TankTooltip",
            "TourneyPlayerSlot",
            "TwitchStream",
        };

        private static readonly string[] ClanTextRoots =
        {
            "HubScreen_Clan",
            "LeaderboardEntry",
            "LobbyChatUserSlot",
            "PlayerSlot",
            "TabSlot",
        };

        private static readonly string[] HostNameRoots =
        {
            "GameSlot",
            "TourneySlot",
        };

        public static bool ShouldTranslate(string hierarchyPath)
        {
            if (string.IsNullOrWhiteSpace(hierarchyPath))
                return true;

            string[] segments = NormalizeSegments(hierarchyPath);
            if (ContainsAny(segments, AlwaysUserTextNodes))
                return false;

            if (ContainsAny(segments, "Name") && ContainsAny(segments, PlayerNameRoots))
                return false;
            if (ContainsAny(segments, ClanTextRoots)
                && (ContainsAny(segments, "Clan") || ContainsAny(segments, "Tag")))
                return false;
            if (ContainsAny(segments, "Host") && ContainsAny(segments, HostNameRoots))
                return false;
            if (ContainsAny(segments, "Message") && ContainsAny(segments, "ClanMessageChunk"))
                return false;
            if (ContainsSequence(segments, "HubScreen_Clan", "Title", "Text"))
                return false;
            if (ContainsSequence(segments, "RoomOptions", "MiniMap", "Name"))
                return false;
            if (segments.Length == 2 && ContainsSequence(segments, "Title", "Text"))
                return false;

            return true;
        }

        private static string[] NormalizeSegments(string hierarchyPath)
        {
            string[] segments = hierarchyPath.Split('/');
            for (int i = 0; i < segments.Length; i++)
                segments[i] = NormalizeSegment(segments[i]);
            return segments;
        }

        private static string NormalizeSegment(string segment)
        {
            string trimmed = segment.Trim();
            int cloneSuffix = trimmed.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            return cloneSuffix < 0 ? trimmed : trimmed.Substring(0, cloneSuffix).TrimEnd();
        }

        private static bool ContainsAny(string[] segments, string nodeName)
        {
            for (int i = 0; i < segments.Length; i++)
            {
                if (string.Equals(segments[i], nodeName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool ContainsAny(string[] segments, string[] nodeNames)
        {
            for (int i = 0; i < segments.Length; i++)
            {
                for (int nodeIndex = 0; nodeIndex < nodeNames.Length; nodeIndex++)
                {
                    if (string.Equals(segments[i], nodeNames[nodeIndex], StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }

        private static bool ContainsSequence(string[] segments, params string[] sequence)
        {
            if (sequence.Length == 0 || segments.Length < sequence.Length)
                return false;

            for (int start = 0; start <= segments.Length - sequence.Length; start++)
            {
                bool matches = true;
                for (int offset = 0; offset < sequence.Length; offset++)
                {
                    if (!string.Equals(segments[start + offset], sequence[offset], StringComparison.OrdinalIgnoreCase))
                    {
                        matches = false;
                        break;
                    }
                }

                if (matches)
                    return true;
            }

            return false;
        }
    }
}
