using System;
using Declutter_Main_Buttons_Bar.Presets;
using RimWorld;
using UnityEngine;
using Verse;

namespace Declutter_Main_Buttons_Bar
{
    // Name entry window for presets (import / rename). Modeled on Verse.Dialog_Rename, which
    // cannot be reused: it requires IRenameable, caps names at 28 characters and force-pauses.
    // The accept callback returns null on success (the dialog closes) or a translated error
    // (shown as a RejectInput message; the dialog stays open).
    public class Dialog_PresetName : Window
    {
        private readonly string title;
        private readonly Func<string, string> tryAccept;
        private string curName;
        private bool focusedField;
        private int startAcceptingInputAtFrame;

        private bool AcceptsInput => startAcceptingInputAtFrame <= Time.frameCount;

        public override Vector2 InitialSize => new Vector2(360f, 175f);

        internal Dialog_PresetName(string title, string initialName, Func<string, string> tryAccept)
        {
            this.title = title;
            this.tryAccept = tryAccept;
            curName = initialName ?? string.Empty;
            doCloseX = true;
            forcePause = false;
            closeOnAccept = false;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            startAcceptingInputAtFrame = Time.frameCount + 1;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Small;
            bool accept = false;
            if (Event.current.type == EventType.KeyDown
                && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
            {
                accept = true;
                Event.current.Use();
            }

            Text.Font = GameFont.Medium;
            Rect titleRect = new Rect(inRect.x, inRect.y, inRect.width, Text.LineHeight + 10f);
            Widgets.Label(titleRect, title);
            Text.Font = GameFont.Small;

            GUI.SetNextControlName("DMMBPresetNameField");
            string text = Widgets.TextField(new Rect(0f, titleRect.height, inRect.width, 35f), curName);
            if (AcceptsInput && text.Length <= PresetData.MaxNameLength)
            {
                curName = text;
            }

            if (!focusedField)
            {
                UI.FocusControl("DMMBPresetNameField", this);
                focusedField = true;
            }

            bool clicked = Widgets.ButtonText(new Rect(15f, inRect.height - 35f - 10f, inRect.width - 30f, 35f), "OK");
            if (!(clicked || accept))
            {
                return;
            }

            string error = PresetStore.ValidateName(curName);
            if (error == null)
            {
                error = tryAccept(curName.Trim());
            }

            if (error != null)
            {
                Messages.Message(error, MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            Find.WindowStack.TryRemove(this);
        }
    }
}
