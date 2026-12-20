using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// A single Grip equips the item. The player can release the button immediately.
public sealed class ProtectiveEquipment : MonoBehaviour
{
    [SerializeField] private XRSimpleInteractable gloves;
    [SerializeField] private XRSimpleInteractable helmet;
    [SerializeField] private Material gloveMaterial;
    [SerializeField] private SkinnedMeshRenderer[] hands;
    [SerializeField] private Transform head;
    [SerializeField] private Transform helmetModel;

    public XRSimpleInteractable Gloves => gloves;
    public XRSimpleInteractable Helmet => helmet;

    private void OnEnable()
    {
        gloves.selectEntered.AddListener(EquipGloves);
        helmet.selectEntered.AddListener(EquipHelmet);
    }

    private void OnDisable()
    {
        gloves.selectEntered.RemoveListener(EquipGloves);
        helmet.selectEntered.RemoveListener(EquipHelmet);
    }

    private void EquipGloves(SelectEnterEventArgs args)
    {
        foreach (var hand in hands)
            hand.sharedMaterial = gloveMaterial;
        gloves.gameObject.SetActive(false);
    }

    private void EquipHelmet(SelectEnterEventArgs args)
    {
        helmetModel.SetParent(head, true);
        helmetModel.SetLocalPositionAndRotation(new Vector3(0f, .115f, -.06f), Quaternion.identity);
        // Keep the shell out of both eyes, including when the headset tilts.
        foreach (var surface in helmetModel.GetComponentsInChildren<Renderer>())
            surface.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        helmet.gameObject.SetActive(false);
    }
}
