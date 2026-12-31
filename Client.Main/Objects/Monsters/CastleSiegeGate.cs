using Client.Main.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client.Main.Objects.Monsters
{
    [NpcInfo(277, "Cổng thành")]
    public class CastleSiegeGate : MonsterObject
    {
        public CastleSiegeGate()
        {
            Blood = false;
            RenderShadow = false;
        }

        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"Monster/Monster74.bmd");
            await base.Load();
            SetFacingYawDegrees(0f); // MoveBattleCastleMonster: o->Angle[2] = 0
        }
    }
}
