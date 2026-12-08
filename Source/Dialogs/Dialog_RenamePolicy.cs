using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BetterPawnControlForked
{
    public class Dialog_RenamePolicy : Dialog_Rename<Policy>
    {
        private Policy policy = null;
        private readonly int maxLength = 12;
        private Resources.Type type = Resources.Type.animal;

        public Dialog_RenamePolicy(Policy policy, Resources.Type type) : base(policy)
        {
            this.policy = policy;
            this.curName = policy.label;
            this.type = type;
            // In the UI Rethemed look the window draws its own background, title bar and close button.
            this.doCloseX = !PresetLook.Themed;
            this.doWindowBackground = !PresetLook.Themed;
        }

        private const string FieldName = "BPCRenameField";
        private const float ThemedPad = 18f;
        private bool focusedField;
        private float openedAt;

        public override Vector2 InitialSize => PresetLook.Themed ? new Vector2(340f, 170f) : base.InitialSize;

        protected override float Margin => PresetLook.Themed ? 0f : base.Margin;

        public override void PostOpen()
        {
            base.PostOpen();
            openedAt = Time.realtimeSinceStartup;
        }

        /// <summary>
        /// The game's rename window in the UI Rethemed look. It keeps the game's steps: Enter or OK accepts, a rejected
        /// name shows the reason, and an accepted one sets the label before OnRenamed.
        /// </summary>
        public override void DoWindowContents(Rect inRect)
        {
            if (!PresetLook.Themed)
            {
                base.DoWindowContents(inRect);
                return;
            }

            // Before the text box, which uses up Enter to leave the field.
            bool accept = false;
            if (Event.current.type == EventType.KeyDown
                && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
            {
                accept = true;
                Event.current.Use();
            }

            PresetLook.WindowFrame(inRect, "Rename".Translate(), Time.realtimeSinceStartup - openedAt, () => Close());

            var field = new Rect(ThemedPad, PresetLook.TitleHeight + 14f, inRect.width - 2f * ThemedPad, 32f);
            // The game takes a name only while it's shorter than MaxNameLength.
            curName = PresetLook.TextBox(field, curName, FieldName, MaxNameLength - 1);
            if (!focusedField)
            {
                UI.FocusControl(FieldName, this);
                focusedField = true;
            }

            var ok = new Rect(inRect.center.x - 80f, inRect.height - ThemedPad - 34f, 160f, 34f);
            if (PresetLook.TextButton(ok, "OK".Translate()) || accept)
            {
                Accept();
            }
        }

        private void Accept()
        {
            AcceptanceReport report = NameIsValid(curName);
            if (!report.Accepted)
            {
                Messages.Message(report.Reason.NullOrEmpty() ? "NameIsInvalid".Translate().ToString() : report.Reason,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            renaming.RenamableLabel = curName;
            OnRenamed(curName);
            Find.WindowStack.TryRemove(this);
        }

        /// <summary>
        /// Copy paste from vanilla
        /// </summary>
        protected override AcceptanceReport NameIsValid(string name)
        {
            AcceptanceReport result = base.NameIsValid(name);
            if (!result.Accepted)
            {
                return result;
            }

            string str = null;

            switch (this.type)
            {
                case Resources.Type.animal:
                    if (AnimalManager.policies.Any((Policy d) => d.label == name))
                    {
                        str = "NameIsInUse".Translate();
                    }
                    break;
                case Resources.Type.assign:
                    if (AssignManager.policies.Any((Policy d) => d.label == name))
                    {
                        str = "NameIsInUse".Translate();
                    }
                    break;
                case Resources.Type.restrict:
                    if (ScheduleManager.policies.Any((Policy d) => d.label == name))
                    {
                        str = "NameIsInUse".Translate();
                    }
                    break;
                case Resources.Type.work:
                    if (WorkManager.policies.Any((Policy d) => d.label == name))
                    {
                        str = "NameIsInUse".Translate();
                    }
                    break;
                case Resources.Type.mech:
                    if (MechManager.policies.Any((Policy d) => d.label == name))
                    {
                        str = "NameIsInUse".Translate();
                    }
                    break;
                case Resources.Type.weapons:
                    if (WeaponsManager.policies.Any((Policy d) => d.label == name))
                    {
                        str = "NameIsInUse".Translate();
                    }
                    break;
                case Resources.Type.robots:
                    if (RobotManager.policies.Any((Policy d) => d.label == name))
                    {
                        str = "NameIsInUse".Translate();
                    }
                    break;
            }
            if (!str.NullOrEmpty())
            {
                return str;
            }
            return true;
        }

        protected override void OnRenamed(string name)
        {
            base.OnRenamed(name);

            bool updateAlertPolicyLabel = false;
            if (AlertManager.GetAlertPolicy(1, this.type).Equals(this.policy))
            {
                updateAlertPolicyLabel = true;
            }

            this.policy.label = this.curName.Length <= maxLength ? this.curName : this.curName.Substring(0, maxLength) + "...";

            if (updateAlertPolicyLabel)
            {
                AlertManager.SaveState(1, this.type, this.policy);
            }
        }
    }
}


