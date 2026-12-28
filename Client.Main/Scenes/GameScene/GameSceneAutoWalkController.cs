using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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
    /// <para>
    /// The client data (Season 20) and the server (Season 6) disagree about some tiles. The server answers a walk
    /// request with the tile it really walks to, which is short of the requested one when a step is blocked there:
    /// such a tile is remembered and the route is searched again around it.
    /// </para>
    /// </summary>
    internal sealed class GameSceneAutoWalkController
    {
        private const int Size = Constants.TERRAIN_SIZE;
        private const int LegSteps = 12;             // below the 15 steps of a walk request
        private const int NextLegDistance = 4;       // tiles before the end of a leg at which the next one is sent
        private const int MaxTargetCorrection = 15;  // tiles between the picked and the nearest reachable tile
        private const int MaxRejects = 8;            // position corrections by the server before giving up
        private const int MaxSearches = 80;
        private const long AnswerTimeoutMs = 900;
        private const long StalledMs = 700;
        private const long RejectPauseMs = 350;
        private const long HelperStopTimeoutMs = 3000;

        // Tiles the server refused, by world: they stay valid for the whole session.
        private static readonly Dictionary<int, HashSet<int>> ServerBlockedTiles = new();

        private readonly GameScene _scene;
        private readonly HashSet<int> _avoidedTiles = new(); // for the current walk only
        private WalkableWorldControl _world;
        private CancellationTokenSource _search;
        private List<Vector2> _route;
        private List<Vector2> _leg;
        private Vector2 _legStart;
        private Vector2 _wanted;
        private int _progress;
        private int _legEnd;
        private bool _walking;
        private bool _awaitingAnswer;
        private int _rejects, _searches, _stalls;
        private uint _expectedMoveCount;
        private long _lastRequestMs, _pauseUntilMs, _helperDeadlineMs;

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
            _wanted = tile;
            Target = tile;
            _avoidedTiles.Clear();
            _rejects = _searches = _stalls = 0;
            _pauseUntilMs = 0;
            _helperDeadlineMs = 0;
            if (MuHelperState.IsRunning)
            {
                // The helper would walk back to its hunting spot.
                _helperDeadlineMs = Environment.TickCount64 + HelperStopTimeoutMs;
                _ = MuGame.Network?.GetCharacterService()?.SendMuHelperStatusChangeAsync(true);
            }

            StartSearch(hero);
        }

        public void Cancel()
        {
            _search?.Cancel();
            _search = null;
            _route = null;
            _leg = null;
            Target = null;
            _walking = false;
            _awaitingAnswer = false;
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

            if (_route == null || now < _pauseUntilMs || hero.IsAttackOrSkillAnimationPlaying())
                return;

            int index = FindOnRoute(TileOf(hero.Location));
            if (index < 0)
            {
                // Pulled off the route (or it was searched from a tile the hero has already left).
                StartSearch(hero);
                return;
            }

            _progress = index;
            int last = _route.Count - 1;
            if (index == last)
            {
                Cancel();
                return;
            }

            bool answered = !_awaitingAnswer || now - _lastRequestMs > AnswerTimeoutMs;
            bool legDone = !_walking || (_legEnd < last && index >= _legEnd - NextLegDistance);
            bool stalled = _walking && !hero.IsMoving && now - _lastRequestMs > StalledMs;
            if (!answered || (!legDone && !stalled))
                return;

            if (stalled && ++_stalls > MaxRejects)
            {
                GiveUp();
                return;
            }

            _legEnd = Math.Min(last, index + LegSteps);
            _legStart = _route[index];
            _leg = _route.GetRange(index + 1, _legEnd - index);
            _lastRequestMs = now;
            _awaitingAnswer = true;
            hero.FollowPath(_leg);
            _expectedMoveCount = hero.LocalMoveRequestCount;
            _walking = true;
        }

        /// <summary>The server confirmed a walk of the hero: <paramref name="tile"/> is where it lets the walk end.</summary>
        public void OnServerWalk(Vector2 tile)
        {
            if (!_awaitingAnswer || _leg == null || Target == null)
                return;

            int index = _leg.IndexOf(tile);
            if (index < 0)
                return; // answer to an earlier request

            _awaitingAnswer = false;
            if (index >= _leg.Count - 1)
                return;

            if (!ServerBlockedTiles.TryGetValue(_world.WorldIndex, out HashSet<int> blocked))
                ServerBlockedTiles[_world.WorldIndex] = blocked = new HashSet<int>();
            blocked.Add(IndexOf(_leg[index + 1]));
            if (_scene.Hero is { } hero)
                StartSearch(hero);
        }

        /// <summary>The server refused a walk and put the hero back to <paramref name="tile"/>.</summary>
        public void OnServerPosition(Vector2 tile)
        {
            if (Target == null || _scene.Hero is not { } hero)
                return;

            if (++_rejects > MaxRejects)
            {
                GiveUp();
                return;
            }

            // Refused although both sides agree on the position: the first step is the problem.
            if (_awaitingAnswer && _leg is { Count: > 0 } && tile == _legStart)
                _avoidedTiles.Add(IndexOf(_leg[0]));

            _awaitingAnswer = false;
            _pauseUntilMs = Environment.TickCount64 + RejectPauseMs;
            StartSearch(hero);
        }

        private void GiveUp()
        {
            _scene.Hero?.ClearPath();
            Cancel();
            Say("Bị kẹt đường, đã dừng tự đi.");
        }

        private void StartSearch(HeroObject hero)
        {
            _search?.Cancel();
            _route = null;
            _leg = null;
            _walking = false;
            _awaitingAnswer = false;
            if (++_searches > MaxSearches)
            {
                GiveUp();
                return;
            }

            var search = new CancellationTokenSource();
            _search = search;
            var refused = new HashSet<int>(_avoidedTiles);
            if (ServerBlockedTiles.TryGetValue(_world.WorldIndex, out HashSet<int> blocked))
                refused.UnionWith(blocked);
            _ = SearchAsync(TileOf(hero.Location), _wanted, _world, refused, search);
        }

        private async Task SearchAsync(Vector2 start, Vector2 wanted, WalkableWorldControl world, HashSet<int> refused, CancellationTokenSource search)
        {
            CancellationToken token = search.Token;
            List<Vector2> route = null;
            try
            {
                route = await Pathfinding.RunBoundedAsync(t => FindRoute(start, wanted, world, refused, t), token).ConfigureAwait(false);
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
                if (route == null)
                {
                    Cancel();
                    Say("Không đi tới chỗ đó được.");
                    return;
                }

                _route = route;
                _progress = 0;
                _legEnd = 0;
                Target = route[^1];
            });
        }

        /// <summary>
        /// Route from <paramref name="start"/> (included) to the reachable tile closest to <paramref name="wanted"/>.
        /// Tiles next to an obstacle cost more, which keeps the hero off edges the server may see differently.
        /// </summary>
        private static List<Vector2> FindRoute(Vector2 start, Vector2 wanted, WorldControl world, HashSet<int> refused, CancellationToken token)
        {
            int startX = (int)start.X, startY = (int)start.Y, wantedX = (int)wanted.X, wantedY = (int)wanted.Y;
            if (startX < 0 || startY < 0 || startX >= Size || startY >= Size)
                return null;

            var walkable = new bool[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    walkable[y * Size + x] = world.IsWalkable(new Vector2(x, y));
            foreach (int index in refused)
                walkable[index] = false;

            var costs = new int[Size * Size];
            Array.Fill(costs, int.MaxValue);
            var parents = new int[Size * Size];
            var done = new bool[Size * Size];
            var open = new PriorityQueue<int, int>();
            int startIndex = startY * Size + startX;
            costs[startIndex] = 0;
            parents[startIndex] = -1;
            open.Enqueue(startIndex, 0);
            int best = -1, bestDistance = MaxTargetCorrection * MaxTargetCorrection + 1, expanded = 0;

            while (open.TryDequeue(out int index, out _))
            {
                if (done[index])
                    continue;
                done[index] = true;
                if ((expanded++ & 1023) == 0 && token.IsCancellationRequested)
                    return null;

                int x = index % Size, y = index / Size;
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
                        if (nextX < 0 || nextY < 0 || nextX >= Size || nextY >= Size)
                            continue;

                        int next = nextY * Size + nextX;
                        if (done[next] || !walkable[next])
                            continue;

                        int cost = costs[index] + (dx != 0 && dy != 0 ? 14 : 10) + (IsNextToObstacle(walkable, nextX, nextY) ? 8 : 0);
                        if (cost >= costs[next])
                            continue;

                        costs[next] = cost;
                        parents[next] = index;
                        open.Enqueue(next, cost);
                    }
                }
            }

            if (best < 0)
                return null;

            var route = new List<Vector2>();
            for (int index = best; index >= 0; index = parents[index])
                route.Add(new Vector2(index % Size, index / Size));
            route.Reverse();
            return route;
        }

        private static bool IsNextToObstacle(bool[] walkable, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nextX = x + dx, nextY = y + dy;
                    if (nextX < 0 || nextY < 0 || nextX >= Size || nextY >= Size || !walkable[nextY * Size + nextX])
                        return true;
                }
            }
            return false;
        }

        /// <summary>Index of a tile on the route, searched around the part being walked; -1 when it is not there.</summary>
        private int FindOnRoute(Vector2 tile)
        {
            int to = Math.Min(_route.Count - 1, _progress + LegSteps * 2);
            for (int i = Math.Max(0, _progress - LegSteps); i <= to; i++)
            {
                if (_route[i] == tile)
                    return i;
            }
            return -1;
        }

        private static Vector2 TileOf(Vector2 location) => new((int)location.X, (int)location.Y);
        private static int IndexOf(Vector2 tile) => (int)tile.Y * Size + (int)tile.X;
        private void Say(string message) => _scene.ChatLog?.AddMessage("Hệ thống", message, MessageType.System);
    }
}
