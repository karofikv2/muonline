using System;
using System.Collections.Generic;
using System.Reflection;
using Client.Main.Core.Utilities;

namespace Client.Main.Controls.UI.Loading
{
    /// <summary>Chooses the loading illustration and display name for a destination world, and holds loading tips.</summary>
    public static class LoadingArt
    {
        public const string Town = "town";

        // First match wins; keys are lower-case fragments of the world type name (e.g. "DeviasWorld").
        private static readonly (string Art, string[] Keys)[] Themes =
        {
            ("underwater", new[] { "atlans", "abyss", "underwater" }),
            ("snow", new[] { "devias", "raklion", "ice" }),
            ("forest", new[] { "noria", "elveland", "crywolf", "swamp", "ferea", "aida" }),
            ("desert", new[] { "tarkan", "kanturu", "karutan", "vulcanus", "blaze", "nars" }),
            ("dungeon", new[]
            {
                "dungeon", "tower", "kalima", "barracks", "refuge", "bloodcastle", "chaoscastle", "devilsquare",
                "illusion", "doppelganger", "acheron", "debenter", "boss"
            }),
        };

        /// <summary>Art key under <c>Ornate/Loading/</c> for the world; the town art when nothing matches.</summary>
        public static string ForWorld(Type worldType)
        {
            string name = worldType?.Name.ToLowerInvariant() ?? string.Empty;
            foreach (var (art, keys) in Themes)
                foreach (string key in keys)
                    if (name.Contains(key, StringComparison.Ordinal))
                        return art;
            return Town;
        }

        /// <summary>Player-facing map name from <see cref="WorldInfoAttribute"/>, or the type name without "World".</summary>
        public static string DisplayName(Type worldType)
        {
            if (worldType == null)
                return null;

            var info = worldType.GetCustomAttribute<WorldInfoAttribute>();
            if (!string.IsNullOrWhiteSpace(info?.DisplayName))
                return info.DisplayName;

            string name = worldType.Name;
            return name.EndsWith("World", StringComparison.Ordinal) ? name[..^5] : name;
        }

        /// <summary>Tips about real client features, shown in rotation while loading.</summary>
        public static IReadOnlyList<string> Tips { get; } = new[]
        {
            "Bấm biểu tượng menu để mở cài đặt và chọn nhân vật.",
            "Chạm vào món đồ dưới đất để nhặt.",
            "Tự đánh (nút Guide) có thể tự nhặt ngọc và đồ xịn.",
            "Trong túi đồ, giữ vào món đồ để dùng.",
            "Bấm nút Forge để chuyển map.",
            "Chạm tên map ở góc trên để mở bản đồ, chạm tiếp để tự đi tới.",
            "Đánh theo nhóm thì cả nhóm cùng nhận kinh nghiệm.",
            "Bấm nút Nhóm để mời người đứng gần vào nhóm.",
            "Chaos Castle cần vé Armor of Guardsman, giữ vào vé trong túi để vào.",
            "Máy chậm thì giảm Độ nét 3D trong Cài đặt.",
            "Đổi giao diện Modern hoặc Classic trong Cài đặt > Giao diện.",
        };
    }
}
