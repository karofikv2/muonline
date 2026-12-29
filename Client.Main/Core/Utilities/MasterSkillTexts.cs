using System;
using System.Collections.Generic;
using System.Linq;

namespace Client.Main.Core.Utilities
{
    /// <summary>Vietnamese names of the master skills and the short code drawn in a node without an icon.</summary>
    public static class MasterSkillTexts
    {
        private static readonly Dictionary<string, (string Name, string Code)> Passives = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Durability Reduction (1)"] = ("Đồ lâu hỏng 1", "BỀN1"),
            ["Durability Reduction (2)"] = ("Đồ lâu hỏng 2", "BỀN2"),
            ["Durability Reduction (3)"] = ("Đồ lâu hỏng 3", "BỀN3"),
            ["Durability Reduction(3)"] = ("Đồ lâu hỏng 3", "BỀN3"),
            ["PvP Defence Rate Inc"] = ("Tăng né khi đánh người", "NÉ+"),
            ["Increase PvP Defense Rate"] = ("Tăng né khi đánh người", "NÉ+"),
            ["Maximum SD increase"] = ("Tăng SD tối đa", "SD"),
            ["Increase Maximum SD"] = ("Tăng SD tối đa", "SD"),
            ["Automatic Mana Rec Inc"] = ("Tự hồi mana nhanh hơn", "HMN"),
            ["Increase Mana Recovery Rate"] = ("Tự hồi mana nhanh hơn", "HMN"),
            ["Poison Resistance Inc"] = ("Kháng độc", "ĐỘC"),
            ["Increase Poison Resistance"] = ("Kháng độc", "ĐỘC"),
            ["Lightning Resistance Inc"] = ("Kháng sét", "SÉT"),
            ["Increase Lightning Resistance"] = ("Kháng sét", "SÉT"),
            ["Ice Resistance Increase"] = ("Kháng băng", "BĂNG"),
            ["Increase Ice Resistance"] = ("Kháng băng", "BĂNG"),
            ["SD Recovery Speed Inc"] = ("Hồi SD nhanh hơn", "HSD"),
            ["Increase SD Recovery Rate"] = ("Hồi SD nhanh hơn", "HSD"),
            ["Automatic HP Rec Inc"] = ("Tự hồi máu nhanh hơn", "HHP"),
            ["Increase HP Recovery Rate"] = ("Tự hồi máu nhanh hơn", "HHP"),
            ["Automatic AG Rec Inc"] = ("Tự hồi AG nhanh hơn", "HAG"),
            ["Increases AG Recovery Rate"] = ("Tự hồi AG nhanh hơn", "HAG"),
            ["Defense Increase"] = ("Tăng phòng thủ", "THỦ"),
            ["Increases Defense"] = ("Tăng phòng thủ", "THỦ"),
            ["Defense Success Rate Inc"] = ("Tăng tỉ lệ né", "NÉ"),
            ["Increase Defense Success Rate"] = ("Tăng tỉ lệ né", "NÉ"),
            ["Attack Succ Rate Inc"] = ("Tăng tỉ lệ đánh trúng", "TRÚNG"),
            ["Increase Attack Success Rate"] = ("Tăng tỉ lệ đánh trúng", "TRÚNG"),
            ["Maximum Life Increase"] = ("Tăng máu tối đa", "HP"),
            ["Increase Maximum HP"] = ("Tăng máu tối đa", "HP"),
            ["Maximum Mana Increase"] = ("Tăng mana tối đa", "MN"),
            ["Increase Maximum Mana"] = ("Tăng mana tối đa", "MN"),
            ["PvP Attack Rate"] = ("Tăng đánh trúng người", "TR+"),
            ["Increase PvP Attack Rate"] = ("Tăng đánh trúng người", "TR+"),
            ["Mana Reduction"] = ("Chiêu tốn ít mana hơn", "-MN"),
            ["Decrease Mana"] = ("Chiêu tốn ít mana hơn", "-MN"),
            ["Monster Attack SD Inc"] = ("Giết quái hồi SD", "QSD"),
            ["Recover SD from Monster Kills"] = ("Giết quái hồi SD", "QSD"),
            ["Monster Attack Life Inc"] = ("Giết quái hồi máu", "QHP"),
            ["Recover HP from Monster Kills"] = ("Giết quái hồi máu", "QHP"),
            ["Monster Attack Mana Inc"] = ("Giết quái hồi mana", "QMN"),
            ["Recover Mana Monster Kills"] = ("Giết quái hồi mana", "QMN"),
            ["Minimum Attack Power Inc"] = ("Tăng sát thương thấp nhất", "ST"),
            ["Minimum Att Power Inc"] = ("Tăng sát thương thấp nhất", "ST"),
            ["Increase Minimum Attack Power"] = ("Tăng sát thương thấp nhất", "ST"),
            ["Minimum Wizardry Inc"] = ("Tăng sát thương phép thấp nhất", "PHÉP"),
            ["Minimum Wiz/Curse Inc"] = ("Tăng sát thương phép thấp nhất", "PHÉP"),
            ["Command Attack Inc"] = ("Mệnh lệnh tăng sát thương", "ML"),
            ["Weapon Mastery"] = ("Tinh thông vũ khí", "VK"),
            ["Magic Mastery"] = ("Tinh thông phép", "PHÉP"),
            ["Two-handed Sword Stren"] = ("Mạnh kiếm hai tay", "K2"),
            ["Two-handed Sword Mast"] = ("Tinh thông kiếm hai tay", "K2+"),
            ["One-handed Sword Stren"] = ("Mạnh kiếm một tay", "K1"),
            ["One-handed Sword Mast"] = ("Tinh thông kiếm một tay", "K1+"),
            ["Mace Strengthener"] = ("Mạnh chùy", "CHÙY"),
            ["Mace Mastery"] = ("Tinh thông chùy", "CHÙY+"),
            ["Spear Strengthener"] = ("Mạnh giáo", "GIÁO"),
            ["Spear Mastery"] = ("Tinh thông giáo", "GIÁO+"),
            ["One-handed Staff Stren"] = ("Mạnh gậy một tay", "G1"),
            ["One-handed Staff Mast"] = ("Tinh thông gậy một tay", "G1+"),
            ["Two-handed Staff Stren"] = ("Mạnh gậy hai tay", "G2"),
            ["Two-handed Staff Mast"] = ("Tinh thông gậy hai tay", "G2+"),
            ["Shield Strengthener"] = ("Mạnh khiên", "KHIÊN"),
            ["Shield Mastery"] = ("Tinh thông khiên", "KHIÊN+"),
            ["Bow Strengthener"] = ("Mạnh cung", "CUNG"),
            ["Bow Mastery"] = ("Tinh thông cung", "CUNG+"),
            ["Crossbow Strengthener"] = ("Mạnh nỏ", "NỎ"),
            ["Crossbow Mastery"] = ("Tinh thông nỏ", "NỎ+"),
            ["Stick Strengthener"] = ("Mạnh trượng", "TRƯ"),
            ["Stick Mastery"] = ("Tinh thông trượng", "TRƯ+"),
            ["Scepter Strengthener"] = ("Mạnh quyền trượng", "QT"),
            ["Scepter Mastery"] = ("Tinh thông quyền trượng", "QT+"),
            ["Use Scepter : Pet Str"] = ("Quyền trượng tăng sức thú", "THÚ"),
            ["Equipped Weapon Strengthener"] = ("Mạnh vũ khí đang cầm", "VK"),
            ["Equipped Weapon Mastery"] = ("Tinh thông vũ khí đang cầm", "VK+"),
            ["Pet Durability Str"] = ("Thú lâu hỏng", "THÚ"),
            ["Dark Horse Streng (1)"] = ("Mạnh Dark Horse", "NGỰA"),
            ["Dark Spirit Str"] = ("Mạnh Dark Raven 1", "QUẠ1"),
            ["Dark Spirit Str (2)"] = ("Mạnh Dark Raven 2", "QUẠ2"),
            ["Dark Spirit Str (3)"] = ("Mạnh Dark Raven 3", "QUẠ3"),
            ["Summoned Monster Str (1)"] = ("Mạnh quái gọi ra 1", "GỌI1"),
            ["Summoned Monster Str (2)"] = ("Mạnh quái gọi ra 2", "GỌI2"),
            ["Fire Tome Strengthener"] = ("Mạnh sách lửa", "LỬA"),
            ["Fire Tome Mastery"] = ("Tinh thông sách lửa", "LỬA+"),
            ["Wind Tome Strengthener"] = ("Mạnh sách gió", "GIÓ"),
            ["Wind Tome Mastery"] = ("Tinh thông sách gió", "GIÓ+"),
            ["Lightning Tome Stren"] = ("Mạnh sách sét", "SÉT"),
            ["Lightning Tome Mastery"] = ("Tinh thông sách sét", "SÉT+"),
            ["Other World Tome Streng"] = ("Mạnh sách dị giới", "DỊ"),
            ["Other World Tome Mastery"] = ("Tinh thông sách dị giới", "DỊ+"),
        };

