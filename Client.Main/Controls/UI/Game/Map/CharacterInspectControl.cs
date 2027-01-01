#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Core.Utilities.ItemTooltip;
using Client.Main.Models;
using Client.Main.Objects.Player;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ServerMessageType = MUnique.OpenMU.Network.Packets.ServerToClient.ServerMessage.MessageType;

namespace Client.Main.Controls.UI.Game.Map
{
    /// <summary>
    /// Shows level, stat points and equipment of another character. The private server's add-on answers <c>/xem name</c>
    /// with lines: <c>N|name|class|level|master|C or N|guild</c>, <c>D|str|agi|vit|ene|cmd</c>,
    /// <c>C|health|shield|mana|damage|wizardry|defense|speed</c>, <c>I|slot|item data in hex</c> and <c>X|name</c> if nobody was found.
    /// </summary>
    public sealed class CharacterInspectControl : UIControl
    {
        private const int Width = 640;
        private const int Height = 428;
        private const int HeaderHeight = 44;
        private const int Pad = 16;
        private const int CloseSize = 40;
        private const int StatsX = 348;
        private const int StatRow = 24;
        private const float TextSize = 14f;
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(4);

        // Same arrangement as in the own inventory: slot number, area inside the equipment panel, glyph of the empty slot.
        private static readonly (byte Slot, Rectangle Area, string Glyph)[] s_slots =
        {
            (8, new Rectangle(0, 0, 74, 76), "pet"),
            (2, new Rectangle(118, 0, 76, 76), "helm"),
            (7, new Rectangle(206, 0, 106, 76), "wings"),
            (0, new Rectangle(0, 86, 74, 126), "weapon"),
            (9, new Rectangle(78, 86, 36, 36), "pendant"),
            (3, new Rectangle(118, 86, 76, 126), "armor"),
            (1, new Rectangle(238, 86, 74, 126), "shield"),
            (5, new Rectangle(0, 222, 74, 76), "gloves"),
            (10, new Rectangle(78, 222, 36, 36), "ring"),
            (4, new Rectangle(118, 222, 76, 76), "pants"),
            (11, new Rectangle(198, 222, 36, 36), "ring"),
            (6, new Rectangle(238, 222, 74, 76), "boots"),
        };

        private readonly Dictionary<byte, InventoryItem> _items = new();
        private readonly Dictionary<byte, byte[]> _itemData = new();
        private readonly ItemTextureCache _textures = new();
        private readonly List<(string Label, string Value)> _stats = new();
        private string _name = string.Empty;
        private string _subtitle = string.Empty;
        private string _note = string.Empty;
        private DateTime _asked;
        private DateTime _shown;
        private bool _loaded;
        private int _selected = -1;
        private Rectangle _closeRect;
        private Rectangle _duelRect;
        private Rectangle _partyRect;

        public CharacterInspectControl()
        {
            AutoViewSize = false;
            Interactive = true;
            Visible = false;
            BackgroundColor = Color.Transparent;
            BorderThickness = 0;
        }

        public void Open(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return;

            _name = name;
            _subtitle = string.Empty;
            _note = "Đang hỏi máy chủ...";
            _items.Clear();
            _itemData.Clear();
            _stats.Clear();
            _textures.Clear();
            _selected = -1;
            _loaded = false;
            _shown = DateTime.UtcNow;
            _asked = DateTime.MinValue;
            Layout();
            Visible = true;
            BringToFront();
            SoundController.Instance.PlayBuffer("Sound/iCreateWindow.wav");
        }

        private void Layout()
        {
            var size = new Point(Width, Height);
            ControlSize = size;
            ViewSize = size;
            X = Math.Max(4, (UiScaler.VirtualSize.X - size.X) / 2);
            Y = Math.Max(4, (UiScaler.VirtualSize.Y - size.Y) / 2);
            _closeRect = new Rectangle(X + size.X - CloseSize - 2, Y + 2, CloseSize, CloseSize);
            int buttonY = Y + Height - Pad - 40;
            _duelRect = new Rectangle(X + Pad, buttonY, 150, 40);
            _partyRect = new Rectangle(_duelRect.Right + 12, buttonY, 150, 40);
        }

