#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Game.Hud;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Map
{
    /// <summary>
    /// A list which the private server's add-on sends as messages of the form <c>#NAME#index/count#text</c>.
    /// It disappears when the server sends a count of 0 or stops reporting.
    /// </summary>
    public sealed class ServerNoticeList
    {
        /// <summary>The living bosses, repeated every few seconds until the last one is gone.</summary>
        public static readonly ServerNoticeList Bosses = new("#BOSS#", TimeSpan.FromSeconds(15));

        /// <summary>
        /// The quest progress. The first character of a line tells its kind:
        /// * quest name, + finished requirement, - open requirement, &gt; where to go next.
        /// </summary>
        public static readonly ServerNoticeList Quests = new("#QUEST#", TimeSpan.FromSeconds(25));

        /// <summary>The events and their next start, sent when the event window asks for them.</summary>
        public static readonly ServerNoticeList Events = new("#EVENT#", TimeSpan.FromMinutes(10));

        /// <summary>One table of the ranking, sent when the ranking window asks for it.</summary>
        public static readonly ServerNoticeList Ranking = new("#RANK#", TimeSpan.FromMinutes(10));

        /// <summary>Level, stats and equipment of one character, sent when the details window asks for them.</summary>
        public static readonly ServerNoticeList Info = new("#INFO#", TimeSpan.FromMinutes(10));

        private readonly string _prefix;
        private readonly TimeSpan _lifetime;
        private string[] _pending = Array.Empty<string>();
        private string[] _lines = Array.Empty<string>();
        private DateTime _received;

        private ServerNoticeList(string prefix, TimeSpan lifetime)
        {
            _prefix = prefix;
            _lifetime = lifetime;
        }

        /// <summary>When the current lines arrived.</summary>
        public DateTime Received => _received;

        /// <summary>The current lines; empty when there is nothing to show.</summary>
        public string[] Lines => DateTime.UtcNow - _received < _lifetime ? _lines : Array.Empty<string>();

        /// <summary>Takes the message if it belongs to one of the lists.</summary>
        public static bool TryHandle(string message) => Bosses.TryTake(message) || Quests.TryTake(message) || Events.TryTake(message) || Ranking.TryTake(message) || Info.TryTake(message);

        private bool TryTake(string message)
        {
            if (message == null || !message.StartsWith(_prefix, StringComparison.Ordinal))
                return false;

            int slash = message.IndexOf('/', _prefix.Length);
            int end = slash < 0 ? -1 : message.IndexOf('#', slash);
            if (end < 0
                || !int.TryParse(message.AsSpan(_prefix.Length, slash - _prefix.Length), out int index)
                || !int.TryParse(message.AsSpan(slash + 1, end - slash - 1), out int count)
                || count is < 0 or > 20)
            {
                return true;
            }

            if (count == 0)
            {
                _lines = Array.Empty<string>();
                return true;
            }

            if (index == 0)
                _pending = new string[count];
            if (index < 0 || index >= _pending.Length || _pending.Length != count)
                return true;

            _pending[index] = message[(end + 1)..];
            if (index == count - 1 && Array.TrueForAll(_pending, line => line != null))
            {
                _lines = _pending;
                _received = DateTime.UtcNow;
                _pending = Array.Empty<string>();
            }

            return true;
        }
    }

    /// <summary>Shows the living bosses and the quest progress below the location bar.</summary>
    public sealed class BossNoticeControl : UIControl
    {
        private const float FontSize = 13f;
        private const int Gap = 6;
        private const int PadX = 8;
        private const int PadY = 5;

        private static readonly Color s_questDone = new(126, 208, 120);
        private static readonly Color s_questOpen = new(236, 232, 220);
        private static readonly Color s_questHint = new(127, 200, 230);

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
            // Shops, the vault and the chaos machine open on the same side of the screen.
            if (Status != GameControlStatus.Ready || !Visible || VirtualJoystickControl.IsCoveredByWindow)
                return;

            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            SpriteFont? font = GraphicsManager.GetUiFont(FontSize, out float scale);
            if (sb == null || pixel == null || font == null)
                return;

            Rectangle bar = _location.DisplayRectangle;
            int y = bar.Bottom + Gap;
            y = DrawPanel(sb, pixel, font, scale, bar.X, y, ServerNoticeList.Bosses.Lines, false);
            DrawPanel(sb, pixel, font, scale, bar.X, y, ServerNoticeList.Quests.Lines, true);
        }

        private static int DrawPanel(SpriteBatch sb, Texture2D pixel, SpriteFont font, float scale, int x, int top, string[] lines, bool quest)
        {
            if (lines.Length == 0)
                return top;

            float width = 0f;
            foreach (string line in lines)
                width = MathF.Max(width, font.MeasureString(Style(line, quest).Text).X * scale);

            float lineHeight = MathF.Ceiling(font.LineSpacing * scale) + 1f;
            var panel = new Rectangle(x, top, (int)MathF.Ceiling(width) + PadX * 2, (int)(lineHeight * lines.Length) + PadY * 2);

            sb.Draw(pixel, panel, Color.Black * 0.55f);
            sb.Draw(pixel, new Rectangle(panel.X, panel.Y, 2, panel.Height), ModernHudTheme.Accent);

            float y = panel.Y + PadY;
            foreach (string line in lines)
            {
                var (text, color) = Style(line, quest);
                var position = new Vector2(panel.X + PadX, y);
                sb.DrawString(font, text, position + Vector2.One, Color.Black * 0.8f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                y += lineHeight;
            }

            return panel.Bottom + Gap;
        }

        private static (string Text, Color Color) Style(string line, bool quest)
        {
            if (!quest || line.Length == 0)
                return (line, ModernHudTheme.TextGold);

            return line[0] switch
            {
                '*' => (line[1..], ModernHudTheme.TextGold),
                '+' => (line[1..], s_questDone),
                '-' => (line[1..], s_questOpen),
                '>' => (line[1..], s_questHint),
                _ => (line, s_questOpen),
            };
        }
    }
}
