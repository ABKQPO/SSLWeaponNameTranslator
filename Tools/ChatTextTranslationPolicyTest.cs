using System;

namespace SSLWeaponNameTranslator.Tests
{
    internal static class ChatTextTranslationPolicyTest
    {
        private static int Main()
        {
            AssertFalse("ResultsChat/InputText", "results chat input must not be translated");
            AssertFalse("Canvas/Chat/Scroll View/Viewport/Content/Message", "chat history must not be translated");
            AssertFalse("HUD/ChatBox/MessageText", "chat box messages must not be translated");
            AssertFalse("HUD/GameChatBox/ChunkHolder/ChatChunk(Clone)/GameChatChunkMessage(Clone)",
                "live game chat messages must not be translated");
            AssertFalse("ChatBubble(Clone)/Text", "tank chat bubbles must not be translated");
            AssertTrue("WeaponPanel/WeaponName", "weapon panel names must remain translatable");
            AssertTrue("Options/ChatSettings/Title", "chat settings labels must remain translatable");

            Console.WriteLine("Chat text translation policy regression tests passed.");
            return 0;
        }

        private static void AssertFalse(string hierarchyPath, string message)
        {
            if (ChatTextTranslationPolicy.ShouldTranslate(hierarchyPath))
                Fail(message);
        }

        private static void AssertTrue(string hierarchyPath, string message)
        {
            if (!ChatTextTranslationPolicy.ShouldTranslate(hierarchyPath))
                Fail(message);
        }

        private static void Fail(string message)
        {
            Console.Error.WriteLine(message);
            Environment.Exit(1);
        }
    }
}