        private Rectangle SlotRect(int index)
        {
            Rectangle area = s_slots[index].Area;
            area.Offset(X + Pad, Y + HeaderHeight + 10);
            return area;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Visible)
                return;

            Layout();
            if (!_loaded)
            {
                Read();
                if (!_loaded && DateTime.UtcNow - _asked >= RetryInterval)
                {
                    _asked = DateTime.UtcNow;
                    _ = MuGame.Network?.SendPublicChatMessageAsync($"/xem {_name}");
                }
            }

            var mouse = MuGame.Instance.UiMouseState;
            bool justPressed = mouse.LeftButton == ButtonState.Pressed && MuGame.Instance.PrevUiMouseState.LeftButton == ButtonState.Released;
            if (!justPressed)
                return;

            Scene?.SetMouseInputConsumed();
            for (int i = 0; i < s_slots.Length; i++)
            {
                if (!SlotRect(i).Contains(mouse.Position))
                    continue;
                _selected = _selected == i || !_items.ContainsKey(s_slots[i].Slot) ? -1 : i;
                return;
            }

            if (_selected >= 0)
            {
                _selected = -1; // the first tap elsewhere only closes the item description
                if (!_closeRect.Contains(mouse.Position))
                    return;
            }

            if (_loaded && _duelRect.Contains(mouse.Position))
            {
                WithTarget(id => RequestDialog.Show($"Thách đấu {_name}?\nAi được 10 điểm trước là thắng.",
                    () =>
                    {
                        _ = MuGame.Network?.GetCharacterService()?.SendDuelStartRequestAsync(id, _name);
                        Notify($"Đã mời {_name}, chờ vài giây.");
                    },
                    acceptText: "Đấu", rejectText: "Thôi"));
            }
            else if (_loaded && _partyRect.Contains(mouse.Position))
            {
                WithTarget(id =>
                {
                    _ = MuGame.Network?.GetCharacterService()?.SendPartyInviteAsync(id);
                    Notify($"Đã mời {_name} vào nhóm.");
                });
            }
            else if (_closeRect.Contains(mouse.Position) || !new Rectangle(X, Y, Width, Height).Contains(mouse.Position))
            {
                Visible = false;
            }
        }

        private void WithTarget(Action<ushort> action)
        {
            Visible = false;
            var players = (Scene as GameScene)?.World?.Players;
            for (int i = 0; players != null && i < players.Count; i++)
            {
                if (players[i]?.Name == _name)
                {
                    action(players[i].NetworkId);
                    return;
                }
            }

            Notify($"{_name} đã đi xa, lại gần rồi thử lại.");
        }

        private void Notify(string message) =>
            (Scene as GameScene)?.ShowNotificationMessage(ServerMessageType.BlueNormal, message);

