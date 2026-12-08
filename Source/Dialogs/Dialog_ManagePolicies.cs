using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static BetterPawnControlForked.BetterPawnControlForkedMod;

namespace BetterPawnControlForked
{
    class Dialog_ManagePolicies : Window
    {
        private Map map;

        /// <summary>
        /// Copy paste from vanilla
        /// </summary>
        //private static readonly Regex validNameRegex = new Regex("^[a-zA-Z0-9 '\\-]*$");
        private const int MAX_POLICIES = 15;
        private const float NORMAL_HEIGHT = 24f;
        private const float SMALL_HEIGHT = 6f;
        private const float OFFSETX = 20f;       
        private static float NTABSCOLUMNS = 5f;
        private static List<PolicySection> sections = new List<PolicySection>();
        enum PawnType { Colonist, Prisoner, Slave };

        /// <summary>
        /// Copy paste from vanilla
        /// </summary>
        public override Vector2 InitialSize
        {
            get
            {
                return new Vector2(1600f, 855f);
            }
        }

        public Dialog_ManagePolicies(Map map)
        {
            this.map = map;
            this.forcePause = true;
            // In the UI Rethemed look the window draws its own background, close X and Close button.
            this.doCloseX = !PresetLook.Themed;
            //this.closeOnEscapeKey = true;
            this.doCloseButton = !PresetLook.Themed;
            this.doWindowBackground = !PresetLook.Themed;
            this.closeOnClickedOutside = true;
            this.absorbInputAroundWindow = true;
            this.resizeable = true;
            this.draggable = true;

            var count = CreateSections();
            NTABSCOLUMNS = count;
        }

        private int CreateSections()
        {
            sections.Clear();

            sections.Add(PolicySection.Create(Resources.Type.work, WorkManager.policies));
            sections.Add(PolicySection.Create(Resources.Type.restrict, ScheduleManager.policies));
            sections.Add(PolicySection.Create(Resources.Type.assign, AssignManager.policies));
            sections.Add(PolicySection.Create(Resources.Type.animal, AnimalManager.policies));
            
            if (ModsConfig.BiotechActive)
            {
                sections.Add(PolicySection.Create(Resources.Type.mech, MechManager.policies));
            }

            if (Widget_ModsAvailable.WTBAvailable)
            {
                sections.Add(PolicySection.Create(Resources.Type.weapons, WeaponsManager.policies));
            }

            if (Widget_ModsAvailable.MiscRobotsAvailable)
            {
                sections.Add(PolicySection.Create(Resources.Type.robots, RobotManager.policies));
            }

            return sections.Count;
        }

        private float openedAt;

        public override void PostOpen()
        {
            base.PostOpen();
            openedAt = Time.realtimeSinceStartup;

            if (Settings.settingsWindowPosX != null)
                windowRect.x = Settings.settingsWindowPosX.Value;

            if (Settings.settingsWindowPosY != null)
                windowRect.y = Settings.settingsWindowPosY.Value;

            if (Settings.settingsWindowWidth != null)
                windowRect.width = Settings.settingsWindowWidth.Value;

            if (Settings.settingsWindowHeight != null)
                windowRect.height = Settings.settingsWindowHeight.Value;
        }

        public override void PreClose()
        {
            base.PreClose();

            Settings.settingsWindowPosX = windowRect.x;
            Settings.settingsWindowPosY = windowRect.y;
            Settings.settingsWindowWidth = windowRect.width;
            Settings.settingsWindowHeight = windowRect.height;
        }

        // The game draws DoWindowContents inside a group already shrunk by Margin, so the themed look
        // takes the whole window (Margin 0) and keeps its own margin inside it.
        protected override float Margin => PresetLook.Themed ? 0f : base.Margin;

        private const float ThemedMargin = 18f;
        private const float ThemedFooterHeight = 48f;

        public override void DoWindowContents(Rect inRect)
        {
            if (!PresetLook.Themed)
            {
                DoContents(inRect);
                return;
            }

            PresetLook.WindowFrame(inRect, "BPC.Settings".Translate(), Time.realtimeSinceStartup - openedAt, () => Close());

            var closeButton = new Rect(inRect.center.x - 80f, inRect.yMax - ThemedFooterHeight + 6f, 160f, 34f);
            if (PresetLook.TextButton(closeButton, "CloseButton".Translate()))
            {
                Close();
            }

            float top = PresetLook.TitleHeight + 10f;
            var body = new Rect(ThemedMargin, top, inRect.width - 2f * ThemedMargin, inRect.height - top - ThemedFooterHeight);
            GUI.BeginGroup(body);
            DoContents(body.AtZero());
            GUI.EndGroup();
        }

