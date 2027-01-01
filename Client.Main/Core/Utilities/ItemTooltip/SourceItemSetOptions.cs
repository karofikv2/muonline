using System;
using System.Collections.Generic;
using static Client.Main.Core.Utilities.ItemTooltip.SourceConstants;

namespace Client.Main.Core.Utilities.ItemTooltip
{
public sealed partial class SourceItemTooltip
{
    /// <summary>Port of the CSItemOption tooltip parts (CSItemOption.cpp).</summary>
    private sealed class ItemSetOptionRenderer
    {
        private const int MAX_EQUIPMENT_INDEX = 12, EQUIPMENT_WEAPON_RIGHT = 0, EQUIPMENT_WEAPON_LEFT = 1, EQUIPMENT_WING = 7,
            EQUIPMENT_HELPER = 8, EQUIPMENT_RING_RIGHT = 10, EQUIPMENT_RING_LEFT = 11;

        private readonly SourceItemTooltip _t;
        private readonly ItemSetOptionData _data = ItemSetOptionData.Instance;

        public ItemSetOptionRenderer(SourceItemTooltip owner) => _t = owner;

        public bool GetSetItemName(ref string strName, int iType, int setType) => _data.GetSetItemName(ref strName, iType, setType);

        // CSItemOption::GetDefaultOptionText (CSItemOption.cpp:659)
        private bool GetDefaultOptionText(SourceItem ip, out string Text)
        {
            Text = string.Empty;
            if (ip.Type > MAX_ITEM || ip.AncientBonusOption <= 0) return false;
            switch (ip.Attribute.AttType)
            {
                case SET_OPTION_STRENGTH: Text = Fmt(GlobalText[950], ip.AncientBonusOption * 5); break;
                case SET_OPTION_DEXTERITY: Text = Fmt(GlobalText[951], ip.AncientBonusOption * 5); break;
                case SET_OPTION_ENERGY: Text = Fmt(GlobalText[952], ip.AncientBonusOption * 5); break;
                case SET_OPTION_VITALITY: Text = Fmt(GlobalText[953], ip.AncientBonusOption * 5); break;
                default: return false;
            }
            return true;
        }

        // CSItemOption::RenderDefaultOptionText (CSItemOption.cpp:726)
        public int RenderDefaultOptionText(SourceItem ip, int TextNum)
        {
            int TNum = TextNum;
            if (GetDefaultOptionText(ip, out var text))
            {
                _t.TextList[TNum] = text;
                _t.TextListColor[TNum] = TEXT_COLOR_BLUE;
                TNum++;
                if ((ip.Type >= ITEM_RING_OF_ICE && ip.Type <= ITEM_RING_OF_POISON) || (ip.Type >= ITEM_PENDANT_OF_LIGHTING && ip.Type <= ITEM_PENDANT_OF_FIRE) || (ip.Type >= ITEM_RING_OF_FIRE && ip.Type <= ITEM_PENDANT_OF_WATER))
                {
                    _t.swprintf(TNum, GlobalText[1165]);
                    _t.TextListColor[TNum] = TEXT_COLOR_BLUE;
                    TNum++;
                }
            }
            return TNum;
        }

        // IsRequireEquipItem (ZzzInfomation.cpp:2342)
        private bool IsRequireEquipItem(SourceItem pItem)
        {
            var hero = _t.Hero;
            var attr = pItem.Attribute;
            int firstClass = ItemTooltipHero.GetBaseClass(hero.Class);
            int stepClass = ItemTooltipHero.GetStepClass(hero.Class);
            bool bEquipable = false;
            if (attr.RequireClass[firstClass] != 0) bEquipable = true;
            else if (firstClass == CLASS_DARK && attr.RequireClass[CLASS_WIZARD] != 0 && attr.RequireClass[CLASS_KNIGHT] != 0) bEquipable = true;
            if (attr.RequireClass[firstClass] > stepClass) return false;
            if (!bEquipable) return false;

            int iDecNeedStrength = 0, iDecNeedDex = 0;
            if (pItem.Level >= pItem.Jewel_Of_Harmony_OptionLevel)
            {
                var SC = new StrengthenCapability();
                JewelHarmonyInfo.Instance.GetStrengthenCapability(SC, pItem, 0);
                if (SC.SI_isNB) { iDecNeedStrength = SC.SI_NB.SI_force; iDecNeedDex = SC.SI_NB.SI_activity; }
            }
            if (pItem.RequireStrength - iDecNeedStrength > hero.Strength + hero.AddStrength) return false;
            if (pItem.RequireDexterity - iDecNeedDex > hero.Dexterity + hero.AddDexterity) return false;
            if (pItem.RequireEnergy > hero.Energy + hero.AddEnergy) return false;
            if (pItem.RequireVitality > hero.Vitality + hero.AddVitality) return false;
            if (pItem.RequireCharisma > hero.Charisma + hero.AddCharisma) return false;
            if (pItem.RequireLevel > hero.Level) return false;
            return bEquipable;
        }