        private void Read()
        {
            var answer = ServerNoticeList.Info;
            string[] lines = answer.Lines;
            if (lines.Length == 0 || answer.Received < _shown)
                return;

            string[] head = lines[0].Split('|');
            if (head.Length < 2 || !string.Equals(head[1], _name, StringComparison.OrdinalIgnoreCase))
                return;

            _loaded = true;
            if (head[0] != "N" || head.Length < 7)
            {
                _note = "Không tìm thấy nhân vật này, có thể vừa thoát game.";
                return;
            }

            _note = string.Empty;
            string level = head[4] is "0" or "" ? head[3] : $"{head[3]} + {head[4]} Master";
            _subtitle = head[5] == "C" ? $"{head[2]}, clone" : head[2];
            _stats.Add(("Cấp", level));
            if (head[6].Length > 0)
                _stats.Add(("Bang", head[6]));

            foreach (string line in lines)
            {
                string[] p = line.Split('|');
                switch (p[0])
                {
                    case "D" when p.Length >= 6:
                        Stat("Sức mạnh", p[1]);
                        Stat("Nhanh nhẹn", p[2]);
                        Stat("Thể lực", p[3]);
                        Stat("Năng lượng", p[4]);
                        if (p[5] != "0")
                            Stat("Mệnh lệnh", p[5]);
                        break;
                    case "C" when p.Length >= 8:
                        Stat("Máu", p[1]);
                        Stat("Khiên", p[2]);
                        Stat("Mana", p[3]);
                        Stat("Sát thương", p[4]);
                        if (p[5].Length > 0)
                            Stat("Sát thương phép", p[5]);
                        Stat("Phòng thủ", p[6]);
                        Stat("Tốc độ đánh", p[7]);
                        break;
                    case "I" when p.Length >= 3 && byte.TryParse(p[1], out byte slot):
                        try
                        {
                            byte[] data = Convert.FromHexString(p[2]);
                            _itemData[slot] = data;
                            if (PlayerShopUi.CreateItem(data, Point.Zero) is { } item)
                                _items[slot] = item;
                        }
                        catch (FormatException)
                        {
                            // A damaged line only hides this one item.
                        }

                        break;
                }
            }
        }

