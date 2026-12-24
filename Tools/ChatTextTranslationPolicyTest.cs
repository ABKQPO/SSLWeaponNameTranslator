using System;
using SSLWeaponNameTranslator;

namespace SSLWeaponNameTranslator.Tests
{
    internal static class ChatTextTranslationPolicyTest
    {
        private static int Main()
        {
            AssertChatFalse("HUD/GameChatBox/GameChatChunkMessage(Clone)/Message",
                "live game chat messages must not be translated");
            AssertChatFalse("Lobby/LobbyChatBox/LobbyChatChunkMC(Clone)/LobbyChatChunkMCMessage(Clone)/Message",
                "lobby chat messages must not be translated");
            AssertChatFalse("Room/ChatBox/RoomChatChunkPrefab(Clone)/RoomChatChunkMessage(Clone)/Message",
                "room chat messages must not be translated");
            AssertChatFalse("Tournament/ChatBox/TournamentChatChunkPrefab(Clone)/TournamentChatChunkMessage(Clone)/Message",
                "tournament chat messages must not be translated");
            AssertChatFalse("World/Tank(Clone)/ChatBubble(Clone)/Text",
                "tank chat bubbles must not be translated");
            AssertChatFalse("Results/ResultTank(Clone)/ChatBubble/Text",
                "result chat bubbles must not be translated");
            AssertChatFalse("Results/ResultsChat/InputText", "results chat input must not be translated");

            AssertUserFalse("HUD/Tank/Username", "tank player names must not be translated");
            AssertUserFalse("HUD/TurnTotalsSlot/Username", "turn total player names must not be translated");
            AssertUserFalse("HUD/PlayerSlot(Clone)/Name", "player slot names must not be translated");
            AssertUserFalse("HUD/PlayerSlot(Clone)/Clan/Tag", "clan tags must not be translated");
            AssertUserFalse("Lobby/GameSlot(Clone)/Name", "lobby room names must not be translated");
            AssertUserFalse("Lobby/GameSlot(Clone)/Host", "host names must not be translated");
            AssertUserFalse("Game/GameName", "user-defined game names must not be translated");
            AssertUserFalse("Room/RoomOptions/MiniMap/Name", "room names must not be translated");
            AssertUserFalse("Title/Text", "room name editor text must not be translated");
            AssertUserFalse("Clans/ClanMessageChunk/Message", "clan messages must not be translated");
            AssertUserFalse("HubScreen_Clan/Popup/CreateNameInput", "user input fields must not be translated");

            AssertChatTrue("WeaponPanel/WeaponName", "weapon panel names must remain translatable");
            AssertChatTrue("Options/ChatSettings/Title", "chat settings labels must remain translatable");
            AssertUserTrue("HUD/BigWeaponSlot/Name", "weapon names must remain translatable");
            AssertUserTrue("Room/RoomOptions/MiniMap/XP", "non-user room values may remain translatable");

            Console.WriteLine("Chat and user-generated text translation policy tests passed.");
            return 0;
        }

        private static void AssertChatFalse(string hierarchyPath, string message)
        {
            if (ChatTextTranslationPolicy.ShouldTranslate(hierarchyPath))
                Fail(message);
        }

        private static void AssertChatTrue(string hierarchyPath, string message)
        {
            if (!ChatTextTranslationPolicy.ShouldTranslate(hierarchyPath))
                Fail(message);
        }

        private static void AssertUserFalse(string hierarchyPath, string message)
        {
            if (UserGeneratedTextTranslationPolicy.ShouldTranslate(hierarchyPath))
                Fail(message);
        }

        private static void AssertUserTrue(string hierarchyPath, string message)
        {
            if (!UserGeneratedTextTranslationPolicy.ShouldTranslate(hierarchyPath))
                Fail(message);
        }

        private static void Fail(string message)
        {
            Console.Error.WriteLine(message);
            Environment.Exit(1);
        }
    }
}
