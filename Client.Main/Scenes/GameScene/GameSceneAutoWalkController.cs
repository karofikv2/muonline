using System;
using System.Collections.Generic;
using System.Threading;
using Client.Main.Controllers;
using Client.Main.Controls;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Objects.Player;
using Microsoft.Xna.Framework;

namespace Client.Main.Scenes
{
    /// <summary>
    /// Walks the hero to a tile picked on the map window. The server accepts at most 15 steps per walk request, so
    /// the route is searched once and then walked in shorter legs. Any other movement or attack of the hero ends it.
    /// </summary>
    internal sealed class GameSceneAutoWalkController
    {
        private const int LegSteps = 12;             // below the 15 steps of a walk request
        private const int NextLegDistance = 2;       // tiles before the end of a leg at which the next one is sent
        private const int LostRouteDistance = 5;     // farther than this from the route: search again
        private const int MaxTargetCorrection = 15;  // tiles between the picked and the nearest reachable tile
        private const long MinRequestIntervalMs = 250;
        private const long StalledMs = 700;
        private const long GiveUpMs = 6000;
        private const long HelperStopTimeoutMs = 3000;

        private readonly GameScene _scene;
        private WalkableWorldControl _world;
        private CancellationTokenSource _search;
        private List<Vector2> _route;
        private int _progress;
        private int _legEnd;
        private bool _walking;
        private uint _expectedMoveCount;
        private long _lastRequestMs, _lastProgressMs, _helperDeadlineMs;

        public GameSceneAutoWalkController(GameScene scene) => _scene = scene;

        /// <summary>The tile being walked to, or null.</summary>
        public Vector2? Target { get; private set; }

        /// <summary>Tiles of the current route (null while it is searched) and the index the hero has reached.</summary>
        public IReadOnlyList<Vector2> Route => _route;
        public int Progress => _progress;

        public void WalkTo(Vector2 tile)
        {
            HeroObject hero = _scene.Hero;
            if (hero == null || !hero.IsAlive() || _scene.World is not WalkableWorldControl world)
                return;

            Cancel();
            _world = world;
            Target = tile;
            _helperDeadlineMs = 0;
            if (MuHelperState.IsRunning)
            {
                // The helper would walk back to its hunting spot.
                _helperDeadlineMs = Environment.TickCount64 + HelperStopTimeoutMs;
                _ = MuGame.Network?.GetCharacterService()?.SendMuHelperStatusChangeAsync(true);
            }

            StartSearch(hero, tile);
        }

        public void Cancel()
        {
            _search?.Cancel();
            _search = null;
            _route = null;
            Target = null;
            _walking = false;
        }

        public void Update()
        {
            if (Target == null)
                return;

            HeroObject hero = _scene.Hero;
            if (hero == null || !hero.IsAlive() || !ReferenceEquals(_scene.World, _world))
            {
                Cancel();
                return;
            }

            // Joystick, ground tap or skill approach: the player took over.
            if (_walking && (hero.LocalMoveRequestCount != _expectedMoveCount || hero.IsAttackOrSkillAnimationPlaying()))
            {
                Cancel();
                return;
            }

            long now = Environment.TickCount64;
            if (MuHelperState.IsRunning)
            {
                if (now > _helperDeadlineMs)
                    Cancel();
                return;
            }
            _helperDeadlineMs = 0;

            if (_route == null || hero.IsAttackOrSkillAnimationPlaying())
                return;

            var location = new Vector2((int)hero.Location.X, (int)hero.Location.Y);
            int last = _route.Count - 1;
            int nearest = FindNearest(location, out int distance);
            if (nearest > _progress || !_walking)
            {
                _progress = Math.Max(_progress, nearest);
                _lastProgressMs = now;
            }

            if (distance == 0 && _progress == last)
            {
                Cancel();
                return;
            }

            if (distance > LostRouteDistance)
            {
                Vector2 target = Target.Value;
                _route = null;
                _walking = false;
                StartSearch(hero, target);
                return;
            }

            if (now - _lastProgressMs > GiveUpMs)
            {
                Cancel();
                Say("Bị kẹt đường, đã dừng tự đi.");
                return;
            }

            bool legDone = !_walking || (_legEnd < last && _progress >= _legEnd - NextLegDistance);
            bool stalled = !hero.IsMoving && now - _lastRequestMs > StalledMs;
            if ((!legDone && !stalled) || now - _lastRequestMs < MinRequestIntervalMs)
                return;

            _legEnd = Math.Min(last, _progress + Math.Max(1, LegSteps - distance));
            _lastRequestMs = now;
            hero.MoveTo(_route[_legEnd]);
            _expectedMoveCount = hero.LocalMoveRequestCount;
            _walking = true;
        }

