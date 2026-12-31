using Client.Main.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.Main.Objects.Monsters
{
    [NpcInfo(283, "Tượng thủ thành")]
    public class GuardianStatue : MonsterObject
    {
        public GuardianStatue()
        {
            Blood = false;
            RenderShadow = false;
        }

        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"Monster/Monster75.bmd");
            await base.Load();
            SetFacingYawDegrees(0f); // MoveBattleCastleMonster: o->Angle[2] = 0
        }
    }
}