        // CSItemOption::checkItemType (CSItemOption.cpp:334)
        private void checkItemType(List<SetSearchResult> optionList, int iType, int ancientDiscriminator)
        {
            if (ancientDiscriminator <= 0 || iType < 0 || iType >= MAX_ITEM) return;
            int setTypeIndex = (ancientDiscriminator - 1) & 0xFF;
            if (setTypeIndex >= ItemSetOptionData.MAX_ITEM_SETS_PER_ITEM) return;
            int itemSetNumber = _data.m_ItemSetType[iType].byOption[setTypeIndex];
            if (itemSetNumber == 255 || itemSetNumber == 0 || itemSetNumber >= ItemSetOptionData.MAX_SET_OPTION) return;
            foreach (var current in optionList)
            {
                if (current.SetNumber == itemSetNumber)
                {
                    current.ItemCount++;
                    current.SetTypeIndex = setTypeIndex;
                    return;
                }
            }
            optionList.Add(new SetSearchResult
            {
                SetNumber = itemSetNumber,
                CompleteSetItemCount = _data.m_ItemSetOption[itemSetNumber].bySetItemCount,
                ItemCount = 1,
                SetTypeIndex = setTypeIndex,
                SetName = _data.m_ItemSetOption[itemSetNumber].strSetName,
            });
        }

        // CSItemOption::isClassRequirementFulfilled (CSItemOption.cpp:374)
        private static bool isClassRequirementFulfilled(ItemSetOptionData.SetOption setOptions, int firstClass, int secondClass)
        {
            bool RequireClass = false;
            for (int i = CLASS_WIZARD; i <= CLASS_RAGEFIGHTER; i++)
            {
                if (setOptions.byRequireClass[i] == 1 && firstClass == i) RequireClass = true;
                if (setOptions.byRequireClass[i] == 2 && firstClass == i && secondClass != 0) RequireClass = true;
            }
            return RequireClass;
        }

        // CSItemOption::TryAddSetOption (CSItemOption.cpp:393)
        private static void TryAddSetOption(int option, int value, int optionIndex, SetSearchResult set,
            bool isThisSetComplete, bool isFullOption, bool isExtOption, bool fulfillsClassRequirement)
        {
            // A mastery option of another class is listed too; RenderSetOptionList marks it red.
            if (option == ItemSetOptionData.EMPTY_OPTION || value == 0)
                return;
            set.SetOption.Add(new SetOptionEntry
            {
                OptionNumber = option,
                FulfillsClassRequirement = fulfillsClassRequirement,
                Value = value,
                IsActive = isThisSetComplete || optionIndex < set.ItemCount - 1,
                RequiredItemCount = isFullOption ? set.CompleteSetItemCount : Math.Min(optionIndex + 2, set.CompleteSetItemCount),
                IsFullOption = isFullOption,
                IsExtOption = isExtOption,
            });
        }

