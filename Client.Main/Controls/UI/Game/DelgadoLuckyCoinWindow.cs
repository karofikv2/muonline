#nullable enable
using System.Collections.Generic;
using Client.Main.Core.Client;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// Lucky Coin dialog of Delgado (NpcWindowResponse DelgadoLuckyCoinRegistration). Opening asks for the registered
    /// count (0xBF/0x0B); Register sends 0xBF/0x0C, the exchange buttons 0xBF/0x0D with the coin tiers of OpenMU.
    /// </summary>
    public sealed class DelgadoLuckyCoinWindow : NpcDialogWindowBase
    {
        public static readonly uint[] ExchangeTiers = [10, 20, 30];

        private static DelgadoLuckyCoinWindow? _instance;

        private DelgadoLuckyCoinWindow() : base(110, 2)
        {
            AddButton(0, 0, 2, () => "ĐĂNG KÝ", () => true,
                () => _ = MuGame.Network?.GetCharacterService()?.SendLuckyCoinRegistrationRequestAsync());
            AddCloseButton(0, 1, 2);
            for (int i = 0; i < ExchangeTiers.Length; i++)
            {
                uint coins = ExchangeTiers[i];
                AddButton(1, i, ExchangeTiers.Length, () => $"ĐỔI {coins}", () => true,
                    () => _ = MuGame.Network?.GetCharacterService()?.SendLuckyCoinExchangeRequestAsync(coins));
            }
        }

        public static DelgadoLuckyCoinWindow Instance => _instance ??= new DelgadoLuckyCoinWindow();

        protected override string Title => "LUCKY COIN";
        protected override string? Subtitle => "Delgado";

        public override IReadOnlyList<string> BodyLines =>
        [
            $"Lucky Coin đã nộp: {EventItemState.LuckyCoinsRegistered}",
            "Đăng ký: nộp một Lucky Coin trong túi.",
            "Đổi: dùng 10, 20 hoặc 30 Lucky Coin để lấy thưởng.",
        ];

        public void Open()
        {
            StatusText = null;
            Show();
            _ = MuGame.Network?.GetCharacterService()?.SendLuckyCoinCountRequestAsync();
        }
    }
}
