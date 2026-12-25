using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DevForge
{
    /// <summary>dialogues.json 的一組 NPC 支線對話。</summary>
    public sealed class DialogueDef
    {
        public string QuestId { get; set; } = "";
        public List<string> Lines { get; set; } = new List<string>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }
    }
}
