using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DevForge
{
    /// <summary>
    /// character.json 的資料模型，欄位跟遊戲的 PlayerState 保持一致。
    /// 保留 JsonExtensionData，未來遊戲新增欄位（例如聲望、靈石）時工坊不會把它吃掉。
    /// </summary>
    public sealed class CharacterData
    {
        public string Name { get; set; } = "";
        public string Realm { get; set; } = "";
        public int Level { get; set; } = 1;
        public int Hp { get; set; } = 100;
        public int Mana { get; set; } = 50;
        public int Attack { get; set; } = 20;
        public int Defense { get; set; } = 15;

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Extra { get; set; }

        public CharacterData Clone()
        {
            return new CharacterData
            {
                Name = Name,
                Realm = Realm,
                Level = Level,
                Hp = Hp,
                Mana = Mana,
                Attack = Attack,
                Defense = Defense,
                Extra = Extra
            };
        }

        /// <summary>給健檢與畫面用的一行摘要。</summary>
        public string Summary()
        {
            return $"{Name}（{Realm}）　等級 {Level}　HP {Hp}　靈力 {Mana}　攻擊 {Attack}　防禦 {Defense}";
        }
    }
}
