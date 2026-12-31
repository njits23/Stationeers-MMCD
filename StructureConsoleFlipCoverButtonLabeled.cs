using Assets.Scripts.Objects;
using modularconsolemod;
using UnityEngine;

namespace MoreModularConsoleDevices
{
    /// <summary>Flip Cover Button that shows its label on its face, the way StructureConsoleUtilityButton does.</summary>
    public class StructureConsoleFlipCoverButtonLabeled : StructureConsoleButton
    {
        const int TextureSize = 512;

        public MeshRenderer labelRenderer;
        RenderTexture _textTexture;

        public override void Awake()
        {
            base.Awake();
            if (IsCursor) return;
            this.InitializeText(labelRenderer, 0, ref _textTexture, TextureSize, TextureSize);
            UpdateLabelText();
        }

        public override void OnFinishedThingSync()
        {
            base.OnFinishedThingSync();
            UpdateLabelText();
        }

        public override void OnRenamed()
        {
            base.OnRenamed();
            UpdateLabelText();
        }

        public override void DeserializeSave(ThingSaveData baseData)
        {
            base.DeserializeSave(baseData);
            UpdateLabelText();
        }

        void UpdateLabelText()
        {
            var text = string.IsNullOrEmpty(CustomName) ? DisplayName : CustomName;
            TextQueue.RenderText(this, _textTexture, text.EndsWith("*") ? "" : text);
        }
    }
}
