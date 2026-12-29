#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game.Common
{
    /// <summary>
    /// Tap rules shared by the item windows: one tap shows an item, two taps take or move it, holding still is a third action.
    /// </summary>
    internal static class ItemTap
    {
        private const long DoubleTapMs = 450;
        private const long HoldMs = 550;
        private const float HoldTolerance = 14f;
        private const long ReservationMs = 1000;

        private static readonly List<(object Owner, Rectangle Area, long Until)> Reserved = new();
        private static object? _owner;
        private static int _slot = -1;
        private static long _pressedAt;
        private static Point _pressedPos;
        private static bool _holding;

        /// <summary>Call when the finger goes down on an item. True on the second tap of the same item.</summary>
        public static bool Press(object owner, int slot, Point position)
        {
            long now = Environment.TickCount64;
            if (ReferenceEquals(_owner, owner) && _slot == slot && now - _pressedAt <= DoubleTapMs)
            {
                Reset();
                return true;
            }

            _owner = owner;
            _slot = slot;
            _pressedAt = now;
            _pressedPos = position;
            _holding = true;
            return false;
        }

        /// <summary>Call every frame while the finger stays down. True once, when it has rested long enough on the same item.</summary>
        public static bool Held(object owner, int slot, Point position)
        {
            if (!_holding || !ReferenceEquals(_owner, owner))
                return false;

            if (_slot != slot || Vector2.Distance(position.ToVector2(), _pressedPos.ToVector2()) > HoldTolerance)
            {
                _holding = false;
                return false;
            }

            if (Environment.TickCount64 - _pressedAt < HoldMs)
                return false;

            Reset();
            return true;
        }

        /// <summary>Call when the finger is up, so that a later press starts a new hold.</summary>
        public static void Release(object owner)
        {
            if (ReferenceEquals(_owner, owner))
                _holding = false;
        }

        public static void Reset()
        {
            _owner = null;
            _slot = -1;
            _holding = false;
        }

        /// <summary>
        /// First free place in a grid. The place is kept for a moment, because the item only appears there once the
        /// server has answered and a second quick move must not aim at the same squares.
        /// </summary>
        public static bool TryReserve(object owner, int columns, int rows, int width, int height,
            Func<Point, bool> canPlace, out Point slot, int rowOffset = 0)
        {
            long now = Environment.TickCount64;
            Reserved.RemoveAll(r => r.Until < now);

            for (int y = 0; y + height <= rows; y++)
            {
                for (int x = 0; x + width <= columns; x++)
                {
                    var candidate = new Point(x, y);
                    var area = new Rectangle(x, y + rowOffset, width, height);
                    if (Reserved.Exists(r => ReferenceEquals(r.Owner, owner) && r.Area.Intersects(area)) || !canPlace(candidate))
                        continue;

                    Reserved.Add((owner, area, now + ReservationMs));
                    slot = candidate;
                    return true;
                }
            }

            slot = new Point(-1, -1);
            return false;
        }
    }
}
