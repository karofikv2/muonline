#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Core.Models;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ServerMessageType = MUnique.OpenMU.Network.Packets.ServerToClient.ServerMessage.MessageType;

namespace Client.Main.Controls.UI.Game.Map
{
    /// <summary>
    /// Challenges a player nearby to a duel, which otherwise needs ALT + right click on somebody standing next to the hero.
    /// Lists everybody in view, the nearest first. During a duel it offers to give up instead.
    /// </summary>
    public sealed class DuelListControl : UIControl
    {
        private const int Width = 420;
        private const int HeaderHeight = 44;
        private const int NoteHeight = 30;
        private const int RowHeight = 46;
        private const int MaxRows = 8;
        private const int Pad = 16;
        private const int CloseSize = 40;
        private const int MinLevel = 30;

        private List<PlayerScopeObject> _players = new();
        private Rectangle _closeRect;
        private double _refreshIn;

        public DuelListControl()
        {
            AutoViewSize = false;
            Interactive = true;
            Visible = false;
            BackgroundColor = Color.Transparent;
            BorderThickness = 0;
        }

        public void Toggle()
        {
            if (Visible)
            {
                Visible = false;
                return;
            }

            var state = MuGame.Network?.GetCharacterState();
            if (state == null)
                return;

            if (state.IsDuelActive)
            {
                RequestDialog.Show("Bỏ trận đấu này?",
                    () => _ = MuGame.Network?.GetCharacterService()?.SendDuelStopRequestAsync(),
                    acceptText: "Bỏ trận", rejectText: "Đấu tiếp");
                return;
            }

            if (state.Level < MinLevel)
            {
                Notify($"Phải từ cấp {MinLevel} mới đấu được.");
                return;
            }

            Refresh();
            Layout();
            Visible = true;
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
        }

        private void Notify(string message) =>
            (Scene as GameScene)?.ShowNotificationMessage(ServerMessageType.BlueNormal, message);

        private void Refresh()
        {
            _refreshIn = 1;
            var network = MuGame.Network;
            var state = network?.GetCharacterState();
            var scope = network?.GetScopeManager();
            _players = state == null || scope == null
                ? new List<PlayerScopeObject>()
                : scope.GetScopeItems(ScopeObjectType.Player)
                    .OfType<PlayerScopeObject>()
                    .Where(p => !string.IsNullOrEmpty(p.Name) && p.Name != state.Name)
                    .OrderBy(p => Math.Max(Math.Abs(p.PositionX - state.PositionX), Math.Abs(p.PositionY - state.PositionY)))
                    .ThenBy(p => p.Name, StringComparer.Ordinal)
                    .Take(MaxRows)
                    .ToList();
        }

        private void Layout()
        {
            var size = new Point(Math.Min(Width, UiScaler.VirtualSize.X - 32), HeaderHeight + NoteHeight + Math.Max(1, _players.Count) * RowHeight + 8);
            ControlSize = size;
            ViewSize = size;
            X = (UiScaler.VirtualSize.X - size.X) / 2;
            Y = Math.Max(4, (UiScaler.VirtualSize.Y - size.Y) / 2);
            _closeRect = new Rectangle(X + size.X - CloseSize - 2, Y + 2, CloseSize, CloseSize);
        }

        private Rectangle RowRect(int index) =>
            new(X, Y + HeaderHeight + NoteHeight + index * RowHeight, ControlSize.X, RowHeight);

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Visible)
                return;

            var mouse = MuGame.Instance.UiMouseState;
            bool justPressed = mouse.LeftButton == ButtonState.Pressed && MuGame.Instance.PrevUiMouseState.LeftButton == ButtonState.Released;
            if (!justPressed)
            {
                // Never reorder the rows in the frame of a tap.
                _refreshIn -= gameTime.ElapsedGameTime.TotalSeconds;
                if (_refreshIn <= 0)
                    Refresh();
                Layout();
                return;
            }

            Scene?.SetMouseInputConsumed();
            for (int i = 0; i < _players.Count; i++)
            {
                if (!RowRect(i).Contains(mouse.Position) || _closeRect.Contains(mouse.Position))
                    continue;

                Challenge(_players[i]);
                Visible = false;
                return;
            }

            if (_closeRect.Contains(mouse.Position) || !new Rectangle(X, Y, ControlSize.X, ControlSize.Y).Contains(mouse.Position))
                Visible = false;
        }

        private void Challenge(PlayerScopeObject player)
        {
            ushort id = player.Id;
            string name = player.Name;
            RequestDialog.Show($"Thách đấu {name}?\nAi được 10 điểm trước là thắng.",
                () =>
                {
                    _ = MuGame.Network?.GetCharacterService()?.SendDuelStartRequestAsync(id, name);
                    Notify($"Đã mời {name}, chờ vài giây.");
                },
                acceptText: "Đấu", rejectText: "Thôi");
        }

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible)
                return;

            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            SpriteFont? title = GraphicsManager.GetUiFont(18f, out float titleScale);
            SpriteFont? big = GraphicsManager.GetUiFont(15f, out float bigScale);
            SpriteFont? small = GraphicsManager.GetUiFont(12f, out float smallScale);
            if (sb == null || pixel == null || title == null || big == null || small == null)
                return;

            var window = new Rectangle(X, Y, ControlSize.X, ControlSize.Y);
            sb.Draw(pixel, new Rectangle(window.X - 2, window.Y - 2, window.Width + 4, window.Height + 4), ModernHudTheme.AccentDim);
            sb.Draw(pixel, window, new Color(14, 13, 12) * 0.96f);
            Text(sb, title, "Thách đấu", window.X + Pad, window.Y + 10, titleScale, ModernHudTheme.TextGold);
            Vector2 x = title.MeasureString("X") * titleScale;
            Text(sb, title, "X", _closeRect.Center.X - x.X / 2f, _closeRect.Center.Y - x.Y / 2f, titleScale, ModernHudTheme.TextGold);

            string note = _players.Count > 0 ? "Chạm vào tên để mời. Gần nhất ở trên." : "Không có ai ở gần. Ra bãi quái để tìm clone.";
            Text(sb, small, note, window.X + Pad, window.Y + HeaderHeight + 4, smallScale, ModernHudTheme.TextGray);

            for (int i = 0; i < _players.Count; i++)
            {
                Rectangle row = RowRect(i);
                if (i % 2 == 0)
                    sb.Draw(pixel, row, Color.White * 0.05f);

                PlayerScopeObject player = _players[i];
                Text(sb, big, player.Name, row.X + Pad, row.Y + 5, bigScale, ModernHudTheme.TextWhite);
                Text(sb, small, CharacterClassDatabase.GetClassName(player.Class), row.X + Pad, row.Y + 26, smallScale, ModernHudTheme.TextGray);
                Vector2 size = big.MeasureString("Đấu") * bigScale;
                Text(sb, big, "Đấu", row.Right - Pad - size.X, row.Y + (row.Height - size.Y) / 2f, bigScale, ModernHudTheme.TextGold);
            }
        }

        private static void Text(SpriteBatch sb, SpriteFont font, string text, float x, float y, float scale, Color color)
        {
            var position = new Vector2(MathF.Round(x), MathF.Round(y));
            sb.DrawString(font, text, position + Vector2.One, Color.Black * 0.8f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }
}