        /// <summary>
        /// CSItemOption::CheckItemSetOptions (CSItemOption.cpp:870) for one set. The original only knows the sets of which
        /// two pieces are worn; here every set is described, with the number of its pieces which are worn right now.
        /// </summary>
        private SetSearchResult DescribeSet(int setNumber)
        {
            var optionList = new List<SetSearchResult>();
            var equipment = _t._equipment;
            SourceItem itemRight = null;
            for (int i = 0; i < MAX_EQUIPMENT_INDEX && i < equipment.Count; ++i)
            {
                if (i == EQUIPMENT_WING || i == EQUIPMENT_HELPER) continue;
                var ip = equipment[i];
                if (ip == null || ip.Type < 0) continue;
                if (!IsRequireEquipItem(ip) || ip.Durability <= 0) continue;
                if ((i == EQUIPMENT_WEAPON_LEFT || i == EQUIPMENT_RING_LEFT) && itemRight != null && itemRight.Type == ip.Type && itemRight.AncientDiscriminator == ip.AncientDiscriminator)
                    continue;
                checkItemType(optionList, ip.Type, ip.AncientDiscriminator);
                if (i == EQUIPMENT_WEAPON_RIGHT || i == EQUIPMENT_RING_RIGHT) itemRight = ip;
            }

            int firstClass = ItemTooltipHero.GetBaseClass(_t.Hero.Class);
            int secondClass = ItemTooltipHero.IsSecondClass(_t.Hero.Class) ? 1 : 0;
            var setOptions = _data.m_ItemSetOption[setNumber];
            var set = new SetSearchResult
            {
                SetNumber = setNumber,
                CompleteSetItemCount = setOptions.bySetItemCount,
                ItemCount = optionList.Find(worn => worn.SetNumber == setNumber)?.ItemCount ?? 0,
                SetName = setOptions.strSetName,
            };
            bool isThisSetComplete = set.CompleteSetItemCount <= set.ItemCount;
            bool requireClass = isClassRequirementFulfilled(setOptions, firstClass, secondClass);
            int standardOptionCount = Math.Min(set.CompleteSetItemCount - 1, ItemSetOptionData.MAX_ITEM_SET_STANDARD_OPTION_COUNT);
            for (int o = 0; o < standardOptionCount; ++o)
                for (int n = 0; n < ItemSetOptionData.MAX_ITEM_SET_STANDARD_OPTION_PER_ITEM_COUNT; ++n)
                    TryAddSetOption(setOptions.byStandardOption[o, n], setOptions.byStandardOptionValue[o, n], o, set, isThisSetComplete, false, false, requireClass);
            for (int o = 0; o < ItemSetOptionData.MAX_ITEM_SET_EXT_OPTION_COUNT; ++o)
                TryAddSetOption(setOptions.byExtOption[o], setOptions.byExtOptionValue[o], 0, set, isThisSetComplete, false, true, requireClass);
            for (int o = 0; o < ItemSetOptionData.MAX_ITEM_SET_FULL_OPTION_COUNT; ++o)
                TryAddSetOption(setOptions.byFullOption[o], setOptions.byFullOptionValue[o], 255, set, isThisSetComplete, true, false, requireClass);
            return set;
        }

        // CSItemOption::getExplainText (CSItemOption.cpp:476)
        private static bool getExplainText(out string text, int option, int value)
        {
            text = string.Empty;
            if (option == ItemSetOptionData.EMPTY_OPTION) return false;
            switch (option + AT_SET_OPTION_IMPROVE_STRENGTH)
            {
                case AT_SET_OPTION_IMPROVE_MAGIC_POWER:
                    text = Fmt(GlobalText[632], value); return true;
                case AT_SET_OPTION_IMPROVE_STRENGTH:
                case AT_SET_OPTION_IMPROVE_DEXTERITY:
                case AT_SET_OPTION_IMPROVE_ENERGY:
                case AT_SET_OPTION_IMPROVE_VITALITY:
                case AT_SET_OPTION_IMPROVE_CHARISMA:
                case AT_SET_OPTION_IMPROVE_ATTACK_MIN:
                case AT_SET_OPTION_IMPROVE_ATTACK_MAX:
                    text = Fmt(GlobalText[950 + option], value); return true;
                case AT_SET_OPTION_IMPROVE_DAMAGE:
                case AT_SET_OPTION_IMPROVE_ATTACKING_PERCENT:
                case AT_SET_OPTION_IMPROVE_DEFENCE:
                case AT_SET_OPTION_IMPROVE_MAX_LIFE:
                case AT_SET_OPTION_IMPROVE_MAX_MANA:
                case AT_SET_OPTION_IMPROVE_MAX_AG:
                case AT_SET_OPTION_IMPROVE_ADD_AG:
                case AT_SET_OPTION_IMPROVE_CRITICAL_DAMAGE_PERCENT:
                case AT_SET_OPTION_IMPROVE_CRITICAL_DAMAGE:
                case AT_SET_OPTION_IMPROVE_EXCELLENT_DAMAGE_PERCENT:
                case AT_SET_OPTION_IMPROVE_EXCELLENT_DAMAGE:
                case AT_SET_OPTION_IMPROVE_SKILL_ATTACK:
                case AT_SET_OPTION_DOUBLE_DAMAGE:
                    text = Fmt(GlobalText[949 + option], value); return true;
                case AT_SET_OPTION_DISABLE_DEFENCE:
                    text = Fmt(GlobalText[970], value); return true;
                case AT_SET_OPTION_TWO_HAND_SWORD_IMPROVE_DAMAGE:
                    text = Fmt(GlobalText[983], value); return true;
                case AT_SET_OPTION_IMPROVE_SHIELD_DEFENCE:
                    text = Fmt(GlobalText[984], value); return true;
                case AT_SET_OPTION_IMPROVE_ATTACK_1:
                case AT_SET_OPTION_IMPROVE_ATTACK_2:
                case AT_SET_OPTION_IMPROVE_MAGIC:
                case AT_SET_OPTION_IMPROVE_DEFENCE_3:
                case AT_SET_OPTION_IMPROVE_DEFENCE_4:
                case AT_SET_OPTION_FIRE_MASTERY:
                case AT_SET_OPTION_ICE_MASTERY:
                case AT_SET_OPTION_THUNDER_MASTERY:
                case AT_SET_OPTION_POSION_MASTERY:
                case AT_SET_OPTION_WATER_MASTERY:
                case AT_SET_OPTION_WIND_MASTERY:
                case AT_SET_OPTION_EARTH_MASTERY:
                    text = Fmt(GlobalText[971 + (option + AT_SET_OPTION_IMPROVE_STRENGTH - AT_SET_OPTION_IMPROVE_ATTACK_2)], value); return true;
            }
            return false;
        }

