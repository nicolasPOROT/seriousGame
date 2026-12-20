using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

// The grip transforms follow the animated palms. Aim the shaft along the tracked
// controller instead so the two hands can share the same screwdriver.
public sealed class ScrewdriverPose : XRBaseGrabTransformer
{
    [SerializeField] private Transform tip;

    public override void Process(XRGrabInteractable tool, XRInteractionUpdateOrder.UpdatePhase phase,
        ref Pose targetPose, ref Vector3 localScale)
    {
        if (!tool.isSelected)
            return;

        var hand = tool.interactorsSelecting[0];
        var grip = hand.GetAttachTransform(tool);
        var controller = hand.transform.parent;
        targetPose.rotation = controller.rotation * Quaternion.Inverse(tip.localRotation);
        var offset = Vector3.Scale(tool.attachTransform.localPosition, localScale);
        targetPose.position = grip.position - targetPose.rotation * offset;
    }
}
