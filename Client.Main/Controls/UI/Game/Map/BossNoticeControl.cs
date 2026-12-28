#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Map
{
    /// <summary>
    /// The list of living bosses which the private server's add-on sends every few seconds as messages of the form
    /// <c>#BOSS#index/count#text</c>. It runs dry (and the panel disappears) when the last boss is gone.
    /// </summary>
    public static class BossNotice
    {
        private const string Prefix = "#BOSS#";
        private static readonly TimeSpan s_lifetime = TimeSpan.FromSeconds(15);
        private static string[] s_pending = Array.Empty<string>();
        private static string[] s_lines = Array.Empty<string>();
        private static DateTime s_received;

        /// <summary>The current lines; empty when there is no boss or the server stopped reporting.</summary>
        public static string[] Lines => DateTime.UtcNow - s_received < s_lifetime ? s_lines : Array.Empty<string>();

        /// <summary>Takes the message if it belongs to the boss list.</summary>
        public static bool TryHandle(string message)
        {
            if (message == null || !message.StartsWith(Prefix, StringComparison.Ordinal))
                return false;

            int slash = message.IndexOf('/', Prefix.Length);
            int end = slash < 0 ? -1 : message.IndexOf('#', slash);
            if (end < 0
                || !int.TryParse(message.AsSpan(Prefix.Length, slash - Prefix.Length), out int index)
                || !int.TryParse(message.AsSpan(slash + 1, end - slash - 1), out int count)
                || count is < 0 or > 20)
            {
                return true;
            }

            if (count == 0)
            {
                s_lines = Array.Empty<string>();
                return true;
            }

            if (index == 0)
                s_pending = new string[count];
            if (index < 0 || index >= s_pending.Length || s_pending.Length != count)
                return true;

            s_pending[index] = message[(end + 1)..];
            if (index == count - 1 && Array.TrueForAll(s_pending, line => line != null))
            {
                s_lines = s_pending;
                s_received = DateTime.UtcNow;
                s_pending = Array.Empty<string>();
            }

            return true;
        }
    }

    /// <summary>Shows the living bosses with their coordinates below the location bar.</summary>
    public sealed class BossNoticeControl : UIControl
    {
        private const float FontSize = 13f;
        private const int Gap = 6;
        private const int PadX = 8;
        private const int PadY = 5;

        private readonly CurrentLocationControl _location;

        public BossNoticeControl(CurrentLocationControl location)
        {
            _location = location;
            AutoViewSize = false;
            Interactive = false;
            BackgroundColor = Color.Transparent;
            BorderThickness = 0;
        }

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible)
                return;

            string[] lines = BossNotice.Lines;
            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            SpriteFont? font = GraphicsManager.GetUiFont(FontSize, out float scale);
            if (lines.Length == 0 || sb == null || pixel == null || font == null)
                return;

            float width = 0f;
            foreach (string line in lines)
                width = MathF.Max(width, font.MeasureString(line).X * scale);

            float lineHeight = MathF.Ceiling(font.LineSpacing * scale) + 1f;
            Rectangle bar = _location.DisplayRectangle;
            var panel = new Rectangle(
                bar.X,
                bar.Bottom + Gap,
                (int)MathF.Ceiling(width) + PadX * 2,
                (int)(lineHeight * lines.Length) + PadY * 2);

            sb.Draw(pixel, panel, Color.Black * 0.55f);
            sb.Draw(pixel, new Rectangle(panel.X, panel.Y, 2, panel.Height), ModernHudTheme.Accent);

            float y = panel.Y + PadY;
            foreach (string line in lines)
            {
                var position = new Vector2(panel.X + PadX, y);
                sb.DrawString(font, line, position + Vector2.One, Color.Black * 0.8f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, line, position, ModernHudTheme.TextGold, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                y += lineHeight;
            }
        }
    }
}