        private static readonly Dictionary<ushort, ServerMasterSkills.Entry> ByNumber = BuildIndex();

        private static Dictionary<ushort, ServerMasterSkills.Entry> BuildIndex()
        {
            var index = new Dictionary<ushort, ServerMasterSkills.Entry>();
            foreach (var entry in ServerMasterSkills.All)
                index.TryAdd(entry.Number, entry);
            return index;
        }

        public static bool IsMasterSkill(ushort number) => ByNumber.ContainsKey(number);

        /// <summary>The normal skill a master skill builds on, or 0 for a passive one.</summary>
        public static ushort GetBaseSkill(ushort number)
        {
            for (int depth = 0; depth < 5 && ByNumber.TryGetValue(number, out var entry); depth++)
            {
                if (entry.Replaced == 0 || entry.Replaced == number)
                    return 0;
                number = entry.Replaced;
            }
            return number;
        }

        /// <summary>Strengthened skills look and sound like the normal skill.</summary>
        public static ushort GetVisualSkill(ushort number)
            => IsMasterSkill(number) && GetBaseSkill(number) is var skill and not 0 ? skill : number;

        public static string GetName(ushort number)
        {
            if (!ByNumber.TryGetValue(number, out var entry))
                return SkillDatabase.GetSkillName(number);
            if (Passives.TryGetValue(entry.Name, out var passive))
                return passive.Name;

            ushort baseSkill = GetBaseSkill(number);
            if (baseSkill == 0)
                return entry.Name;
            bool mastery = entry.Name.Contains("Mast", StringComparison.OrdinalIgnoreCase) || entry.Name.Contains("Mas", StringComparison.Ordinal)
                || entry.Name.Contains("Profic", StringComparison.OrdinalIgnoreCase);
            return $"{(mastery ? "Tinh thông" : "Mạnh")} {SkillDatabase.GetSkillName(baseSkill)}";
        }

        /// <summary>Up to five characters for a node without an icon.</summary>
        public static string GetCode(ushort number)
        {
            if (!ByNumber.TryGetValue(number, out var entry))
                return string.Empty;
            if (Passives.TryGetValue(entry.Name, out var passive))
                return passive.Code;
            ushort baseSkill = GetBaseSkill(number);
            string name = baseSkill != 0 ? SkillDatabase.GetSkillName(baseSkill) : entry.Name;
            return new string(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3).Select(w => char.ToUpperInvariant(w[0])).ToArray());
        }
    }
}
