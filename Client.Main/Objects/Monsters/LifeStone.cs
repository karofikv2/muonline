using Client.Main.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.Main.Objects.Monsters
{
    [NpcInfo(278, "Đá sinh mệnh")]
    public class LifeStone : MonsterObject
    {
        public LifeStone()
        {
            Blood = false;
            RenderShadow = false;
        }

        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"Monster/Monster87.bmd");
            await base.Load();
            SetFacingYawDegrees(0f); // MoveBattleCastleMonster: o->Angle[2] = 0
        }
    }
}
