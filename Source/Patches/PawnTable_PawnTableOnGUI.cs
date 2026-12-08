using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace BetterPawnControlForked.Patches
{

    [HarmonyPatch(typeof(PawnTable), nameof(PawnTable.PawnTableOnGUI))]
    static class PawnTable_PawnTableOnGUI
    {
        private const string NUMBERS_DEFNAME = "Numbers_Animals";
        private const string WEAPONSTAB_DEFNAME = "WeaponsTab";
        private const string MISCROBOTS_AIROBOTS_DEFNAME = "AIRobots";

        static void Postfix(PawnTable __instance, Vector2 position, PawnTableDef ___def)
        {

            if (___def == PawnTableDefOf.Assign)
            {
                DrawAssignBPCButtons(position, __instance.Size.y + 15f, PawnCompatibility.HumanlikePolicyPawns(Find.CurrentMap).Where(PawnCompatibility.SupportsAssign).ToList());
            }

            if (___def == PawnTableDefOf.Restrict)
            {
                DrawSheduleBPCButtons(position, __instance.Size.y + 15f, PawnCompatibility.HumanlikePolicyPawns(Find.CurrentMap).Where(PawnCompatibility.SupportsSchedule).ToList());
            }

            if (___def == PawnTableDefOf.Work && !Widget_ModsAvailable.DisableBPCOnWorkTab)
            {
                DrawWorkBPCButtons(position, __instance.Size.y + 15f, PawnCompatibility.HumanlikePolicyPawns(Find.CurrentMap).Where(PawnCompatibility.SupportsWork).ToList());
            }

            if (___def == PawnTableDefOf.Animals || ___def.defName == NUMBERS_DEFNAME)
            {
                DrawAnimalBPCButtons(position, __instance.Size.y + 15f);
            }

            if (___def == PawnTableDefOf.Mechs)
            {
                DrawMechBPCButtons(__instance, position);
            }

            if (___def.defName == WEAPONSTAB_DEFNAME && Widget_ModsAvailable.WTBAvailable)
            {
                DrawWeaponsBPCButtons(__instance, position, PawnCompatibility.HumanlikePolicyPawns(Find.CurrentMap).Where(PawnCompatibility.SupportsWeapons).ToList());
            }

            if (___def.defName == MISCROBOTS_AIROBOTS_DEFNAME && Widget_ModsAvailable.MiscRobotsAvailable)
            {
                DrawMiscRobotsBPCButtons(__instance, position);
            }
        }

        internal static void DrawWorkBPCButtons(Vector2 position, float yOffset, List<Pawn> colonists)
        {
            if (WorkManager.DirtyPolicy)
            {
                WorkManager.LoadState(WorkManager.links, colonists, WorkManager.GetActivePolicy());
                WorkManager.DirtyPolicy = false;
            }

            DrawBPCButtons_WorkTab(position, 5f, yOffset, colonists);
        }

        internal static void DrawAnimalBPCButtons(Vector2 position, float yOffset)
        {
            var animals = AnimalManager.Animals().ToList();
            if (AnimalManager.DirtyPolicy)
            {
                AnimalManager.LoadState(AnimalManager.links, animals, AnimalManager.GetActivePolicy());
                AnimalManager.DirtyPolicy = false;
            }

            if (Widget_ModsAvailable.AnimalTabAvailable)
            {
                position.x += 40f;
                position.y += 7f;
            }

            DrawBPCButtons_AnimalTab(position, 5f, yOffset);
        }

        internal static void DrawSheduleBPCButtons(Vector2 position, float yOffset, List<Pawn> colonists)
        {

            if (ScheduleManager.DirtyPolicy)
            {
                ScheduleManager.LoadState(ScheduleManager.links, colonists, ScheduleManager.GetActivePolicy());
                ScheduleManager.DirtyPolicy = false;
            }

            if (Widget_ModsAvailable.CSLAvailable)
            {
                position.x += 87f;
            }

            DrawBPCButtons_ScheduleTab(position, 5f, yOffset, colonists);
        }

        internal static void DrawAssignBPCButtons(Vector2 position, float yOffset, List<Pawn> colonists)
        {
            if (AssignManager.DirtyPolicy)
            {
                AssignManager.LoadState(AssignManager.links, colonists, AssignManager.GetActivePolicy());
                AssignManager.DirtyPolicy = false;
            }

            DrawBPCButtons_AssignTab(position, 5f, yOffset, colonists);
        }

        private static void DrawMechBPCButtons(PawnTable __instance, Vector2 position)
        {
            var mechs = MechManager.Mechs().ToList();
            if (MechManager.DirtyPolicy)
            {
                MechManager.LoadState(MechManager.links, mechs, MechManager.GetActivePolicy());
                MechManager.DirtyPolicy = false;
            }

            DrawBPCButtons_MechTab(position, 5f, __instance.Size.y + 15f);
        }

        private static void DrawWeaponsBPCButtons(PawnTable __instance, Vector2 position, List<Pawn> colonists)
        {
            if (WeaponsManager.DirtyPolicy)
            {
                WeaponsManager.LoadState(WeaponsManager.links, colonists, WeaponsManager.GetActivePolicy());
                WeaponsManager.DirtyPolicy = false;
            }

            DrawBPCButtons_WeaponsTab(position, 5f, __instance.Size.y + 15f, colonists);
        }

        private static void DrawMiscRobotsBPCButtons(PawnTable __instance, Vector2 position)
        {
            var robots = RobotManager.Robots().ToList();
            if (RobotManager.DirtyPolicy)
            {
                RobotManager.LoadState(RobotManager.links, robots, RobotManager.GetActivePolicy());
                RobotManager.DirtyPolicy = false;
            }

            DrawBPCButtons_RobotsTab(position, 5f, __instance.Size.y + 15f, robots);
        }

        /// <summary>
        /// What one tab's preset row shows and does; copy and paste are left null on tabs without them. Each tab
        /// keeps one, made once, so drawing the row every frame allocates nothing; the frame's pawns are passed in.
        /// </summary>
        private sealed class PresetRow
        {
            public string captionKey;
            public System.Func<string> activeLabel;
            public System.Action<List<Pawn>> openMenu;
            public System.Action copy;
            public string copyTipKey = "BPC.Copy";
            public System.Func<bool> showPaste;
            public System.Action paste;
            public string pasteTipKey = "BPC.Paste";
        }

        private static void DrawPresetRow(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace, PresetRow row, List<Pawn> pawns)
        {
            Rect pos = new Rect(position.x + X_ExtraSpace, position.y + Y_ExtraSpace, 600f, 65f);
            float offSetX = 0f;
            float offSetY = -8f;

            if (Verse.Prefs.DisableTinyText)
            {
                offSetY = -6f;
            }

            GUI.BeginGroup(pos);

            Rect rect1 = new Rect(offSetX, offSetY, 165f, Mathf.Round(pos.height / 3f));
            PresetLook.Caption(rect1, row.captionKey.Translate());

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Rect rect2 = new Rect(offSetX, Mathf.Round(pos.height / 4f) - 4f, rect1.width, Mathf.Round(pos.height / 4f) + 4f);

            if (PresetLook.TextButton(rect2, row.activeLabel()))
            {
                PresetLook.AnchorNextMenu(rect2);
                row.openMenu(pawns);
            }

            offSetX += rect1.width;
            Rect rect3 = new Rect(offSetX, 0f, 20f, Mathf.Round(pos.height / 2f));
            if (PresetLook.Themed)
            {
                // The themed buttons are square: one 24px slot per icon, beside the preset button.
                offSetX += 4f;
                if (PresetLook.IconButton(new Rect(offSetX, rect2.y, 24f, 24f), PresetLook.SettingsIcon, Resources.Textures.Settings, "BPC.Settings".Translate()))
                {
                    Find.WindowStack.Add(new Dialog_ManagePolicies(Find.CurrentMap));
                }

                if (row.copy != null)
                {
                    offSetX += 28f;
                    if (PresetLook.IconButton(new Rect(offSetX, rect2.y, 24f, 24f), PresetLook.CopyIcon, Resources.Textures.Copy, row.copyTipKey.Translate()))
                    {
                        row.copy();
                    }
                }

                if (row.copy != null && row.showPaste())
                {
                    offSetX += 28f;
                    if (PresetLook.IconButton(new Rect(offSetX, rect2.y, 24f, 24f), PresetLook.PasteIcon, Resources.Textures.Paste, row.pasteTipKey.Translate()))
                    {
                        row.paste();
                    }
                }

                GUI.EndGroup();
                return;
            }

            if (Widgets.ButtonText(rect3, "", true, false, true))
            {
                Find.WindowStack.Add(new Dialog_ManagePolicies(Find.CurrentMap));
            }
            Rect rect4 = new Rect(offSetX + 4f, rect3.height / 4f, 14f, 14f);
            GUI.DrawTexture(rect4, Resources.Textures.Settings);
            TooltipHandler.TipRegion(rect4, "BPC.Settings".Translate());

            if (row.copy != null)
            {
                offSetX += rect3.width;
                Rect rect5 = new Rect(offSetX + 3f, rect3.height / 4f - 6f, 21f, 28f);
                if (Widgets.ButtonImage(rect5, Resources.Textures.Copy))
                {
                    row.copy();
                }
                TooltipHandler.TipRegion(rect5, row.copyTipKey.Translate());

                if (row.showPaste())
                {
                    offSetX += rect3.width;
                    Rect rect6 = new Rect(offSetX + 3f, rect3.height / 4f - 6f, 21f, 28f);
                    if (Widgets.ButtonImage(rect6, Resources.Textures.Paste))
                    {
                        row.paste();
                    }
                    TooltipHandler.TipRegion(rect6, row.pasteTipKey.Translate());
                }
            }

            GUI.EndGroup();
        }


        private static System.Action CopyAction(System.Action copy, System.Action showPaste) => () =>
        {
            copy();
            SoundDefOf.Tick_High.PlayOneShotOnCamera(null);
            showPaste();
        };

        private static System.Action PasteAction(System.Action paste) => () =>
        {
            paste();
            SoundDefOf.Tick_Low.PlayOneShotOnCamera(null);
        };

        private static readonly PresetRow AssignRow = new PresetRow
        {
            captionKey = "BPC.CurrentAssignPolicy",
            activeLabel = () => AssignManager.GetActivePolicy().label,
            openMenu = colonists =>
            {
                AssignManager.SaveCurrentState(colonists);
                OpenAssignPolicySelectMenu(AssignManager.links, colonists);
            },
            copy = CopyAction(AssignManager.CopyToClipboard, () => AssignManager.showPaste = true),
            showPaste = () => AssignManager.showPaste,
            paste = PasteAction(AssignManager.PasteToActivePolicy),
        };

        private static void DrawBPCButtons_AssignTab(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace, List<Pawn> colonists) =>
            DrawPresetRow(position, X_ExtraSpace, Y_ExtraSpace, AssignRow, colonists);

        private static void OpenAssignPolicySelectMenu(List<AssignLink> links, List<Pawn> pawns)
        {
            OpenPresetMenu("BPC.CurrentAssignPolicy", AssignManager.policies, AssignManager.GetActivePolicy(),
                policy => AssignManager.LoadState(links, pawns, policy),
                AssignManager.DefaultPreset, () => AssignManager.ResetActivePresetToDefault(pawns));
        }

        /// <summary>
        /// The preset menu: every preset, the active one lit, then, on tabs whose presets follow a default,
        /// an entry that makes every setting of the active non-default preset follow the default preset again.
        /// </summary>
        private static void OpenPresetMenu(string titleKey, List<Policy> policies, Policy active, System.Action<Policy> load,
            Policy defaultPreset = null, System.Action resetToDefault = null)
        {
            var labels = new List<string>();
            var lit = new List<bool>();
            var picks = new List<System.Action>();

            foreach (Policy policy in policies)
            {
                Policy picked = policy;
                labels.Add(picked.label);
                lit.Add(active != null && active.id == picked.id);
                picks.Add(() => load(picked));
            }

            if (resetToDefault != null && active != null && defaultPreset != null && active.id != defaultPreset.id)
            {
                labels.Add("BPC.FollowDefaultPreset".Translate(active.label, defaultPreset.label));
                lit.Add(false);
                picks.Add(resetToDefault);
            }

            PresetLook.Menu(titleKey.Translate(), labels, lit, picks);
        }

        private static readonly PresetRow ScheduleRow = new PresetRow
        {
            captionKey = "BPC.CurrentRestrictPolicy",
            activeLabel = () => ScheduleManager.GetActivePolicy().label,
            openMenu = colonists =>
            {
                ScheduleManager.SaveCurrentState(colonists);
                OpenSchedulePolicySelectMenu(ScheduleManager.links, colonists);
            },
            copy = CopyAction(ScheduleManager.CopyToClipboard, () => ScheduleManager.showPaste = true),
            copyTipKey = "BPC.CopySchedule",
            showPaste = () => ScheduleManager.showPaste,
            paste = PasteAction(ScheduleManager.PasteToActivePolicy),
            pasteTipKey = "BPC.PasteSchedule",
        };

        private static void DrawBPCButtons_ScheduleTab(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace, List<Pawn> colonists) =>
            DrawPresetRow(position, X_ExtraSpace, Y_ExtraSpace, ScheduleRow, colonists);

        private static void OpenSchedulePolicySelectMenu(List<ScheduleLink> links, List<Pawn> pawns)
        {
            OpenPresetMenu("BPC.CurrentRestrictPolicy", ScheduleManager.policies, ScheduleManager.GetActivePolicy(),
                policy => ScheduleManager.LoadState(links, pawns, policy),
                ScheduleManager.DefaultPreset, () => ScheduleManager.ResetActivePresetToDefault(pawns));
        }

        private static readonly PresetRow WorkRow = new PresetRow
        {
            captionKey = "BPC.CurrentWorkPolicy",
            activeLabel = () => WorkManager.GetActivePolicy().label,
            openMenu = colonists =>
            {
                WorkManager.SaveCurrentState(colonists);
                OpenWorkPolicySelectMenu(WorkManager.links, colonists);
            },
            copy = CopyAction(WorkManager.CopyToClipboard, () => WorkManager.showPaste = true),
            showPaste = () => WorkManager.showPaste,
            paste = PasteAction(WorkManager.PasteToActivePolicy),
        };

        private static void DrawBPCButtons_WorkTab(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace, List<Pawn> colonists) =>
            DrawPresetRow(position, X_ExtraSpace, Y_ExtraSpace, WorkRow, colonists);

        internal static void OpenWorkPolicySelectMenu(
            List<WorkLink> links, List<Pawn> pawns)
        {
            OpenPresetMenu("BPC.CurrentWorkPolicy", WorkManager.policies, WorkManager.GetActivePolicy(),
                policy => WorkManager.LoadState(links, pawns, policy),
                WorkManager.DefaultPreset, () => WorkManager.ResetActivePresetToDefault(pawns));
        }

        private static readonly PresetRow AnimalRow = new PresetRow
        {
            captionKey = "BPC.CurrentAnimalPolicy",
            activeLabel = () => AnimalManager.GetActivePolicy().label,
            openMenu = _ =>
            {
                AnimalManager.SaveCurrentState(AnimalManager.Animals().ToList());
                OpenAnimalPolicySelectMenu(AnimalManager.links, AnimalManager.Animals().ToList());
            },
        };

        private static void DrawBPCButtons_AnimalTab(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace) =>
            DrawPresetRow(position, X_ExtraSpace, Y_ExtraSpace, AnimalRow, null);

        private static void OpenAnimalPolicySelectMenu(List<AnimalLink> links, List<Pawn> pawns)
        {
            OpenPresetMenu("BPC.CurrentAnimalPolicy", AnimalManager.policies, AnimalManager.GetActivePolicy(),
                policy => AnimalManager.LoadState(links, pawns, policy));
        }

        private static readonly PresetRow MechRow = new PresetRow
        {
            captionKey = "BPC.CurrentMechPolicy",
            activeLabel = () => MechManager.GetActivePolicy().label,
            openMenu = _ =>
            {
                MechManager.SaveCurrentState(MechManager.Mechs().ToList());
                OpenMechPolicySelectMenu(MechManager.links, MechManager.Mechs().ToList());
            },
            copy = CopyAction(MechManager.CopyToClipboard, () => MechManager.showPaste = true),
            showPaste = () => MechManager.showPaste,
            paste = PasteAction(MechManager.PasteToActivePolicy),
        };

        private static void DrawBPCButtons_MechTab(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace) =>
            DrawPresetRow(position, X_ExtraSpace, Y_ExtraSpace, MechRow, null);

        private static void OpenMechPolicySelectMenu(List<MechLink> links, List<Pawn> pawns)
        {
            OpenPresetMenu("BPC.CurrentMechPolicy", MechManager.policies, MechManager.GetActivePolicy(),
                policy => MechManager.LoadState(links, pawns, policy));
        }

        private static readonly PresetRow WeaponsRow = new PresetRow
        {
            captionKey = "BPC.CurrentWeaponsPolicy",
            activeLabel = () => WeaponsManager.GetActivePolicy().label,
            openMenu = colonists =>
            {
                WeaponsManager.SaveCurrentState(colonists);
                OpenWeaponsPolicySelectMenu(WeaponsManager.links, colonists);
            },
            copy = CopyAction(WeaponsManager.CopyToClipboard, () => WeaponsManager.showPaste = true),
            showPaste = () => WeaponsManager.showPaste,
            paste = PasteAction(WeaponsManager.PasteToActivePolicy),
        };

        private static void DrawBPCButtons_WeaponsTab(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace, List<Pawn> colonists) =>
            DrawPresetRow(position, X_ExtraSpace, Y_ExtraSpace, WeaponsRow, colonists);

        private static readonly PresetRow RobotsRow = new PresetRow
        {
            captionKey = "BPC.CurrentRobotsPolicy",
            activeLabel = () => RobotManager.GetActivePolicy().label,
            openMenu = pawns =>
            {
                RobotManager.SaveCurrentState(pawns);
                OpenRobotsPolicySelectMenu(RobotManager.links, pawns);
            },
        };

        private static void DrawBPCButtons_RobotsTab(Vector2 position, float X_ExtraSpace, float Y_ExtraSpace, List<Pawn> pawns) =>
            DrawPresetRow(position, X_ExtraSpace, Y_ExtraSpace, RobotsRow, pawns);

        private static void OpenWeaponsPolicySelectMenu(List<WeaponsLink> links, List<Pawn> pawns)
        {
            OpenPresetMenu("BPC.CurrentWeaponsPolicy", WeaponsManager.policies, WeaponsManager.GetActivePolicy(),
                policy => WeaponsManager.LoadState(links, pawns, policy));
        }

        private static void OpenRobotsPolicySelectMenu(List<RobotLink> links, List<Pawn> pawns)
        {
            OpenPresetMenu("BPC.CurrentRobotsPolicy", RobotManager.policies, RobotManager.GetActivePolicy(),
                policy => RobotManager.LoadState(links, pawns, policy));
        }
    }
}
