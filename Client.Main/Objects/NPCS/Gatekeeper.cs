using Client.Main.Content;
using Client.Main.Controls.UI;
using Client.Main.Core.Client;
using Client.Main.Networking;
using MUnique.OpenMU.Network.Packets;
using System.Threading.Tasks;

namespace Client.Main.Objects.NPCS
{
    [NpcInfo(408, "Gatekeeper")]
    public class Gatekeeper : NPCObject
    {
        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"NPC/Npc_Castel_Gate.bmd");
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

            // Devin Part 3 (quest index 6)
            var questState = state.GetLegacyQuestState(6);
            if (questState != LegacyQuestState.Active)
            {
                string msg = questState == LegacyQuestState.Complete
                    ? "Bước này đã làm xong."
                    : "Cần nhận nhiệm vụ thứ ba của Devin (Into The Darkness) trước.";
                RequestDialog.ShowInfo(msg);
                return;
            }

            if (state.Level < 400)
            {
                RequestDialog.ShowInfo("Cần cấp 400.");
                return;
            }

            if (state.InventoryZen < 10_000_000)
            {
                RequestDialog.ShowInfo("Trong túi cần có ít nhất 10,000,000 Zen.");
                return;
            }

            RequestDialog.Show(
                "Vào Refuge of Balgass?",
                onAccept: () => _ = svc.SendEnterOnGatekeeperRequestAsync(NetworkId),
                onReject: () => { },
                acceptText: "Vào",
                rejectText: "Thôi");
        }
    }
}