        // CSItemOption::RenderSetOptionList (CSItemOption.cpp:1181), but inactive options are listed as well, in gray
        // and with the number of pieces they need.
        private int RenderSetOptionList(SetSearchResult set, int textIndex)
        {
            foreach (var option in set.SetOption)
            {
                if (getExplainText(out var text, option.OptionNumber, option.Value))
                {
                    _t.TextList[textIndex] = option.IsActive ? text
                        : option.RequiredItemCount >= set.CompleteSetItemCount ? $"{text} (đủ bộ)" : $"{text} ({option.RequiredItemCount} món)";
                    if (!option.IsActive) _t.TextListColor[textIndex] = TEXT_COLOR_GRAY;
                    else if (option.OptionNumber + AT_SET_OPTION_IMPROVE_STRENGTH >= AT_SET_OPTION_IMPROVE_ATTACK_1 && !option.FulfillsClassRequirement) _t.TextListColor[textIndex] = TEXT_COLOR_RED;
                    else _t.TextListColor[textIndex] = TEXT_COLOR_GREEN;
                    _t.TextBold[textIndex] = option.IsActive;
                    textIndex++;
                }
            }
            return textIndex;
        }

        // CSItemOption::RenderSetOptionListInItem (CSItemOption.cpp:1137)
        public int RenderSetOptionListInItem(SourceItem ip, int TextNum)
        {
            if (ip.AncientDiscriminator <= 0 || ip.Type < 0 || ip.Type >= MAX_ITEM) return TextNum;
            int index = ip.AncientDiscriminator - 1;
            if (index >= ItemSetOptionData.MAX_ITEM_SETS_PER_ITEM) return TextNum;
            int selected = _data.m_ItemSetType[ip.Type].byOption[index];
            if (selected <= 0 || selected == 255 || selected >= ItemSetOptionData.MAX_SET_OPTION) return TextNum;

            int TNum = TextNum;
            var setOption = _data.m_ItemSetOption[selected];
            if (setOption.byOptionCount >= 255) return TNum;

            var set = DescribeSet(selected);
            _t.swprintf(TNum, "\n"); TNum++;
            _t.TextList[TNum] = $"{GlobalText[1089]} - {set.SetName.Trim()}: đang mặc {Math.Min(set.ItemCount, set.CompleteSetItemCount)}/{set.CompleteSetItemCount} món";
            _t.TextListColor[TNum] = TEXT_COLOR_YELLOW;
            TNum++;
            TNum = RenderSetOptionList(set, TNum);
            _t.swprintf(TNum, "\n"); TNum++;
            return TNum;
        }
    }
}
}
