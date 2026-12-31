using Assets.Scripts.Networks;
using Assets.Scripts.Objects;
using modularconsolemod;
using UnityEngine;

namespace MoreModularConsoleDevices
{
    /// <summary>
    /// Utility Button with the Color, On and Power states of the Logic Button Square.
    /// The overrides are those of ModularConsolesReloaded's StructureConsoleButton.
    /// </summary>
    public class StructureConsoleUtilityButtonColor : StructureConsoleUtilityButton
    {
        public MeshRenderer emissiveRenderer;

        public override void Awake()
        {
            base.Awake();
            if (!IsCursor) this.InitializeEmissive(emissiveRenderer);
        }

        protected override void AssessPower(CableNetwork cableNetwork, bool isOn)
        {
            (Board as IPoweredBoard)?.AssessPower(this, isOn);
        }

        public override void OnInteractableUpdated(Interactable interactable)
        {
            base.OnInteractableUpdated(interactable);
            this.SyncMaterials();
        }

        public override void SetCustomColor(int index, bool emissive = false)
        {
            emissive = this.CheckEmissive(emissiveRenderer);
            base.SetCustomColor(index, emissive);
            this.SetEmissive(emissiveRenderer, emissive);
        }
    }
}