        /// <summary>
        /// Draw AnimalPolicys management table � l� vanilla
        /// </summary>
        private void DoContents(Rect inRect)
        {
            Listing_Standard listing_Standard = new Listing_Standard();
            listing_Standard.ColumnWidth = inRect.width;
            listing_Standard.Begin(inRect);

            Rect lineWithTextPolicies = listing_Standard.GetRect(NORMAL_HEIGHT);
            DrawHorizontalLineWithTextCentered(inRect, lineWithTextPolicies, 0f, "BPC.PoliciesConfigText");
            listing_Standard.Gap(SMALL_HEIGHT);

            Rect policiesHeader = listing_Standard.GetRect(NORMAL_HEIGHT + 8f);

            int rows = sections.Max(x => x.Policies.Count);

            float border = 3f;
            float columWidth = policiesHeader.width / NTABSCOLUMNS;
            float columHeight = (NORMAL_HEIGHT + SMALL_HEIGHT) * rows + 38f + NORMAL_HEIGHT + SMALL_HEIGHT + 8f;

            for (int num = 0; num < sections.Count; num++)
            {
                DoBackground(columWidth * num, policiesHeader.y, columWidth, columHeight, border, 0f);
            }

            DoHeaderRow(policiesHeader);

            for (int rowNum = 0; rowNum < rows; rowNum++)
            {
                Rect policiesRow = listing_Standard.GetRect(NORMAL_HEIGHT);
                DoRow(policiesRow, rowNum);
                listing_Standard.Gap(6f);
            }

            Rect newPolicyRow = listing_Standard.GetRect(NORMAL_HEIGHT);
            DoNewPoliciesRow(newPolicyRow);
            listing_Standard.Gap(NORMAL_HEIGHT);

            Rect lineWithTextAlertRow = listing_Standard.GetRect(NORMAL_HEIGHT);
            DrawHorizontalLineWithTextCentered(inRect, lineWithTextAlertRow, -30f, "BPC.AlertConfigText", true);
            listing_Standard.Gap(SMALL_HEIGHT);

            Rect alertRow = listing_Standard.GetRect(NORMAL_HEIGHT);
            border = 3f;
            columWidth = alertRow.width / NTABSCOLUMNS;
            columHeight = NORMAL_HEIGHT + 18f;
            for (int num = 0; num < sections.Count; num++)
            {
                DoBackground(columWidth * num, alertRow.y, columWidth, columHeight, border, 0f);
            }
            
            DoAlertRow(alertRow);
            listing_Standard.Gap(NORMAL_HEIGHT);

            Rect lineWithTextDefaults = listing_Standard.GetRect(NORMAL_HEIGHT);
            DrawHorizontalLineWithTextCentered(inRect, lineWithTextDefaults, 50f, "BPC.DefaultsConfigText");
            listing_Standard.Gap(SMALL_HEIGHT);

            Rect defaultsHeaders = listing_Standard.GetRect(NORMAL_HEIGHT);

            columWidth = defaultsHeaders.width / 5f;
            columHeight = NORMAL_HEIGHT * 8f;

            if (Widget_ModsAvailable.WTBAvailable)
            {
                columHeight = NORMAL_HEIGHT * 11f;
            }
                                   
            DoBackground(columWidth * 0f, defaultsHeaders.y, 2f * columWidth, columHeight, border, 0f);
            DoBackground(columWidth * 2f, defaultsHeaders.y, columWidth, columHeight, border, 0f);
            DoBackground(columWidth * 3f, defaultsHeaders.y, 2f * columWidth, columHeight, border, 0f);

            DoDefaultsRowHeaders(defaultsHeaders);
            //listing_Standard.Gap(-10f);
            listing_Standard.Gap(-5f);

            Rect defaultsRowOne = listing_Standard.GetRect(NORMAL_HEIGHT);
            DoDefaultsRowLabels(defaultsRowOne, 1);
            listing_Standard.Gap(-5f);

            Rect defaultsRowTwo = listing_Standard.GetRect(NORMAL_HEIGHT);
            DoDefaultsRowButtons(defaultsRowTwo, 1);
            listing_Standard.Gap(0f);

            Rect defaultsRowThree = listing_Standard.GetRect(NORMAL_HEIGHT);
            DoDefaultsRowLabels(defaultsRowThree, 2);
            listing_Standard.Gap(-5f);

            Rect defaultsRowFour = listing_Standard.GetRect(NORMAL_HEIGHT);
            DoDefaultsRowButtons(defaultsRowFour, 2);
            listing_Standard.Gap(SMALL_HEIGHT);

            Rect defaultsRowFive = listing_Standard.GetRect(NORMAL_HEIGHT);
            DoDefaultsRowLabels(defaultsRowFive, 3);
            listing_Standard.Gap(-5f);

            Rect defaultsRowSix = listing_Standard.GetRect(NORMAL_HEIGHT);
            DoDefaultsRowButtons(defaultsRowSix, 3);
            listing_Standard.Gap(SMALL_HEIGHT);

            if (Widget_ModsAvailable.WTBAvailable)
            {
                Rect defaultsRowSeven = listing_Standard.GetRect(NORMAL_HEIGHT);
                DoDefaultsRowLabels(defaultsRowSeven, 4);
                listing_Standard.Gap(-5f);

                Rect defaultsRowEight = listing_Standard.GetRect(NORMAL_HEIGHT);
                DoDefaultsRowButtons(defaultsRowEight, 4);
                listing_Standard.Gap(SMALL_HEIGHT);
            }

            listing_Standard.End();
        }


