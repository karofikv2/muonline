using Client.Main.Content;
using Client.Main.Controls.UI;
using MUnique.OpenMU.Network.Packets;
using System.Threading.Tasks;

namespace Client.Main.Objects.NPCS
{
    [NpcInfo(407, "Werewolf Quarrel")]
    public class WerewolfQuarrel : NPCObject
    {
        private const uint EntranceFee = 3_000_000;

        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare("NPC/WereQuarrel.bmd", "Monster");
            await base.Load();
        }
        protected override void HandleClick()
        {
            var svc = MuGame.Network?.GetCharacterService();
            var state = MuGame.Network?.GetCharacterState();
            if (svc == null)
            {
                return;
            }

            if (state == null)
            {
                RequestDialog.ShowInfo("Chưa có thông tin nhân vật, thử lại sau.");
                return;
            }

            // OpenMU accepts either of the last two steps of Devin's quest.
            if (state.GetLegacyQuestState(5) != LegacyQuestState.Active &&
                state.GetLegacyQuestState(6) != LegacyQuestState.Active)
            {
                RequestDialog.ShowInfo("Cần nhận nhiệm vụ thứ hai hoặc thứ ba của Devin trước.");
                return;
            }

            if (state.InventoryZen < EntranceFee)
            {
                RequestDialog.ShowInfo("Cần 3,000,000 Zen.");
                return;
            }

            RequestDialog.Show(
                "Vào Barracks of Balgass, phí 3,000,000 Zen?",
                onAccept: () => _ = svc.SendEnterOnWerewolfRequestAsync(NetworkId),
                onReject: () => { },
                acceptText: "Vào",
                rejectText: "Thôi");
        }
    }
}