        private void Stat(string label, string value) =>
            _stats.Add((label, long.TryParse(value, out long number) ? number.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) : value));

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible)
                return;

            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            if (sb == null || pixel == null)
                return;

            var scope = PlayerShopUi.BeginUiBatch();
            try
            {
                var window = new Rectangle(X, Y, Width, Height);
                sb.Draw(pixel, new Rectangle(window.X - 2, window.Y - 2, window.Width + 4, window.Height + 4), ModernHudTheme.AccentDim);
                sb.Draw(pixel, window, new Color(14, 13, 12) * 0.97f);
                PlayerShopUi.DrawText(sb, _name, new Vector2(window.X + Pad, window.Y + 10), ModernHudTheme.TextGold, 18f);
                PlayerShopUi.DrawText(sb, _subtitle, new Vector2(window.X + Pad + PlayerShopUi.Measure(_name, 18f).X + 14, window.Y + 14), ModernHudTheme.TextGray, TextSize);
                PlayerShopUi.DrawTextCentered(sb, "X", _closeRect, ModernHudTheme.TextGold, 18f);

                for (int i = 0; i < s_slots.Length; i++)
                {
                    Rectangle rect = SlotRect(i);
                    bool worn = _items.TryGetValue(s_slots[i].Slot, out var item);
                    OrnateItemUi.EquipSlot(sb, rect, s_slots[i].Glyph, !worn, i == _selected, false, 1f);
                    if (worn)
                        PlayerShopUi.DrawItem(sb, _textures, item!, Fit(item!, rect), i == _selected, false, gameTime, 1f);
                }

                int x = window.X + StatsX;
                int y = window.Y + HeaderHeight + 10;
                if (_note.Length > 0)
                {
                    PlayerShopUi.DrawText(sb, PlayerShopUi.Ellipsize(_note, TextSize, Width - StatsX - Pad), new Vector2(x, y), ModernHudTheme.TextGray, TextSize);
                    return;
                }

                foreach (var (label, value) in _stats)
                {
                    PlayerShopUi.DrawText(sb, label, new Vector2(x, y), ModernHudTheme.TextGray, TextSize);
                    float width = PlayerShopUi.Measure(value, TextSize).X;
                    PlayerShopUi.DrawText(sb, value, new Vector2(window.Right - Pad - width, y), ModernHudTheme.TextWhite, TextSize);
                    y += StatRow;
                }

                PlayerShopUi.DrawButton(sb, _duelRect, "Thách đấu", false, true, ModernHudTheme.Accent, 1f);
                PlayerShopUi.DrawButton(sb, _partyRect, "Mời nhóm", false, true, ModernHudTheme.Accent, 1f);
            }
            finally
            {
                scope?.Dispose();
            }
        }

        public override void DrawAfter(GameTime gameTime)
        {
            base.DrawAfter(gameTime);
            var sb = GraphicsManager.Instance?.Sprite;
            if (!Visible || _selected < 0 || sb == null || !_items.TryGetValue(s_slots[_selected].Slot, out var item))
                return;

            // The lines of ancient sets depend on what this character wears, not on the own equipment.
            var lines = ItemUiHelper.BuildTooltipLines(item, new ItemTooltipContext { IsEquipped = true, WornItems = _itemData });
            var scope = PlayerShopUi.BeginUiBatch();
            try
            {
                PlayerShopUi.DrawTooltip(sb, lines, item, SlotRect(_selected));
            }
            finally
            {
                scope?.Dispose();
            }
        }

        /// <summary>The largest area with the proportions of the item inside its slot.</summary>
        private static Rectangle Fit(InventoryItem item, Rectangle slot)
        {
            int columns = Math.Max(1, item.Definition.Width);
            int rows = Math.Max(1, item.Definition.Height);
            int cell = Math.Max(8, Math.Min((slot.Width - 8) / columns, (slot.Height - 8) / rows));
            return new Rectangle(slot.Center.X - cell * columns / 2, slot.Center.Y - cell * rows / 2, cell * columns, cell * rows);
        }
    }

    /// <summary>A small button which appears for a few seconds where a character was tapped and opens its details.</summary>
    public sealed class CharacterInspectHint : UIControl
    {
        private const int Height = 44;
        private const float TextSize = 15f;
        private const long ShownMs = 4000;

        private readonly CharacterInspectControl _window;
        private string _name = string.Empty;
        private long _until;

        public CharacterInspectHint(CharacterInspectControl window)
        {
            _window = window;
            AutoViewSize = false;
            Interactive = true;
            Visible = false;
            BackgroundColor = Color.Transparent;
            BorderThickness = 0;
        }

        public void Offer(string name, Point position)
        {
            if (string.IsNullOrWhiteSpace(name))
                return;

            _name = name;
            _until = Environment.TickCount64 + ShownMs;
            var size = new Point((int)PlayerShopUi.Measure(Caption, TextSize).X + 32, Height);
            ControlSize = size;
            ViewSize = size;

            // Above the finger, inside the screen.
            X = Math.Clamp(position.X - size.X / 2, 4, Math.Max(4, UiScaler.VirtualSize.X - size.X - 4));
            Y = Math.Clamp(position.Y - size.Y - 36, 4, Math.Max(4, UiScaler.VirtualSize.Y - size.Y - 4));
            Visible = true;
            BringToFront();
        }

        private string Caption => $"Xem {_name}";

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Visible)
                return;

            if (Environment.TickCount64 > _until || _window.Visible)
            {
                Visible = false;
                return;
            }

            var mouse = MuGame.Instance.UiMouseState;
            bool justPressed = mouse.LeftButton == ButtonState.Pressed && MuGame.Instance.PrevUiMouseState.LeftButton == ButtonState.Released;
            if (justPressed && new Rectangle(X, Y, ControlSize.X, ControlSize.Y).Contains(mouse.Position))
            {
                Scene?.SetMouseInputConsumed();
                Visible = false;
                _window.Open(_name);
            }
        }

        public override void Draw(GameTime gameTime)
        {
            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            if (Status != GameControlStatus.Ready || !Visible || sb == null || pixel == null)
                return;

            var scope = PlayerShopUi.BeginUiBatch();
            try
            {
                var rect = new Rectangle(X, Y, ControlSize.X, ControlSize.Y);
                sb.Draw(pixel, new Rectangle(rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2), ModernHudTheme.Accent);
                sb.Draw(pixel, rect, new Color(14, 13, 12));
                PlayerShopUi.DrawTextCentered(sb, Caption, rect, ModernHudTheme.TextGold, TextSize);
            }
            finally
            {
                scope?.Dispose();
            }
        }
    }
}
