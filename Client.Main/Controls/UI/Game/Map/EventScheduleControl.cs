#nullable enable
using System;
using System.Globalization;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Map
{
    /// <summary>
    /// The events of the private server with a countdown to their next start. The server's add-on answers /sukien
    /// with lines of the form <c>name|state|seconds|place</c>; state C waits for the start, M is open to enter
    /// and D is running, the seconds count down to the end of that state.
    /// </summary>
    public sealed class EventScheduleControl : UIControl
    {
        private const int MaxWidth = 640;
        private const int HeaderHeight = 44;
        private const int RowHeight = 46;
        private const int Pad = 16;
        private const int CloseSize = 40;
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);
        private static readonly Color s_open = new(126, 208, 120);
        private static readonly Color s_soon = new(255, 196, 92);
        private static readonly string[] s_days = { "CN", "T2", "T3", "T4", "T5", "T6", "T7" };

        private DateTime _asked;
        private Rectangle _closeRect;
        private long _closedAt;

        public EventScheduleControl()
        {
            AutoViewSize = false;
            Interactive = true;
            Visible = false;
            BackgroundColor = Color.Transparent;
            BorderThickness = 0;
        }

        public void Toggle()
        {
            // A tap on the clock button is also a tap outside the window, which has just closed it.
            if (Visible || Environment.TickCount64 - _closedAt < 300)
            {
                Visible = false;
                return;
            }

            Visible = true;

            _asked = DateTime.MinValue;
            Layout();
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
        }

        private void Layout()
        {
            int rows = Math.Max(3, ServerNoticeList.Events.Lines.Length);
            var size = new Point(Math.Min(MaxWidth, UiScaler.VirtualSize.X - 40), HeaderHeight + rows * RowHeight + 8);
            ControlSize = size;
            ViewSize = size;
            X = (UiScaler.VirtualSize.X - size.X) / 2;
            Y = Math.Max(4, (UiScaler.VirtualSize.Y - size.Y) / 2);
            _closeRect = new Rectangle(X + size.X - CloseSize - 2, Y + 2, CloseSize, CloseSize);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Visible)
                return;

            Layout();
            Ask();

            var mouse = MuGame.Instance.UiMouseState;
            bool justPressed = mouse.LeftButton == ButtonState.Pressed && MuGame.Instance.PrevUiMouseState.LeftButton == ButtonState.Released;
            if (!justPressed)
                return;

            var window = new Rectangle(X, Y, ControlSize.X, ControlSize.Y);
            Scene?.SetMouseInputConsumed();
            if (_closeRect.Contains(mouse.Position) || !window.Contains(mouse.Position))
            {
                Visible = false;
                _closedAt = Environment.TickCount64;
            }
        }

        // Asks on opening, once a minute, and when a countdown has run out.
        private void Ask()
        {
            DateTime now = DateTime.UtcNow;
            TimeSpan sinceAsked = now - _asked;
            if (sinceAsked < RetryInterval)
                return;

            var events = ServerNoticeList.Events;
            bool expired = events.Lines.Length == 0;
            foreach (string line in events.Lines)
                expired |= TryParse(line, out _, out _, out double seconds, out _) && Remaining(seconds) <= TimeSpan.Zero;
            if (!expired && sinceAsked < RefreshInterval)
                return;

            _asked = now;
            _ = MuGame.Network?.SendPublicChatMessageAsync("/sukien");
        }

        private static TimeSpan Remaining(double seconds) =>
            TimeSpan.FromSeconds(seconds) - (DateTime.UtcNow - ServerNoticeList.Events.Received);

        private static bool TryParse(string line, out string name, out char state, out double seconds, out string place)
        {
            string[] parts = line.Split('|');
            name = parts[0];
            state = parts.Length > 1 && parts[1].Length > 0 ? parts[1][0] : 'C';
            place = parts.Length > 3 ? parts[3] : string.Empty;
            seconds = 0;
            return parts.Length > 3 && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        }

        private static string Countdown(TimeSpan left)
        {
            if (left < TimeSpan.Zero)
                left = TimeSpan.Zero;
            return left.TotalHours >= 1
                ? $"{(int)left.TotalHours} giờ {left.Minutes:00} phút"
                : $"{left.Minutes:00}:{left.Seconds:00}";
        }

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible)
                return;

            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            SpriteFont? title = GraphicsManager.GetUiFont(18f, out float titleScale);
            SpriteFont? big = GraphicsManager.GetUiFont(16f, out float bigScale);
            SpriteFont? small = GraphicsManager.GetUiFont(12.5f, out float smallScale);
            if (sb == null || pixel == null || title == null || big == null || small == null)
                return;

            var window = new Rectangle(X, Y, ControlSize.X, ControlSize.Y);
            sb.Draw(pixel, new Rectangle(window.X - 2, window.Y - 2, window.Width + 4, window.Height + 4), ModernHudTheme.AccentDim);
            sb.Draw(pixel, window, new Color(14, 13, 12) * 0.96f);
            sb.Draw(pixel, new Rectangle(window.X, window.Y + HeaderHeight - 1, window.Width, 1), ModernHudTheme.AccentDim);

            Text(sb, title, "Giờ sự kiện", window.X + Pad, window.Y + 10, titleScale, ModernHudTheme.TextGold);
            Vector2 x = title.MeasureString("X") * titleScale;
            Text(sb, title, "X", _closeRect.Center.X - x.X / 2f, _closeRect.Center.Y - x.Y / 2f, titleScale, ModernHudTheme.TextGold);

            string[] lines = ServerNoticeList.Events.Lines;
            if (lines.Length == 0)
            {
                Text(sb, big, "Đang hỏi máy chủ...", window.X + Pad, window.Y + HeaderHeight + 14, bigScale, ModernHudTheme.TextGray);
                return;
            }

            float y = window.Y + HeaderHeight;
            for (int i = 0; i < lines.Length; i++, y += RowHeight)
            {
                if (!TryParse(lines[i], out string name, out char state, out double seconds, out string place))
                    continue;

                if (i % 2 == 1)
                    sb.Draw(pixel, new Rectangle(window.X, (int)y, window.Width, RowHeight), Color.White * 0.04f);

                TimeSpan left = Remaining(seconds);
                DateTime at = DateTime.Now + left;
                string main = Countdown(left);
                string note = state switch
                {
                    'M' => "Đang mở cửa, còn",
                    'D' => "Đang diễn ra, còn",
                    _ when left.TotalHours >= 20 => $"{s_days[(int)at.DayOfWeek]} lúc {at:HH:mm}",
                    _ => $"lúc {at:HH:mm}",
                };
                Color color = state is 'M' or 'D' ? s_open
                    : left.TotalMinutes <= 15 ? s_soon
                    : ModernHudTheme.TextWhite;

                if (state is 'M' or 'D')
                    sb.Draw(pixel, new Rectangle(window.X, (int)y + 4, 3, RowHeight - 8), s_open);

                Text(sb, big, name, window.X + Pad, y + 4, bigScale, ModernHudTheme.TextGold);
                Text(sb, small, place, window.X + Pad, y + 25, smallScale, ModernHudTheme.TextGray);
                // While an event runs, its note leads the countdown; otherwise the clock time stands below it.
                TextRight(sb, big, main, window.Right - Pad, y + (state == 'C' ? 4 : 21), bigScale, color);
                TextRight(sb, small, note, window.Right - Pad, y + (state == 'C' ? 25 : 5), smallScale, state == 'C' ? ModernHudTheme.TextGray : color);
            }
        }

        private static void TextRight(SpriteBatch sb, SpriteFont font, string text, float right, float y, float scale, Color color) =>
            Text(sb, font, text, right - font.MeasureString(text).X * scale, y, scale, color);

        private static void Text(SpriteBatch sb, SpriteFont font, string text, float x, float y, float scale, Color color)
        {
            var position = new Vector2(MathF.Round(x), MathF.Round(y));
            sb.DrawString(font, text, position + Vector2.One, Color.Black * 0.8f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }
}