        private static void DoBackground(float x, float y, float width, float height, float border, float gap)
        {
            Rect bg = new Rect(x + border + gap, y - 4f - border, width - 2f * (border + gap), height);
            if (!PresetLook.Panel(bg))
            {
                Widgets.DrawBoxSolid(bg, Color.HSVToRGB(0.583333f, 0.28f, 0.14f));
            }
        }

        private static void DrawHorizontalLineWithTextCentered(Rect inRect, Rect rect, float offset, string text, bool icon = false)
        {
            if (PresetLook.Heading(rect, text.Translate(), icon ? Resources.Textures.EmergencyOn : null,
                icon ? "BPC.EmergencyLocationTooltip".Translate().ToString() : null))
            {
                return;
            }

            GUI.color = Color.gray;
            //Widgets.DrawLineHorizontal(rect.x + inRect.width / 8, rect.y + 12f, inRect.width / 6);
            GUI.BeginGroup(rect);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            WidgetRow widgetRow = new WidgetRow(inRect.width / 3 + offset, 0f);
            widgetRow.Label(text.Translate());
            if (icon) 
            {
                widgetRow.Icon(Resources.Textures.EmergencyOn, "BPC.EmergencyLocationTooltip".Translate());
            }
            GUI.EndGroup();
            //Widgets.DrawLineHorizontal(rect.x + (inRect.width / 6 * 4) + (inRect.width / 6 / 2), rect.y + 12f, inRect.width / 6);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        /// <summary>
        /// Draw table row with Policy label, rename button and delete button
        /// </summary>
        private static void DoRow(Rect rect, int policyNum)
        {
            float columnWidth = rect.width / NTABSCOLUMNS;

            for (int num = 0; num < sections.Count; num++)
            {
                var section = sections[num];
                var policy = policyNum < section.Policies.Count
                    ? section.Policies[policyNum]
                    : null;
                Rect columnRect = new Rect((columnWidth * num) + OFFSETX, rect.y, columnWidth, rect.height);
                DoColumn(columnRect, policy, section.Type);
            }
        }

        private static void DoColumn(Rect rect, Policy policy, Resources.Type type)
        {
            if (PresetLook.Themed)
            {
                DoThemedColumn(rect, policy, type);
                return;
            }

            GUI.BeginGroup(rect);
            WidgetRow widgetRow = new WidgetRow(0f, 0f, UIDirection.RightThenUp, 99999f, 4f);
            widgetRow.Gap(4f);
            if (policy != null)
            {
                widgetRow.Label(policy.label, 138f);
                if (widgetRow.ButtonText(
                    "BPC.Rename".Translate(), null, true, false))
                {
                    Find.WindowStack.Add(new Dialog_RenamePolicy(policy, type));
                }
                if (policy.id > 0 && widgetRow.ButtonIcon(Resources.Textures.Delete, null))
                {
                    DeletePolicy(policy, type);
                }
            }
            GUI.EndGroup();
        }

        /// <summary>The same row in the UI Rethemed look: the name, a Rename button and a delete button.</summary>
        private static void DoThemedColumn(Rect rect, Policy policy, Resources.Type type)
        {
            if (policy == null)
            {
                return;
            }

            GUI.BeginGroup(rect);
            PresetLook.Label(new Rect(4f, 0f, 138f, rect.height), policy.label, PresetLook.LabelStyle.Name);

            string rename = "BPC.Rename".Translate();
            float x = 146f;
            float renameWidth = Text.CalcSize(rename).x + 24f;
            if (PresetLook.TextButton(new Rect(x, 0f, renameWidth, rect.height), rename))
            {
                Find.WindowStack.Add(new Dialog_RenamePolicy(policy, type));
            }

            x += renameWidth + 4f;
            if (policy.id > 0 && PresetLook.IconButton(new Rect(x, 0f, rect.height, rect.height), PresetLook.DeleteIcon,
                Resources.Textures.Delete, "Delete".Translate()))
            {
                DeletePolicy(policy, type);
            }
            GUI.EndGroup();
        }

        private static void DeletePolicy(Policy policy, Resources.Type type)
        {
            switch (type)
            {
                case Resources.Type.assign: AssignManager.DeletePolicy(policy); break;
                case Resources.Type.animal: AnimalManager.DeletePolicy(policy); break;
                case Resources.Type.restrict: ScheduleManager.DeletePolicy(policy); break;
                case Resources.Type.work: WorkManager.DeletePolicy(policy); break;
                case Resources.Type.mech: MechManager.DeletePolicy(policy); break;
                case Resources.Type.weapons: WeaponsManager.DeletePolicy(policy); break;
                case Resources.Type.robots: RobotManager.DeletePolicy(policy); break;
            }
            AlertManager.OnPolicyDeleted(type, policy.id);
        }

        private static void DoHeaderRow(Rect rect)
        {
            float totalColumns = rect.width / NTABSCOLUMNS;
            float columnWidth = totalColumns - 4f;

            for (int num = 0; num < sections.Count; num++)
            {
                var section = sections[num];
                float offset = columnWidth * num;
                var columnRect = new Rect(offset, rect.y, columnWidth, rect.height);

                PresetLook.Label(columnRect, section.HeaderLabelKey.Translate(), PresetLook.LabelStyle.Title);
            }
        }

        private static void DoNewPoliciesRow(Rect rect)
        {
            float columnWidth = rect.width / NTABSCOLUMNS;
            float buttonWidth = (columnWidth / 4f) * 3f;
            for (int num = 0; num < sections.Count; num++)
            {
                var section = sections[num];
                var newPolicyRowRect = new Rect(OFFSETX + (columnWidth * num), rect.y, buttonWidth, rect.height + 6f);
                var button = PresetLook.TextButton(newPolicyRowRect, section.NewButtonLabelKey.Translate());
                if (section.Policies.Count < MAX_POLICIES && button)
                {
                    var labelId = section.Policies.Last().id + 1;
                    section.Policies.Add(new Policy(labelId, section.HeaderLabelKey.Translate() + labelId));
                }
            }
        }

        private static void DoDefaultsRowHeaders(Rect rect)
        {
            float one = rect.width / 5f;
            float two = one * 2f;
            float three = one * 3f;
            //float four = one * 4f;
            //float width = one * 0.8f;

            Rect rect1 = new Rect(rect.x, rect.y, one*2f, rect.height);
            Rect rect2 = new Rect(two, rect.y, one, rect.height);
            Rect rect3 = new Rect(three , rect.y, one*2f, rect.height);

            PresetLook.Label(rect1, "BPC.ColonistDefaultHeader".Translate(), PresetLook.LabelStyle.Caption);
            PresetLook.Label(rect2, "BPC.PrisonerDefaultHeader".Translate(), PresetLook.LabelStyle.Caption);

            if (ModsConfig.IdeologyActive)
            {
                PresetLook.Label(rect3, "BPC.SlaveDefaultHeader".Translate(), PresetLook.LabelStyle.Caption);
            }
        }

        private static void DoDefaultsRowLabels(Rect rect, byte rowNumber)
        {
            float one = rect.width / 5f;
            float two = one * 2f;
            float three = one * 3f;
            float four = one * 4f;
            float buttonWidth = 4f * one / 5f;
            float buttonHeight = rect.height;

            if (rowNumber == 1)
            {
                Rect labelDefaultOutfit = new Rect(0, rect.y, one, buttonHeight);
                Rect labelDefaultFood = new Rect(one, rect.y, one, buttonHeight);
                Rect labelPrisonerDefaultFood = new Rect(two, rect.y, one, buttonHeight);
                Rect labelSlaveDefaultOutfit = new Rect(three, rect.y, one, buttonHeight);
                Rect labelSlaveDefaultFood = new Rect(four, rect.y, one, buttonHeight);
                
                PresetLook.Label(labelDefaultOutfit, "BPC.SelectedDefaultOutfit".Translate(), PresetLook.LabelStyle.Note);
                PresetLook.Label(labelDefaultFood, "BPC.SelectedDefaultFood".Translate(), PresetLook.LabelStyle.Note);
                PresetLook.Label(labelPrisonerDefaultFood, "BPC.SelectedPrisonerDefaultFood".Translate(), PresetLook.LabelStyle.Note);

                if (ModsConfig.IdeologyActive)
                {
                    PresetLook.Label(labelSlaveDefaultOutfit, "BPC.SelectedSlaveDefaultOutfit".Translate(), PresetLook.LabelStyle.Note);
                    PresetLook.Label(labelSlaveDefaultFood, "BPC.SelectedSlaveDefaultFood".Translate(), PresetLook.LabelStyle.Note);
                }
            }
            else if (rowNumber == 2)
            {
                Rect labelDefaultDrugs = new Rect(0, rect.y, one, buttonHeight);
                Rect labelDefaultReading = new Rect(one, rect.y, one, buttonHeight);
                Rect labelPrisonerDefaultMed = new Rect(two, rect.y, one, buttonHeight);
                Rect labelSlaveDrugs = new Rect(three, rect.y, one, buttonHeight);
                Rect labelSlaveReading = new Rect(four, rect.y, one, buttonHeight);

                PresetLook.Label(labelDefaultDrugs, "BPC.SelectedDefaultDrug".Translate(), PresetLook.LabelStyle.Note);
                PresetLook.Label(labelDefaultReading, "BPC.SelectedDefaultReading".Translate(), PresetLook.LabelStyle.Note);
                PresetLook.Label(labelPrisonerDefaultMed, "BPC.SelectedPrisonerDefaultMeds".Translate(), PresetLook.LabelStyle.Note);
                if (ModsConfig.IdeologyActive)
                {
                    PresetLook.Label(labelSlaveDrugs, "BPC.SelectedSlaveDefaultDrugs".Translate(), PresetLook.LabelStyle.Note);
                    PresetLook.Label(labelSlaveReading, "BPC.SelectedSlaveDefaultReading".Translate(), PresetLook.LabelStyle.Note);
                }
            }
            else if (rowNumber == 3)
            {
                Rect labelDefaultMeds = new Rect(0, rect.y, one, buttonHeight);
                Rect labelSlaveDefaultMeds = new Rect(three, rect.y, one, buttonHeight);

                PresetLook.Label(labelDefaultMeds, "BPC.SelectedDefaultMeds".Translate(), PresetLook.LabelStyle.Note);
                if (ModsConfig.IdeologyActive)
                {
                    PresetLook.Label(labelSlaveDefaultMeds, "BPC.SelectedSlaveDefaultMeds".Translate(), PresetLook.LabelStyle.Note);
                }
            }
            else
            {
                if (Widget_ModsAvailable.WTBAvailable)
                {
                    Rect labelDefaultWeapons = new Rect(0, rect.y, one, buttonHeight);
                    PresetLook.Label(labelDefaultWeapons, "BPC.SelectedDefaultWeapons".Translate(), PresetLook.LabelStyle.Note);
                }
            }
        }

        private static void DoDefaultsRowButtons(Rect rect, byte rowNumber)
        {
            float one = rect.width / 5f;
            float two = one * 2f;
            float three = one * 3f;
            float four = one * 4f;
            float buttonWidth =  0.6f * one;
            float buttonHeight = rect.height;
            float alignCenter = 0.2f * one;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;

            if (rowNumber == 1) //first row
            {
                Rect buttonDefaultOutfit = new Rect(0f + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonDefaultFood = new Rect(one + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonPrisonerDefaultFood = new Rect(two + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonSlaveDefaultOutfit = new Rect(three + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonSlaveDefaultFood = new Rect(four + alignCenter, rect.y, buttonWidth, buttonHeight);

                if (MenuButton(buttonDefaultOutfit, AssignManager.DefaultOutfit.label))
                {
                    OpenOutfitSelectMenu(PawnType.Colonist);
                }

                if (MenuButton(buttonDefaultFood, AssignManager.DefaultFoodPolicy.label))
                {
                    OpenFoodSelectMenu(PawnType.Colonist);
                }

                if (MenuButton(buttonPrisonerDefaultFood, AssignManager.DefaultPrisonerFoodPolicy.label))
                {
                    OpenFoodSelectMenu(PawnType.Prisoner);
                }

                if (ModsConfig.IdeologyActive)
                {
                    if (MenuButton(buttonSlaveDefaultOutfit, AssignManager.DefaultSlaveOutfit.label))
                    {
                        OpenOutfitSelectMenu(PawnType.Slave);
                    }

                    if (MenuButton(buttonSlaveDefaultFood, AssignManager.DefaultSlaveFoodPolicy.label))
                    {
                        OpenFoodSelectMenu(PawnType.Slave);
                    }
                }
            }
            else if (rowNumber == 2) //second row
            {
                Rect buttonDefaultDrugs = new Rect(0f + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonDefaultReading = new Rect(one + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonPrisonerDefaultMeds = new Rect(two + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonSlaveDefaultDrugs = new Rect(three + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonSlaveDefaultReading = new Rect(four + alignCenter, rect.y, buttonWidth, buttonHeight);

                if (MenuButton(buttonDefaultDrugs, AssignManager.DefaultDrugPolicy.label))
                {
                    OpenDrugSelectMenu(PawnType.Colonist);
                }

                if (MenuButton(buttonDefaultReading, AssignManager.DefaultReadingPolicy.label))
                {
                    OpenReadingSelectMenu(PawnType.Colonist);
                }

                if (MenuButton(buttonPrisonerDefaultMeds, AssignManager.DefaultPrisonerMedicinePolicy.GetLabel()))
                {
                    OpenMedicineSelectMenu(PawnType.Prisoner);
                }

                if (ModsConfig.IdeologyActive)
                {
                    if (MenuButton(buttonSlaveDefaultDrugs, AssignManager.DefaultSlaveDrugPolicy.label))
                    {
                        OpenDrugSelectMenu(PawnType.Slave);
                    }

                    if (MenuButton(buttonSlaveDefaultReading, AssignManager.DefaultSlaveReadingPolicy.label))
                    {
                        OpenReadingSelectMenu(PawnType.Slave);
                    }
                }
            }
            else if (rowNumber == 3) //third  row
            {
                Rect buttonDefaultMeds = new Rect(0f + alignCenter, rect.y, buttonWidth, buttonHeight);
                Rect buttonSlaveDefaultMeds = new Rect(three + alignCenter, rect.y, buttonWidth, buttonHeight);

                if (MenuButton(buttonDefaultMeds, AssignManager.DefaultMedsPolicy.GetLabel()))
                {
                    OpenMedicineSelectMenu(PawnType.Colonist);
                }

                if (ModsConfig.IdeologyActive)
                {
                    if (MenuButton(buttonSlaveDefaultMeds, AssignManager.DefaultSlaveMedicinePolicy.GetLabel()))
                    {
                        OpenMedicineSelectMenu(PawnType.Slave);
                    }
                }
            }
            else //forth row
            {
                if (Widget_ModsAvailable.WTBAvailable) 
                {
                    Rect buttonDefaultWeapons = new Rect(0f + alignCenter, rect.y, buttonWidth, buttonHeight);
                    if (MenuButton(buttonDefaultWeapons, Widget_WeaponsTabReborn.GetLoadoutNameById(WeaponsManager.DefaultWeaponsLoadoutById)))
                    {
                        OpenWeaponsSelectMenu(PawnType.Colonist);
                    }
                }
            }
            
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        /// <summary>A button that opens a menu: themed or the game's, recording where it is so the menu opens against it.</summary>
        private static bool MenuButton(Rect rect, string label)
        {
            if (!PresetLook.TextButton(rect, label))
            {
                return false;
            }

            PresetLook.AnchorNextMenu(rect);
            return true;
        }

        /// <summary>A pick-one menu with the current choice lit.</summary>
        private static void OpenMenu<T>(string titleKey, IEnumerable<T> items, Func<T, string> label, T current, Action<T> pick,
            Func<T, Texture2D> icon = null)
        {
            var labels = new List<string>();
            var lit = new List<bool>();
            var picks = new List<Action>();
            var icons = icon == null ? null : new List<Texture2D>();
            foreach (T item in items)
            {
                T picked = item;
                labels.Add(label(picked));
                lit.Add(EqualityComparer<T>.Default.Equals(picked, current));
                picks.Add(() => pick(picked));
                icons?.Add(icon(picked));
            }

            PresetLook.Menu(titleKey.Translate(), labels, lit, picks, icons);
        }

        private static void OpenOutfitSelectMenu(PawnType type)
        {
            bool slave = type == PawnType.Slave;
            OpenMenu(slave ? "BPC.SelectedSlaveDefaultOutfit" : "BPC.SelectedDefaultOutfit",
                Current.Game.outfitDatabase.AllOutfits, p => p.label,
                slave ? AssignManager.DefaultSlaveOutfit : AssignManager.DefaultOutfit,
                apparelPolicy =>
                {
                    if (type == PawnType.Colonist)
                    {
                        AssignManager.DefaultOutfit = apparelPolicy;
                    }
                    else if (ModsConfig.IdeologyActive && type == PawnType.Slave)
                    {
                        AssignManager.DefaultSlaveOutfit = apparelPolicy;
                    }
                });
        }

        private static void OpenDrugSelectMenu(PawnType type)
        {
            bool slave = type == PawnType.Slave;
            OpenMenu(slave ? "BPC.SelectedSlaveDefaultDrugs" : "BPC.SelectedDefaultDrug",
                Current.Game.drugPolicyDatabase.AllPolicies, p => p.label,
                slave ? AssignManager.DefaultSlaveDrugPolicy : AssignManager.DefaultDrugPolicy,
                drugPolicy =>
                {
                    if (type == PawnType.Colonist)
                    {
                        AssignManager.DefaultDrugPolicy = drugPolicy;
                    }
                    else if (ModsConfig.IdeologyActive && type == PawnType.Slave)
                    {
                        AssignManager.DefaultSlaveDrugPolicy = drugPolicy;
                    }
                });
        }

        private static void OpenReadingSelectMenu(PawnType type)
        {
            bool slave = type == PawnType.Slave;
            OpenMenu(slave ? "BPC.SelectedSlaveDefaultReading" : "BPC.SelectedDefaultReading",
                Current.Game.readingPolicyDatabase.AllReadingPolicies, p => p.label,
                slave ? AssignManager.DefaultSlaveReadingPolicy : AssignManager.DefaultReadingPolicy,
                readingPolicy =>
                {
                    if (type == PawnType.Colonist)
                    {
                        AssignManager.DefaultReadingPolicy = readingPolicy;
                    }
                    else if (ModsConfig.IdeologyActive && type == PawnType.Slave)
                    {
                        AssignManager.DefaultSlaveReadingPolicy = readingPolicy;
                    }
                });
        }

        internal static MedicalCareCategory[] medicalCategories = Enum.GetValues(typeof(MedicalCareCategory)).Cast<MedicalCareCategory>().ToArray();

        private static void OpenMedicineSelectMenu(PawnType type)
        {
            string titleKey;
            MedicalCareCategory current;
            switch (type)
            {
                case PawnType.Prisoner:
                    titleKey = "BPC.SelectedPrisonerDefaultMeds";
                    current = AssignManager.DefaultPrisonerMedicinePolicy;
                    break;
                case PawnType.Slave:
                    titleKey = "BPC.SelectedSlaveDefaultMeds";
                    current = AssignManager.DefaultSlaveMedicinePolicy;
                    break;
                default:
                    titleKey = "BPC.SelectedDefaultMeds";
                    current = AssignManager.DefaultMedsPolicy;
                    break;
            }

            OpenMenu(titleKey, medicalCategories, c => c.GetLabel(), current,
                category =>
                {
                    if (type == PawnType.Colonist)
                    {
                        AssignManager.DefaultMedsPolicy = category;
                    }
                    else if (type == PawnType.Prisoner)
                    {
                        AssignManager.DefaultPrisonerMedicinePolicy = category;
                    }
                    else if (ModsConfig.IdeologyActive && type == PawnType.Slave)
                    {
                        AssignManager.DefaultSlaveMedicinePolicy = category;
                    }
                },
                category => Resources.Textures.medcareGraphics[(int)category]);
        }

        private static void OpenWeaponsSelectMenu(PawnType type)
        {
            Dictionary<string, int> weaponsLoadoutDatabase = Widget_WeaponsTabReborn.GetWeaponsLoadoutsDatabase();
            if (weaponsLoadoutDatabase == null)
            {
                return;
            }

            int current = WeaponsManager.DefaultWeaponsLoadoutById;
            OpenMenu("BPC.SelectedDefaultWeapons", weaponsLoadoutDatabase.ToList(), l => l.Key,
                weaponsLoadoutDatabase.FirstOrDefault(l => l.Value == current),
                weaponLoadout => WeaponsManager.DefaultWeaponsLoadoutById = weaponLoadout.Value);
        }

        private static void OpenFoodSelectMenu(PawnType type)
        {
            string titleKey;
            FoodPolicy current;
            switch (type)
            {
                case PawnType.Prisoner:
                    titleKey = "BPC.SelectedPrisonerDefaultFood";
                    current = AssignManager.DefaultPrisonerFoodPolicy;
                    break;
                case PawnType.Slave:
                    titleKey = "BPC.SelectedSlaveDefaultFood";
                    current = AssignManager.DefaultSlaveFoodPolicy;
                    break;
                default:
                    titleKey = "BPC.SelectedDefaultFood";
                    current = AssignManager.DefaultFoodPolicy;
                    break;
            }

            OpenMenu(titleKey, Current.Game.foodRestrictionDatabase.AllFoodRestrictions, p => p.label, current,
                foodPolicy =>
                {
                    if (type == PawnType.Colonist)
                    {
                        AssignManager.DefaultFoodPolicy = foodPolicy;
                    }
                    else if (type == PawnType.Prisoner)
                    {
                        AssignManager.DefaultPrisonerFoodPolicy = foodPolicy;
                    }
                    else if (ModsConfig.IdeologyActive && type == PawnType.Slave)
                    {
                        AssignManager.DefaultSlaveFoodPolicy = foodPolicy;
                    }
                });
        }

        private static void DoAlertRow(Rect rect)
        {
            float columnWidth = rect.width / (NTABSCOLUMNS * 2);
            float buttonWidth = 4f * columnWidth / 5f;
            int alertLevel = 1;
            float posX = 0;
            
            for (int num = 0; num < sections.Count; num++)
            {
                var section = sections[num];
                Rect label = new Rect(posX, rect.y, columnWidth, rect.height + 6f);
                posX += columnWidth;
                Rect buttonAlert = new Rect(posX, rect.y, buttonWidth, rect.height + 6f);
                posX += columnWidth;

                PresetLook.Label(label, section.HeaderLabelKey.Translate(), PresetLook.LabelStyle.Centered);
                DrawAlertButton(alertLevel, buttonAlert, section);
            }
        }

        private static void DrawAlertButton(int alertLevel, Rect buttonWorkAlert, PolicySection section)
        {
            var type = section.Type;
            if (MenuButton(buttonWorkAlert, AlertManager.GetAlertPolicy(alertLevel, type).label))
            {
                OpenPolicySelectMenu(alertLevel, section);
            }
        }

        private static void OpenPolicySelectMenu(int alertLevel, PolicySection section)
        {
            Policy current = AlertManager.GetAlertPolicy(alertLevel, section.Type);
            OpenMenu(section.HeaderLabelKey, section.Policies, p => p.label, current,
                policy => AlertManager.SaveState(alertLevel, section.Type, policy));
        }

        class PolicySection
        {
            public Resources.Type Type { get; private set; }
            public string HeaderLabelKey { get; private set; }
            public string NewButtonLabelKey { get; private set; }
            public List<Policy> Policies { get; private set; }

            public static PolicySection Create(Resources.Type type, List<Policy> policies)
            {
                var newSection = new PolicySection
                {
                    Type = type,
                    HeaderLabelKey = GetHeaderLabelKey(type),
                    NewButtonLabelKey = GetNewButtonLabelKey(type),
                    Policies = policies,
                };
                return newSection;
            }

            private static string GetHeaderLabelKey(Resources.Type type)
            {
                switch (type)
                {
                    case Resources.Type.work:
                        return "BPC.WorkTab";
                    case Resources.Type.restrict:
                        return "BPC.RestrictTab";
                    case Resources.Type.assign:
                        return "BPC.AssignTab";
                    case Resources.Type.animal:
                        return "BPC.AnimalTab";
                    case Resources.Type.mech:
                        return "BPC.MechTab";
                    case Resources.Type.weapons:
                        return "BPC.WeaponsTab";
                    case Resources.Type.robots:
                        return "BPC.RobotsTab";
                }

                Log.Warning("[BPC] Missing policy label for " + type + ".");
                return type.ToString();
            }

            private static string GetNewButtonLabelKey(Resources.Type type)
            {
                switch (type)
                {
                    case Resources.Type.work:
                        return "BPC.NewWorkPolicy";
                    case Resources.Type.restrict:
                        return "BPC.NewRestrictPolicy";
                    case Resources.Type.assign:
                        return "BPC.NewAssignPolicy";
                    case Resources.Type.animal:
                        return "BPC.NewAnimalPolicy";
                    case Resources.Type.mech:
                        return "BPC.NewMechPolicy";
                    case Resources.Type.weapons:
                        return "BPC.NewWeaponsPolicy";
                    case Resources.Type.robots:
                        return "BPC.NewRobotsPolicy";
                }

                Log.Warning("[BPC] Missing policy label for " + type + ".");
                return type.ToString();
            }
        }
    }
}