        private void StartSearch(HeroObject hero, Vector2 tile)
        {
            _search?.Cancel();
            var search = new CancellationTokenSource();
            _search = search;
            WalkableWorldControl world = _world;
            var start = new Vector2((int)hero.Location.X, (int)hero.Location.Y);
            _ = SearchAsync(start, tile, world, search);
        }

        private async System.Threading.Tasks.Task SearchAsync(Vector2 start, Vector2 tile, WalkableWorldControl world, CancellationTokenSource search)
        {
            CancellationToken token = search.Token;
            List<Vector2> route = null;
            try
            {
                route = await Pathfinding.RunBoundedAsync(t =>
                {
                    Vector2? goal = FindReachableTile(start, tile, world, t);
                    return goal is { } reachable && reachable != start ? Pathfinding.FindPath(start, reachable, world, t) : null;
                }, token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AutoWalk] Route search failed: {ex}");
            }

            MuGame.ScheduleOnMainThread(() =>
            {
                if (token.IsCancellationRequested || !ReferenceEquals(_search, search))
                    return;

                _search = null;
                if (route == null || route.Count == 0)
                {
                    Cancel();
                    Say("Không đi tới chỗ đó được.");
                    return;
                }

                _route = route;
                _progress = 0;
                _legEnd = 0;
                _walking = false;
                _lastRequestMs = 0;
                _lastProgressMs = Environment.TickCount64;
                Target = route[^1];
            });
        }

        /// <summary>The tile connected to <paramref name="start"/> which is closest to <paramref name="wanted"/>.</summary>
        private static Vector2? FindReachableTile(Vector2 start, Vector2 wanted, WorldControl world, CancellationToken token)
        {
            const int size = Constants.TERRAIN_SIZE;
            int startX = (int)start.X, startY = (int)start.Y, wantedX = (int)wanted.X, wantedY = (int)wanted.Y;
            if ((uint)startX >= size || (uint)startY >= size)
                return null;

            var visited = new bool[size * size];
            var queue = new Queue<int>();
            int startIndex = startY * size + startX;
            visited[startIndex] = true;
            queue.Enqueue(startIndex);
            int best = -1, bestDistance = MaxTargetCorrection * MaxTargetCorrection + 1;
            int expanded = 0;

            while (queue.Count > 0)
            {
                if ((expanded++ & 1023) == 0 && token.IsCancellationRequested)
                    return null;

                int index = queue.Dequeue();
                int x = index % size, y = index / size;
                int distance = (x - wantedX) * (x - wantedX) + (y - wantedY) * (y - wantedY);
                if (distance < bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                    if (distance == 0)
                        break;
                }

                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nextX = x + dx, nextY = y + dy;
                        if ((uint)nextX >= size || (uint)nextY >= size)
                            continue;

                        int next = nextY * size + nextX;
                        if (visited[next] || !world.IsWalkable(new Vector2(nextX, nextY)))
                            continue;

                        visited[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            return best < 0 ? null : new Vector2(best % size, best / size);
        }

        /// <summary>Route index near the reached one that is closest to the hero, and its distance in steps.</summary>
        private int FindNearest(Vector2 location, out int distance)
        {
            int from = Math.Max(0, _progress - 3), to = Math.Min(_route.Count - 1, _progress + LegSteps * 2);
            int best = from;
            distance = int.MaxValue;
            for (int i = from; i <= to; i++)
            {
                int d = (int)MathF.Max(MathF.Abs(_route[i].X - location.X), MathF.Abs(_route[i].Y - location.Y));
                if (d <= distance)
                {
                    distance = d;
                    best = i;
                }
            }
            return best;
        }

        private void Say(string message) => _scene.ChatLog?.AddMessage("System", message, MessageType.System);
    }
}
