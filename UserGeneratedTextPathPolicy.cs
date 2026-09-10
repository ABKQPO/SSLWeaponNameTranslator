using System;
using System.Collections.Generic;

namespace SSLWeaponNameTranslator
{
    public static class UserGeneratedTextPathPolicy
    {
        private static readonly HashSet<string> AlwaysUserTextNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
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

        private static readonly HashSet<string> PlayerNameRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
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

        private static readonly HashSet<string> ClanTextRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HubScreen_Clan",
            "LeaderboardEntry",
            "LobbyChatUserSlot",
            "PlayerSlot",
            "TabSlot",
        };

        private static readonly HashSet<string> HostNameRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "GameSlot",
            "TourneySlot",
        };

        public static bool ShouldPreserveText(string hierarchyPath)
        {
            if (string.IsNullOrEmpty(hierarchyPath))
                return false;

            string[] nodes = hierarchyPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = NormalizeNodeName(nodes[i]);
                if (AlwaysUserTextNodes.Contains(nodes[i]))
                    return true;
            }

            if (ContainsNode(nodes, "Name") && ContainsAny(nodes, PlayerNameRoots))
                return true;
            if (ContainsAny(nodes, ClanTextRoots)
                && (ContainsNode(nodes, "Clan") || ContainsNode(nodes, "Tag")))
                return true;
            if (ContainsNode(nodes, "Host") && ContainsAny(nodes, HostNameRoots))
                return true;
            if (ContainsNode(nodes, "Message") && ContainsNode(nodes, "ClanMessageChunk"))
                return true;
            if (ContainsSequence(nodes, "HubScreen_Clan", "Title", "Text"))
                return true;

            return false;
        }

        private static string NormalizeNodeName(string nodeName)
        {
            int cloneSuffix = nodeName.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            return cloneSuffix < 0 ? nodeName : nodeName.Substring(0, cloneSuffix).TrimEnd();
        }

        private static bool ContainsNode(string[] nodes, string nodeName)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                if (string.Equals(nodes[i], nodeName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool ContainsAny(string[] nodes, HashSet<string> candidates)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                if (candidates.Contains(nodes[i]))
                    return true;
            }

            return false;
        }

        private static bool ContainsSequence(string[] nodes, params string[] sequence)
        {
            if (sequence.Length == 0 || nodes.Length < sequence.Length)
                return false;

            for (int start = 0; start <= nodes.Length - sequence.Length; start++)
            {
                bool matches = true;
                for (int offset = 0; offset < sequence.Length; offset++)
                {
                    if (!string.Equals(nodes[start + offset], sequence[offset], StringComparison.OrdinalIgnoreCase))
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