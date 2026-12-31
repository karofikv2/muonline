using Client.Main.Controls;
using Client.Main.Core.Client;
using Microsoft.Xna.Framework;
using static Client.Main.Core.Client.CastleSiegeManager;

namespace Client.Main.Objects.Player
{
    /// <summary>
    /// Which players the hero may attack. A phone has no Ctrl key to force an attack: enemies of a duel, of the castle
    /// siege and of Chaos Castle are always targets, everybody else only after switching <see cref="ForceAttack"/> on.
    /// </summary>
    internal static class PvpTargets
    {
        /// <summary>The attack buttons pick a player over a monster within this distance (tiles).</summary>
        private const float PreferredRange = 8f;

        // Side of a player on the castle siege map: the server shows it as a magic effect (14 defense, 15-17 attack).
        private const byte FirstSideEffect = 14;
        private const byte LastSideEffect = 17;

        /// <summary>Attack any player outside of safe zones, with the usual penalty for killing.</summary>
        public static bool ForceAttack { get; set; }

        public static bool IsEnemy(PlayerObject player)
        {
            var network = MuGame.Network;
            var state = network?.GetCharacterState();
            if (state == null || player == null || player.IsMainWalker || player.IsDead || player.NetworkId == state.Id || player.World == null)
                return false;

            if (state.IsDuelActive)
            {
                ushort enemy = state.GetDuelPlayerId(CharacterState.DuelPlayerType.Enemy);
                return enemy != 0 && player.NetworkId == enemy;
            }

            if (state.MapId is >= 18 and <= 23 or 53) // Chaos Castle 1-7
                return true;

            var siege = network.GetCastleSiegeManager();
            if (state.MapId == SiegeMapId && siege != null && siege.Side != JoinSide.None)
            {
                var side = GetSiegeSide(network, player.NetworkId);
                return side != JoinSide.None ? side != siege.Side : !IsFriend(network, player.NetworkId);
            }

            return ForceAttack && !IsFriend(network, player.NetworkId);
        }

        /// <summary>The closest enemy player in reach of the attack buttons, or null.</summary>
        public static PlayerObject FindNearest(WorldControl world, Vector2 from)
        {
            PlayerObject nearest = null;
            float best = PreferredRange * PreferredRange;
            var players = world?.Players;
            for (int i = 0; players != null && i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || player.World != world)
                    continue;
                float distance = Vector2.DistanceSquared(from, player.Location);
                if (distance <= best && IsEnemy(player))
                {
                    best = distance;
                    nearest = player;
                }
            }

            return nearest;
        }

        private static JoinSide GetSiegeSide(Networking.NetworkManager network, ushort id)
        {
            var effects = network.GetBuffManager();
            for (byte effect = FirstSideEffect; effects != null && effect <= LastSideEffect; effect++)
            {
                if (effects.HasBuff(id, (BuffEffectId)effect))
                    return (JoinSide)(effect - FirstSideEffect + 1);
            }

            return JoinSide.None;
        }

        private static bool IsFriend(Networking.NetworkManager network, ushort id)
            => network.GetPartyManager()?.IsMember(id) == true || IsSameGuild(network, id);

        private static bool IsSameGuild(Networking.NetworkManager network, ushort id)
        {
            var guilds = network.GetGuildManager();
            return guilds != null && guilds.HasGuild && guilds.GetPlayerGuildId(id) == guilds.OwnGuildId;
        }
    }
}
