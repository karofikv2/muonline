#nullable enable
using System;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Map
{
    /// <summary>
    /// Rankings of the private server: level, events, duels and bosses, players and clones together. The server's
    /// add-on answers <c>/xephang 1..4</c> with lines of the form <c>table|rank|name|class|kind|value|note</c>;
    /// kind T is the own character, N another player and C a clone.
    /// </summary>
    public sealed class RankingControl : UIControl
    {
        private const int MaxWidth = 860;
        private const int TwoColumnWidth = 720;
        private const int HeaderHeight = 44;
        private const int TabHeight = 40;
        private const int RowHeight = 40;
        private const int RowsPerColumn = 10;
        private const int Pad = 16;
        private const int CloseSize = 40;
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(4);
        private static readonly string[] s_tabs = { "Cấp độ", "Sự kiện", "Đấu tay đôi", "Săn boss" };
        private static readonly Color s_self = new(126, 208, 120);
        private static readonly Color[] s_medals = { new(255, 205, 84), new(205, 214, 222), new(214, 148, 92) };

        private readonly Rectangle[] _tabRects = new Rectangle[s_tabs.Length];
        private Rectangle _closeRect;
        private DateTime _asked;
        private long _closedAt;
        private int _tab;
        private int _columns = 1;

        public RankingControl()
        {
            AutoViewSize = false;
            Interactive = true;
            Visible = false;
            BackgroundColor = Color.Transparent;
            BorderThickness = 0;
        }

        public void Toggle()
        {
            // A tap on the button is also a tap outside the window, which has just closed it.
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
            int width = Math.Min(MaxWidth, UiScaler.VirtualSize.X - 40);
            _columns = width >= TwoColumnWidth ? 2 : 1;
            var size = new Point(width, HeaderHeight + TabHeight + RowsPerColumn * RowHeight + 8);
            ControlSize = size;
            ViewSize = size;
            X = (UiScaler.VirtualSize.X - size.X) / 2;
            Y = Math.Max(4, (UiScaler.VirtualSize.Y - size.Y) / 2);
            _closeRect = new Rectangle(X + size.X - CloseSize - 2, Y + 2, CloseSize, CloseSize);
            int tabWidth = size.X / s_tabs.Length;
            for (int i = 0; i < s_tabs.Length; i++)
                _tabRects[i] = new Rectangle(X + i * tabWidth, Y + HeaderHeight, tabWidth, TabHeight);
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

            Scene?.SetMouseInputConsumed();
            for (int i = 0; i < _tabRects.Length; i++)
            {
                if (_tabRects[i].Contains(mouse.Position) && i != _tab)
                {
                    _tab = i;
                    _asked = DateTime.MinValue;
                    return;
                }
            }

            if (_closeRect.Contains(mouse.Position) || !new Rectangle(X, Y, ControlSize.X, ControlSize.Y).Contains(mouse.Position))
            {
                Visible = false;
                _closedAt = Environment.TickCount64;
            }
        }

        private void Ask()
        {
            DateTime now = DateTime.UtcNow;
            TimeSpan sinceAsked = now - _asked;
            if (sinceAsked < RetryInterval || (HasTab(ServerNoticeList.Ranking.Lines) && sinceAsked < RefreshInterval))
                return;

            _asked = now;
            _ = MuGame.Network?.SendPublicChatMessageAsync($"/xephang {_tab + 1}");
        }

        // The list holds the answer for one tab at a time.
        private bool HasTab(string[] lines) => lines.Length > 0 && lines[0].StartsWith($"{_tab + 1}|", StringComparison.Ordinal);

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible)
                return;

            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            SpriteFont? title = GraphicsManager.GetUiFont(18f, out float titleScale);
            SpriteFont? big = GraphicsManager.GetUiFont(15f, out float bigScale);
            SpriteFont? small = GraphicsManager.GetUiFont(11.5f, out float smallScale);
            if (sb == null || pixel == null || title == null || big == null || small == null)
                return;

            var window = new Rectangle(X, Y, ControlSize.X, ControlSize.Y);
            sb.Draw(pixel, new Rectangle(window.X - 2, window.Y - 2, window.Width + 4, window.Height + 4), ModernHudTheme.AccentDim);
            sb.Draw(pixel, window, new Color(14, 13, 12) * 0.96f);

            Text(sb, title, "Bảng xếp hạng", window.X + Pad, window.Y + 10, titleScale, ModernHudTheme.TextGold);
            Vector2 x = title.MeasureString("X") * titleScale;
            Text(sb, title, "X", _closeRect.Center.X - x.X / 2f, _closeRect.Center.Y - x.Y / 2f, titleScale, ModernHudTheme.TextGold);

            for (int i = 0; i < s_tabs.Length; i++)
            {
                Rectangle tab = _tabRects[i];
                bool active = i == _tab;
                sb.Draw(pixel, tab, active ? ModernHudTheme.AccentDim * 0.55f : Color.White * 0.03f);
                sb.Draw(pixel, new Rectangle(tab.X, tab.Bottom - (active ? 3 : 1), tab.Width, active ? 3 : 1), active ? ModernHudTheme.Accent : ModernHudTheme.AccentDim);
                Vector2 size = big.MeasureString(s_tabs[i]) * bigScale;
                Text(sb, big, s_tabs[i], tab.Center.X - size.X / 2f, tab.Center.Y - size.Y / 2f, bigScale, active ? ModernHudTheme.TextGold : ModernHudTheme.TextGray);
            }

            int top = window.Y + HeaderHeight + TabHeight + 4;
            string[] lines = ServerNoticeList.Ranking.Lines;
            if (!HasTab(lines))
            {
                Text(sb, big, "Đang hỏi máy chủ...", window.X + Pad, top + 12, bigScale, ModernHudTheme.TextGray);
                return;
            }

            // With one column only the first ten fit; the own line comes last and takes the place of the tenth.
            int columnWidth = window.Width / _columns;
            int shown = Math.Min(lines.Length, RowsPerColumn * _columns);
            int own = Array.FindIndex(lines, line => line.Split('|') is { Length: > 4 } p && p[4] == "T");
            for (int i = 0; i < shown; i++)
            {
                string line = i == shown - 1 && own >= shown ? lines[own] : lines[i];
                var row = new Rectangle(window.X + i / RowsPerColumn * columnWidth, top + i % RowsPerColumn * RowHeight, columnWidth, RowHeight);
                DrawRow(sb, pixel, big, bigScale, small, smallScale, row, i, line.Split('|'));
            }

            if (_columns > 1)
                sb.Draw(pixel, new Rectangle(window.X + columnWidth, top + 4, 1, RowsPerColumn * RowHeight - 8), ModernHudTheme.AccentDim * 0.6f);
        }

        private static void DrawRow(SpriteBatch sb, Texture2D pixel, SpriteFont big, float bigScale, SpriteFont small, float smallScale, Rectangle row, int index, string[] parts)
        {
            if (parts.Length < 7)
                return;

            if (!int.TryParse(parts[1], out int rank) || rank == 0)
            {
                Text(sb, big, parts[5], row.X + Pad, row.Y + 10, bigScale, ModernHudTheme.TextGray);
                return;
            }

            bool self = parts[4] == "T";
            if (self)
            {
                sb.Draw(pixel, row, s_self * 0.14f);
                sb.Draw(pixel, new Rectangle(row.X, row.Y + 3, 3, row.Height - 6), s_self);
            }
            else if (index % 2 == 1)
            {
                sb.Draw(pixel, row, Color.White * 0.04f);
            }

            Color rankColor = rank <= s_medals.Length ? s_medals[rank - 1] : ModernHudTheme.TextGray;
            Vector2 rankSize = big.MeasureString(parts[1]) * bigScale;
            Text(sb, big, parts[1], row.X + 30 - rankSize.X / 2f, row.Y + (row.Height - rankSize.Y) / 2f, bigScale, rankColor);

            Color nameColor = self ? s_self : parts[4] == "N" ? ModernHudTheme.TextGold : ModernHudTheme.TextWhite;
            Text(sb, big, parts[2], row.X + 58, row.Y + 3, bigScale, nameColor);
            string kind = self ? "bạn" : parts[4] == "N" ? "người chơi" : "clone";
            Text(sb, small, $"{parts[3]}, {kind}", row.X + 58, row.Y + 22, smallScale, ModernHudTheme.TextGray);

            bool note = parts[6].Length > 0;
            TextRight(sb, big, parts[5], row.Right - Pad, row.Y + (note ? 3 : 10), bigScale, self ? s_self : ModernHudTheme.TextWhite);
            if (note)
                TextRight(sb, small, parts[6], row.Right - Pad, row.Y + 22, smallScale, ModernHudTheme.TextGray);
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
